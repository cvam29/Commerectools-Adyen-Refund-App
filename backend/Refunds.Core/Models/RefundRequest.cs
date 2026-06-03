namespace Refunds.Core.Models;

/// <summary>
/// An externally-supplied request to create a refund. The caller declares intent (order,
/// payment, mode, lines, currency) and supplies the <see cref="IdempotencyKey"/> and
/// <see cref="CorrelationId"/>. The refund amount is NOT taken from the caller — it is
/// computed server-side from the <see cref="OrderSnapshot"/>; the server is the source of
/// truth for money.
/// </summary>
public sealed record RefundRequest
{
    /// <summary>The order to refund against.</summary>
    public required string OrderId { get; init; }

    /// <summary>The payment backing the order (the gateway captures/refunds against this).</summary>
    public required string PaymentId { get; init; }

    /// <summary>Caller-supplied key that makes the whole operation idempotent end to end.</summary>
    public required string IdempotencyKey { get; init; }

    public required RefundMode Mode { get; init; }

    /// <summary>Lines + quantities to refund. Required for <see cref="RefundMode.ItemOnly"/>; ignored otherwise.</summary>
    public IReadOnlyList<LineItemRefund> Lines { get; init; } = [];

    /// <summary>The currency the caller believes the order is in; validated against the payment.</summary>
    public required Currency Currency { get; init; }

    /// <summary>One correlation id flows frontend → API → gateway → webhook → reconciliation.</summary>
    public required string CorrelationId { get; init; }

    /// <summary>Identity of the principal requesting the refund (for authorization + audit).</summary>
    public required string RequestedBy { get; init; }

    /// <summary>The caller's roles (from the authenticated principal), used for authorization.</summary>
    public IReadOnlyCollection<string> Roles { get; init; } = [];

    /// <summary>Optional: the commercetools return item this refund settles; its payment state is updated on success.</summary>
    public string? ReturnItemId { get; init; }
}
