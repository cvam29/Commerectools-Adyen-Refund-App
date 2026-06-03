namespace Refunds.Core.Models;

/// <summary>
/// States of the refund saga. Transitions are forward-only and enforced by
/// <see cref="RefundStateTransitions"/> (table) and the RefundStateMachine (Phase 3 logic).
/// Terminal states (<see cref="Succeeded"/>, <see cref="Failed"/>, <see cref="Rejected"/>)
/// are immutable.
/// </summary>
public enum RefundState
{
    /// <summary>Intent recorded; not yet validated.</summary>
    Requested,

    /// <summary>Business rules passed; ready to submit to the gateway.</summary>
    Validated,

    /// <summary>Refund call sent to the gateway (outcome not yet confirmed).</summary>
    SubmittedToGateway,

    /// <summary>Submitted; waiting for the async signed webhook to confirm settlement.</summary>
    AwaitingWebhook,

    /// <summary>Gateway result unknown (timeout/5xx/circuit-open). Never re-submitted.</summary>
    Indeterminate,

    /// <summary>Being reconciled against the gateway (source of truth for money).</summary>
    Reconciling,

    /// <summary>Terminal: refund confirmed settled.</summary>
    Succeeded,

    /// <summary>Terminal: refund confirmed failed.</summary>
    Failed,

    /// <summary>Terminal: rejected before any gateway call (validation/authorization).</summary>
    Rejected,
}
