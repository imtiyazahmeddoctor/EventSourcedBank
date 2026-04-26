namespace EventSourcedBank.Domain.Common;

/// <summary>
/// Marker interface for all domain events.
/// A domain event is an immutable fact that something happened in the past.
/// Names are always past tense: AccountOpened, MoneyDeposited, etc.
/// </summary>
public interface IDomainEvent
{
    Guid EventId { get; }
    DateTimeOffset OccurredAt { get; }
}
