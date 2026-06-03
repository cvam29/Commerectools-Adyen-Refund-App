using commercetools.Sdk.Api.Client;
using commercetools.Sdk.Api.Models.Common;
using commercetools.Sdk.Api.Models.Orders;
using commercetools.Sdk.Api.Models.Payments;
using commercetools.Sdk.Api.Models.Types;
using Refunds.Core.Models;
using CtError = commercetools.Base.Client.Error;

namespace Refunds.Infrastructure.Commercetools;

/// <summary>
/// <see cref="ICommercetoolsClient"/> backed by the official commercetools .NET SDK v2
/// (<c>commercetools.Sdk.Api</c>, <see cref="ProjectApiRoot"/>). Maps SDK resources to the
/// narrow contracts the repository consumes, records a refund as a Refund transaction with
/// Custom Fields, supports order search and return payment-state updates, and surfaces a 409
/// version conflict as <see cref="CommercetoolsConcurrencyException"/>.
/// </summary>
public sealed class SdkCommercetoolsClient : ICommercetoolsClient
{
    private readonly ProjectApiRoot _root;

    public SdkCommercetoolsClient(ProjectApiRoot root)
    {
        ArgumentNullException.ThrowIfNull(root);
        _root = root;
    }

    public async Task<CtOrder> GetOrderAsync(string orderId, CancellationToken cancellationToken = default)
    {
        var order = await _root.Orders().WithId(orderId).Get().ExecuteAsync(cancellationToken).ConfigureAwait(false);
        return MapOrder(order);
    }

    public async Task<CtPayment> GetPaymentAsync(string paymentId, CancellationToken cancellationToken = default)
    {
        var payment = await _root.Payments().WithId(paymentId).Get().ExecuteAsync(cancellationToken).ConfigureAwait(false);
        var planned = ToCtMoney(payment.AmountPlanned);

        var transactions = payment.Transactions
            .Select(t => new CtPaymentTransaction(t.Id, t.Type?.ToString() ?? string.Empty, t.State?.ToString() ?? string.Empty, ToCtMoney(t.Amount), t.InteractionId))
            .ToList();

        return new CtPayment(payment.Id, (int)payment.Version, planned.CurrencyCode, planned, transactions, payment.InterfaceId);
    }

    public async Task AddPaymentTransactionAsync(CtRefundTransactionDraft draft, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);

        var fields = new FieldContainer();
        foreach (var (key, value) in draft.CustomFields)
        {
            fields[key] = value;
        }

        var update = new PaymentUpdate
        {
            Version = draft.PaymentVersion,
            Actions =
            [
                new PaymentAddTransactionAction
                {
                    Transaction = new TransactionDraft
                    {
                        Type = ITransactionType.Refund,
                        State = ToTransactionState(draft.State),
                        Amount = new Money { CentAmount = draft.Amount.CentAmount, CurrencyCode = draft.Amount.CurrencyCode },
                        Custom = new CustomFieldsDraft
                        {
                            Type = new TypeResourceIdentifier { Key = draft.CustomTypeKey },
                            Fields = fields,
                        },
                    },
                },
            ],
        };

        await PostPaymentAsync(draft.PaymentId, update, cancellationToken).ConfigureAwait(false);
    }

    public async Task TransitionTransactionStateAsync(
        string paymentId,
        int paymentVersion,
        string transactionId,
        string newTransactionState,
        CancellationToken cancellationToken = default)
    {
        var update = new PaymentUpdate
        {
            Version = paymentVersion,
            Actions =
            [
                new PaymentChangeTransactionStateAction
                {
                    TransactionId = transactionId,
                    State = ToTransactionState(newTransactionState),
                },
            ],
        };

        await PostPaymentAsync(paymentId, update, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CtOrderSummary>> SearchOrdersAsync(
        OrderSearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        var clauses = new List<string>();
        if (!string.IsNullOrWhiteSpace(criteria.OrderId))
        {
            clauses.Add($"id = {Quote(criteria.OrderId)}");
        }

        if (!string.IsNullOrWhiteSpace(criteria.OrderNumber))
        {
            clauses.Add($"orderNumber = {Quote(criteria.OrderNumber)}");
        }

        if (!string.IsNullOrWhiteSpace(criteria.CustomerEmail))
        {
            clauses.Add($"customerEmail = {Quote(criteria.CustomerEmail)}");
        }

        if (clauses.Count == 0)
        {
            return [];
        }

        var response = await _root.Orders().Get()
            .WithWhere(string.Join(" or ", clauses))
            .ExecuteAsync(cancellationToken)
            .ConfigureAwait(false);

        return response.Results
            .Select(o => new CtOrderSummary(o.Id, o.OrderNumber, o.CustomerEmail, ToCtMoney(o.TotalPrice)))
            .ToList();
    }

    public async Task SetReturnPaymentStateAsync(
        string orderId,
        int orderVersion,
        string returnItemId,
        string paymentState,
        CancellationToken cancellationToken = default)
    {
        var update = new OrderUpdate
        {
            Version = orderVersion,
            Actions =
            [
                new OrderSetReturnPaymentStateAction
                {
                    ReturnItemId = returnItemId,
                    PaymentState = ToReturnPaymentState(paymentState),
                },
            ],
        };

        try
        {
            await _root.Orders().WithId(orderId).Post(update).ExecuteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (CtError.ConcurrentModificationException ex)
        {
            throw new CommercetoolsConcurrencyException("Order version conflict.", ex);
        }
    }

    private async Task PostPaymentAsync(string paymentId, PaymentUpdate update, CancellationToken cancellationToken)
    {
        try
        {
            await _root.Payments().WithId(paymentId).Post(update).ExecuteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (CtError.ConcurrentModificationException ex)
        {
            throw new CommercetoolsConcurrencyException("Payment version conflict.", ex);
        }
    }

    private static CtOrder MapOrder(IOrder order)
    {
        var shipping = order.ShippingInfo?.Price;
        var firstLinePrice = order.LineItems.Count > 0 ? order.LineItems[0].Price.Value : null;
        var currencyCode = shipping?.CurrencyCode ?? firstLinePrice?.CurrencyCode ?? "USD";
        var fractionDigits = shipping?.FractionDigits ?? firstLinePrice?.FractionDigits ?? 2;

        var lines = order.LineItems
            .Select(li => new CtOrderLine(li.Id, ToCtMoney(li.Price.Value), (int)li.Quantity, 0))
            .ToList();

        var returns = order.ReturnInfo?
            .SelectMany(ri => ri.Items)
            .Select(MapReturnItem)
            .ToList() ?? [];

        return new CtOrder(
            order.Id,
            currencyCode,
            lines,
            shipping is null ? new CtMoney(0, currencyCode, fractionDigits) : ToCtMoney(shipping),
            ShippingRefundedCentAmount: 0,
            Version: order.Version,
            OrderNumber: order.OrderNumber,
            CustomerEmail: order.CustomerEmail,
            Returns: returns);
    }

    private static CtReturnItem MapReturnItem(IReturnItem item) => new(
        item.Id ?? string.Empty,
        (item as ILineItemReturnItem)?.LineItemId ?? string.Empty,
        (int)item.Quantity,
        item.ShipmentState?.ToString(),
        item.PaymentState?.ToString());

    private static CtMoney ToCtMoney(ITypedMoney money) => new(money.CentAmount, money.CurrencyCode, money.FractionDigits);

    private static ITransactionState ToTransactionState(string state) => state switch
    {
        "Success" => ITransactionState.Success,
        "Failure" => ITransactionState.Failure,
        "Initial" => ITransactionState.Initial,
        _ => ITransactionState.Pending,
    };

    private static IReturnPaymentState ToReturnPaymentState(string state) => state switch
    {
        "Refunded" => IReturnPaymentState.Refunded,
        "NotRefunded" => IReturnPaymentState.NotRefunded,
        "Initial" => IReturnPaymentState.Initial,
        _ => IReturnPaymentState.NonRefundable,
    };

    private static string Quote(string value) =>
        "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";
}
