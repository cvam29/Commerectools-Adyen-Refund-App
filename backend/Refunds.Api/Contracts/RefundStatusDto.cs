using Refunds.Core.Models;

namespace Refunds.Api.Contracts;

/// <summary>
/// The serializable, client-facing view of a refund. Uses primitives (money as minor units +
/// currency code) so it round-trips cleanly across the Durable activity boundary and the HTTP
/// API without needing the Money converter.
/// </summary>
public sealed record RefundStatusDto(
    string RefundId,
    string OrderId,
    RefundState State,
    long AmountMinorUnits,
    string Currency,
    string? GatewayReference,
    string? ErrorCode,
    string? ErrorMessage,
    string CorrelationId)
{
    public static RefundStatusDto From(RefundRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return new(
            record.RefundId,
            record.OrderId,
            record.State,
            record.Amount.ToInt64(),
            record.Amount.Currency.Code,
            record.GatewayReference,
            record.Error?.Code.ToString(),
            record.Error?.Message,
            record.CorrelationId);
    }
}
