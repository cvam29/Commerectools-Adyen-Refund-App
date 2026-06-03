using Refunds.Core;

namespace Refunds.Tests.Unit;

public class MoneyTests
{
    private static readonly Currency Usd = Currency.FromCode("USD");
    private static readonly Currency Eur = Currency.FromCode("EUR");

    [Fact]
    public void Add_same_currency_sums_minor_units()
    {
        var result = new Money(100, Usd).Add(new Money(50, Usd));

        Assert.Equal(150, result.ToInt64());
        Assert.Equal(Usd, result.Currency);
    }

    [Fact]
    public void Subtract_same_currency_subtracts_minor_units()
    {
        var result = new Money(100, Usd) - new Money(30, Usd);

        Assert.Equal(70, result.ToInt64());
    }

    [Fact]
    public void MultiplyBy_quantity_uses_integer_math()
    {
        // 33 × 3 = 99 — never silently rounded up to a 100 line total (6B.3).
        var result = new Money(33, Usd).MultiplyBy(3);

        Assert.Equal(99, result.ToInt64());
    }

    [Fact]
    public void Add_different_currencies_throws()
    {
        var ex = Assert.Throws<CurrencyMismatchException>(
            () => new Money(100, Usd).Add(new Money(100, Eur)));

        Assert.Equal(Usd, ex.Left);
        Assert.Equal(Eur, ex.Right);
    }

    [Fact]
    public void Subtract_different_currencies_throws()
    {
        Assert.Throws<CurrencyMismatchException>(
            () => new Money(100, Usd) - new Money(100, Eur));
    }

    [Fact]
    public void Comparison_across_currencies_throws()
    {
        Assert.Throws<CurrencyMismatchException>(
            () => new Money(100, Usd) > new Money(50, Eur));
    }

    [Fact]
    public void Comparison_within_currency_orders_by_amount()
    {
        Assert.True(new Money(100, Usd) > new Money(50, Usd));
        Assert.True(new Money(50, Usd) < new Money(100, Usd));
        Assert.True(new Money(50, Usd) <= new Money(50, Usd));
        Assert.True(new Money(50, Usd) >= new Money(50, Usd));
    }

    [Fact]
    public void Zero_factory_produces_zero_in_currency()
    {
        var zero = Money.Zero(Usd);

        Assert.True(zero.IsZero);
        Assert.Equal(0, zero.ToInt64());
        Assert.Equal(Usd, zero.Currency);
    }

    [Fact]
    public void Equality_requires_same_amount_and_currency()
    {
        Assert.Equal(new Money(100, Usd), new Money(100, Usd));
        Assert.NotEqual(new Money(100, Usd), new Money(100, Eur));
        Assert.NotEqual(new Money(100, Usd), new Money(101, Usd));
    }
}
