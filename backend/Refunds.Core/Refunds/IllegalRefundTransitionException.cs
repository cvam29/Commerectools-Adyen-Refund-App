using Refunds.Core.Models;

namespace Refunds.Core.Refunds;

/// <summary>
/// Thrown by <see cref="RefundStateMachine"/> when a transition is not permitted by the
/// forward-only transition table. Callers that expect possible illegality (e.g. an
/// out-of-order webhook) must check <see cref="RefundStateMachine.CanTransition"/> first.
/// </summary>
public sealed class IllegalRefundTransitionException : InvalidOperationException
{
    public RefundState From { get; }
    public RefundState To { get; }

    public IllegalRefundTransitionException(RefundState from, RefundState to)
        : base($"Illegal refund transition: {from} → {to}.")
    {
        From = from;
        To = to;
    }
}
