using Refunds.Core;

namespace Refunds.Tests.Unit;

public class CurrencyTests
{
    [Theory]
    [InlineData("USD", 2)]
    [InlineData("EUR", 2)]
    [InlineData("GBP", 2)]
    [InlineData("JPY", 0)]   // zero-decimal — no implicit ×100 (6B.2)
    [InlineData("KRW", 0)]
    [InlineData("BHD", 3)]   // three-decimal
    [InlineData("KWD", 3)]
    public void FromCode_resolves_known_currency_with_correct_fraction_digits(string code, int expectedDigits)
    {
        var currency = Currency.FromCode(code);

        Assert.Equal(code, currency.Code);
        Assert.Equal(expectedDigits, currency.FractionDigits);
    }

    [Fact]
    public void FromCode_uppercases_the_code()
    {
        var currency = Currency.FromCode("usd");

        Assert.Equal("USD", currency.Code);
    }

    [Fact]
    public void FromCode_throws_for_unknown_currency()
    {
        Assert.Throws<ArgumentException>(() => Currency.FromCode("ZZZ"));
    }

    [Theory]
    [InlineData("US")]    // too short
    [InlineData("USDD")]  // too long
    [InlineData("U5D")]   // non-letter
    [InlineData(" ")]
    public void Constructor_rejects_malformed_code(string code)
    {
        Assert.Throws<ArgumentException>(() => new Currency(code, 2));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void Constructor_rejects_out_of_range_fraction_digits(int digits)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Currency("USD", digits));
    }

    [Fact]
    public void Currencies_with_same_code_and_digits_are_equal()
    {
        Assert.Equal(new Currency("USD", 2), Currency.FromCode("USD"));
    }
}
