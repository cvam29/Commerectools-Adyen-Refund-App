using NSubstitute;
using Refunds.Core;
using Refunds.Core.Abstractions;
using Refunds.Core.Models;
using Refunds.Core.Refunds;
using Refunds.Infrastructure.Security;
using Refunds.Tests.Builders;
using Refunds.Tests.Fakes;

namespace Refunds.Tests.Unit;

/// <summary>
/// Saga orchestration logic with collaborators stubbed. Covers concurrency/idempotency (6C)
/// and workflow/resume (6F) at the logic level: the saga is durable and resumable, never
/// re-submits an indeterminate refund, and replays idempotently.
/// </summary>
public class RefundSagaTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 3, 10, 0, 0, TimeSpan.Zero);
    private static readonly Currency Usd = Currency.FromCode("USD");

    private readonly InMemoryRefundStore _store = new();
    private readonly InMemoryIdempotencyStore _idempotency = new();
    private readonly InMemoryAuditLog _audit = new();
    private readonly IPaymentGateway _gateway = Substitute.For<IPaymentGateway>();
    private readonly ICommerceRepository _commerce = Substitute.For<ICommerceRepository>();
    private readonly RefundSaga _saga;

    public RefundSagaTests()
    {
        var clock = new TestClock(Now);
        _saga = new RefundSaga(
            _store,
            _idempotency,
            _gateway,
            _commerce,
            _audit,
            clock,
            new CountingIdGenerator(),
            new RefundValidator(new RefundAmountCalculator()),
            new RefundStateMachine(clock));
    }

    private void GivenOrderAndPayment(OrderSnapshot order, PaymentSnapshot payment)
    {
        _commerce.GetOrderAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(order);
        _commerce.GetPaymentAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(payment);
    }

    private void GivenValidOrderAndPayment() => GivenOrderAndPayment(
        new OrderBuilder().WithLine("L1", 500, 2).WithShipping(800).Build(),
        new PaymentBuilder().WithCapture(5000).Build());

    private void GatewayReturns(GatewayOutcome outcome, string? psp = "psp-1") =>
        _gateway.RefundAsync(Arg.Any<GatewayRefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new GatewayRefundResult { Outcome = outcome, GatewayReference = psp });

    private void GatewayStatusReturns(GatewayOutcome outcome, bool found, string? psp = "psp-1") =>
        _gateway.GetRefundStatusAsync(Arg.Any<RefundRecord>(), Arg.Any<CancellationToken>())
            .Returns(new GatewayRefundStatus { Outcome = outcome, Found = found, GatewayReference = psp });

    private static RefundRequest FullOrder(string key = "idem-1") =>
        new RefundRequestBuilder().WithMode(RefundMode.FullOrder).WithIdempotencyKey(key).Build();

    // ---------- Happy / sad gateway paths ----------

    [Fact]
    public async Task ExecuteAsync_valid_request_awaits_webhook_after_gateway_success()
    {
        GivenValidOrderAndPayment();
        GatewayReturns(GatewayOutcome.Success);

        var record = await _saga.ExecuteAsync(FullOrder());

        Assert.Equal(RefundState.AwaitingWebhook, record.State);
        Assert.Equal(1800, record.Amount.ToInt64());   // (500×2)+800
        Assert.Equal("psp-1", record.GatewayReference);
        await _gateway.Received(1).RefundAsync(Arg.Any<GatewayRefundRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_invalid_request_is_rejected_without_calling_gateway()
    {
        GivenOrderAndPayment(
            new OrderBuilder().WithLine("L1", 500, 2).Build(),
            new PaymentBuilder().Authorized(1000).Build());   // not captured → NotCaptured
        var request = new RefundRequestBuilder().WithMode(RefundMode.ItemOnly).RefundLine("L1", 1).Build();

        var record = await _saga.ExecuteAsync(request);

        Assert.Equal(RefundState.Rejected, record.State);
        Assert.NotNull(record.Error);
        await _gateway.DidNotReceive().RefundAsync(Arg.Any<GatewayRefundRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_gateway_permanent_failure_moves_to_Failed()
    {
        GivenValidOrderAndPayment();
        GatewayReturns(GatewayOutcome.PermanentFailure, psp: null);

        var record = await _saga.ExecuteAsync(FullOrder());

        Assert.Equal(RefundState.Failed, record.State);
        Assert.NotNull(record.Error);
    }

    [Fact]
    public async Task ExecuteAsync_gateway_indeterminate_parks_and_never_resubmits()   // 6D.1 / 6F.2
    {
        GivenValidOrderAndPayment();
        GatewayReturns(GatewayOutcome.Indeterminate, psp: null);

        var record = await _saga.ExecuteAsync(FullOrder());

        Assert.Equal(RefundState.Indeterminate, record.State);
        await _gateway.Received(1).RefundAsync(Arg.Any<GatewayRefundRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_writes_an_audit_entry_per_transition()   // 6G.5
    {
        GivenValidOrderAndPayment();
        GatewayReturns(GatewayOutcome.Success);

        await _saga.ExecuteAsync(FullOrder());

        var states = _audit.Entries.Select(e => e.ToState).ToList();
        Assert.Equal(
            [RefundState.Requested, RefundState.Validated, RefundState.SubmittedToGateway, RefundState.AwaitingWebhook],
            states);
    }

    // ---------- 6C. Concurrency & idempotency ----------

    [Fact]
    public async Task ExecuteAsync_with_already_used_key_replays_and_skips_gateway()   // 6C.1 / 6C.3
    {
        GivenValidOrderAndPayment();
        GatewayReturns(GatewayOutcome.Success);
        var request = FullOrder("dup-key");

        var first = await _saga.ExecuteAsync(request);
        var second = await _saga.ExecuteAsync(request);   // same key — double-click

        Assert.Equal(first.RefundId, second.RefundId);
        Assert.Equal(first.State, second.State);
        await _gateway.Received(1).RefundAsync(Arg.Any<GatewayRefundRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Concurrent_callers_with_same_key_only_one_reaches_the_gateway()   // 6C.2
    {
        GivenValidOrderAndPayment();
        GatewayReturns(GatewayOutcome.Success);
        var request = FullOrder("race-key");

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => _saga.ExecuteAsync(request)));

        Assert.All(results, r => Assert.Equal(results[0].RefundId, r.RefundId));
        await _gateway.Received(1).RefundAsync(Arg.Any<GatewayRefundRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Second_operator_on_same_order_cannot_over_refund()   // 6C.5
    {
        var order = new OrderBuilder().WithLine("L1", 1000, 1).Build();
        _commerce.GetOrderAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(order);
        _commerce.GetPaymentAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new PaymentBuilder().WithCapture(1000).Build());
        GatewayReturns(GatewayOutcome.Success);

        var operatorA = await _saga.ExecuteAsync(
            new RefundRequestBuilder().WithMode(RefundMode.ItemOnly).RefundLine("L1", 1).WithIdempotencyKey("op-A").Build());
        Assert.Equal(RefundState.AwaitingWebhook, operatorA.State);

        // The payment is now fully consumed; the second operator must be arbitrated by the server.
        _commerce.GetPaymentAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new PaymentBuilder().WithCapture(1000).AlreadyRefunded(1000).Build());

        var operatorB = await _saga.ExecuteAsync(
            new RefundRequestBuilder().WithMode(RefundMode.ItemOnly).RefundLine("L1", 1).WithIdempotencyKey("op-B").Build());

        Assert.Equal(RefundState.Rejected, operatorB.State);
        await _gateway.Received(1).RefundAsync(Arg.Any<GatewayRefundRequest>(), Arg.Any<CancellationToken>());
    }

    // ---------- 6F. Workflow, resume & reconciliation ----------

    [Fact]
    public async Task ResumeAsync_from_Requested_revalidates_and_submits()   // 6F.1
    {
        GivenValidOrderAndPayment();
        GatewayReturns(GatewayOutcome.Success);
        var crashed = new RefundRecordBuilder()
            .WithRefundId("r-crash")
            .WithMode(RefundMode.FullOrder)
            .WithAmount(Money.Zero(Usd))
            .InState(RefundState.Requested)
            .Build();
        await _store.SaveAsync(crashed);

        var resumed = await _saga.ResumeAsync("r-crash");

        Assert.Equal(RefundState.AwaitingWebhook, resumed.State);
        await _gateway.Received(1).RefundAsync(Arg.Any<GatewayRefundRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResumeAsync_from_SubmittedToGateway_never_resubmits_and_reconciles()   // 6F.2
    {
        GivenValidOrderAndPayment();
        GatewayStatusReturns(GatewayOutcome.Success, found: true, psp: "psp-x");
        var crashed = new RefundRecordBuilder()
            .WithRefundId("r-mid")
            .InState(RefundState.SubmittedToGateway)
            .Build();
        await _store.SaveAsync(crashed);

        var resumed = await _saga.ResumeAsync("r-mid");

        Assert.Equal(RefundState.Succeeded, resumed.State);
        await _gateway.DidNotReceive().RefundAsync(Arg.Any<GatewayRefundRequest>(), Arg.Any<CancellationToken>());
        await _gateway.Received().GetRefundStatusAsync(Arg.Any<RefundRecord>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReconcileAsync_converges_to_Succeeded_when_gateway_reports_success()   // 6F.4
    {
        var awaiting = new RefundRecordBuilder()
            .WithRefundId("r-aw")
            .InState(RefundState.AwaitingWebhook)
            .WithGatewayReference("psp-1")
            .Build();
        await _store.SaveAsync(awaiting);
        GatewayStatusReturns(GatewayOutcome.Success, found: true);

        var result = await _saga.ReconcileAsync("r-aw");

        Assert.Equal(RefundState.Succeeded, result.State);
        await _commerce.Received().TransitionRefundTransactionAsync(
            Arg.Any<string>(), Arg.Any<string>(), RefundState.Succeeded, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReconcileAsync_converges_to_Failed_when_gateway_has_no_record()   // 6F.5
    {
        var awaiting = new RefundRecordBuilder()
            .WithRefundId("r-nf")
            .InState(RefundState.AwaitingWebhook)
            .WithGatewayReference("psp-1")
            .Build();
        await _store.SaveAsync(awaiting);
        GatewayStatusReturns(GatewayOutcome.Indeterminate, found: false);

        var result = await _saga.ReconcileAsync("r-nf");

        Assert.Equal(RefundState.Failed, result.State);
    }

    // ---------- Webhook outcome application (6E) ----------

    [Fact]
    public async Task ApplyWebhookOutcome_transitions_awaiting_webhook_to_succeeded()
    {
        var awaiting = new RefundRecordBuilder()
            .WithRefundId("r-wh")
            .InState(RefundState.AwaitingWebhook)
            .WithGatewayReference("psp-1")
            .Build();
        await _store.SaveAsync(awaiting);

        var result = await _saga.ApplyWebhookOutcomeAsync("r-wh", RefundState.Succeeded);

        Assert.Equal(RefundState.Succeeded, result.State);
        await _commerce.Received().TransitionRefundTransactionAsync(
            Arg.Any<string>(), Arg.Any<string>(), RefundState.Succeeded, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ApplyWebhookOutcome_marks_the_associated_return_refunded_on_success()
    {
        var awaiting = new RefundRecordBuilder()
            .WithRefundId("r-ret")
            .InState(RefundState.AwaitingWebhook)
            .WithGatewayReference("psp-1")
            .WithReturnItemId("return-item-1")
            .Build();
        await _store.SaveAsync(awaiting);

        await _saga.ApplyWebhookOutcomeAsync("r-ret", RefundState.Succeeded);

        await _commerce.Received().SetReturnPaymentStateAsync(
            awaiting.OrderId, "return-item-1", "Refunded", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ApplyWebhookOutcome_ignores_an_out_of_order_event_on_a_terminal_refund()   // 6E.3
    {
        var settled = new RefundRecordBuilder().WithRefundId("r-done").InState(RefundState.Succeeded).Build();
        await _store.SaveAsync(settled);

        var result = await _saga.ApplyWebhookOutcomeAsync("r-done", RefundState.Failed);   // late failure

        Assert.Equal(RefundState.Succeeded, result.State);   // unchanged — terminal is immutable
    }

    [Fact]
    public async Task ExecuteAsync_uses_the_supplied_refund_id_as_the_identity()
    {
        GivenValidOrderAndPayment();
        GatewayReturns(GatewayOutcome.Success);

        var record = await _saga.ExecuteAsync(FullOrder(), refundId: "host-supplied-id");

        Assert.Equal("host-supplied-id", record.RefundId);
    }

    [Fact]
    public async Task Correlation_id_flows_through_to_every_audit_entry()   // observability / 6G.5
    {
        GivenValidOrderAndPayment();
        GatewayReturns(GatewayOutcome.Success);
        var request = new RefundRequestBuilder().WithMode(RefundMode.FullOrder).WithCorrelationId("corr-xyz").Build();

        await _saga.ExecuteAsync(request);

        Assert.NotEmpty(_audit.Entries);
        Assert.All(_audit.Entries, entry => Assert.Equal("corr-xyz", entry.CorrelationId));
    }

    [Fact]
    public async Task ExecuteAsync_rejects_an_unauthorized_caller_before_the_gateway()   // 6G.1
    {
        GivenValidOrderAndPayment();
        GatewayReturns(GatewayOutcome.Success);

        var clock = new TestClock(Now);
        var saga = new RefundSaga(
            _store, _idempotency, _gateway, _commerce, _audit, clock, new CountingIdGenerator(),
            new RefundValidator(new RefundAmountCalculator()), new RefundStateMachine(clock),
            new RoleBasedAuthorizationPolicy(new AuthorizationOptions()));

        // The default request carries no roles → no refund permission → denied.
        var record = await saga.ExecuteAsync(new RefundRequestBuilder().WithMode(RefundMode.FullOrder).Build());

        Assert.Equal(RefundState.Rejected, record.State);
        Assert.Equal(RefundErrorCode.Unauthorized, record.Error!.Code);
        await _gateway.DidNotReceive().RefundAsync(Arg.Any<GatewayRefundRequest>(), Arg.Any<CancellationToken>());
    }
}
