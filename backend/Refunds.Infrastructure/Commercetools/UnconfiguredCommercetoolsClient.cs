using Refunds.Core.Models;

namespace Refunds.Infrastructure.Commercetools;

/// <summary>
/// Default <see cref="ICommercetoolsClient"/> registered when no live client is configured.
/// The repository logic (mapping, custom fields, 409 retry) is fully unit-tested against the
/// seam; the live wiring is the documented integration boundary: implement this interface with
/// the <c>commercetools.Sdk.Api</c> V2 SDK (ProjectApiRoot + PaymentAddTransactionAction +
/// CustomFieldsDraft) and register it in place of this type. Every call throws so a
/// misconfigured deployment fails loudly rather than silently dropping refunds.
/// </summary>
public sealed class UnconfiguredCommercetoolsClient : ICommercetoolsClient
{
    private const string Message =
        "No commercetools client is configured. Register an ICommercetoolsClient backed by " +
        "commercetools.Sdk.Api before processing refunds.";

    public Task<CtOrder> GetOrderAsync(string orderId, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException(Message);

    public Task<CtPayment> GetPaymentAsync(string paymentId, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException(Message);

    public Task AddPaymentTransactionAsync(CtRefundTransactionDraft draft, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException(Message);

    public Task TransitionTransactionStateAsync(
        string paymentId,
        int paymentVersion,
        string transactionId,
        string newTransactionState,
        CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException(Message);

    public Task<IReadOnlyList<CtOrderSummary>> SearchOrdersAsync(
        OrderSearchCriteria criteria, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException(Message);

    public Task SetReturnPaymentStateAsync(
        string orderId,
        int orderVersion,
        string returnItemId,
        string paymentState,
        CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException(Message);
}
