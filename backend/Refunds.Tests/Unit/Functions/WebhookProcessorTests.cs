using Refunds.Api.Processing;
using Refunds.Core.Models;
using Refunds.Infrastructure.Adyen;
using Refunds.Tests.Fakes;

namespace Refunds.Tests.Unit;

/// <summary>
/// Covers webhook safety (SETUP PROMPT 6E.1 / 6E.2): the HMAC is verified BEFORE any
/// processing, and a duplicate (pspReference+eventCode) is an idempotent no-op.
/// </summary>
public class WebhookProcessorTests
{
    private const string HmacKey = "44782DEF547AAA06C910C43932B1EB0C71FC68D9D0C057550C48EC2ACF6BA056";

    private readonly AdyenHmacValidator _validator = new();
    private readonly InMemoryWebhookDeduplicationStore _dedupe = new();

    private WebhookProcessor CreateProcessor() => new(_validator, _dedupe, HmacKey);

    private AdyenNotificationItem SignedItem(string eventCode = "REFUND", bool success = true, string psp = "psp-1")
    {
        var item = new AdyenNotificationItem
        {
            PspReference = psp,
            OriginalReference = "orig-1",
            MerchantAccountCode = "TestMerchant",
            MerchantReference = "refund-1",
            Amount = new AdyenAmount(1000, "USD"),
            EventCode = eventCode,
            Success = success,
        };
        return item with { HmacSignature = _validator.CalculateSignature(item, HmacKey) };
    }

    [Fact]
    public async Task Forged_signature_is_rejected_before_any_processing()   // 6E.1
    {
        var forged = SignedItem() with { HmacSignature = "not-the-real-signature" };

        var decision = await CreateProcessor().EvaluateAsync(forged);

        Assert.Equal(WebhookAction.Rejected, decision.Action);
    }

    [Fact]
    public async Task Valid_refund_success_is_processed_as_Succeeded()
    {
        var decision = await CreateProcessor().EvaluateAsync(SignedItem("REFUND", success: true));

        Assert.Equal(WebhookAction.Process, decision.Action);
        Assert.Equal(RefundState.Succeeded, decision.Outcome);
    }

    [Fact]
    public async Task Valid_refund_failed_is_processed_as_Failed()
    {
        var decision = await CreateProcessor().EvaluateAsync(SignedItem("REFUND_FAILED", success: false));

        Assert.Equal(WebhookAction.Process, decision.Action);
        Assert.Equal(RefundState.Failed, decision.Outcome);
    }

    [Fact]
    public async Task Duplicate_webhook_is_an_idempotent_no_op()   // 6E.2
    {
        var processor = CreateProcessor();
        var item = SignedItem();

        var first = await processor.EvaluateAsync(item);
        var second = await processor.EvaluateAsync(item);   // same pspReference + eventCode

        Assert.Equal(WebhookAction.Process, first.Action);
        Assert.Equal(WebhookAction.Duplicate, second.Action);
    }
}
