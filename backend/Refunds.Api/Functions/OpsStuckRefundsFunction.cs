using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Refunds.Api.Contracts;
using Refunds.Core.Abstractions;

namespace Refunds.Api.Functions;

/// <summary>Operations view feed: refunds stuck in AwaitingWebhook / Indeterminate / Reconciling.</summary>
public sealed class OpsStuckRefundsFunction
{
    private readonly IRefundStore _store;

    public OpsStuckRefundsFunction(IRefundStore store) => _store = store;

    [Function(nameof(OpsStuckRefundsFunction))]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "refunds/ops/stuck")] HttpRequest request)
    {
        var stuck = await _store.GetStuckRefundsAsync();
        return new OkObjectResult(stuck.Select(RefundStatusDto.From));
    }
}
