using Refunds.Core;
using Refunds.Core.Models;
using Refunds.Infrastructure.Commercetools;
using Refunds.Tests.Builders;
using Refunds.Tests.Fakes;

namespace Refunds.Tests.Unit;

public class CommercetoolsRepositoryTests
{
    private readonly FakeCommercetoolsClient _client = new();
    private readonly CommercetoolsRepository _repository;

    public CommercetoolsRepositoryTests()
    {
        var retrier = new OptimisticConcurrencyRetrier(maxAttempts: 4, delay: (_, _) => Task.CompletedTask);
        _repository = new CommercetoolsRepository(_client, retrier, new CommercetoolsOptions());
    }

    [Fact]
    public async Task GetOrderAsync_maps_lines_shipping_and_currency()
    {
        _client.Order = new CtOrder(
            "order-1",
            "USD",
            [new CtOrderLine("L1", new CtMoney(500, "USD", 2), Quantity: 3, QuantityRefunded: 1)],
            new CtMoney(800, "USD", 2),
            ShippingRefundedCentAmount: 300);

        var order = await _repository.GetOrderAsync("order-1");

        Assert.Equal("USD", order.Currency.Code);
        Assert.Single(order.Lines);
        Assert.Equal(2, order.Lines[0].RemainingQuantity);             // 3 − 1
        Assert.Equal(500, order.Lines[0].UnitPrice.ToInt64());
        Assert.Equal(500, order.ShippingRefundable.ToInt64());          // 800 − 300
    }

    [Fact]
    public async Task GetPaymentAsync_sums_successful_charges_and_refunds()
    {
        _client.Payment = new CtPayment(
            "pay-1",
            Version: 5,
            "USD",
            new CtMoney(2000, "USD", 2),
            [
                new CtPaymentTransaction("t1", "Charge", "Success", new CtMoney(1500, "USD", 2), "psp-charge"),
                new CtPaymentTransaction("t2", "Refund", "Success", new CtMoney(400, "USD", 2), "psp-refund"),
                new CtPaymentTransaction("t3", "Refund", "Pending", new CtMoney(100, "USD", 2), null),   // not counted
            ],
            InterfaceId: "psp-original");

        var payment = await _repository.GetPaymentAsync("pay-1");

        Assert.Equal(1500, payment.Captured.ToInt64());
        Assert.Equal(400, payment.Refunded.ToInt64());     // only successful refund
        Assert.Equal(1100, payment.Refundable.ToInt64());  // 1500 − 400
        Assert.Equal("psp-original", payment.GatewayReference);
    }

    [Fact]
    public async Task AddPendingRefundTransaction_writes_mode_lines_and_pending_state_in_custom_fields()
    {
        _client.Payment = new CtPayment("pay-1", 5, "USD", new CtMoney(2000, "USD", 2), [], "psp-original");
        var refund = new RefundRecordBuilder()
            .WithMode(RefundMode.ItemOnly)
            .WithAmount(new Money(1000, Currency.FromCode("USD")))
            .InState(RefundState.Validated)
            .Build();

        await _repository.AddPendingRefundTransactionAsync(refund);

        var draft = Assert.Single(_client.AddedDrafts);
        Assert.Equal("Pending", draft.State);
        Assert.Equal(1000, draft.Amount.CentAmount);
        Assert.Equal(5, draft.PaymentVersion);
        Assert.Equal("ItemOnly", draft.CustomFields["refundMode"]);
        Assert.Equal(false, draft.CustomFields["shippingIncluded"]);
        Assert.Contains("refundLines", draft.CustomFields.Keys);
    }

    [Fact]
    public async Task AddPendingRefundTransaction_marks_shipping_included_for_ItemsAndShipping()
    {
        _client.Payment = new CtPayment("pay-1", 5, "USD", new CtMoney(3000, "USD", 2), [], "psp-original");
        var refund = new RefundRecordBuilder()
            .WithMode(RefundMode.ItemsAndShipping)
            .WithAmount(new Money(1800, Currency.FromCode("USD")))
            .InState(RefundState.Validated)
            .Build();

        await _repository.AddPendingRefundTransactionAsync(refund);

        var draft = Assert.Single(_client.AddedDrafts);
        Assert.Equal("ItemsAndShipping", draft.CustomFields["refundMode"]);
        Assert.Equal(true, draft.CustomFields["shippingIncluded"]);
    }

    [Fact]
    public async Task AddPendingRefundTransaction_retries_on_409_then_succeeds()   // 6C.4
    {
        _client.Payment = new CtPayment("pay-1", 5, "USD", new CtMoney(2000, "USD", 2), [], "psp-original");
        _client.ConflictsBeforeSuccess = 1;   // first add → 409, second → success
        var refund = new RefundRecordBuilder().WithAmount(new Money(1000, Currency.FromCode("USD"))).Build();

        await _repository.AddPendingRefundTransactionAsync(refund);

        Assert.Equal(2, _client.AddCallCount);          // retried once
        Assert.Equal(2, _client.GetPaymentCallCount);   // refetched the version before retrying
        Assert.Single(_client.AddedDrafts);
    }

    [Fact]
    public async Task SearchOrdersAsync_maps_matches_to_summaries()
    {
        _client.SearchResults =
        [
            new CtOrderSummary("o1", "1001", "a@b.com", new CtMoney(5000, "USD", 2)),
        ];

        var results = await _repository.SearchOrdersAsync(new OrderSearchCriteria(OrderNumber: "1001"));

        var summary = Assert.Single(results);
        Assert.Equal("o1", summary.OrderId);
        Assert.Equal("1001", summary.OrderNumber);
        Assert.Equal(5000, summary.Total.ToInt64());
        Assert.Equal("1001", _client.LastSearch!.OrderNumber);
    }

    [Fact]
    public async Task SetReturnPaymentStateAsync_uses_the_current_order_version()
    {
        _client.Order = new CtOrder("o1", "USD", [], new CtMoney(0, "USD", 2), Version: 9);

        await _repository.SetReturnPaymentStateAsync("o1", "ret-1", "Refunded");

        Assert.Equal(("o1", 9, "ret-1", "Refunded"), _client.LastReturnState);
    }

    [Fact]
    public async Task GetOrderAsync_maps_return_items()
    {
        _client.Order = new CtOrder(
            "o1", "USD",
            [new CtOrderLine("L1", new CtMoney(500, "USD", 2), 1)],
            new CtMoney(0, "USD", 2),
            Returns: [new CtReturnItem("ret-1", "L1", 1, "Returned", "NonRefundable")]);

        var order = await _repository.GetOrderAsync("o1");

        var ret = Assert.Single(order.Returns);
        Assert.Equal("ret-1", ret.ReturnItemId);
        Assert.Equal("L1", ret.LineItemId);
    }

    [Fact]
    public async Task TransitionRefundTransaction_transitions_the_matching_transaction()
    {
        _client.Payment = new CtPayment(
            "pay-1",
            7,
            "USD",
            new CtMoney(2000, "USD", 2),
            [new CtPaymentTransaction("t-refund", "Refund", "Pending", new CtMoney(1000, "USD", 2), "psp-refund-1")],
            "psp-original");

        await _repository.TransitionRefundTransactionAsync("pay-1", "psp-refund-1", RefundState.Succeeded);

        Assert.NotNull(_client.LastTransition);
        Assert.Equal("t-refund", _client.LastTransition!.Value.TransactionId);
        Assert.Equal("Success", _client.LastTransition.Value.State);
        Assert.Equal(7, _client.LastTransition.Value.Version);
    }
}
