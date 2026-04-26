namespace EventSourcedBank.Infrastructure.ReadModels;

/// <summary>
/// Denormalized read model. Updated by the Projector from domain events.
/// The API's GET endpoints query these tables, not EventStoreDB.
/// If corrupted, these can be dropped and rebuilt by replaying all events.
/// </summary>
public class AccountSummaryEntity
{
    public Guid AccountId { get; set; }
    public string OwnerName { get; set; } = string.Empty;
    public decimal Balance { get; set; }
    public string Currency { get; set; } = "USD";
    public bool IsOpen { get; set; }
    public DateTimeOffset OpenedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public class TransactionEntity
{
    public Guid TransactionId { get; set; }          // == event ID for uniqueness
    public Guid AccountId { get; set; }
    public string Type { get; set; } = string.Empty; // Deposit | Withdrawal | TransferOut | TransferIn
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public string? Reference { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}

/// <summary>
/// Tracks the projector's position in the $all stream. On restart, resume from here
/// so we don't reprocess everything. Critical for production-grade projections.
/// </summary>
public class ProjectionCheckpointEntity
{
    public string ProjectionName { get; set; } = string.Empty; // primary key
    public ulong CommitPosition { get; set; }
    public ulong PreparePosition { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
