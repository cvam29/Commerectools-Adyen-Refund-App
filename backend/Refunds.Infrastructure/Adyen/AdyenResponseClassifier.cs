using System.Net;
using Refunds.Core.Abstractions;

namespace Refunds.Infrastructure.Adyen;

/// <summary>
/// Maps an Adyen HTTP response (or a transport failure) to a <see cref="GatewayOutcome"/>
/// per SETUP PROMPT 6D. The critical distinction:
/// <list type="bullet">
///   <item><b>Retryable</b> (429, 5xx): the request definitely did not settle; it is safe to
///         retry with the SAME Idempotency-Key (Adyen returns the original result if it did).</item>
///   <item><b>Indeterminate</b> (timeout/connection reset): outcome unknown; NEVER re-send —
///         park for reconciliation.</item>
/// </list>
/// </summary>
public static class AdyenResponseClassifier
{
    public static GatewayOutcome ClassifyStatus(HttpStatusCode statusCode)
    {
        var code = (int)statusCode;

        if (code is >= 200 and <= 299)
        {
            return GatewayOutcome.Success;
        }

        if (statusCode == HttpStatusCode.TooManyRequests || code is >= 500 and <= 599)
        {
            return GatewayOutcome.Retryable;
        }

        if (code is >= 400 and <= 499)
        {
            return GatewayOutcome.PermanentFailure;
        }

        // 1xx/3xx are unexpected for this API — treat as unknown.
        return GatewayOutcome.Indeterminate;
    }

    /// <summary>A timeout, connection reset, or other transport failure: outcome unknown.</summary>
    public static GatewayOutcome ClassifyTransportFailure() => GatewayOutcome.Indeterminate;
}
