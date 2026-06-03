namespace Refunds.Infrastructure.Commercetools;

/// <summary>commercetools money: integer cent amount + currency + fraction digits.</summary>
public sealed record CtMoney(long CentAmount, string CurrencyCode, int FractionDigits);

/// <summary>A commercetools order line. <see cref="QuantityRefunded"/> is read back from our own custom fields.</summary>
public sealed record CtOrderLine(string Id, CtMoney UnitPrice, int Quantity, int QuantityRefunded = 0);

public sealed record CtOrder(
    string Id,
    string CurrencyCode,
    IReadOnlyList<CtOrderLine> Lines,
    CtMoney ShippingPrice,
    long ShippingRefundedCentAmount = 0,
    long Version = 0,
    string? OrderNumber = null,
    string? CustomerEmail = null,
    IReadOnlyList<CtReturnItem>? Returns = null);

/// <summary>A commercetools return item (from the order's returnInfo).</summary>
public sealed record CtReturnItem(
    string ReturnItemId,
    string LineItemId,
    int Quantity,
    string? ShipmentState,
    string? PaymentState);

/// <summary>A lightweight order match for search results.</summary>
public sealed record CtOrderSummary(
    string Id,
    string? OrderNumber,
    string? CustomerEmail,
    CtMoney TotalPrice);

/// <summary>Search criteria — any combination of order id, order number, or customer email.</summary>
public sealed record OrderSearchCriteria(string? OrderId = null, string? OrderNumber = null, string? CustomerEmail = null);

/// <summary>A commercetools payment transaction (type Charge/Refund; state Initial/Pending/Success/Failure).</summary>
public sealed record CtPaymentTransaction(string Id, string Type, string State, CtMoney Amount, string? InteractionId);

public sealed record CtPayment(
    string Id,
    int Version,
    string CurrencyCode,
    CtMoney AmountAuthorized,
    IReadOnlyList<CtPaymentTransaction> Transactions,
    string? InterfaceId);

/// <summary>
/// A draft to add a pending Refund transaction to a payment, carrying the custom fields that
/// record the refund mode/lines/shipping. Mirrors the commercetools <c>addTransaction</c>
/// action + transaction Custom Fields (verified against docs — see <see cref="ICommercetoolsClient"/>).
/// </summary>
public sealed record CtRefundTransactionDraft(
    string PaymentId,
    int PaymentVersion,
    CtMoney Amount,
    string State,
    string CustomTypeKey,
    IReadOnlyDictionary<string, object> CustomFields);

/// <summary>Thrown on a commercetools 409 version conflict (optimistic concurrency).</summary>
public sealed class CommercetoolsConcurrencyException : Exception
{
    public CommercetoolsConcurrencyException(string message)
        : base(message)
    {
    }

    public CommercetoolsConcurrencyException()
    {
    }

    public CommercetoolsConcurrencyException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public sealed record CommercetoolsOptions
{
    /// <summary>The key of the custom Type that extends payment transactions with our refund fields.</summary>
    public string RefundCustomTypeKey { get; init; } = "refund-metadata";
}

/// <summary>
/// Narrow seam over the commercetools .NET SDK so the repository's mapping, custom-field
/// construction, and 409 retry are unit-testable without the live SDK.
///
/// Implemented in production with the official V2 SDK (verified against docs, not memory):
///   Package: <c>commercetools.Sdk.Api</c> (+ <c>commercetools.Sdk.Client</c>)
///   Add a refund transaction via <c>PaymentUpdate</c> + <c>PaymentAddTransactionAction</c>
///   carrying a <c>TransactionDraft</c> (Type=Refund, State=Initial/Pending) with a
///   <c>CustomFieldsDraft</c> (Type ResourceIdentifier by key + FieldContainer).
///   https://docs.commercetools.com/sdk/dotnet-sdk-getting-started
///   https://docs.commercetools.com/api/projects/payments#add-transaction
///   https://docs.commercetools.com/api/releases/2021-12-15-payment-transactions-can-now-be-extended-with-custom-fields
/// A 409 from the SDK maps to <see cref="CommercetoolsConcurrencyException"/>.
/// </summary>
public interface ICommercetoolsClient
{
    Task<CtOrder> GetOrderAsync(string orderId, CancellationToken cancellationToken = default);

    Task<CtPayment> GetPaymentAsync(string paymentId, CancellationToken cancellationToken = default);

    Task AddPaymentTransactionAsync(CtRefundTransactionDraft draft, CancellationToken cancellationToken = default);

    Task TransitionTransactionStateAsync(
        string paymentId,
        int paymentVersion,
        string transactionId,
        string newTransactionState,
        CancellationToken cancellationToken = default);

    /// <summary>Finds orders by id, order number, or customer email (any combination).</summary>
    Task<IReadOnlyList<CtOrderSummary>> SearchOrdersAsync(
        OrderSearchCriteria criteria, CancellationToken cancellationToken = default);

    /// <summary>Sets the payment state of a return item (e.g. to "Refunded") once a refund settles.</summary>
    Task SetReturnPaymentStateAsync(
        string orderId,
        int orderVersion,
        string returnItemId,
        string paymentState,
        CancellationToken cancellationToken = default);
}
