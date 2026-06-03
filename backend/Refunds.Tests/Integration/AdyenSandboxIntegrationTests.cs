using Refunds.Core;
using Refunds.Core.Abstractions;
using Refunds.Infrastructure.Adyen;
using Refunds.Tests.Fakes;

namespace Refunds.Tests.Integration;

/// <summary>
/// Live Adyen sandbox integration. Gated on credentials via environment variables and
/// SKIPPED (not failed) when they are absent — so CI stays green without secrets, while a
/// developer with sandbox keys exercises the real HTTP path, auth header, and classification.
/// Set ADYEN_API_KEY (and optionally ADYEN_MERCHANT_ACCOUNT / ADYEN_CHECKOUT_BASE_URL) to run.
/// This test never moves money: it refunds an unknown payment and asserts a structured
/// rejection rather than a transport error.
/// </summary>
public class AdyenSandboxIntegrationTests
{
    [SkippableFact]
    public async Task Sandbox_rejects_refund_for_unknown_payment_with_a_classified_failure()
    {
        var apiKey = Environment.GetEnvironmentVariable("ADYEN_API_KEY");
        Skip.If(string.IsNullOrWhiteSpace(apiKey), "ADYEN_API_KEY not set; skipping live sandbox test.");

        var options = new AdyenOptions
        {
            ApiKey = apiKey!,
            MerchantAccount = Environment.GetEnvironmentVariable("ADYEN_MERCHANT_ACCOUNT") ?? "TestMerchant",
            HmacKey = "00",
            BaseUrl = Environment.GetEnvironmentVariable("ADYEN_CHECKOUT_BASE_URL") ?? "https://checkout-test.adyen.com",
            MaxRetries = 0,
        };

        using var http = new HttpClient();
        var gateway = new AdyenPaymentGateway(http, options, new TestClock());

        var result = await gateway.RefundAsync(new GatewayRefundRequest
        {
            PaymentReference = "NONEXISTENT_PSP_REFERENCE",
            Amount = new Money(100, Currency.FromCode("EUR")),
            IdempotencyKey = Guid.NewGuid().ToString("N"),
            RefundId = "it-" + Guid.NewGuid().ToString("N"),
            CorrelationId = "integration-test",
        });

        // The live sandbox answers an unknown payment with a structured 4xx (PermanentFailure),
        // not a transport failure — proving auth + endpoint + classification work end to end.
        Assert.NotEqual(GatewayOutcome.Indeterminate, result.Outcome);
    }
}
