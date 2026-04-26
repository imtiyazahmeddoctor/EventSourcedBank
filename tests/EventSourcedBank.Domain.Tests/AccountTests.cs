using EventSourcedBank.Domain.Accounts;
using EventSourcedBank.Domain.Common;
using FluentAssertions;
using Xunit;

namespace EventSourcedBank.Domain.Tests;

public class AccountTests
{
    private static readonly Guid AccountId = Guid.NewGuid();

    [Fact]
    public void Open_produces_AccountOpened_event_and_sets_state()
    {
        var account = Account.Open(AccountId, "Imtiyaz Ahmed", "USD");

        account.Id.Should().Be(AccountId);
        account.OwnerName.Should().Be("Imtiyaz Ahmed");
        account.Balance.Amount.Should().Be(0m);
        account.IsOpen.Should().BeTrue();

        var events = account.GetUncommittedEvents();
        events.Should().ContainSingle().Which.Should().BeOfType<AccountOpened>();
    }

    [Fact]
    public void Open_with_empty_id_throws()
    {
        Action act = () => Account.Open(Guid.Empty, "Owner", "USD");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Open_with_empty_owner_throws()
    {
        Action act = () => Account.Open(AccountId, "", "USD");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Deposit_increases_balance_and_raises_event()
    {
        var account = Account.Open(AccountId, "Owner", "USD");
        account.ClearUncommittedEvents();

        account.Deposit(new Money(100m, "USD"), "salary");

        account.Balance.Amount.Should().Be(100m);
        account.GetUncommittedEvents().Should().ContainSingle()
            .Which.Should().BeOfType<MoneyDeposited>()
            .Which.Amount.Should().Be(100m);
    }

    [Fact]
    public void Deposit_negative_amount_throws()
    {
        var account = Account.Open(AccountId, "Owner", "USD");
        Action act = () => account.Deposit(new Money(0m, "USD"));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Deposit_wrong_currency_throws()
    {
        var account = Account.Open(AccountId, "Owner", "USD");
        Action act = () => account.Deposit(new Money(100m, "EUR"));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Withdraw_decreases_balance()
    {
        var account = Account.Open(AccountId, "Owner", "USD");
        account.Deposit(new Money(500m));

        account.Withdraw(new Money(200m));

        account.Balance.Amount.Should().Be(300m);
    }

    [Fact]
    public void Withdraw_more_than_balance_throws_insufficient_funds()
    {
        var account = Account.Open(AccountId, "Owner", "USD");
        account.Deposit(new Money(100m));

        Action act = () => account.Withdraw(new Money(150m));
        act.Should().Throw<DomainException>().WithMessage("*Insufficient*");
    }

    [Fact]
    public void Close_requires_zero_balance()
    {
        var account = Account.Open(AccountId, "Owner", "USD");
        account.Deposit(new Money(50m));

        Action act = () => account.Close();
        act.Should().Throw<DomainException>().WithMessage("*non-zero balance*");
    }

    [Fact]
    public void Close_succeeds_when_balance_is_zero()
    {
        var account = Account.Open(AccountId, "Owner", "USD");
        account.Deposit(new Money(100m));
        account.Withdraw(new Money(100m));

        account.Close();

        account.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void Operations_on_closed_account_throw()
    {
        var account = Account.Open(AccountId, "Owner", "USD");
        account.Close();

        Action deposit = () => account.Deposit(new Money(10m));
        Action withdraw = () => account.Withdraw(new Money(10m));

        deposit.Should().Throw<DomainException>().WithMessage("*not open*");
        withdraw.Should().Throw<DomainException>().WithMessage("*not open*");
    }

    [Fact]
    public void Transfer_cannot_go_to_self()
    {
        var account = Account.Open(AccountId, "Owner", "USD");
        account.Deposit(new Money(100m));

        Action act = () => account.InitiateTransfer(Guid.NewGuid(), AccountId, new Money(10m));
        act.Should().Throw<DomainException>().WithMessage("*self*");
    }

    [Fact]
    public void Transfer_is_idempotent_on_transferId()
    {
        var account = Account.Open(AccountId, "Owner", "USD");
        account.Deposit(new Money(100m));
        var transferId = Guid.NewGuid();
        var destination = Guid.NewGuid();

        account.InitiateTransfer(transferId, destination, new Money(30m));
        account.InitiateTransfer(transferId, destination, new Money(30m)); // duplicate

        account.Balance.Amount.Should().Be(70m); // only one debit applied
    }

    [Fact]
    public void Replay_from_history_produces_identical_state()
    {
        // Arrange: build an account through normal operation and capture events
        var original = Account.Open(AccountId, "Owner", "USD");
        original.Deposit(new Money(500m), "salary");
        original.Withdraw(new Money(200m), "rent");
        original.Deposit(new Money(100m), "bonus");

        var history = original.GetUncommittedEvents().ToList();

        // Act: rebuild from the same event stream
        var rebuilt = Account.FromHistory(history);

        // Assert: state matches exactly
        rebuilt.Id.Should().Be(original.Id);
        rebuilt.OwnerName.Should().Be(original.OwnerName);
        rebuilt.Balance.Amount.Should().Be(original.Balance.Amount);
        rebuilt.IsOpen.Should().Be(original.IsOpen);
        // Rebuilt aggregate should have NO uncommitted events - it's pristine
        rebuilt.GetUncommittedEvents().Should().BeEmpty();
    }

    [Fact]
    public void Version_tracks_event_count()
    {
        var account = Account.Open(AccountId, "Owner", "USD");
        account.Version.Should().Be(0); // after one event: AccountOpened
        account.Deposit(new Money(50m));
        account.Version.Should().Be(1);
        account.Withdraw(new Money(20m));
        account.Version.Should().Be(2);
    }
}
