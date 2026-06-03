using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask.Client;
using Microsoft.Extensions.Logging;
using Refunds.Api.Contracts;
using Refunds.Api.Processing;

namespace Refunds.Api.Functions;

/// <summary>
/// Receives Adyen REFUND webhooks. The HMAC is verified before ANY processing (6E.1); a
/// duplicate (pspReference+eventCode) is an idempotent no-op (6E.2); a confirmed outcome is
/// raised to the orchestration as an external event. The endpoint always answers 200
/// <c>[accepted]</c> (so Adyen stops retrying) — except on HMAC rejection, which is 401.
/// A malformed payload is accepted-and-parked rather than retried (6E.5).
/// </summary>
public sealed partial class AdyenWebhookFunction
{
    private readonly WebhookProcessor _processor;
    private readonly ILogger<AdyenWebhookFunction> _logger;

    public AdyenWebhookFunction(WebhookProcessor processor, ILogger<AdyenWebhookFunction> logger)
    {
        _processor = processor;
        _logger = logger;
    }

    [Function(nameof(AdyenWebhookFunction))]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "webhooks/adyen")] HttpRequest request,
        [DurableClient] DurableTaskClient durableClient)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(durableClient);

        AdyenWebhookPayload? payload;
        try
        {
            payload = await request.ReadFromJsonAsync<AdyenWebhookPayload>();
        }
        catch (System.Text.Json.JsonException)
        {
            LogMalformedPayload();
            return Accepted();
        }

        foreach (var wrapper in payload?.NotificationItems ?? [])
        {
            if (wrapper.NotificationRequestItem is not { } dto)
            {
                continue;
            }

            var decision = await _processor.EvaluateAsync(dto.ToNotificationItem());

            switch (decision.Action)
            {
                case WebhookAction.Rejected:
                    LogRejectedWebhook();
                    return new UnauthorizedResult();   // do not acknowledge a forgery (6E.1)

                case WebhookAction.Process when decision is { Outcome: { } outcome, RefundReference: { } refundId }:
                    await durableClient.RaiseEventAsync(refundId, "RefundWebhook", outcome);
                    break;

                case WebhookAction.Duplicate:
                default:
                    break;   // idempotent no-op / unrelated event
            }
        }

        return Accepted();
    }

    private static OkObjectResult Accepted() => new("[accepted]");

    [LoggerMessage(Level = LogLevel.Warning, Message = "Malformed Adyen webhook payload; accepting and parking.")]
    private partial void LogMalformedPayload();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Rejected Adyen webhook: HMAC verification failed.")]
    private partial void LogRejectedWebhook();
}
