using Refunds.Core;
using Refunds.Core.Abstractions;
using Refunds.Core.Models;
using Refunds.Infrastructure.Security;

namespace Refunds.Tests.Unit;

/// <summary>
/// Covers SETUP PROMPT 6G.1–6G.3: role check, per-refund amount cap, and a large-refund
/// approval threshold that requires a second authoriser.
/// </summary>
public class RoleBasedAuthorizationPolicyTests
{
    private static readonly Currency Usd = Currency.FromCode("USD");

    private readonly RoleBasedAuthorizationPolicy _policy = new(new AuthorizationOptions
    {
        RequiredRole = "refund-operator",
        ApproverRole = "refund-approver",
        ApprovalThresholdMinorUnits = 50_000,
        AmountCapMinorUnits = 100_000,
    });

    private static RefundAuthorizationContext Context(long amountMinor, params string[] roles) => new()
    {
        PrincipalId = "u1",
        Roles = roles,
        Amount = new Money(amountMinor, Usd),
        Mode = RefundMode.FullOrder,
        OrderId = "o1",
    };

    [Fact]
    public void Operator_within_threshold_is_allowed()
    {
        var result = _policy.Authorize(Context(10_000, "refund-operator"));

        Assert.Equal(AuthorizationDecision.Allow, result.Decision);
    }

    [Fact]
    public void Caller_without_a_refund_role_is_denied()   // 6G.1
    {
        var result = _policy.Authorize(Context(10_000, "viewer"));

        Assert.Equal(AuthorizationDecision.Deny, result.Decision);
    }

    [Fact]
    public void Refund_above_the_amount_cap_is_denied()   // 6G.2
    {
        var result = _policy.Authorize(Context(150_000, "refund-operator"));

        Assert.Equal(AuthorizationDecision.Deny, result.Decision);
    }

    [Fact]
    public void Refund_over_the_approval_threshold_requires_a_second_authoriser()   // 6G.3
    {
        var result = _policy.Authorize(Context(60_000, "refund-operator"));

        Assert.Equal(AuthorizationDecision.RequiresApproval, result.Decision);
    }

    [Fact]
    public void An_approver_can_authorise_over_the_threshold()   // 6G.3
    {
        var result = _policy.Authorize(Context(60_000, "refund-operator", "refund-approver"));

        Assert.Equal(AuthorizationDecision.Allow, result.Decision);
    }
}
