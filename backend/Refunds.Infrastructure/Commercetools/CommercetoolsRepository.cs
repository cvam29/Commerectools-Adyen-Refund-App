using System.Text.Json;
using Refunds.Core;
using Refunds.Core.Abstractions;
using Refunds.Core.Models;

namespace Refunds.Infrastructure.Commercetools;

/// <summary>
/// <see cref="ICommerceRepository"/> backed by commercetools. Maps commercetools Order/Payment
/// resources to the Core snapshots, records a refund as a <b>pending Refund transaction</b> on
/// the payment with the mode/lines/shipping stored in transaction Custom Fields, and resolves
/// 409 version conflicts by refetch → reapply → capped backoff (6C.4). The Core never sees a 409.
/// </summary>
public sealed class CommercetoolsRepository : ICommerceRepository
{
    private readonly ICommercetoolsClient _client;
    private readonly OptimisticConcurrencyRetrier _retrier;
    private readonly CommercetoolsOptions _options;

    public CommercetoolsRepository(
        ICommercetoolsClient client,
        OptimisticConcurrencyRetrier retrier,
        CommercetoolsOptions options)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(retrier);
        ArgumentNullException.ThrowIfNull(options);
        _client = client;
        _retrier = retrier;
        _options = options;
    }

    public async Task<OrderSnapshot> GetOrderAsync(string orderId, CancellationToken cancellationToken = default)
    {
        var order = await _client.GetOrderAsync(orderId, cancellationToken).ConfigureAwait(false);
        var currency = ToCurrency(order.ShippingPrice);

        var lines = order.Lines
            .Select(l => new OrderLineSnapshot(l.Id, ToMoney(l.UnitPrice), l.Quantity, l.QuantityRefunded))
            .ToList();

        var returns = order.Returns?
            .Select(r => new ReturnItemSnapshot(r.ReturnItemId, r.LineItemId, r.Quantity, r.ShipmentState, r.PaymentState))
            .ToList() ?? [];

        return new OrderSnapshot(
            order.Id,
            currency,
            lines,
            ToMoney(order.ShippingPrice),
            new Money(order.ShippingRefundedCentAmount, currency))
        {
            Returns = returns,
        };
    }

    public async Task<IReadOnlyList<OrderSummary>> SearchOrdersAsync(
        OrderSearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        if (criteria.IsEmpty)
        {
            return [];
        }

        var matches = await _client.SearchOrdersAsync(criteria, cancellationToken).ConfigureAwait(false);
        return matches
            .Select(m => new OrderSummary(m.Id, m.OrderNumber, m.CustomerEmail, ToMoney(m.TotalPrice)))
            .ToList();
    }

    public Task SetReturnPaymentStateAsync(
        string orderId, string returnItemId, string paymentState, CancellationToken cancellationToken = default)
    {
        return _retrier.ExecuteAsync(
            async token =>
            {
                var order = await _client.GetOrderAsync(orderId, token).ConfigureAwait(false);
                await _client.SetReturnPaymentStateAsync(orderId, (int)order.Version, returnItemId, paymentState, token)
                    .ConfigureAwait(false);
                return true;
            },
            IsConflict,
            cancellationToken);
    }

    public async Task<PaymentSnapshot> GetPaymentAsync(string paymentId, CancellationToken cancellationToken = default)
    {
        var payment = await _client.GetPaymentAsync(paymentId, cancellationToken).ConfigureAwait(false);
        var currency = ToCurrency(payment.AmountAuthorized);

        var captured = SumTransactions(payment, "Charge", currency);
        var refunded = SumTransactions(payment, "Refund", currency);

        return new PaymentSnapshot(
            payment.Id,
            currency,
            ToMoney(payment.AmountAuthorized),
            captured,
            refunded,
            payment.InterfaceId);
    }

    public Task AddPendingRefundTransactionAsync(RefundRecord refund, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(refund);

        return _retrier.ExecuteAsync(
            async token =>
            {
                // Refetch for the current version so the retry reapplies against fresh state.
                var payment = await _client.GetPaymentAsync(refund.PaymentId, token).ConfigureAwait(false);
                var draft = BuildRefundTransactionDraft(refund, payment.Version);
                await _client.AddPaymentTransactionAsync(draft, token).ConfigureAwait(false);
                return true;
            },
            IsConflict,
            cancellationToken);
    }

    public Task TransitionRefundTransactionAsync(
        string paymentId,
        string gatewayReference,
        RefundState newState,
        CancellationToken cancellationToken = default)
    {
        return _retrier.ExecuteAsync(
            async token =>
            {
                var payment = await _client.GetPaymentAsync(paymentId, token).ConfigureAwait(false);
                var transaction = payment.Transactions.FirstOrDefault(
                    t => t.InteractionId == gatewayReference || t.Id == gatewayReference);

                if (transaction is null)
                {
                    return false;   // nothing to transition yet
                }

                await _client.TransitionTransactionStateAsync(
                    paymentId, payment.Version, transaction.Id, MapTransactionState(newState), token)
                    .ConfigureAwait(false);
                return true;
            },
            IsConflict,
            cancellationToken);
    }

    private CtRefundTransactionDraft BuildRefundTransactionDraft(RefundRecord refund, int paymentVersion)
    {
        var customFields = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["refundId"] = refund.RefundId,
            ["refundMode"] = refund.Mode.ToString(),
            ["refundLines"] = JsonSerializer.Serialize(
                refund.Lines.Select(l => new { lineItemId = l.LineItemId, quantity = l.Quantity })),
            ["shippingIncluded"] =
                refund.Mode is RefundMode.ShippingOnly or RefundMode.FullOrder or RefundMode.ItemsAndShipping,
            ["correlationId"] = refund.CorrelationId,
        };

        return new CtRefundTransactionDraft(
            refund.PaymentId,
            paymentVersion,
            new CtMoney(refund.Amount.ToInt64(), refund.Amount.Currency.Code, refund.Amount.Currency.FractionDigits),
            State: "Pending",
            _options.RefundCustomTypeKey,
            customFields);
    }

    private static bool IsConflict(Exception ex) => ex is CommercetoolsConcurrencyException;

    private static Money SumTransactions(CtPayment payment, string type, Currency currency)
    {
        var total = Money.Zero(currency);
        foreach (var transaction in payment.Transactions)
        {
            if (string.Equals(transaction.Type, type, StringComparison.Ordinal)
                && string.Equals(transaction.State, "Success", StringComparison.Ordinal))
            {
                total = total.Add(ToMoney(transaction.Amount));
            }
        }

        return total;
    }

    private static Money ToMoney(CtMoney money) => new(money.CentAmount, ToCurrency(money));

    private static Currency ToCurrency(CtMoney money) => new(money.CurrencyCode, money.FractionDigits);

    private static string MapTransactionState(RefundState state) => state switch
    {
        RefundState.Succeeded => "Success",
        RefundState.Failed => "Failure",
        _ => "Pending",
    };
}
