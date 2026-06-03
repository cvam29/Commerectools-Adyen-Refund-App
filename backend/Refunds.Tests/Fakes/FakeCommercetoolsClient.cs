using Refunds.Core.Models;
using Refunds.Infrastructure.Commercetools;

namespace Refunds.Tests.Fakes;

/// <summary>A scriptable fake commercetools client for repository tests.</summary>
public sealed class FakeCommercetoolsClient : ICommercetoolsClient
{
    public CtOrder? Order { get; set; }
    public CtPayment? Payment { get; set; }

    public List<CtRefundTransactionDraft> AddedDrafts { get; } = [];
    public int GetPaymentCallCount { get; private set; }
    public int AddCallCount { get; private set; }

    /// <summary>Number of 409 conflicts to throw on AddPaymentTransactionAsync before succeeding.</summary>
    public int ConflictsBeforeSuccess { get; set; }

    public (string PaymentId, int Version, string TransactionId, string State)? LastTransition { get; private set; }

    public IReadOnlyList<CtOrderSummary> SearchResults { get; set; } = [];
    public OrderSearchCriteria? LastSearch { get; private set; }
    public (string OrderId, int Version, string ReturnItemId, string PaymentState)? LastReturnState { get; private set; }

    public Task<CtOrder> GetOrderAsync(string orderId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Order ?? throw new InvalidOperationException("Order not configured."));

    public Task<CtPayment> GetPaymentAsync(string paymentId, CancellationToken cancellationToken = default)
    {
        GetPaymentCallCount++;
        return Task.FromResult(Payment ?? throw new InvalidOperationException("Payment not configured."));
    }

    public Task AddPaymentTransactionAsync(CtRefundTransactionDraft draft, CancellationToken cancellationToken = default)
    {
        AddCallCount++;
        if (AddCallCount <= ConflictsBeforeSuccess)
        {
            throw new CommercetoolsConcurrencyException("version mismatch");
        }

        AddedDrafts.Add(draft);
        return Task.CompletedTask;
    }

    public Task TransitionTransactionStateAsync(
        string paymentId,
        int paymentVersion,
        string transactionId,
        string newTransactionState,
        CancellationToken cancellationToken = default)
    {
        LastTransition = (paymentId, paymentVersion, transactionId, newTransactionState);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<CtOrderSummary>> SearchOrdersAsync(
        OrderSearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        LastSearch = criteria;
        return Task.FromResult(SearchResults);
    }

    public Task SetReturnPaymentStateAsync(
        string orderId,
        int orderVersion,
        string returnItemId,
        string paymentState,
        CancellationToken cancellationToken = default)
    {
        LastReturnState = (orderId, orderVersion, returnItemId, paymentState);
        return Task.CompletedTask;
    }
}
