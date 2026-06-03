using Refunds.Core;
using Refunds.Core.Models;

namespace Refunds.Tests.Builders;

/// <summary>Fluent builder for <see cref="RefundRequest"/> test data.</summary>
public sealed class RefundRequestBuilder
{
    private string _orderId = "order-1";
    private string _paymentId = "pay-1";
    private string _idempotencyKey = "idem-1";
    private RefundMode _mode = RefundMode.FullOrder;
    private readonly List<LineItemRefund> _lines = [];
    private Currency _currency = Currency.FromCode("USD");
    private string _correlationId = "corr-1";
    private string _requestedBy = "user-1";

    public RefundRequestBuilder WithMode(RefundMode mode)
    {
        _mode = mode;
        return this;
    }

    public RefundRequestBuilder InCurrency(string code)
    {
        _currency = Currency.FromCode(code);
        return this;
    }

    public RefundRequestBuilder InCurrency(Currency currency)
    {
        _currency = currency;
        return this;
    }

    public RefundRequestBuilder RefundLine(string lineItemId, int quantity)
    {
        _lines.Add(new LineItemRefund(lineItemId, quantity));
        return this;
    }

    public RefundRequestBuilder WithOrderId(string orderId)
    {
        _orderId = orderId;
        return this;
    }

    public RefundRequestBuilder WithPaymentId(string paymentId)
    {
        _paymentId = paymentId;
        return this;
    }

    public RefundRequestBuilder WithIdempotencyKey(string key)
    {
        _idempotencyKey = key;
        return this;
    }

    public RefundRequestBuilder WithCorrelationId(string id)
    {
        _correlationId = id;
        return this;
    }

    public RefundRequestBuilder RequestedBy(string principal)
    {
        _requestedBy = principal;
        return this;
    }

    public RefundRequest Build() => new()
    {
        OrderId = _orderId,
        PaymentId = _paymentId,
        IdempotencyKey = _idempotencyKey,
        Mode = _mode,
        Lines = _lines,
        Currency = _currency,
        CorrelationId = _correlationId,
        RequestedBy = _requestedBy,
    };
}
