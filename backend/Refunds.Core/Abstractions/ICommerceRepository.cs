using Refunds.Core.Models;

namespace Refunds.Core.Abstractions;

/// <summary>
/// Port for the commerce platform (commercetools adapter implements this in Infrastructure,
/// Phase 5). Reads authoritative order/payment snapshots and records the refund as a
/// pending payment transaction with custom fields, transitioning it on webhook. The adapter
/// owns optimistic-concurrency (409 refetch → reapply → backoff); Core never sees a 409.
/// </summary>
public interface ICommerceRepository
{
    Task<OrderSnapshot> GetOrderAsync(string orderId, CancellationToken cancellationToken = default);

    Task<PaymentSnapshot> GetPaymentAsync(string paymentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a <b>pending</b> refund transaction to the payment, storing mode/lines/shipping in
    /// custom fields. Idempotent on the refund's identity.
    /// </summary>
    Task AddPendingRefundTransactionAsync(RefundRecord refund, CancellationToken cancellationToken = default);

    /// <summary>
    /// Transitions the refund transaction's state (e.g. Pending → Success/Failure) when the
    /// outcome is known, keyed by the gateway reference.
    /// </summary>
    Task TransitionRefundTransactionAsync(
        string paymentId,
        string gatewayReference,
        RefundState newState,
        CancellationToken cancellationToken = default);

    /// <summary>Finds orders by id, order number, or customer email (for the order-lookup UI).</summary>
    Task<IReadOnlyList<OrderSummary>> SearchOrdersAsync(
        OrderSearchCriteria criteria, CancellationToken cancellationToken = default);

    /// <summary>Sets a return item's payment state (e.g. "Refunded") once its refund settles.</summary>
    Task SetReturnPaymentStateAsync(
        string orderId,
        string returnItemId,
        string paymentState,
        CancellationToken cancellationToken = default);
}
