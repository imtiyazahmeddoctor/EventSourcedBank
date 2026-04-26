using EventSourcedBank.Application.Common.Abstractions;
using EventSourcedBank.Infrastructure.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace EventSourcedBank.Infrastructure.ReadModels;

public class AccountReadStore : IAccountReadStore
{
    private readonly ReadDbContext _db;

    public AccountReadStore(ReadDbContext db) => _db = db;

    public async Task<AccountSummaryDto?> GetSummaryAsync(Guid accountId, CancellationToken ct = default)
    {
        var e = await _db.AccountSummaries.AsNoTracking()
            .FirstOrDefaultAsync(x => x.AccountId == accountId, ct);

        return e is null ? null : new AccountSummaryDto(
            e.AccountId, e.OwnerName, e.Balance, e.Currency, e.IsOpen, e.OpenedAt);
    }

    public async Task<IReadOnlyList<TransactionDto>> GetTransactionsAsync(Guid accountId, CancellationToken ct = default)
    {
        var rows = await _db.Transactions.AsNoTracking()
            .Where(x => x.AccountId == accountId)
            .OrderBy(x => x.OccurredAt)
            .ToListAsync(ct);

        return rows.Select(e => new TransactionDto(
            e.TransactionId, e.AccountId, e.Type, e.Amount, e.Currency, e.Reference, e.OccurredAt
        )).ToList();
    }
}
