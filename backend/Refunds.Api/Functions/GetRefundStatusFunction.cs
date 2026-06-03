using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Refunds.Api.Contracts;
using Refunds.Core.Abstractions;

namespace Refunds.Api.Functions;

/// <summary>Returns the current status of a refund saga (read-only).</summary>
public sealed class GetRefundStatusFunction
{
    private readonly IRefundStore _store;

    public GetRefundStatusFunction(IRefundStore store) => _store = store;

    [Function(nameof(GetRefundStatusFunction))]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "refunds/{refundId}")] HttpRequest request,
        string refundId)
    {
        var record = await _store.GetAsync(refundId);
        return record is null
            ? new NotFoundResult()
            : new OkObjectResult(RefundStatusDto.From(record));
    }
}
