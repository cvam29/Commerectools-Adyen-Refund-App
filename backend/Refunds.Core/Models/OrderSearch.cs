namespace Refunds.Core.Models;

/// <summary>Criteria for finding an order — any combination of id, order number, or customer email.</summary>
public sealed record OrderSearchCriteria(string? OrderId = null, string? OrderNumber = null, string? CustomerEmail = null)
{
    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(OrderId)
        && string.IsNullOrWhiteSpace(OrderNumber)
        && string.IsNullOrWhiteSpace(CustomerEmail);
}

/// <summary>A lightweight order match returned from search (for the order-lookup UI).</summary>
public sealed record OrderSummary(string OrderId, string? OrderNumber, string? CustomerEmail, Money Total);
