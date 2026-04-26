using EventSourcedBank.Application.Features.Deposit;
using EventSourcedBank.Application.Features.OpenAccount;
using EventSourcedBank.Domain.Accounts;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace EventSourcedBank.Application.Tests;

public class OpenAccountHandlerTests
{
    [Fact]
    public async Task Creates_account_and_saves_to_repository()
    {
        var repo = Substitute.For<IAccountRepository>();
        var handler = new OpenAccountHandler(repo);

        var result = await handler.Handle(new OpenAccountCommand("Imtiyaz", "USD"), CancellationToken.None);

        result.AccountId.Should().NotBe(Guid.Empty);
        await repo.Received(1).SaveAsync(Arg.Any<Account>(), Arg.Any<CancellationToken>());
    }
}

public class DepositHandlerTests
{
    [Fact]
    public async Task Loads_account_applies_deposit_and_saves()
    {
        var accountId = Guid.NewGuid();
        var account = Account.Open(accountId, "Owner", "USD");

        var repo = Substitute.For<IAccountRepository>();
        repo.LoadAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);

        var handler = new DepositHandler(repo);

        var result = await handler.Handle(
            new DepositCommand(accountId, 250m, "USD", "test"),
            CancellationToken.None);

        result.NewBalance.Should().Be(250m);
        await repo.Received(1).SaveAsync(account, Arg.Any<CancellationToken>());
    }
}
