using EventSourcedBank.Domain.Common;

namespace EventSourcedBank.Domain.Accounts;

/// <summary>
/// The Account aggregate root. This is the heart of the domain.
///
/// Key principles:
///   - State is never set directly. It's only changed by applying events.
///   - Business methods (Deposit, Withdraw) VALIDATE rules, then RAISE events.
///   - The Apply() method is the ONLY place state mutates.
///   - This means the state after replay == the state after normal operation.
/// </summary>
public class Account : AggregateRoot
{
    private Guid _id;
    private string _ownerName = string.Empty;
    private Money _balance;
    private bool _isOpen;
    private readonly HashSet<Guid> _processedTransfers = new();

    public override Guid Id => _id;
    public string OwnerName => _ownerName;
    public Money Balance => _balance;
    public bool IsOpen => _isOpen;

    /// <summary>Private constructor - use Open() factory or load from history.</summary>
    private Account() { }

    /// <summary>Factory method to open a new account. Produces AccountOpened event.</summary>
    public static Account Open(Guid accountId, string ownerName, string currency)
    {
        if (accountId == Guid.Empty)
            throw new DomainException("Account ID must not be empty.");
        if (string.IsNullOrWhiteSpace(ownerName))
            throw new DomainException("Owner name is required.");

        var account = new Account();
        account.RaiseEvent(new AccountOpened(
            AccountId: accountId,
            OwnerName: ownerName,
            Currency: currency,
            EventId: Guid.NewGuid(),
            OccurredAt: DateTimeOffset.UtcNow
        ));
        return account;
    }

    /// <summary>Factory for rebuilding from event history (used by repository).</summary>
    public static Account FromHistory(IEnumerable<IDomainEvent> history)
    {
        var account = new Account();
        account.LoadFromHistory(history);
        return account;
    }

    public void Deposit(Money amount, string? reference = null)
    {
        EnsureOpen();
        if (!amount.IsPositive)
            throw new DomainException("Deposit amount must be positive.");
        if (amount.Currency != _balance.Currency)
            throw new DomainException($"Currency mismatch. Account is {_balance.Currency}.");

        RaiseEvent(new MoneyDeposited(
            AccountId: _id,
            Amount: amount.Amount,
            Currency: amount.Currency,
            Reference: reference,
            EventId: Guid.NewGuid(),
            OccurredAt: DateTimeOffset.UtcNow
        ));
    }

    public void Withdraw(Money amount, string? reference = null)
    {
        EnsureOpen();
        if (!amount.IsPositive)
            throw new DomainException("Withdrawal amount must be positive.");
        if (amount.Currency != _balance.Currency)
            throw new DomainException($"Currency mismatch. Account is {_balance.Currency}.");
        if (!_balance.IsGreaterThanOrEqualTo(amount))
            throw new DomainException($"Insufficient funds. Balance: {_balance}, requested: {amount}.");

        RaiseEvent(new MoneyWithdrawn(
            AccountId: _id,
            Amount: amount.Amount,
            Currency: amount.Currency,
            Reference: reference,
            EventId: Guid.NewGuid(),
            OccurredAt: DateTimeOffset.UtcNow
        ));
    }

    public void InitiateTransfer(Guid transferId, Guid destinationAccountId, Money amount)
    {
        EnsureOpen();
        if (transferId == Guid.Empty) throw new DomainException("Transfer ID required.");
        if (destinationAccountId == _id) throw new DomainException("Cannot transfer to self.");
        if (_processedTransfers.Contains(transferId)) return; // idempotency: already processed

        if (!amount.IsPositive)
            throw new DomainException("Transfer amount must be positive.");
        if (amount.Currency != _balance.Currency)
            throw new DomainException($"Currency mismatch. Account is {_balance.Currency}.");
        if (!_balance.IsGreaterThanOrEqualTo(amount))
            throw new DomainException($"Insufficient funds for transfer. Balance: {_balance}, requested: {amount}.");

        RaiseEvent(new TransferInitiated(
            AccountId: _id,
            TransferId: transferId,
            DestinationAccountId: destinationAccountId,
            Amount: amount.Amount,
            Currency: amount.Currency,
            EventId: Guid.NewGuid(),
            OccurredAt: DateTimeOffset.UtcNow
        ));
    }

    public void ReceiveTransfer(Guid transferId, Guid sourceAccountId, Money amount)
    {
        EnsureOpen();
        if (_processedTransfers.Contains(transferId)) return; // idempotency

        if (!amount.IsPositive)
            throw new DomainException("Transfer amount must be positive.");
        if (amount.Currency != _balance.Currency)
            throw new DomainException($"Currency mismatch. Account is {_balance.Currency}.");

        RaiseEvent(new TransferReceived(
            AccountId: _id,
            TransferId: transferId,
            SourceAccountId: sourceAccountId,
            Amount: amount.Amount,
            Currency: amount.Currency,
            EventId: Guid.NewGuid(),
            OccurredAt: DateTimeOffset.UtcNow
        ));
    }

    public void Close()
    {
        EnsureOpen();
        if (_balance.IsPositive)
            throw new DomainException($"Cannot close account with non-zero balance: {_balance}.");

        RaiseEvent(new AccountClosed(
            AccountId: _id,
            EventId: Guid.NewGuid(),
            OccurredAt: DateTimeOffset.UtcNow
        ));
    }

    private void EnsureOpen()
    {
        if (!_isOpen)
            throw new DomainException("Account is not open.");
    }

    /// <summary>
    /// The ONLY place state mutates. Called both for new events and for replay.
    /// This guarantees replay produces identical state to the original sequence.
    /// </summary>
    protected override void Apply(IDomainEvent @event)
    {
        switch (@event)
        {
            case AccountOpened e:
                _id = e.AccountId;
                _ownerName = e.OwnerName;
                _balance = Money.Zero(e.Currency);
                _isOpen = true;
                break;

            case MoneyDeposited e:
                _balance = _balance.Add(new Money(e.Amount, e.Currency));
                break;

            case MoneyWithdrawn e:
                _balance = _balance.Subtract(new Money(e.Amount, e.Currency));
                break;

            case TransferInitiated e:
                _balance = _balance.Subtract(new Money(e.Amount, e.Currency));
                _processedTransfers.Add(e.TransferId);
                break;

            case TransferReceived e:
                _balance = _balance.Add(new Money(e.Amount, e.Currency));
                _processedTransfers.Add(e.TransferId);
                break;

            case AccountClosed:
                _isOpen = false;
                break;

            default:
                throw new InvalidOperationException($"Unknown event type: {@event.GetType().Name}");
        }
    }
}
