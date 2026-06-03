using Refunds.Core.Models;
using Refunds.Core.Refunds;
using Refunds.Infrastructure.Commercetools;

namespace Refunds.Api.Processing;

/// <summary>
/// Maps domain errors/exceptions to HTTP status codes for the HTTP-triggered functions
/// (SETUP PROMPT Phase 6): 422 validation, 403 authz, 409 conflict, 429 rate-limit,
/// 502 gateway-indeterminate.
/// </summary>
public static class HttpStatusMapper
{
    public static int ForErrorCode(RefundErrorCode code) => code switch
    {
        RefundErrorCode.Unauthorized
            or RefundErrorCode.ExceedsAmountCap
            or RefundErrorCode.RequiresApproval => 403,
        RefundErrorCode.RateLimited => 429,
        RefundErrorCode.GatewayIndeterminate => 502,
        // Validation & business-rule failures (and a permanent gateway rejection) are unprocessable.
        _ => 422,
    };

    public static int ForException(Exception exception) => exception switch
    {
        IllegalRefundTransitionException => 409,
        CommercetoolsConcurrencyException => 409,
        _ => 500,
    };
}
