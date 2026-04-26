namespace EventSourcedBank.Domain.Common;

/// <summary>
/// Base class for aggregate roots in an event-sourced system.
///
/// An aggregate is a cluster of objects treated as one unit for data changes.
/// In event sourcing, its state is NOT stored directly - instead, we store the
/// stream of events that led to the current state. To get current state, we
/// replay those events.
///
/// Lifecycle:
///   1. Load: read events from the event store, call Apply() on each to rebuild state
///   2. Command: call a business method (e.g. Deposit), which validates rules
///      and calls RaiseEvent() with a new event
///   3. Save: the infrastructure layer reads uncommitted events via
///      GetUncommittedEvents() and appends them to the event store
/// </summary>
public abstract class AggregateRoot
{
    private readonly List<IDomainEvent> _uncommittedEvents = new();

    /// <summary>The aggregate's unique identifier. Used as the stream ID in the event store.</summary>
    public abstract Guid Id { get; }

    /// <summary>
    /// The number of events this aggregate has seen. Used for optimistic concurrency:
    /// when we append new events, we tell the event store "I expect version N" and
    /// the append fails if someone else got there first. Prevents lost updates.
    /// </summary>
    public int Version { get; private set; } = -1;

    /// <summary>Events produced since load, waiting to be persisted.</summary>
    public IReadOnlyList<IDomainEvent> GetUncommittedEvents() => _uncommittedEvents.AsReadOnly();

    /// <summary>Called by infrastructure after successfully persisting events.</summary>
    public void ClearUncommittedEvents() => _uncommittedEvents.Clear();

    /// <summary>
    /// Called by business methods to record that something happened.
    /// Applies the event immediately (mutates state) and queues it for persistence.
    /// </summary>
    protected void RaiseEvent(IDomainEvent @event)
    {
        ApplyEvent(@event);
        _uncommittedEvents.Add(@event);
    }

    /// <summary>
    /// Called during load to replay historical events from the event store.
    /// Does NOT queue the event for persistence - it's already persisted.
    /// </summary>
    public void LoadFromHistory(IEnumerable<IDomainEvent> history)
    {
        foreach (var @event in history)
        {
            ApplyEvent(@event);
        }
    }

    private void ApplyEvent(IDomainEvent @event)
    {
        Apply(@event);
        Version++;
    }

    /// <summary>
    /// Implemented by the concrete aggregate to mutate state based on an event.
    /// Typically uses pattern matching: switch (event) { case AccountOpened e: ... }
    /// </summary>
    protected abstract void Apply(IDomainEvent @event);
}
