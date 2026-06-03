using Refunds.Core.Models;

namespace Refunds.Core.Refunds;

/// <summary>
/// Validates a refund request against the authoritative order + payment snapshots, applying
/// every business rule in SETUP PROMPT 6A and the data-integrity rules in 6B. Validation is
/// atomic: any error rejects the whole request and computes no amount. The server is the
/// source of truth — the caller's currency/lines are checked, never trusted.
/// </summary>
public static class RefundValidator
{
    public static RefundValidationResult Validate(RefundRequest request, OrderSnapshot order, PaymentSnapshot payment)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(payment);

        // 1. Currency integrity (6A.2, 6B.4) — bail before any money arithmetic so we never
        //    risk a CurrencyMismatchException from operating across currencies.
        var currencyErrors = new List<RefundError>();
        if (IsMixedCurrency(order))
        {
            currencyErrors.Add(new RefundError(
                RefundErrorCode.MixedCurrency, $"Order '{order.OrderId}' spans multiple currencies."));
        }

        if (request.Currency != payment.Currency || order.Currency != payment.Currency)
        {
            currencyErrors.Add(new RefundError(
                RefundErrorCode.CurrencyMismatch, "Request, order and payment currencies must all match."));
        }

        if (currencyErrors.Count > 0)
        {
            return RefundValidationResult.Invalid(currencyErrors);
        }

        // 2. Payment state (6A.4, 6A.5).
        if (!payment.IsCaptured)
        {
            return RefundValidationResult.Invalid(
                new RefundError(RefundErrorCode.NotCaptured, "Payment is authorized but not captured."));
        }

        if (!payment.Refundable.IsPositive)
        {
            return RefundValidationResult.Invalid(
                new RefundError(RefundErrorCode.NothingToRefund, "Nothing remains to refund on this payment."));
        }

        // 3. Mode-specific structural checks.
        switch (request.Mode)
        {
            case RefundMode.ItemOnly:
            case RefundMode.ItemsAndShipping:
                // Both validate the selected lines identically; they differ only in whether the
                // calculator adds shipping. ItemsAndShipping tolerates zero remaining shipping —
                // the positive-amount check below still rejects a wholly-empty refund.
                var lineErrors = ValidateItemLines(request, order);
                if (lineErrors.Count > 0)
                {
                    return RefundValidationResult.Invalid(lineErrors);   // atomic — nothing computed (6A.10)
                }

                break;

            case RefundMode.ShippingOnly:
                if (order.ShippingAmount.IsZero)
                {
                    return RefundValidationResult.Invalid(
                        new RefundError(RefundErrorCode.NothingToRefund, "Shipping is free; there is nothing to refund."));
                }

                if (!order.ShippingRefundable.IsPositive)
                {
                    return RefundValidationResult.Invalid(
                        new RefundError(RefundErrorCode.ShippingAlreadyRefunded, "Shipping has already been refunded."));
                }

                break;

            case RefundMode.FullOrder:
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(request), request.Mode, "Unknown refund mode.");
        }

        // 4. Amount integrity (6A.3, 6A.1).
        var calculation = RefundAmountCalculator.Calculate(request, order);

        if (!calculation.Total.IsPositive)
        {
            return RefundValidationResult.Invalid(
                new RefundError(RefundErrorCode.InvalidAmount, "Refund amount must be positive."));
        }

        if (calculation.Total > payment.Refundable)
        {
            return RefundValidationResult.Invalid(
                new RefundError(RefundErrorCode.ExceedsRefundable, "Refund exceeds the refundable balance."));
        }

        return RefundValidationResult.Valid(calculation);
    }

    private static List<RefundError> ValidateItemLines(RefundRequest request, OrderSnapshot order)
    {
        var errors = new List<RefundError>();

        foreach (var line in request.Lines)
        {
            var orderLine = order.Lines.FirstOrDefault(l => l.LineItemId == line.LineItemId);
            if (orderLine is null)
            {
                errors.Add(new RefundError(
                    RefundErrorCode.LineItemNotFound, $"Line '{line.LineItemId}' is not on the order."));
            }
            else if (line.Quantity > orderLine.RemainingQuantity)
            {
                errors.Add(new RefundError(
                    RefundErrorCode.QuantityExceedsLine,
                    $"Line '{line.LineItemId}' quantity {line.Quantity} exceeds remaining {orderLine.RemainingQuantity}."));
            }
        }

        return errors;
    }

    private static bool IsMixedCurrency(OrderSnapshot order)
    {
        foreach (var line in order.Lines)
        {
            if (line.UnitPrice.Currency != order.Currency)
            {
                return true;
            }
        }

        return order.ShippingAmount.Currency != order.Currency
            || order.ShippingRefunded.Currency != order.Currency;
    }
}
