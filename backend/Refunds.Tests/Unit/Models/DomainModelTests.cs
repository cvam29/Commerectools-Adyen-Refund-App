using Refunds.Core;
using Refunds.Core.Models;

namespace Refunds.Tests.Unit;

/// <summary>Behaviour of the domain model records: computed properties + invariants.</summary>
public class DomainModelTests
{
    private static readonly Currency Usd = Currency.FromCode("USD");

    private static RefundRecord NewRecord(RefundState state) => new()
    {
        RefundId = "r1",
        OrderId = "o1",
        PaymentId = "p1",
        IdempotencyKey = "k1",
        Mode = RefundMode.FullOrder,
        Amount = new Money(1000, Usd),
        State = state,
        CorrelationId = "c1",
        RequestedBy = "u1",
        CreatedAt = DateTimeOffset.UnixEpoch,
        UpdatedAt = DateTimeOffset.UnixEpoch,
    };

    [Theory]
    [InlineData(RefundState.Succeeded, true)]
    [InlineData(RefundState.Failed, true)]
    [InlineData(RefundState.Rejected, true)]
    [InlineData(RefundState.Requested, false)]
    [InlineData(RefundState.AwaitingWebhook, false)]
    public void RefundRecord_IsTerminal_matches_transition_table(RefundState state, bool expected)
    {
        Assert.Equal(expected, NewRecord(state).IsTerminal);
    }

    [Fact]
    public void RefundRecord_with_expression_transitions_state_immutably()
    {
        var original = NewRecord(RefundState.Requested);
        var next = original with { State = RefundState.Validated };

        Assert.Equal(RefundState.Requested, original.State);   // original unchanged
        Assert.Equal(RefundState.Validated, next.State);
    }

    [Fact]
    public void PaymentSnapshot_refundable_is_captured_minus_refunded()
    {
        var payment = new PaymentSnapshot("p1", Usd, new Money(1000, Usd), new Money(1000, Usd), new Money(400, Usd));

        Assert.Equal(600, payment.Refundable.ToInt64());
        Assert.True(payment.IsCaptured);
    }

    [Fact]
    public void PaymentSnapshot_with_no_capture_is_not_captured()
    {
        var payment = new PaymentSnapshot("p1", Usd, new Money(1000, Usd), Money.Zero(Usd), Money.Zero(Usd));

        Assert.False(payment.IsCaptured);
    }

    [Fact]
    public void OrderSnapshot_shipping_helpers()
    {
        var order = new OrderSnapshot("o1", Usd, [], new Money(800, Usd), new Money(800, Usd));

        Assert.True(order.ShippingRefundable.IsZero);
        Assert.True(order.ShippingFullyRefunded);
    }

    [Fact]
    public void OrderLineSnapshot_remaining_helpers()
    {
        var line = new OrderLineSnapshot("L1", new Money(500, Usd), Quantity: 3, QuantityRefunded: 1);

        Assert.Equal(2, line.RemainingQuantity);
        Assert.Equal(1000, line.RemainingRefundable.ToInt64());
    }

    [Fact]
    public void RefundError_to_string_includes_code_and_message()
    {
        var error = new RefundError(RefundErrorCode.ExceedsRefundable, "too much");

        Assert.Equal("ExceedsRefundable: too much", error.ToString());
    }

    [Fact]
    public void AuditEntry_carries_who_what_when()
    {
        var entry = new AuditEntry
        {
            RefundId = "r1",
            FromState = RefundState.Requested,
            ToState = RefundState.Validated,
            Timestamp = DateTimeOffset.UnixEpoch,
            Actor = "system",
            Amount = new Money(1000, Usd),
            Mode = RefundMode.FullOrder,
            CorrelationId = "c1",
            Detail = "validated",
        };

        Assert.Equal(RefundState.Requested, entry.FromState);
        Assert.Equal(RefundState.Validated, entry.ToState);
        Assert.Equal("system", entry.Actor);
        Assert.Equal(1000, entry.Amount!.Value.ToInt64());
    }
}
