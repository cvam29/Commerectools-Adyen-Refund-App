namespace Refunds.Core.Models;

/// <summary>
/// Every way a refund can be refused or fail, mapped to the SETUP PROMPT §6 catalogue.
/// Stable identifiers — surfaced to clients and recorded in the audit log.
/// </summary>
public enum RefundErrorCode
{
    // --- Validation & business rules (6A) ---
    /// <summary>Requested amount exceeds (captured − refunded). 6A.1</summary>
    ExceedsRefundable,

    /// <summary>Request currency does not match the payment currency. 6A.2</summary>
    CurrencyMismatch,

    /// <summary>Computed amount is zero or negative. 6A.3</summary>
    InvalidAmount,

    /// <summary>Payment is authorized but nothing has been captured. 6A.4</summary>
    NotCaptured,

    /// <summary>There is nothing left to refund (refundable == 0). 6A.5 / 6A.6</summary>
    NothingToRefund,

    /// <summary>ShippingOnly when shipping has already been refunded. 6A.7</summary>
    ShippingAlreadyRefunded,

    /// <summary>ItemOnly quantity exceeds the line's remaining quantity. 6A.8</summary>
    QuantityExceedsLine,

    /// <summary>ItemOnly references a line id not present on the order. 6A.9</summary>
    LineItemNotFound,

    // --- Money & data integrity (6B) ---
    /// <summary>Order/lines/payment span more than one currency. 6B.4</summary>
    MixedCurrency,

    // --- Gateway (6D) ---
    /// <summary>Gateway permanently rejected the refund (e.g. 4xx, balance exceeded). 6D.4/6D.6</summary>
    PermanentFailure,

    /// <summary>Gateway outcome is unknown (timeout/5xx/circuit-open); parked for reconciliation. 6D.1/6D.7</summary>
    GatewayIndeterminate,

    // --- Security, authz & audit (6G) ---
    /// <summary>Caller lacks refund permission. 6G.1</summary>
    Unauthorized,

    /// <summary>Refund exceeds the caller's per-refund amount cap. 6G.2</summary>
    ExceedsAmountCap,

    /// <summary>Refund is over the approval threshold and needs a second authoriser. 6G.3</summary>
    RequiresApproval,

    /// <summary>Endpoint rate limit exceeded. 6G.4</summary>
    RateLimited,
}
