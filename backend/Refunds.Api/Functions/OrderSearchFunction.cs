using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Refunds.Core.Abstractions;
using Refunds.Core.Models;

namespace Refunds.Api.Functions;

/// <summary>Order lookup by id, order number, or customer email (SETUP PROMPT / order search).</summary>
public sealed class OrderSearchFunction
{
    private readonly ICommerceRepository _commerce;

    public OrderSearchFunction(ICommerceRepository commerce) => _commerce = commerce;

    [Function(nameof(OrderSearchFunction))]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "orders/search")] HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var criteria = new OrderSearchCriteria(
            OrderId: request.Query["orderId"].ToString(),
            OrderNumber: request.Query["orderNumber"].ToString(),
            CustomerEmail: request.Query["email"].ToString());

        if (criteria.IsEmpty)
        {
            return new BadRequestObjectResult(new { error = "Provide one of: orderId, orderNumber, or email." });
        }

        var results = await _commerce.SearchOrdersAsync(criteria);

        return new OkObjectResult(results.Select(o => new
        {
            orderId = o.OrderId,
            orderNumber = o.OrderNumber,
            customerEmail = o.CustomerEmail,
            totalMinorUnits = o.Total.ToInt64(),
            currency = o.Total.Currency.Code,
            fractionDigits = o.Total.Currency.FractionDigits,
        }));
    }
}
