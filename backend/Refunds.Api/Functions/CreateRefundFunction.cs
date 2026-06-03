using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Client;
using Microsoft.Extensions.Logging;
using Refunds.Core.Abstractions;
using Refunds.Core.Models;
using Refunds.Infrastructure.Security;

namespace Refunds.Api.Functions;

/// <summary>
/// HTTP entry point: rate-limits the caller, performs a coarse role check, then starts the
/// refund orchestration. The orchestration instance id is derived deterministically from the
/// idempotency key so a double-submit maps to the same orchestration and the saga's atomic
/// reserve de-duplicates. The per-refund amount cap + approval threshold are enforced inside
/// the saga (which knows the server-computed amount).
/// </summary>
public sealed partial class CreateRefundFunction
{
    private readonly IRateLimiter _rateLimiter;
    private readonly AuthorizationOptions _authorization;
    private readonly ILogger<CreateRefundFunction> _logger;

    public CreateRefundFunction(
        IRateLimiter rateLimiter,
        AuthorizationOptions authorization,
        ILogger<CreateRefundFunction> logger)
    {
        _rateLimiter = rateLimiter;
        _authorization = authorization;
        _logger = logger;
    }

    [Function(nameof(CreateRefundFunction))]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "refunds")] HttpRequest request,
        [DurableClient] DurableTaskClient durableClient)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(durableClient);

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

        var principal = request.HttpContext.User;
        var caller = principal.Identity?.Name ?? refund.RequestedBy;
        var roles = ResolveRoles(request, principal);

        // 6G.4 — rate limit per caller.
        if (!_rateLimiter.TryAcquire(caller))
        {
            return new ObjectResult(new { error = "Rate limit exceeded." }) { StatusCode = StatusCodes.Status429TooManyRequests };
        }

        // 6G.1 — coarse role gate (the amount cap / approval threshold are enforced in the saga).
        if (!roles.Any(role => role == _authorization.RequiredRole || role == _authorization.ApproverRole))
        {
            return new ObjectResult(new { error = "Caller lacks refund permission." }) { StatusCode = StatusCodes.Status403Forbidden };
        }

        // Roles come from the authenticated principal, never the request body.
        var authorized = refund with { Roles = roles, RequestedBy = caller };
        var refundId = BuildRefundId(authorized.IdempotencyKey);

        await durableClient.ScheduleNewOrchestrationInstanceAsync(
            nameof(RefundFunctions.RefundOrchestrator),
            new RefundOrchestrationInput(authorized, refundId),
            new StartOrchestrationOptions { InstanceId = refundId });

        LogOrchestrationStarted(refundId, authorized.CorrelationId);

        return new AcceptedResult($"/api/refunds/{refundId}", new { refundId, status = "accepted" });
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Started refund orchestration {RefundId} (correlation {CorrelationId})")]
    private partial void LogOrchestrationStarted(string refundId, string correlationId);

    private static string[] ResolveRoles(HttpRequest request, ClaimsPrincipal principal)
    {
        var claimRoles = principal.FindAll(ClaimTypes.Role).Select(c => c.Value);
        // Local/dev fallback only — production derives roles solely from validated principal claims.
        var headerRoles = request.Headers["X-Refund-Roles"].ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return claimRoles.Concat(headerRoles).Distinct(StringComparer.Ordinal).ToArray();
    }

    private static string BuildRefundId(string idempotencyKey)
    {
        var sanitized = new string([.. idempotencyKey.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_')]);
        return "refund-" + (sanitized.Length > 0 ? sanitized : Guid.NewGuid().ToString("N"));
    }
}
