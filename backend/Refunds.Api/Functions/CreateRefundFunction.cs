using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Client;
using Microsoft.Extensions.Logging;
using Refunds.Core.Models;

namespace Refunds.Api.Functions;

/// <summary>
/// HTTP entry point: validates the request, then starts the refund orchestration. The
/// orchestration instance id is derived deterministically from the idempotency key so that a
/// double-submit maps to the same orchestration and the saga's atomic reserve de-duplicates.
/// Authorization + rate-limiting are layered in Phase 8.
/// </summary>
public sealed class CreateRefundFunction
{
    private readonly ILogger<CreateRefundFunction> _logger;

    public CreateRefundFunction(ILogger<CreateRefundFunction> logger) => _logger = logger;

    [Function(nameof(CreateRefundFunction))]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "refunds")] HttpRequest request,
        [DurableClient] DurableTaskClient durableClient)
    {
        RefundRequest? refund;
        try
        {
            refund = await request.ReadFromJsonAsync<RefundRequest>();
        }
        catch (System.Text.Json.JsonException)
        {
            return new BadRequestObjectResult(new { error = "Invalid request body." });
        }

        if (refund is null || string.IsNullOrWhiteSpace(refund.IdempotencyKey))
        {
            return new BadRequestObjectResult(new { error = "idempotencyKey is required." });
        }

        var refundId = BuildRefundId(refund.IdempotencyKey);

        await durableClient.ScheduleNewOrchestrationInstanceAsync(
            nameof(RefundFunctions.RefundOrchestrator),
            new RefundOrchestrationInput(refund, refundId),
            new StartOrchestrationOptions { InstanceId = refundId });

        _logger.LogInformation(
            "Started refund orchestration {RefundId} (correlation {CorrelationId})", refundId, refund.CorrelationId);

        return new AcceptedResult($"/api/refunds/{refundId}", new { refundId, status = "accepted" });
    }

    private static string BuildRefundId(string idempotencyKey)
    {
        // Orchestration instance ids must be stable + free of reserved characters.
        var sanitized = new string([.. idempotencyKey.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_')]);
        return "refund-" + (sanitized.Length > 0 ? sanitized : Guid.NewGuid().ToString("N"));
    }
}
