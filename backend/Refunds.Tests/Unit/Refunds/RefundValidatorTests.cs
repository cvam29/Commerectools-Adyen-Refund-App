using Refunds.Core.Models;
using Refunds.Core.Refunds;
using Refunds.Tests.Builders;

namespace Refunds.Tests.Unit;

/// <summary>
/// Covers every validation &amp; business-rule case in SETUP PROMPT 6A and the
/// data-integrity cases in 6B that the validator owns. One named test per catalogue entry.
/// </summary>
public class RefundValidatorTests
{
    // ---------- Happy paths: one fixture per refund mode ----------

    [Fact]
    public void Valid_ItemOnly_request_passes_with_computed_amount()
    {
        var order = new OrderBuilder().WithLine("L1", 500, 2).WithShipping(800).Build();
        var payment = new PaymentBuilder().WithCapture(2000).Build();
        var request = new RefundRequestBuilder().WithMode(RefundMode.ItemOnly).RefundLine("L1", 2).Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.True(result.IsValid);
        Assert.Equal(1000, result.Calculation!.Total.ToInt64());   // shipping excluded
    }

    [Fact]
    public void Valid_ShippingOnly_request_passes_with_computed_amount()
    {
        var order = new OrderBuilder().WithLine("L1", 500, 2).WithShipping(800).Build();
        var payment = new PaymentBuilder().WithCapture(2000).Build();
        var request = new RefundRequestBuilder().WithMode(RefundMode.ShippingOnly).Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.True(result.IsValid);
        Assert.Equal(800, result.Calculation!.Total.ToInt64());
    }

    [Fact]
    public void Valid_FullOrder_request_passes_with_computed_amount()
    {
        var order = new OrderBuilder().WithLine("L1", 500, 2).WithShipping(800).Build();
        var payment = new PaymentBuilder().WithCapture(2000).Build();
        var request = new RefundRequestBuilder().WithMode(RefundMode.FullOrder).Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.True(result.IsValid);
        Assert.Equal(1800, result.Calculation!.Total.ToInt64());   // (500×2)+800
    }

    [Fact]
    public void Valid_ItemsAndShipping_request_passes_with_items_plus_shipping()
    {
        var order = new OrderBuilder()
            .WithLine("L1", 500, 2)
            .WithLine("L2", 250, 2)   // left untouched — proves this is not a FullOrder refund
            .WithShipping(800)
            .Build();
        var payment = new PaymentBuilder().WithCapture(3000).Build();
        var request = new RefundRequestBuilder().WithMode(RefundMode.ItemsAndShipping).RefundLine("L1", 2).Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.True(result.IsValid);
        Assert.Equal(1800, result.Calculation!.Total.ToInt64());   // (500×2) + 800 shipping
    }

    [Fact]
    public void ItemsAndShipping_quantity_exceeding_line_is_QuantityExceedsLine()
    {
        var order = new OrderBuilder().WithLine("L1", 500, 2).WithShipping(800).Build();
        var payment = new PaymentBuilder().WithCapture(5000).Build();
        var request = new RefundRequestBuilder().WithMode(RefundMode.ItemsAndShipping).RefundLine("L1", 3).Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.False(result.IsValid);
        Assert.True(result.HasError(RefundErrorCode.QuantityExceedsLine));
    }

    // ---------- 6A. Validation & business rules ----------

    [Fact]
    public void Amount_exceeding_captured_minus_refunded_is_ExceedsRefundable()   // 6A.1
    {
        var order = new OrderBuilder().WithLine("L1", 600, 2).Build();      // refundable items 1200
        var payment = new PaymentBuilder().WithCapture(1000).Build();        // payment refundable 1000
        var request = new RefundRequestBuilder().WithMode(RefundMode.ItemOnly).RefundLine("L1", 2).Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.False(result.IsValid);
        Assert.True(result.HasError(RefundErrorCode.ExceedsRefundable));
    }

    [Fact]
    public void Request_currency_not_matching_payment_is_CurrencyMismatch()    // 6A.2
    {
        var order = new OrderBuilder().InCurrency("USD").WithLine("L1", 500, 1).Build();
        var payment = new PaymentBuilder().InCurrency("USD").WithCapture(1000).Build();
        var request = new RefundRequestBuilder().InCurrency("EUR").WithMode(RefundMode.ItemOnly).RefundLine("L1", 1).Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.False(result.IsValid);
        Assert.True(result.HasError(RefundErrorCode.CurrencyMismatch));
    }

    [Fact]
    public void Zero_amount_is_InvalidAmount()    // 6A.3
    {
        var order = new OrderBuilder().WithLine("L1", 500, 2).Build();
        var payment = new PaymentBuilder().WithCapture(1000).Build();
        var request = new RefundRequestBuilder().WithMode(RefundMode.ItemOnly).RefundLine("L1", 0).Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.False(result.IsValid);
        Assert.True(result.HasError(RefundErrorCode.InvalidAmount));
    }

    [Fact]
    public void Authorized_but_not_captured_is_NotCaptured()    // 6A.4
    {
        var order = new OrderBuilder().WithLine("L1", 500, 2).Build();
        var payment = new PaymentBuilder().Authorized(1000).Build();   // no captures
        var request = new RefundRequestBuilder().WithMode(RefundMode.ItemOnly).RefundLine("L1", 1).Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.False(result.IsValid);
        Assert.True(result.HasError(RefundErrorCode.NotCaptured));
    }

    [Fact]
    public void Fully_refunded_order_is_NothingToRefund()    // 6A.5
    {
        var order = new OrderBuilder().WithLine("L1", 500, 2, quantityRefunded: 2).Build();
        var payment = new PaymentBuilder().WithCapture(1000).AlreadyRefunded(1000).Build();   // refundable 0
        var request = new RefundRequestBuilder().WithMode(RefundMode.FullOrder).Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.False(result.IsValid);
        Assert.True(result.HasError(RefundErrorCode.NothingToRefund));
    }

    [Fact]
    public void ShippingOnly_with_free_shipping_is_NothingToRefund()    // 6A.6
    {
        var order = new OrderBuilder().WithLine("L1", 500, 2).WithShipping(0).Build();
        var payment = new PaymentBuilder().WithCapture(1000).Build();
        var request = new RefundRequestBuilder().WithMode(RefundMode.ShippingOnly).Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.False(result.IsValid);
        Assert.True(result.HasError(RefundErrorCode.NothingToRefund));
    }

    [Fact]
    public void ShippingOnly_when_shipping_already_refunded_is_ShippingAlreadyRefunded()    // 6A.7
    {
        var order = new OrderBuilder().WithLine("L1", 500, 2).WithShipping(amountMinor: 800, refundedMinor: 800).Build();
        var payment = new PaymentBuilder().WithCapture(1800).AlreadyRefunded(800).Build();
        var request = new RefundRequestBuilder().WithMode(RefundMode.ShippingOnly).Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.False(result.IsValid);
        Assert.True(result.HasError(RefundErrorCode.ShippingAlreadyRefunded));
    }

    [Fact]
    public void ItemOnly_quantity_exceeding_line_remaining_is_QuantityExceedsLine()    // 6A.8
    {
        var order = new OrderBuilder().WithLine("L1", 500, quantity: 2).Build();
        var payment = new PaymentBuilder().WithCapture(5000).Build();
        var request = new RefundRequestBuilder().WithMode(RefundMode.ItemOnly).RefundLine("L1", 3).Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.False(result.IsValid);
        Assert.True(result.HasError(RefundErrorCode.QuantityExceedsLine));
    }

    [Fact]
    public void ItemOnly_unknown_line_is_LineItemNotFound()    // 6A.9
    {
        var order = new OrderBuilder().WithLine("L1", 500, 2).Build();
        var payment = new PaymentBuilder().WithCapture(1000).Build();
        var request = new RefundRequestBuilder().WithMode(RefundMode.ItemOnly).RefundLine("L9", 1).Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.False(result.IsValid);
        Assert.True(result.HasError(RefundErrorCode.LineItemNotFound));
    }

    [Fact]
    public void ItemOnly_multiline_with_one_invalid_line_rejects_whole_request_atomically()    // 6A.10
    {
        var order = new OrderBuilder().WithLine("L1", 500, 2).Build();
        var payment = new PaymentBuilder().WithCapture(5000).Build();
        var request = new RefundRequestBuilder()
            .WithMode(RefundMode.ItemOnly)
            .RefundLine("L1", 1)   // valid
            .RefundLine("L9", 1)   // invalid (not on order)
            .Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.False(result.IsValid);
        Assert.Null(result.Calculation);   // nothing computed → nothing refunded
        Assert.True(result.HasError(RefundErrorCode.LineItemNotFound));
    }

    // ---------- 6B. Money & data integrity ----------

    [Fact]
    public void Refund_up_to_sum_of_multiple_captures_is_valid()    // 6B.1
    {
        var order = new OrderBuilder().WithLine("L1", 1000, 1).Build();
        var payment = new PaymentBuilder().WithCapture(600).WithCapture(400).Build();   // summed captured = 1000
        var request = new RefundRequestBuilder().WithMode(RefundMode.ItemOnly).RefundLine("L1", 1).Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.True(result.IsValid);
        Assert.Equal(1000, result.Calculation!.Total.ToInt64());
    }

    [Fact]
    public void Mixed_currency_order_is_rejected()    // 6B.4
    {
        var eur = Refunds.Core.Currency.FromCode("EUR");
        var order = new OrderBuilder()
            .InCurrency("USD")
            .WithLine("L1", 500, 1)
            .WithLine("L2", 500, 1, lineCurrency: eur)   // foreign-currency line
            .Build();
        var payment = new PaymentBuilder().InCurrency("USD").WithCapture(5000).Build();
        var request = new RefundRequestBuilder().InCurrency("USD").WithMode(RefundMode.FullOrder).Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.False(result.IsValid);
        Assert.True(result.HasError(RefundErrorCode.MixedCurrency));
    }

    [Fact]
    public void Per_line_refunded_history_reduces_future_refundable()    // 6B.5
    {
        // 3 ordered, 2 already refunded → only 1 remaining; asking for 2 exceeds the line.
        var order = new OrderBuilder().WithLine("L1", 500, quantity: 3, quantityRefunded: 2).Build();
        var payment = new PaymentBuilder().WithCapture(1500).AlreadyRefunded(1000).Build();
        var request = new RefundRequestBuilder().WithMode(RefundMode.ItemOnly).RefundLine("L1", 2).Build();

        var result = RefundValidator.Validate(request, order, payment);

        Assert.False(result.IsValid);
        Assert.True(result.HasError(RefundErrorCode.QuantityExceedsLine));
    }
}
