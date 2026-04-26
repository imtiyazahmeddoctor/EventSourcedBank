using EventSourcedBank.Domain.Common;

namespace EventSourcedBank.Domain.Accounts;

/// <summary>
/// All events that can happen to an Account.
/// Each event is a FACT - something that has already happened. Immutable.
/// These are the ONLY way account state changes.
///
/// Rules for good events:
///   - Past tense names (AccountOpened, not OpenAccount)
///   - Contain enough data to reconstruct what happened
///   - Never change after being written (if rules change, add a new event type)
/// </summary>
public abstract record AccountEvent(Guid EventId, DateTimeOffset OccurredAt) : IDomainEvent;

public record AccountOpened(
    Guid AccountId,
    string OwnerName,
    string Currency,
    Guid EventId,
    DateTimeOffset OccurredAt
) : AccountEvent(EventId, OccurredAt);

public record MoneyDeposited(
    Guid AccountId,
    decimal Amount,
    string Currency,
    string? Reference,
    Guid EventId,
    DateTimeOffset OccurredAt
) : AccountEvent(EventId, OccurredAt);

public record MoneyWithdrawn(
    Guid AccountId,
    decimal Amount,
    string Currency,
    string? Reference,
    Guid EventId,
    DateTimeOffset OccurredAt
) : AccountEvent(EventId, OccurredAt);

public record TransferInitiated(
    Guid AccountId,
    Guid TransferId,
    Guid DestinationAccountId,
    decimal Amount,
    string Currency,
    Guid EventId,
    DateTimeOffset OccurredAt
) : AccountEvent(EventId, OccurredAt);

public record TransferReceived(
    Guid AccountId,
    Guid TransferId,
    Guid SourceAccountId,
    decimal Amount,
    string Currency,
    Guid EventId,
    DateTimeOffset OccurredAt
) : AccountEvent(EventId, OccurredAt);

public record AccountClosed(
    Guid AccountId,
    Guid EventId,
    DateTimeOffset OccurredAt
) : AccountEvent(EventId, OccurredAt);
