using System.Net;
using Refunds.Core.Abstractions;
using Refunds.Infrastructure.Adyen;

namespace Refunds.Tests.Unit;

/// <summary>
/// Covers SETUP PROMPT 6D — mapping an Adyen HTTP response (or transport failure) to a
/// <see cref="GatewayOutcome"/>. The retryable/indeterminate split is the safety boundary:
/// retryable failures definitely did not settle and may be retried (with the same
/// Idempotency-Key); indeterminate failures are of unknown effect and must never be re-sent.
/// </summary>
public class AdyenResponseClassifierTests
{
    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.Created)]
    [InlineData(HttpStatusCode.Accepted)]
    public void Success_status_codes_classify_as_Success(HttpStatusCode status)
    {
        Assert.Equal(GatewayOutcome.Success, AdyenResponseClassifier.ClassifyStatus(status));
    }

    [Fact]
    public void Rate_limited_429_classifies_as_Retryable()   // 6D.3
    {
        Assert.Equal(GatewayOutcome.Retryable, AdyenResponseClassifier.ClassifyStatus(HttpStatusCode.TooManyRequests));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]   // 500
    [InlineData(HttpStatusCode.BadGateway)]            // 502
    [InlineData(HttpStatusCode.ServiceUnavailable)]    // 503
    [InlineData(HttpStatusCode.GatewayTimeout)]        // 504
    public void Server_error_5xx_classifies_as_Retryable(HttpStatusCode status)   // 6D.2
    {
        Assert.Equal(GatewayOutcome.Retryable, AdyenResponseClassifier.ClassifyStatus(status));
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]            // 400
    [InlineData(HttpStatusCode.Unauthorized)]          // 401
    [InlineData(HttpStatusCode.Forbidden)]             // 403
    [InlineData(HttpStatusCode.UnprocessableEntity)]   // 422 (e.g. payment too old, balance exceeded)
    public void Client_error_4xx_classifies_as_PermanentFailure(HttpStatusCode status)   // 6D.4 / 6D.6
    {
        Assert.Equal(GatewayOutcome.PermanentFailure, AdyenResponseClassifier.ClassifyStatus(status));
    }

    [Fact]
    public void Transport_failure_classifies_as_Indeterminate()   // 6D.1
    {
        // A timeout / connection reset means we do not know whether the refund settled.
        Assert.Equal(GatewayOutcome.Indeterminate, AdyenResponseClassifier.ClassifyTransportFailure());
    }
}
