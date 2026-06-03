using Refunds.Core;
using Refunds.Core.Models;

namespace Refunds.Tests.Builders;

/// <summary>Fluent builder for <see cref="RefundRecord"/> saga-state test data.</summary>
public sealed class RefundRecordBuilder
{
    private string _refundId = "r1";
    private readonly string _orderId = "o1";
    private readonly string _paymentId = "p1";
    private string _idempotencyKey = "k1";
    private readonly string _correlationId = "c1";
    private readonly string _requestedBy = "u1";
    private RefundMode _mode = RefundMode.FullOrder;
    private Money _amount = new(1000, Currency.FromCode("USD"));
    private RefundState _state = RefundState.Requested;
    private string? _gatewayReference;
    private string? _etag;
    private string? _returnItemId;
    private readonly DateTimeOffset _created = DateTimeOffset.UnixEpoch;

    public RefundRecordBuilder WithRefundId(string id)
    {
        _refundId = id;
        return this;
    }

    public RefundRecordBuilder WithIdempotencyKey(string key)
    {
        _idempotencyKey = key;
        return this;
    }

    public RefundRecordBuilder WithMode(RefundMode mode)
    {
        _mode = mode;
        return this;
    }

    public RefundRecordBuilder WithAmount(Money amount)
    {
        _amount = amount;
        return this;
    }

    public RefundRecordBuilder InState(RefundState state)
    {
        _state = state;
        return this;
    }

    public RefundRecordBuilder WithGatewayReference(string? reference)
    {
        _gatewayReference = reference;
        return this;
    }

    public RefundRecordBuilder WithETag(string? etag)
    {
        _etag = etag;
        return this;
    }

    public RefundRecordBuilder WithReturnItemId(string? returnItemId)
    {
        _returnItemId = returnItemId;
        return this;
    }

    public RefundRecord Build() => new()
    {
        RefundId = _refundId,
        OrderId = _orderId,
        PaymentId = _paymentId,
        IdempotencyKey = _idempotencyKey,
        Mode = _mode,
        Amount = _amount,
        State = _state,
        CorrelationId = _correlationId,
        RequestedBy = _requestedBy,
        GatewayReference = _gatewayReference,
        ETag = _etag,
        ReturnItemId = _returnItemId,
        CreatedAt = _created,
        UpdatedAt = _created,
    };
}
