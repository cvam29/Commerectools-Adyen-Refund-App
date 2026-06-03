using Refunds.Core.Models;

namespace Refunds.Core.Abstractions;

/// <summary>The inputs an authorization decision is made against.</summary>
public sealed record RefundAuthorizationContext
{
    public required string PrincipalId { get; init; }
    public required IReadOnlyCollection<string> Roles { get; init; }

    /// <summary>The server-computed refund amount being authorized.</summary>
    public required Money Amount { get; init; }

    public required RefundMode Mode { get; init; }
    public required string OrderId { get; init; }
}

public enum AuthorizationDecision
{
    Allow,
    Deny,
    RequiresApproval,
}

/// <summary>The outcome of an authorization check, with a safe-to-log reason.</summary>
public sealed record AuthorizationResult(AuthorizationDecision Decision, string? Reason = null)
{
    public bool IsAllowed => Decision == AuthorizationDecision.Allow;

    public static AuthorizationResult Allow() => new(AuthorizationDecision.Allow);
    public static AuthorizationResult Deny(string reason) => new(AuthorizationDecision.Deny, reason);
    public static AuthorizationResult NeedsApproval(string reason) => new(AuthorizationDecision.RequiresApproval, reason);
}

/// <summary>
/// Port for refund authorization (Infrastructure implements in Phase 8): role check +
/// per-refund amount cap + a large-refund approval threshold that requires a second
/// authoriser (SETUP PROMPT 6G.1–6G.3).
/// </summary>
public interface IAuthorizationPolicy
{
    AuthorizationResult Authorize(RefundAuthorizationContext context);
}
