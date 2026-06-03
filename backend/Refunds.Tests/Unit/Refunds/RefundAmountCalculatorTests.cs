using Refunds.Core.Models;
using Refunds.Core.Refunds;
using Refunds.Tests.Builders;

namespace Refunds.Tests.Unit;

/// <summary>
/// Covers the money arithmetic of the RefundAmountCalculator — the server-side source of
/// truth for "how much". Money rules from SETUP PROMPT 6B and the mode semantics from §1.
/// </summary>
public class RefundAmountCalculatorTests
{
    [Fact]
    public void ItemOnly_single_line_is_unit_price_times_quantity()
    {
        var order = new OrderBuilder().WithLine("L1", unitPriceMinor: 500, quantity: 3).WithShipping(999).Build();
        var request = new RefundRequestBuilder().WithMode(RefundMode.ItemOnly).RefundLine("L1", 2).Build();

        var result = RefundAmountCalculator.Calculate(request, order);

        Assert.Equal(1000, result.Total.ToInt64());   // 500 × 2
        Assert.Equal(1000, result.ItemsAmount.ToInt64());
    }

    [Fact]
    public void ItemOnly_multiple_lines_sum()
    {
        var order = new OrderBuilder()
            .WithLine("L1", unitPriceMinor: 500, quantity: 3)
            .WithLine("L2", unitPriceMinor: 250, quantity: 4)
            .Build();
        var request = new RefundRequestBuilder()
            .WithMode(RefundMode.ItemOnly)
            .RefundLine("L1", 2)   // 1000
            .RefundLine("L2", 1)   // 250
            .Build();

        var result = RefundAmountCalculator.Calculate(request, order);

        Assert.Equal(1250, result.Total.ToInt64());
    }

    [Fact]
    public void ItemOnly_never_includes_shipping_even_when_captured_would_allow_it()
    {
        // 6A.11 — ItemOnly excludes shipping unconditionally.
        var order = new OrderBuilder().WithLine("L1", 500, 1).WithShipping(2000).Build();
        var request = new RefundRequestBuilder().WithMode(RefundMode.ItemOnly).RefundLine("L1", 1).Build();

        var result = RefundAmountCalculator.Calculate(request, order);

        Assert.True(result.ShippingAmount.IsZero);
        Assert.Equal(500, result.Total.ToInt64());
    }

    [Fact]
    public void ItemOnly_three_units_at_33_sum_to_99_and_are_never_rounded_up()
    {
        // 6B.3 — three units at 33 gross on a notionally-100 line → 99, never 100.
        var order = new OrderBuilder().WithLine("L1", unitPriceMinor: 33, quantity: 3).Build();
        var request = new RefundRequestBuilder().WithMode(RefundMode.ItemOnly).RefundLine("L1", 3).Build();

        var result = RefundAmountCalculator.Calculate(request, order);

        Assert.Equal(99, result.Total.ToInt64());
    }

    [Fact]
    public void ShippingOnly_is_remaining_shipping()
    {
        var order = new OrderBuilder().WithLine("L1", 500, 2).WithShipping(amountMinor: 800, refundedMinor: 300).Build();
        var request = new RefundRequestBuilder().WithMode(RefundMode.ShippingOnly).Build();

        var result = RefundAmountCalculator.Calculate(request, order);

        Assert.Equal(500, result.ShippingAmount.ToInt64());   // 800 − 300
        Assert.Equal(500, result.Total.ToInt64());
        Assert.True(result.ItemsAmount.IsZero);
    }

    [Fact]
    public void FullOrder_is_all_remaining_items_plus_remaining_shipping()
    {
        var order = new OrderBuilder()
            .WithLine("L1", unitPriceMinor: 500, quantity: 2)
            .WithLine("L2", unitPriceMinor: 250, quantity: 2)
            .WithShipping(800)
            .Build();
        var request = new RefundRequestBuilder().WithMode(RefundMode.FullOrder).Build();

        var result = RefundAmountCalculator.Calculate(request, order);

        Assert.Equal(2300, result.Total.ToInt64());          // (500×2)+(250×2)+800
        Assert.Equal(1500, result.ItemsAmount.ToInt64());
        Assert.Equal(800, result.ShippingAmount.ToInt64());
    }

    [Fact]
    public void FullOrder_after_partial_refunds_only_refunds_the_remainder()
    {
        // 6A.12 — one unit of L1 and 300 of shipping already refunded.
        var order = new OrderBuilder()
            .WithLine("L1", unitPriceMinor: 500, quantity: 2, quantityRefunded: 1)
            .WithLine("L2", unitPriceMinor: 250, quantity: 2)
            .WithShipping(amountMinor: 800, refundedMinor: 300)
            .Build();
        var request = new RefundRequestBuilder().WithMode(RefundMode.FullOrder).Build();

        var result = RefundAmountCalculator.Calculate(request, order);

        // remaining: L1 1×500 + L2 2×250 + shipping (800−300)=500 → 500+500+500 = 1500
        Assert.Equal(1500, result.Total.ToInt64());
    }

    [Fact]
    public void ItemsAndShipping_is_selected_lines_plus_remaining_shipping()
    {
        // A partial return where shipping is also refunded: refund L1 ×2 AND the shipping,
        // while leaving the rest of the order untouched. Distinct from FullOrder.
        var order = new OrderBuilder()
            .WithLine("L1", unitPriceMinor: 500, quantity: 3)
            .WithLine("L2", unitPriceMinor: 250, quantity: 2)
            .WithShipping(800)
            .Build();
        var request = new RefundRequestBuilder()
            .WithMode(RefundMode.ItemsAndShipping)
            .RefundLine("L1", 2)
            .Build();

        var result = RefundAmountCalculator.Calculate(request, order);

        Assert.Equal(1000, result.ItemsAmount.ToInt64());      // 500 × 2 (L2 untouched)
        Assert.Equal(800, result.ShippingAmount.ToInt64());
        Assert.Equal(1800, result.Total.ToInt64());            // items + shipping
    }

    [Fact]
    public void ItemsAndShipping_uses_only_the_remaining_shipping()
    {
        // 6A.12 parallel — shipping partly refunded already → only the remainder is added.
        var order = new OrderBuilder()
            .WithLine("L1", unitPriceMinor: 500, quantity: 2)
            .WithShipping(amountMinor: 800, refundedMinor: 300)
            .Build();
        var request = new RefundRequestBuilder()
            .WithMode(RefundMode.ItemsAndShipping)
            .RefundLine("L1", 1)
            .Build();

        var result = RefundAmountCalculator.Calculate(request, order);

        Assert.Equal(500, result.ItemsAmount.ToInt64());       // 500 × 1
        Assert.Equal(500, result.ShippingAmount.ToInt64());    // 800 − 300
        Assert.Equal(1000, result.Total.ToInt64());
    }

    [Fact]
    public void ZeroDecimal_currency_amounts_have_no_implicit_scaling()
    {
        // 6B.2 — JPY (0 fraction digits): ¥500 is 500 minor units, never ×100.
        var order = new OrderBuilder().InCurrency("JPY").WithLine("L1", unitPriceMinor: 500, quantity: 2).Build();
        var request = new RefundRequestBuilder().InCurrency("JPY").WithMode(RefundMode.ItemOnly).RefundLine("L1", 2).Build();

        var result = RefundAmountCalculator.Calculate(request, order);

        Assert.Equal(1000, result.Total.ToInt64());
        Assert.Equal("JPY", result.Total.Currency.Code);
        Assert.Equal(0, result.Total.Currency.FractionDigits);
    }
}
