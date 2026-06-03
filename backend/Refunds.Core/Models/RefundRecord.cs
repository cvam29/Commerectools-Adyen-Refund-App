namespace Refunds.Core.Models;

/// <summary>
/// The durable saga record — the persisted intent + current state of a refund. Created
/// (state <see cref="RefundState.Requested"/>) BEFORE any external call, so a crash is
/// always recoverable by replaying state. Re-entry with the same
/// <see cref="IdempotencyKey"/> returns the existing record, never re-runs.
/// Immutable: state changes produce a new record via the RefundStateMachine (Phase 3).
/// </summary>
public sealed record RefundRecord
{
    public required string RefundId { get; init; }
    public required string OrderId { get; init; }
    public required string PaymentId { get; init; }
    public required string IdempotencyKey { get; init; }

    public required RefundMode Mode { get; init; }
    public IReadOnlyList<LineItemRefund> Lines { get; init; } = [];

    /// <summary>The server-computed, authoritative refund amount.</summary>
    public required Money Amount { get; init; }

    public required RefundState State { get; init; }

    public required string CorrelationId { get; init; }
    public required string RequestedBy { get; init; }

    /// <summary>The gateway's refund reference (Adyen <c>pspReference</c>), once known.</summary>
    public string? GatewayReference { get; init; }

    /// <summary>Set when the saga reaches <see cref="RefundState.Failed"/>/<see cref="RefundState.Rejected"/>.</summary>
    public RefundError? Error { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
    public required DateTimeOffset UpdatedAt { get; init; }

    /// <summary>Optimistic-concurrency token for the store (ETag/version). Null until persisted.</summary>
    public string? ETag { get; init; }

    /// <summary>Optional: the commercetools return item this refund settles.</summary>
    public string? ReturnItemId { get; init; }

    /// <summary>Whether the saga has reached a terminal, immutable state.</summary>
    public bool IsTerminal => RefundStateTransitions.IsTerminal(State);
}
