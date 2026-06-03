using System.Text;
using System.Text.Json;
using Refunds.Core.Abstractions;
using Refunds.Core.Models;

namespace Refunds.Infrastructure.Adyen;

/// <summary>
/// <see cref="IPaymentGateway"/> backed by the Adyen Checkout API. Sends an Idempotency-Key
/// on every request, classifies responses per 6D, retries retryable failures (5xx/429) with
/// bounded backoff using the SAME Idempotency-Key (so a retry can never double-refund), parks
/// indeterminate outcomes for reconciliation, and fails fast when the circuit is open.
///
/// API shape verified against current Adyen docs (not recalled from memory):
///   Endpoint:        POST {BaseUrl}/v72/payments/{paymentPspReference}/refunds
///   Idempotency:     "Idempotency-Key" header (≤ 64 chars)
///   https://docs.adyen.com/api-explorer/Checkout/latest/post/payments/(paymentPspReference)/refunds
///   https://docs.adyen.com/online-payments/refund
/// The refund outcome is confirmed asynchronously via a signed REFUND webhook.
/// </summary>
public sealed class AdyenPaymentGateway : IPaymentGateway
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly AdyenOptions _options;
    private readonly CircuitBreaker _breaker;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    public AdyenPaymentGateway(
        HttpClient http,
        AdyenOptions options,
        IClock clock,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(clock);

        _http = http;
        _options = options;
        _breaker = new CircuitBreaker(options.CircuitBreakerThreshold, options.CircuitBreakerCooldown, clock);
        _delay = delay ?? Task.Delay;
    }

    public async Task<GatewayRefundResult> RefundAsync(GatewayRefundRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (_breaker.IsOpen)
        {
            return Indeterminate("circuit open; parked for reconciliation");
        }

        var url = new Uri(
            $"{_options.BaseUrl.TrimEnd('/')}/{AdyenOptions.ApiVersion}/payments/{request.PaymentReference}/refunds",
            UriKind.Absolute);

        var body = JsonSerializer.Serialize(
            new AdyenRefundRequestBody(
                new AdyenAmount(request.Amount.ToInt64(), request.Amount.Currency.Code),
                _options.MerchantAccount,
                request.RefundId),
            JsonOptions);

        GatewayRefundResult? last = null;

        for (var attempt = 0; attempt <= _options.MaxRetries; attempt++)
        {
            if (attempt > 0)
            {
                await _delay(BackoffFor(attempt), cancellationToken).ConfigureAwait(false);
            }

            GatewayRefundResult result;
            try
            {
                using var message = BuildRequest(url, request.IdempotencyKey, body);
                using var response = await _http.SendAsync(message, cancellationToken).ConfigureAwait(false);
                result = await ClassifyResponseAsync(response, cancellationToken).ConfigureAwait(false);
            }
            catch (HttpRequestException)
            {
                return TransportFailure();
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // A client-side timeout: we do not know if the refund settled → never re-send.
                return TransportFailure();
            }

            last = result;

            if (result.Outcome == GatewayOutcome.Retryable)
            {
                _breaker.RecordFailure();
                continue;   // safe to retry with the same Idempotency-Key
            }

            _breaker.RecordSuccess();   // Success or PermanentFailure is a definitive, healthy response
            return result;
        }

        // Retryable failures exhausted → park as indeterminate for reconciliation (6D.2 "then park").
        return Indeterminate(last?.Message ?? "retryable failure; retries exhausted");

        GatewayRefundResult TransportFailure()
        {
            _breaker.RecordFailure();
            return Indeterminate("transport failure; outcome unknown");
        }
    }

    public async Task<GatewayRefundStatus> GetRefundStatusAsync(RefundRecord refund, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(refund);

        // Adyen surfaces refund outcomes asynchronously via webhooks. Reconciliation converges
        // by RE-ISSUING the refund command with the SAME Idempotency-Key: Adyen returns the
        // original result without creating a duplicate (6D.5), so this both reads the outcome
        // and — if the original request never arrived — completes the refund exactly once.
        var result = await RefundAsync(
            new GatewayRefundRequest
            {
                PaymentReference = refund.GatewayReference ?? refund.PaymentId,
                Amount = refund.Amount,
                IdempotencyKey = refund.IdempotencyKey,
                RefundId = refund.RefundId,
                CorrelationId = refund.CorrelationId,
            },
            cancellationToken).ConfigureAwait(false);

        return new GatewayRefundStatus
        {
            Outcome = result.Outcome,
            Found = result.Outcome is GatewayOutcome.Success or GatewayOutcome.PermanentFailure,
            GatewayReference = result.GatewayReference,
            Code = result.Code,
            Message = result.Message,
        };
    }

    private static async Task<GatewayRefundResult> ClassifyResponseAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var outcome = AdyenResponseClassifier.ClassifyStatus(response.StatusCode);
        var content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var parsed = TryParse(content);

        return new GatewayRefundResult
        {
            Outcome = outcome,
            GatewayReference = parsed?.PspReference,
            Code = parsed?.ErrorCode ?? parsed?.Status,
            Message = parsed?.Message ?? parsed?.RefusalReason,
        };
    }

    private static AdyenRefundResponseBody? TryParse(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<AdyenRefundResponseBody>(content, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private HttpRequestMessage BuildRequest(Uri url, string idempotencyKey, string json)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        message.Headers.TryAddWithoutValidation("x-API-key", _options.ApiKey);
        message.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        return message;
    }

    private TimeSpan BackoffFor(int attempt) =>
        TimeSpan.FromMilliseconds(_options.RetryBaseDelay.TotalMilliseconds * Math.Pow(2, attempt - 1));

    private static GatewayRefundResult Indeterminate(string message) =>
        new() { Outcome = GatewayOutcome.Indeterminate, Message = message };

    private sealed record AdyenRefundRequestBody(AdyenAmount Amount, string MerchantAccount, string Reference);

    private sealed record AdyenRefundResponseBody(
        string? PspReference,
        string? Status,
        string? ErrorCode,
        string? Message,
        string? RefusalReason);
}
