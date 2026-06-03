using Refunds.Core.Abstractions;
using Refunds.Core.Models;

namespace Refunds.Core.Refunds;

/// <summary>The new record plus the audit entry produced by a single transition.</summary>
public sealed record RefundTransitionResult(RefundRecord Record, AuditEntry Audit);

/// <summary>
/// Enforces the forward-only saga transitions. Pure (no I/O): a transition produces a new
/// immutable <see cref="RefundRecord"/> and an <see cref="AuditEntry"/>; the saga persists
/// both. Illegal transitions throw <see cref="IllegalRefundTransitionException"/> — there is
/// no silent failure and no backward movement, so a late/duplicate event can never corrupt
/// a terminal refund.
/// </summary>
public sealed class RefundStateMachine
{
    private readonly IClock _clock;

    public RefundStateMachine(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
    }

    /// <summary>Whether moving <paramref name="record"/> to <paramref name="to"/> is legal.</summary>
    public static bool CanTransition(RefundRecord record, RefundState to)
    {
        ArgumentNullException.ThrowIfNull(record);
        return RefundStateTransitions.IsLegal(record.State, to);
    }

    /// <summary>
    /// Transitions the record to <paramref name="to"/>, returning the new record + audit entry.
    /// Throws <see cref="IllegalRefundTransitionException"/> if the transition is not legal.
    /// </summary>
    public RefundTransitionResult Transition(RefundRecord record, RefundState to, string actor, string detail = "")
    {
        ArgumentNullException.ThrowIfNull(record);

        if (!RefundStateTransitions.IsLegal(record.State, to))
        {
            throw new IllegalRefundTransitionException(record.State, to);
        }

        var now = _clock.UtcNow;
        var newRecord = record with { State = to, UpdatedAt = now };

        var audit = new AuditEntry
        {
            RefundId = record.RefundId,
            FromState = record.State,
            ToState = to,
            Timestamp = now,
            Actor = actor,
            Amount = record.Amount,
            Mode = record.Mode,
            CorrelationId = record.CorrelationId,
            Detail = detail,
        };

        return new RefundTransitionResult(newRecord, audit);
    }
}
