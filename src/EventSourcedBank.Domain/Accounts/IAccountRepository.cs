namespace EventSourcedBank.Domain.Accounts;

/// <summary>
/// Repository abstraction for Account aggregate. Lives in Domain so Application
/// can depend on it without knowing about EventStoreDB. Infrastructure provides
/// the concrete implementation. Classic dependency inversion.
/// </summary>
public interface IAccountRepository
{
    /// <summary>Load an account by replaying its events. Returns null if not found.</summary>
    Task<Account?> LoadAsync(Guid accountId, CancellationToken ct = default);

    /// <summary>
    /// Persist the account's uncommitted events. Uses optimistic concurrency:
    /// the append fails if someone else has written to the stream since load.
    /// </summary>
    Task SaveAsync(Account account, CancellationToken ct = default);
}
