using Refunds.Core;

namespace Refunds.Tests.Unit;

public class MoneyFormattingTests
{
    [Fact]
    public void Money_to_string_shows_amount_and_currency()
    {
        Assert.Equal("1000 USD", new Money(1000, Currency.FromCode("USD")).ToString());
    }

    [Fact]
    public void MinorUnits_to_string_is_the_integer_value()
    {
        Assert.Equal("1000", new MinorUnits(1000).ToString());
    }

    [Fact]
    public void Currency_to_string_is_the_code()
    {
        Assert.Equal("USD", Currency.FromCode("USD").ToString());
    }

    [Fact]
    public void MinorUnits_compares_via_CompareTo()
    {
        Assert.True(new MinorUnits(50).CompareTo(new MinorUnits(100)) < 0);
        Assert.Equal(0, new MinorUnits(100).CompareTo(new MinorUnits(100)));
    }

    [Fact]
    public void Money_compares_via_CompareTo_within_currency()
    {
        var usd = Currency.FromCode("USD");
        Assert.True(new Money(50, usd).CompareTo(new Money(100, usd)) < 0);
    }
}
