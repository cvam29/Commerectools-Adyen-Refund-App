using Refunds.Core;
using Refunds.Core.Models;
using Refunds.Infrastructure.Storage;

namespace Refunds.Tests.Unit;

public class RefundRecordJsonTests
{
    [Fact]
    public void Round_trips_a_record_preserving_money_mode_state_and_lines()
    {
        var original = new RefundRecord
        {
            RefundId = "r1",
            OrderId = "o1",
            PaymentId = "p1",
            IdempotencyKey = "k1",
            Mode = RefundMode.ItemOnly,
            Lines = [new LineItemRefund("L1", 2), new LineItemRefund("L2", 1)],
            Amount = new Money(1234, Currency.FromCode("JPY")),
            State = RefundState.AwaitingWebhook,
            CorrelationId = "c1",
            RequestedBy = "u1",
            GatewayReference = "psp-1",
            Error = new RefundError(RefundErrorCode.ExceedsRefundable, "nope"),
            CreatedAt = DateTimeOffset.UnixEpoch,
            UpdatedAt = DateTimeOffset.UnixEpoch,
            ETag = "etag-1",
        };

        var restored = RefundRecordJson.Deserialize(RefundRecordJson.Serialize(original));

        Assert.Equal(original.RefundId, restored.RefundId);
        Assert.Equal(RefundMode.ItemOnly, restored.Mode);
        Assert.Equal(RefundState.AwaitingWebhook, restored.State);
        Assert.Equal(1234, restored.Amount.ToInt64());
        Assert.Equal("JPY", restored.Amount.Currency.Code);
        Assert.Equal(0, restored.Amount.Currency.FractionDigits);
        Assert.Equal(2, restored.Lines.Count);
        Assert.Equal("L1", restored.Lines[0].LineItemId);
        Assert.Equal(RefundErrorCode.ExceedsRefundable, restored.Error!.Code);
        Assert.Equal("psp-1", restored.GatewayReference);
    }
}
