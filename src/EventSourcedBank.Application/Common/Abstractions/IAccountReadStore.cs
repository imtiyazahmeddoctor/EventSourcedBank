namespace EventSourcedBank.Application.Common.Abstractions;

/// <summary>
/// Read-side abstraction. Queries hit this; it's backed by Postgres read models.
/// Kept separate from the write-side repository on purpose - that's CQRS.
/// </summary>
public interface IAccountReadStore
{
    Task<AccountSummaryDto?> GetSummaryAsync(Guid accountId, CancellationToken ct = default);
    Task<IReadOnlyList<TransactionDto>> GetTransactionsAsync(Guid accountId, CancellationToken ct = default);
}

public record AccountSummaryDto(
    Guid AccountId,
    string OwnerName,
    decimal Balance,
    string Currency,
    bool IsOpen,
    DateTimeOffset OpenedAt
);

public record TransactionDto(
    Guid TransactionId,
    Guid AccountId,
    string Type,        // Deposit | Withdrawal | TransferOut | TransferIn
    decimal Amount,
    string Currency,
    string? Reference,
    DateTimeOffset OccurredAt
);
