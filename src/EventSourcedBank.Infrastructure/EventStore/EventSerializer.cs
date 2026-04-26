using EventSourcedBank.Domain.Accounts;
using EventStore.Client;
using System.Text;
using System.Text.Json;

namespace EventSourcedBank.Infrastructure.EventStore;

/// <summary>
/// Converts domain events to EventData (for writes) and back (for reads).
///
/// Event type names are stored as strings in ESDB. This is the mapping layer
/// that knows which string maps to which .NET type. Keep this stable - if you
/// rename an event type, old events in ESDB still have the old name.
/// </summary>
public class EventSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    // Type map: string name <-> CLR type. Add new events here as they're introduced.
    private static readonly Dictionary<string, Type> TypeMap = new()
    {
        [nameof(AccountOpened)] = typeof(AccountOpened),
        [nameof(MoneyDeposited)] = typeof(MoneyDeposited),
        [nameof(MoneyWithdrawn)] = typeof(MoneyWithdrawn),
        [nameof(TransferInitiated)] = typeof(TransferInitiated),
        [nameof(TransferReceived)] = typeof(TransferReceived),
        [nameof(AccountClosed)] = typeof(AccountClosed),
    };

    public EventData Serialize(AccountEvent @event)
    {
        var typeName = @event.GetType().Name;
        var json = JsonSerializer.SerializeToUtf8Bytes(@event, @event.GetType(), JsonOptions);

        return new EventData(
            eventId: Uuid.FromGuid(@event.EventId),
            type: typeName,
            data: json,
            contentType: "application/json"
        );
    }

    public AccountEvent? Deserialize(ResolvedEvent resolvedEvent)
    {
        var typeName = resolvedEvent.Event.EventType;
        if (!TypeMap.TryGetValue(typeName, out var type))
        {
            // Unknown event type - skip. Logged elsewhere.
            return null;
        }

        var json = Encoding.UTF8.GetString(resolvedEvent.Event.Data.Span);
        return JsonSerializer.Deserialize(json, type, JsonOptions) as AccountEvent;
    }
}
