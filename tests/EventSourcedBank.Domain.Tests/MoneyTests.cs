using EventSourcedBank.Domain.Common;
using FluentAssertions;
using Xunit;

namespace EventSourcedBank.Domain.Tests;

public class MoneyTests
{
    [Fact]
    public void Negative_amount_throws() =>
        ((Action)(() => new Money(-1m))).Should().Throw<ArgumentException>();

    [Fact]
    public void Rounds_to_2_decimals_banker_rounding()
    {
        new Money(1.005m).Amount.Should().Be(1.00m); // banker's rounding
        new Money(1.015m).Amount.Should().Be(1.02m);
    }

    [Fact]
    public void Currency_is_uppercased() =>
        new Money(10m, "usd").Currency.Should().Be("USD");

    [Fact]
    public void Addition_matches_currency()
    {
        var result = new Money(10m, "USD").Add(new Money(5m, "USD"));
        result.Amount.Should().Be(15m);
    }

    [Fact]
    public void Mismatched_currency_throws_on_operations()
    {
        var usd = new Money(10m, "USD");
        var eur = new Money(10m, "EUR");
        ((Action)(() => usd.Add(eur))).Should().Throw<InvalidOperationException>();
    }
}
