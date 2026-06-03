using Refunds.Core.Abstractions;

namespace Refunds.Infrastructure.Security;

/// <summary>Authorization thresholds (loaded from config / Key Vault, not hard-coded secrets).</summary>
public sealed record AuthorizationOptions
{
    public string RequiredRole { get; init; } = "refund-operator";
    public string ApproverRole { get; init; } = "refund-approver";

    /// <summary>Refunds above this need a second authoriser (the approver role).</summary>
    public long ApprovalThresholdMinorUnits { get; init; } = 50_000;

    /// <summary>Hard per-refund cap; refunds above this are denied outright.</summary>
    public long AmountCapMinorUnits { get; init; } = 100_000;
}

/// <summary>
/// Role + amount-cap + approval-threshold authorization (SETUP PROMPT 6G.1–6G.3). Pure and
/// fully testable; the host invokes it before starting a refund and maps the decision to HTTP.
/// </summary>
public sealed class RoleBasedAuthorizationPolicy : IAuthorizationPolicy
{
    private readonly AuthorizationOptions _options;

    public RoleBasedAuthorizationPolicy(AuthorizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    public AuthorizationResult Authorize(RefundAuthorizationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var canRefund = context.Roles.Contains(_options.RequiredRole) || context.Roles.Contains(_options.ApproverRole);
        if (!canRefund)
        {
            return AuthorizationResult.Deny("Caller lacks refund permission.");
        }

        var amount = context.Amount.ToInt64();
        if (amount > _options.AmountCapMinorUnits)
        {
            return AuthorizationResult.Deny("Refund exceeds the per-refund amount cap.");
        }

        if (amount > _options.ApprovalThresholdMinorUnits && !context.Roles.Contains(_options.ApproverRole))
        {
            return AuthorizationResult.NeedsApproval("Refund exceeds the approval threshold; a second authoriser is required.");
        }

        return AuthorizationResult.Allow();
    }
}
