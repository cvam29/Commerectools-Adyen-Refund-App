using System.Net;
using Refunds.Core;
using Refunds.Core.Abstractions;
using Refunds.Infrastructure.Adyen;
using Refunds.Tests.Builders;
using Refunds.Tests.Fakes;

namespace Refunds.Tests.Unit;

/// <summary>
/// Contract-tests the Adyen gateway against scripted HTTP responses (no network). Covers the
/// Idempotency-Key header, the v72 endpoint, response classification (6D), bounded
/// retry-with-backoff for retryable failures only, indeterminate-on-timeout (never re-send),
/// and the circuit breaker (6D.7).
/// </summary>
public class AdyenPaymentGatewayTests
{
    private static readonly Currency Usd = Currency.FromCode("USD");
    private readonly StubHttpMessageHandler _handler = new();
    private readonly TestClock _clock = new();

    private AdyenPaymentGateway CreateGateway(AdyenOptions? options = null) =>
        new(new HttpClient(_handler), options ?? DefaultOptions(), _clock, (_, _) => Task.CompletedTask);

    private static AdyenOptions DefaultOptions() => new()
    {
        ApiKey = "test-api-key",
        MerchantAccount = "TestMerchant",
        HmacKey = "00",
        BaseUrl = "https://checkout-test.adyen.com",
        MaxRetries = 2,
        CircuitBreakerThreshold = 5,
        CircuitBreakerCooldown = TimeSpan.FromSeconds(30),
    };

    private static GatewayRefundRequest RefundRequest() => new()
    {
        PaymentReference = "PSP-ORIGINAL",
        Amount = new Money(1800, Usd),
        IdempotencyKey = "idem-1",
        RefundId = "r1",
        CorrelationId = "c1",
    };

    [Fact]
    public async Task RefundAsync_success_returns_Success_with_pspReference()
    {
        _handler.EnqueueJson(HttpStatusCode.OK, """{"pspReference":"PSP-REFUND-1","status":"received"}""");

        var result = await CreateGateway().RefundAsync(RefundRequest());

        Assert.Equal(GatewayOutcome.Success, result.Outcome);
        Assert.Equal("PSP-REFUND-1", result.GatewayReference);
    }

    [Fact]
    public async Task RefundAsync_sends_idempotency_key_api_key_and_v72_endpoint()
    {
        _handler.EnqueueJson(HttpStatusCode.OK, """{"pspReference":"x","status":"received"}""");

        await CreateGateway().RefundAsync(RefundRequest());

        Assert.Equal("idem-1", _handler.IdempotencyKeys[0]);
        Assert.Equal("test-api-key", _handler.ApiKeys[0]);
        Assert.Contains("/v72/payments/PSP-ORIGINAL/refunds", _handler.RequestUris[0]!.ToString(), StringComparison.Ordinal);
        Assert.Contains("\"value\":1800", _handler.Bodies[0]!, StringComparison.Ordinal);
        Assert.Contains("\"reference\":\"r1\"", _handler.Bodies[0]!, StringComparison.Ordinal);
        Assert.Contains("\"merchantAccount\":\"TestMerchant\"", _handler.Bodies[0]!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RefundAsync_4xx_is_PermanentFailure_and_is_not_retried()   // 6D.4
    {
        _handler.EnqueueJson(HttpStatusCode.UnprocessableEntity, """{"status":422,"errorCode":"702","message":"Original pspReference required"}""");

        var result = await CreateGateway().RefundAsync(RefundRequest());

        Assert.Equal(GatewayOutcome.PermanentFailure, result.Outcome);
        Assert.Equal(1, _handler.RequestCount);
    }

    [Fact]
    public async Task RefundAsync_retries_on_5xx_then_succeeds_with_same_idempotency_key()   // 6D.2
    {
        _handler.EnqueueJson(HttpStatusCode.ServiceUnavailable, "{}");
        _handler.EnqueueJson(HttpStatusCode.OK, """{"pspReference":"PSP-REFUND-2","status":"received"}""");

        var result = await CreateGateway().RefundAsync(RefundRequest());

        Assert.Equal(GatewayOutcome.Success, result.Outcome);
        Assert.Equal(2, _handler.RequestCount);
        Assert.All(_handler.IdempotencyKeys, k => Assert.Equal("idem-1", k));
    }

    [Fact]
    public async Task RefundAsync_parks_as_Indeterminate_when_retries_are_exhausted()   // 6D.2 "then park"
    {
        _handler.EnqueueJson(HttpStatusCode.ServiceUnavailable, "{}");
        _handler.EnqueueJson(HttpStatusCode.ServiceUnavailable, "{}");
        _handler.EnqueueJson(HttpStatusCode.ServiceUnavailable, "{}");   // 1 initial + 2 retries

        var result = await CreateGateway().RefundAsync(RefundRequest());

        Assert.Equal(GatewayOutcome.Indeterminate, result.Outcome);
        Assert.Equal(3, _handler.RequestCount);
    }

    [Fact]
    public async Task RefundAsync_timeout_is_Indeterminate_and_is_never_resent()   // 6D.1
    {
        _handler.EnqueueThrow(new TaskCanceledException("timeout"));

        var result = await CreateGateway().RefundAsync(RefundRequest());

        Assert.Equal(GatewayOutcome.Indeterminate, result.Outcome);
        Assert.Equal(1, _handler.RequestCount);   // never retried — could double refund
    }

    [Fact]
    public async Task Open_circuit_fails_fast_without_calling_the_gateway()   // 6D.7
    {
        var options = DefaultOptions() with { MaxRetries = 0, CircuitBreakerThreshold = 1 };
        var gateway = CreateGateway(options);
        _handler.EnqueueJson(HttpStatusCode.ServiceUnavailable, "{}");

        var first = await gateway.RefundAsync(RefundRequest());   // fails → opens the circuit
        Assert.Equal(GatewayOutcome.Indeterminate, first.Outcome);
        var afterFirst = _handler.RequestCount;

        var second = await gateway.RefundAsync(RefundRequest());   // circuit open → fail fast

        Assert.Equal(GatewayOutcome.Indeterminate, second.Outcome);
        Assert.Equal(afterFirst, _handler.RequestCount);   // no new HTTP call
    }

    [Fact]
    public async Task GetRefundStatusAsync_reports_success_via_idempotent_replay()   // 6D.5 / reconciliation
    {
        _handler.EnqueueJson(HttpStatusCode.OK, """{"pspReference":"PSP-REFUND-3","status":"received"}""");
        var record = new RefundRecordBuilder().WithGatewayReference("PSP-ORIGINAL").Build();

        var status = await CreateGateway().GetRefundStatusAsync(record);

        Assert.Equal(GatewayOutcome.Success, status.Outcome);
        Assert.True(status.Found);
    }
}
