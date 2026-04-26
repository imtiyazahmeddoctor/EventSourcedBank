using EventSourcedBank.Domain.Accounts;
using EventSourcedBank.Domain.Common;
using EventStore.Client;

namespace EventSourcedBank.Infrastructure.EventStore;

/// <summary>
/// EventStoreDB-backed repository for Account aggregates.
///
/// Stream naming convention: "account-{id}"
/// One stream per aggregate - this is the ESDB idiom.
///
/// Concurrency: we pass the aggregate's Version as StreamRevision on append.
/// If another process has written to the stream since we loaded it, ESDB
/// returns WrongExpectedVersionException and we surface it as a DomainException.
/// </summary>
public class EventStoreAccountRepository : IAccountRepository
{
    private readonly EventStoreClient _client;
    private readonly EventSerializer _serializer;

    public EventStoreAccountRepository(EventStoreClient client, EventSerializer serializer)
    {
        _client = client;
        _serializer = serializer;
    }

    private static string StreamName(Guid accountId) => $"account-{accountId}";

    public async Task<Account?> LoadAsync(Guid accountId, CancellationToken ct = default)
    {
        var streamName = StreamName(accountId);
        var result = _client.ReadStreamAsync(
            Direction.Forwards,
            streamName,
            StreamPosition.Start,
            cancellationToken: ct
        );

        if (await result.ReadState == ReadState.StreamNotFound)
            return null;

        var events = new List<IDomainEvent>();
        await foreach (var resolvedEvent in result.WithCancellation(ct))
        {
            var @event = _serializer.Deserialize(resolvedEvent);
            if (@event is not null)
                events.Add(@event);
        }

        return events.Count == 0 ? null : Account.FromHistory(events);
    }

    public async Task SaveAsync(Account account, CancellationToken ct = default)
    {
        var uncommitted = account.GetUncommittedEvents().ToList();
        if (uncommitted.Count == 0)
            return;

        var streamName = StreamName(account.Id);
        var eventData = uncommitted.Cast<AccountEvent>().Select(e => _serializer.Serialize(e)).ToArray();

        // Expected version = version BEFORE we applied the new events.
        // account.Version now reflects state after applying; so subtract uncommitted count.
        var versionBeforeNewEvents = account.Version - uncommitted.Count;

        try
        {
            if (versionBeforeNewEvents < 0)
            {
                // New stream - require that it does NOT yet exist
                await _client.AppendToStreamAsync(
                    streamName,
                    StreamState.NoStream,
                    eventData,
                    cancellationToken: ct
                );
            }
            else
            {
                await _client.AppendToStreamAsync(
                    streamName,
                    StreamRevision.FromInt64(versionBeforeNewEvents),
                    eventData,
                    cancellationToken: ct
                );
            }

            account.ClearUncommittedEvents();
        }
        catch (WrongExpectedVersionException ex)
        {
            throw new DomainException(
                $"Concurrency conflict on account {account.Id}. " +
                $"Another process modified this account. Reload and retry. ({ex.Message})");
        }
    }
}
