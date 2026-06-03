using Refunds.Core;
using Refunds.Core.Models;

namespace Refunds.Tests.Builders;

/// <summary>
/// Fluent builder for <see cref="OrderSnapshot"/> test data. Defaults to a single-currency
/// order; <see cref="WithLine"/> accepts a per-line currency override to construct the
/// mixed-currency case (6B.4).
/// </summary>
public sealed class OrderBuilder
{
    private string _orderId = "order-1";
    private Currency _currency = Currency.FromCode("USD");
    private readonly List<OrderLineSnapshot> _lines = [];
    private long _shippingMinor;
    private long _shippingRefundedMinor;

    public OrderBuilder WithOrderId(string orderId)
    {
        _orderId = orderId;
        return this;
    }

    public OrderBuilder InCurrency(string code)
    {
        _currency = Currency.FromCode(code);
        return this;
    }

    public OrderBuilder InCurrency(Currency currency)
    {
        _currency = currency;
        return this;
    }

    /// <summary>
    /// Adds a line. <paramref name="unitPriceMinor"/> is the per-unit gross in minor units.
    /// <paramref name="lineCurrency"/> overrides the order currency (only for the mixed-currency test).
    /// </summary>
    public OrderBuilder WithLine(
        string lineItemId,
        long unitPriceMinor,
        int quantity,
        int quantityRefunded = 0,
        Currency? lineCurrency = null)
    {
        _lines.Add(new OrderLineSnapshot(
            lineItemId,
            new Money(unitPriceMinor, lineCurrency ?? _currency),
            quantity,
            quantityRefunded));
        return this;
    }

    public OrderBuilder WithShipping(long amountMinor, long refundedMinor = 0)
    {
        _shippingMinor = amountMinor;
        _shippingRefundedMinor = refundedMinor;
        return this;
    }

    public OrderSnapshot Build() => new(
        _orderId,
        _currency,
        _lines,
        new Money(_shippingMinor, _currency),
        new Money(_shippingRefundedMinor, _currency));
}
