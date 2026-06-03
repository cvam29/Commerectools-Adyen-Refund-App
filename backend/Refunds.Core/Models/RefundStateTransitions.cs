using System.Collections.Frozen;

namespace Refunds.Core.Models;

/// <summary>
/// The legal forward-only transition table for the refund saga (SETUP PROMPT §2). This is
/// pure data + lookups; the throwing/auditing behaviour lives in the RefundStateMachine
/// (Phase 3). Encodes:
/// <code>
/// Requested → Validated → SubmittedToGateway → AwaitingWebhook ─┬→ Succeeded
///    │           │              │                  │            ├→ Failed
///    │           │              │                  └─(timeout)──→ Reconciling → Succeeded/Failed
///    └→ Rejected └→ Rejected    └→ Indeterminate → Reconciling
/// </code>
/// </summary>
public static class RefundStateTransitions
{
    private static readonly FrozenDictionary<RefundState, FrozenSet<RefundState>> Allowed =
        new Dictionary<RefundState, FrozenSet<RefundState>>
        {
            [RefundState.Requested] = Set(RefundState.Validated, RefundState.Rejected),
            [RefundState.Validated] = Set(RefundState.SubmittedToGateway, RefundState.Rejected),
            // A submit can be accepted (→AwaitingWebhook), be permanently rejected by the
            // gateway (→Failed, e.g. 4xx), or have an unknown outcome (→Indeterminate:
            // timeout/5xx/circuit-open). Never re-submitted from Indeterminate.
            [RefundState.SubmittedToGateway] = Set(RefundState.AwaitingWebhook, RefundState.Failed, RefundState.Indeterminate),
            [RefundState.AwaitingWebhook] = Set(RefundState.Succeeded, RefundState.Failed, RefundState.Reconciling),
            [RefundState.Indeterminate] = Set(RefundState.Reconciling),
            [RefundState.Reconciling] = Set(RefundState.Succeeded, RefundState.Failed),
            // Terminal states: no outgoing transitions.
            [RefundState.Succeeded] = FrozenSet<RefundState>.Empty,
            [RefundState.Failed] = FrozenSet<RefundState>.Empty,
            [RefundState.Rejected] = FrozenSet<RefundState>.Empty,
        }.ToFrozenDictionary();

    private static FrozenSet<RefundState> Set(params RefundState[] states) => states.ToFrozenSet();

    /// <summary>Whether <paramref name="to"/> is a legal next state from <paramref name="from"/>.</summary>
    public static bool IsLegal(RefundState from, RefundState to) =>
        Allowed.TryGetValue(from, out var next) && next.Contains(to);

    /// <summary>Whether the state is terminal (no outgoing transitions; immutable).</summary>
    public static bool IsTerminal(RefundState state) =>
        Allowed.TryGetValue(state, out var next) && next.Count == 0;

    /// <summary>The set of legal next states from <paramref name="from"/>.</summary>
    public static IReadOnlySet<RefundState> LegalNextStates(RefundState from) =>
        Allowed.TryGetValue(from, out var next) ? next : FrozenSet<RefundState>.Empty;
}
