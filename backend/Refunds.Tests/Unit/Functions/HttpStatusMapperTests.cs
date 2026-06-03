using Refunds.Api.Processing;
using Refunds.Core.Models;
using Refunds.Core.Refunds;
using Refunds.Infrastructure.Commercetools;

namespace Refunds.Tests.Unit;

/// <summary>
/// Covers the domain-error → HTTP status map (SETUP PROMPT Phase 6): 422 validation,
/// 403 authz, 409 conflict, 429 rate-limit, 502 gateway-indeterminate.
/// </summary>
public class HttpStatusMapperTests
{
    [Theory]
    [InlineData(RefundErrorCode.ExceedsRefundable, 422)]
    [InlineData(RefundErrorCode.CurrencyMismatch, 422)]
    [InlineData(RefundErrorCode.InvalidAmount, 422)]
    [InlineData(RefundErrorCode.NotCaptured, 422)]
    [InlineData(RefundErrorCode.NothingToRefund, 422)]
    [InlineData(RefundErrorCode.QuantityExceedsLine, 422)]
    [InlineData(RefundErrorCode.LineItemNotFound, 422)]
    [InlineData(RefundErrorCode.MixedCurrency, 422)]
    [InlineData(RefundErrorCode.Unauthorized, 403)]
    [InlineData(RefundErrorCode.ExceedsAmountCap, 403)]
    [InlineData(RefundErrorCode.RequiresApproval, 403)]
    [InlineData(RefundErrorCode.RateLimited, 429)]
    [InlineData(RefundErrorCode.GatewayIndeterminate, 502)]
    public void Maps_error_codes_to_http_status(RefundErrorCode code, int expected)
    {
        Assert.Equal(expected, HttpStatusMapper.ForErrorCode(code));
    }

    [Fact]
    public void Illegal_transition_maps_to_409_conflict()
    {
        Assert.Equal(409, HttpStatusMapper.ForException(
            new IllegalRefundTransitionException(RefundState.Succeeded, RefundState.Failed)));
    }

    [Fact]
    public void Commercetools_concurrency_maps_to_409_conflict()
    {
        Assert.Equal(409, HttpStatusMapper.ForException(new CommercetoolsConcurrencyException("conflict")));
    }
}
