namespace Refunds.Core.Models;

/// <summary>
/// One immutable audit record, appended on every state transition. Captures who/what/when/
/// amount/mode/correlation-id (SETUP PROMPT 6G.5). Append-only — never mutated or deleted.
/// </summary>
public sealed record AuditEntry
{
    public required string RefundId { get; init; }

    /// <summary>Source state, or null for the initial entry.</summary>
    public RefundState? FromState { get; init; }

    public required RefundState ToState { get; init; }

    public required DateTimeOffset Timestamp { get; init; }

    /// <summary>The actor responsible (principal id, "system", "reconciliation", "webhook").</summary>
    public required string Actor { get; init; }

    /// <summary>The refund amount at the time of the transition, if known.</summary>
    public Money? Amount { get; init; }

    public required RefundMode Mode { get; init; }

    public required string CorrelationId { get; init; }

    /// <summary>Free-text reason/detail. Must not contain PAN/PII.</summary>
    public string Detail { get; init; } = string.Empty;
}
