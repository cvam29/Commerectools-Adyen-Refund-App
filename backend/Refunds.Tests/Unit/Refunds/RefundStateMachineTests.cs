using Refunds.Core.Models;
using Refunds.Core.Refunds;
using Refunds.Tests.Builders;
using Refunds.Tests.Fakes;

namespace Refunds.Tests.Unit;

/// <summary>
/// The state machine is the guardian of the forward-only saga. It throws on any illegal
/// transition (the full matrix is asserted here) and emits an audit entry for every legal
/// one (SETUP PROMPT §2, 6E.3, 6G.5).
/// </summary>
public class RefundStateMachineTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 3, 10, 0, 0, TimeSpan.Zero);
    private readonly RefundStateMachine _machine = new(new TestClock(Now));

    private static readonly RefundState[] AllStates = Enum.GetValues<RefundState>();

    public static IEnumerable<object[]> AllStatePairs() =>
        from f in AllStates from t in AllStates select new object[] { f, t };

    [Theory]
    [MemberData(nameof(AllStatePairs))]
    public void Transition_succeeds_iff_the_transition_is_legal(RefundState from, RefundState to)
    {
        var record = new RefundRecordBuilder().InState(from).Build();
        var legal = RefundStateTransitions.IsLegal(from, to);

        if (legal)
        {
            var result = _machine.Transition(record, to, actor: "system");
            Assert.Equal(to, result.Record.State);
        }
        else
        {
            Assert.Throws<IllegalRefundTransitionException>(() => _machine.Transition(record, to, actor: "system"));
        }
    }

    [Fact]
    public void Legal_transition_updates_state_and_timestamp_from_the_clock()
    {
        var record = new RefundRecordBuilder().InState(RefundState.Requested).Build();

        var result = _machine.Transition(record, RefundState.Validated, actor: "system", detail: "ok");

        Assert.Equal(RefundState.Validated, result.Record.State);
        Assert.Equal(Now, result.Record.UpdatedAt);
        Assert.Equal(RefundState.Requested, record.State);   // original untouched (immutable)
    }

    [Fact]
    public void Legal_transition_emits_an_audit_entry_with_who_what_when()
    {
        var record = new RefundRecordBuilder()
            .WithRefundId("r-42")
            .InState(RefundState.Requested)
            .Build();

        var result = _machine.Transition(record, RefundState.Validated, actor: "operator-7", detail: "passed validation");

        var audit = result.Audit;
        Assert.Equal("r-42", audit.RefundId);
        Assert.Equal(RefundState.Requested, audit.FromState);
        Assert.Equal(RefundState.Validated, audit.ToState);
        Assert.Equal("operator-7", audit.Actor);
        Assert.Equal(Now, audit.Timestamp);
        Assert.Equal(record.CorrelationId, audit.CorrelationId);
        Assert.Equal("passed validation", audit.Detail);
    }

    [Fact]
    public void Indeterminate_never_transitions_back_to_the_gateway()
    {
        // 6D.1 — once indeterminate, never re-submit; only reconciliation may proceed.
        var record = new RefundRecordBuilder().InState(RefundState.Indeterminate).Build();

        Assert.Throws<IllegalRefundTransitionException>(
            () => _machine.Transition(record, RefundState.SubmittedToGateway, actor: "system"));
        Assert.True(RefundStateMachine.CanTransition(record, RefundState.Reconciling));
    }

    [Theory]
    [InlineData(RefundState.Succeeded)]
    [InlineData(RefundState.Failed)]
    [InlineData(RefundState.Rejected)]
    public void Terminal_records_cannot_transition(RefundState terminal)
    {
        // 6E.3 — a late/out-of-order webhook cannot move a terminal refund.
        var record = new RefundRecordBuilder().InState(terminal).Build();

        Assert.False(RefundStateMachine.CanTransition(record, RefundState.Succeeded));
        Assert.False(RefundStateMachine.CanTransition(record, RefundState.Failed));
        Assert.Throws<IllegalRefundTransitionException>(
            () => _machine.Transition(record, RefundState.Succeeded, actor: "webhook"));
    }
}
