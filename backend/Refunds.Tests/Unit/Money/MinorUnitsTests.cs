using Refunds.Core;

namespace Refunds.Tests.Unit;

public class MinorUnitsTests
{
    [Fact]
    public void Addition_and_subtraction_are_exact_integers()
    {
        Assert.Equal(new MinorUnits(150), new MinorUnits(100) + new MinorUnits(50));
        Assert.Equal(new MinorUnits(50), new MinorUnits(100) - new MinorUnits(50));
    }

    [Fact]
    public void Multiplication_by_quantity_is_exact()
    {
        Assert.Equal(new MinorUnits(99), new MinorUnits(33) * 3);
    }

    [Fact]
    public void Zero_is_zero()
    {
        Assert.True(MinorUnits.Zero.IsZero);
        Assert.Equal(0, MinorUnits.Zero.Value);
    }

    [Theory]
    [InlineData(5, false, false, true)]
    [InlineData(0, true, false, false)]
    [InlineData(-5, false, true, false)]
    public void Sign_predicates(long value, bool isZero, bool isNegative, bool isPositive)
    {
        var mu = new MinorUnits(value);

        Assert.Equal(isZero, mu.IsZero);
        Assert.Equal(isNegative, mu.IsNegative);
        Assert.Equal(isPositive, mu.IsPositive);
    }

    [Fact]
    public void Comparison_operators_order_by_value()
    {
        Assert.True(new MinorUnits(100) > new MinorUnits(50));
        Assert.True(new MinorUnits(50) < new MinorUnits(100));
        Assert.True(new MinorUnits(50) <= new MinorUnits(50));
        Assert.True(new MinorUnits(50) >= new MinorUnits(50));
    }

    [Fact]
    public void Arithmetic_is_checked_and_throws_on_overflow()
    {
        Assert.Throws<OverflowException>(() => new MinorUnits(long.MaxValue) * 2);
        Assert.Throws<OverflowException>(() => new MinorUnits(long.MaxValue) + new MinorUnits(1));
    }
}
