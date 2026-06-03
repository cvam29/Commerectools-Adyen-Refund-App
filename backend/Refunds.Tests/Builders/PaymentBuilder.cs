using Refunds.Core;
using Refunds.Core.Models;

namespace Refunds.Tests.Builders;

/// <summary>
/// Fluent builder for <see cref="PaymentSnapshot"/> test data. Supports multiple capture
/// transactions that sum into the captured total (6B.1), an authorized-but-not-captured
/// payment (6A.4), and prior refunds reducing refundable.
/// </summary>
public sealed class PaymentBuilder
{
    private string _paymentId = "pay-1";
    private Currency _currency = Currency.FromCode("USD");
    private readonly List<long> _captures = [];
    private long _refundedMinor;
    private long? _authorizedMinor;

    public PaymentBuilder WithPaymentId(string paymentId)
    {
        _paymentId = paymentId;
        return this;
    }

    public PaymentBuilder InCurrency(string code)
    {
        _currency = Currency.FromCode(code);
        return this;
    }

    public PaymentBuilder InCurrency(Currency currency)
    {
        _currency = currency;
        return this;
    }

    public PaymentBuilder Authorized(long minorUnits)
    {
        _authorizedMinor = minorUnits;
        return this;
    }

    /// <summary>Adds one capture transaction. Call multiple times to sum across captures (6B.1).</summary>
    public PaymentBuilder WithCapture(long minorUnits)
    {
        _captures.Add(minorUnits);
        return this;
    }

    public PaymentBuilder AlreadyRefunded(long minorUnits)
    {
        _refundedMinor = minorUnits;
        return this;
    }

    public PaymentSnapshot Build()
    {
        var captured = _captures.Sum();
        // Authorized defaults to the captured total unless set explicitly.
        var authorized = _authorizedMinor ?? captured;

        return new PaymentSnapshot(
            _paymentId,
            _currency,
            new Money(authorized, _currency),
            new Money(captured, _currency),
            new Money(_refundedMinor, _currency));
    }
}
