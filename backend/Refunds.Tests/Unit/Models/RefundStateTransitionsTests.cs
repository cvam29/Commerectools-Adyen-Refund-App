using Refunds.Core.Models;

namespace Refunds.Tests.Unit;

public class RefundStateTransitionsTests
{
    [Theory]
    // The full set of legal forward transitions (SETUP PROMPT §2).
    [InlineData(RefundState.Requested, RefundState.Validated)]
    [InlineData(RefundState.Requested, RefundState.Rejected)]
    [InlineData(RefundState.Validated, RefundState.SubmittedToGateway)]
    [InlineData(RefundState.Validated, RefundState.Rejected)]
    [InlineData(RefundState.SubmittedToGateway, RefundState.AwaitingWebhook)]
    [InlineData(RefundState.SubmittedToGateway, RefundState.Failed)]
    [InlineData(RefundState.SubmittedToGateway, RefundState.Indeterminate)]
    [InlineData(RefundState.AwaitingWebhook, RefundState.Succeeded)]
    [InlineData(RefundState.AwaitingWebhook, RefundState.Failed)]
    [InlineData(RefundState.AwaitingWebhook, RefundState.Reconciling)]
    [InlineData(RefundState.Indeterminate, RefundState.Reconciling)]
    [InlineData(RefundState.Reconciling, RefundState.Succeeded)]
    [InlineData(RefundState.Reconciling, RefundState.Failed)]
    public void Legal_transitions_are_allowed(RefundState from, RefundState to)
    {
        Assert.True(RefundStateTransitions.IsLegal(from, to));
    }

    [Theory]
    [InlineData(RefundState.Requested, RefundState.Succeeded)]          // can't skip ahead
    [InlineData(RefundState.Requested, RefundState.SubmittedToGateway)]
    [InlineData(RefundState.Validated, RefundState.AwaitingWebhook)]
    [InlineData(RefundState.Indeterminate, RefundState.SubmittedToGateway)] // never re-submit (6D.1)
    [InlineData(RefundState.Succeeded, RefundState.Failed)]              // backward from terminal (6E.3)
    [InlineData(RefundState.Failed, RefundState.Succeeded)]
    [InlineData(RefundState.Rejected, RefundState.Validated)]
    [InlineData(RefundState.AwaitingWebhook, RefundState.SubmittedToGateway)]
    public void Illegal_transitions_are_rejected(RefundState from, RefundState to)
    {
        Assert.False(RefundStateTransitions.IsLegal(from, to));
    }

    [Theory]
    [InlineData(RefundState.Succeeded)]
    [InlineData(RefundState.Failed)]
    [InlineData(RefundState.Rejected)]
    public void Terminal_states_have_no_outgoing_transitions(RefundState state)
    {
        Assert.True(RefundStateTransitions.IsTerminal(state));
        Assert.Empty(RefundStateTransitions.LegalNextStates(state));
    }

    [Theory]
    [InlineData(RefundState.Requested)]
    [InlineData(RefundState.Validated)]
    [InlineData(RefundState.SubmittedToGateway)]
    [InlineData(RefundState.AwaitingWebhook)]
    [InlineData(RefundState.Indeterminate)]
    [InlineData(RefundState.Reconciling)]
    public void Non_terminal_states_have_outgoing_transitions(RefundState state)
    {
        Assert.False(RefundStateTransitions.IsTerminal(state));
        Assert.NotEmpty(RefundStateTransitions.LegalNextStates(state));
    }

    [Fact]
    public void Indeterminate_can_only_go_to_reconciling()
    {
        var next = RefundStateTransitions.LegalNextStates(RefundState.Indeterminate);

        Assert.Equal([RefundState.Reconciling], next);
    }
}
