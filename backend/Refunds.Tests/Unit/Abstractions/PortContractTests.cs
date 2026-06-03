using Refunds.Core;
using Refunds.Core.Abstractions;
using Refunds.Core.Models;

namespace Refunds.Tests.Unit;

/// <summary>Behaviour of the Core-owned port contracts (DTOs + result helpers).</summary>
public class PortContractTests
{
    private static readonly Currency Usd = Currency.FromCode("USD");

    [Fact]
    public void AuthorizationResult_Allow_is_allowed()
    {
        var result = AuthorizationResult.Allow();

        Assert.True(result.IsAllowed);
        Assert.Equal(AuthorizationDecision.Allow, result.Decision);
    }

    [Fact]
    public void AuthorizationResult_Deny_carries_reason_and_is_not_allowed()
    {
        var result = AuthorizationResult.Deny("no permission");

        Assert.False(result.IsAllowed);
        Assert.Equal(AuthorizationDecision.Deny, result.Decision);
        Assert.Equal("no permission", result.Reason);
    }

    [Fact]
    public void AuthorizationResult_NeedsApproval_is_not_allowed()
    {
        var result = AuthorizationResult.NeedsApproval("over threshold");

        Assert.False(result.IsAllowed);
        Assert.Equal(AuthorizationDecision.RequiresApproval, result.Decision);
    }

    [Fact]
    public void RefundAuthorizationContext_holds_principal_amount_and_mode()
    {
        var ctx = new RefundAuthorizationContext
        {
            PrincipalId = "u1",
            Roles = ["refund-operator"],
            Amount = new Money(1000, Usd),
            Mode = RefundMode.FullOrder,
            OrderId = "o1",
        };

        Assert.Equal("u1", ctx.PrincipalId);
        Assert.Contains("refund-operator", ctx.Roles);
        Assert.Equal(1000, ctx.Amount.ToInt64());
    }

    [Fact]
    public void GatewayRefundRequest_carries_idempotency_key_and_amount()
    {
        var request = new GatewayRefundRequest
        {
            PaymentReference = "psp-1",
            Amount = new Money(1000, Usd),
            IdempotencyKey = "idem-1",
            RefundId = "r1",
            CorrelationId = "c1",
        };

        Assert.Equal("idem-1", request.IdempotencyKey);
        Assert.Equal(1000, request.Amount.ToInt64());
    }

    [Fact]
    public void GatewayRefundResult_classifies_outcome()
    {
        var result = new GatewayRefundResult
        {
            Outcome = GatewayOutcome.Success,
            GatewayReference = "psp-refund-1",
            Code = "received",
            Message = "ok",
        };

        Assert.Equal(GatewayOutcome.Success, result.Outcome);
        Assert.Equal("psp-refund-1", result.GatewayReference);
    }

    [Fact]
    public void GatewayRefundStatus_reports_found_and_outcome()
    {
        var status = new GatewayRefundStatus
        {
            Outcome = GatewayOutcome.Indeterminate,
            Found = false,
            Code = "unknown",
            Message = "no record",
        };

        Assert.False(status.Found);
        Assert.Equal(GatewayOutcome.Indeterminate, status.Outcome);
    }
}
