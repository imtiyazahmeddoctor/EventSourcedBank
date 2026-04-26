using EventSourcedBank.Domain.Accounts;
using EventSourcedBank.Infrastructure.EventStore;
using EventSourcedBank.Infrastructure.ReadModels;
using EventStore.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EventSourcedBank.Infrastructure.Projections;

/// <summary>
/// Background service that subscribes to the ESDB $all stream and updates
/// the Postgres read models. This is the "R" in CQRS that keeps the query side
/// eventually consistent with the command side.
///
/// Resilience features:
///   - Persists checkpoint after each event so restart resumes from last position
///   - On startup, reads checkpoint and resumes from there
///   - Filters out system events ($stream, $metadata, etc.) - they're noise
///   - Idempotent: uses event ID as primary key on transactions so duplicate
///     delivery (at-least-once semantics) is safe
/// </summary>
public class AccountProjector : BackgroundService
{
    private const string ProjectionName = "account-read-models";

    private readonly EventStoreClient _client;
    private readonly EventSerializer _serializer;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AccountProjector> _logger;

    public AccountProjector(
        EventStoreClient client,
        EventSerializer serializer,
        IServiceScopeFactory scopeFactory,
        ILogger<AccountProjector> logger)
    {
        _client = client;
        _serializer = serializer;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Retry loop: if subscription drops, wait and reconnect
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunSubscriptionAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Projector subscription failed. Retrying in 5s...");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task RunSubscriptionAsync(CancellationToken ct)
    {
        var checkpoint = await LoadCheckpointAsync(ct);
        var from = checkpoint is null
            ? FromAll.Start
            : FromAll.After(new Position(checkpoint.CommitPosition, checkpoint.PreparePosition));

        var filter = EventTypeFilter.ExcludeSystemEvents();

        _logger.LogInformation("Projector starting from {From}",
            checkpoint is null ? "beginning" : $"{checkpoint.CommitPosition}/{checkpoint.PreparePosition}");

        // Use the tcs-backed pattern: subscribe with callbacks, await cancellation
        var tcs = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = ct.Register(() => tcs.TrySetResult(null));

        using var subscription = await _client.SubscribeToAllAsync(
            from,
            eventAppeared: async (_, resolvedEvent, cancellationToken) =>
            {
                try
                {
                    await HandleEventAsync(resolvedEvent, cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to handle event {EventId}", resolvedEvent.Event.EventId);
                    throw; // let subscription drop; outer loop reconnects
                }
            },
            filterOptions: new SubscriptionFilterOptions(filter),
            subscriptionDropped: (_, reason, exception) =>
            {
                _logger.LogWarning(exception,
                    "Subscription dropped: {Reason}. Outer loop will retry.", reason);
                tcs.TrySetResult(null);
            },
            cancellationToken: ct
        );

        await tcs.Task;
    }

    private async Task HandleEventAsync(ResolvedEvent resolvedEvent, CancellationToken ct)
    {
        var @event = _serializer.Deserialize(resolvedEvent);

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ReadDbContext>();

        try
        {
            if (@event is not null)
            {
                await ApplyToReadModelAsync(db, @event, ct);
            }
            // Always advance checkpoint so unknown events don't stall the projector
            await SaveCheckpointAsync(db, resolvedEvent.OriginalPosition, ct);
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("duplicate key") == true)
        {
            // Idempotent: event already applied. Just advance checkpoint.
            _logger.LogDebug("Event already applied; advancing checkpoint.");
        }
    }

    private static async Task ApplyToReadModelAsync(ReadDbContext db, object @event, CancellationToken ct)
    {
        switch (@event)
        {
            case AccountOpened e:
                db.AccountSummaries.Add(new AccountSummaryEntity
                {
                    AccountId = e.AccountId,
                    OwnerName = e.OwnerName,
                    Balance = 0m,
                    Currency = e.Currency,
                    IsOpen = true,
                    OpenedAt = e.OccurredAt,
                    UpdatedAt = e.OccurredAt
                });
                break;

            case MoneyDeposited e:
                {
                    var acc = await db.AccountSummaries.FindAsync(new object[] { e.AccountId }, ct);
                    if (acc is null) return;
                    acc.Balance += e.Amount;
                    acc.UpdatedAt = e.OccurredAt;
                    db.Transactions.Add(new TransactionEntity
                    {
                        TransactionId = e.EventId,
                        AccountId = e.AccountId,
                        Type = "Deposit",
                        Amount = e.Amount,
                        Currency = e.Currency,
                        Reference = e.Reference,
                        OccurredAt = e.OccurredAt
                    });
                    break;
                }

            case MoneyWithdrawn e:
                {
                    var acc = await db.AccountSummaries.FindAsync(new object[] { e.AccountId }, ct);
                    if (acc is null) return;
                    acc.Balance -= e.Amount;
                    acc.UpdatedAt = e.OccurredAt;
                    db.Transactions.Add(new TransactionEntity
                    {
                        TransactionId = e.EventId,
                        AccountId = e.AccountId,
                        Type = "Withdrawal",
                        Amount = e.Amount,
                        Currency = e.Currency,
                        Reference = e.Reference,
                        OccurredAt = e.OccurredAt
                    });
                    break;
                }

            case TransferInitiated e:
                {
                    var acc = await db.AccountSummaries.FindAsync(new object[] { e.AccountId }, ct);
                    if (acc is null) return;
                    acc.Balance -= e.Amount;
                    acc.UpdatedAt = e.OccurredAt;
                    db.Transactions.Add(new TransactionEntity
                    {
                        TransactionId = e.EventId,
                        AccountId = e.AccountId,
                        Type = "TransferOut",
                        Amount = e.Amount,
                        Currency = e.Currency,
                        Reference = $"Transfer {e.TransferId} -> {e.DestinationAccountId}",
                        OccurredAt = e.OccurredAt
                    });
                    break;
                }

            case TransferReceived e:
                {
                    var acc = await db.AccountSummaries.FindAsync(new object[] { e.AccountId }, ct);
                    if (acc is null) return;
                    acc.Balance += e.Amount;
                    acc.UpdatedAt = e.OccurredAt;
                    db.Transactions.Add(new TransactionEntity
                    {
                        TransactionId = e.EventId,
                        AccountId = e.AccountId,
                        Type = "TransferIn",
                        Amount = e.Amount,
                        Currency = e.Currency,
                        Reference = $"Transfer {e.TransferId} from {e.SourceAccountId}",
                        OccurredAt = e.OccurredAt
                    });
                    break;
                }

            case AccountClosed e:
                {
                    var acc = await db.AccountSummaries.FindAsync(new object[] { e.AccountId }, ct);
                    if (acc is null) return;
                    acc.IsOpen = false;
                    acc.UpdatedAt = e.OccurredAt;
                    break;
                }
        }
    }

    private async Task<ProjectionCheckpointEntity?> LoadCheckpointAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ReadDbContext>();
        return await db.ProjectionCheckpoints.AsNoTracking()
            .FirstOrDefaultAsync(x => x.ProjectionName == ProjectionName, ct);
    }

    private static async Task SaveCheckpointAsync(ReadDbContext db, Position? position, CancellationToken ct)
    {
        if (position is null) return;
        var existing = await db.ProjectionCheckpoints.FindAsync(new object[] { ProjectionName }, ct);
        if (existing is null)
        {
            db.ProjectionCheckpoints.Add(new ProjectionCheckpointEntity
            {
                ProjectionName = ProjectionName,
                CommitPosition = position.Value.CommitPosition,
                PreparePosition = position.Value.PreparePosition,
                UpdatedAt = DateTimeOffset.UtcNow
            });
        }
        else
        {
            existing.CommitPosition = position.Value.CommitPosition;
            existing.PreparePosition = position.Value.PreparePosition;
            existing.UpdatedAt = DateTimeOffset.UtcNow;
        }
    }
}
