using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Refunds.Core.Abstractions;
using Refunds.Core.Refunds;

namespace Refunds.Api.Functions;

/// <summary>
/// Periodically sweeps refunds stuck in AwaitingWebhook / Indeterminate / Reconciling and
/// reconciles each against the gateway (the source of truth), converging them to a terminal
/// state (SETUP PROMPT 6F). This is the safety net for missing/late webhooks and parked
/// indeterminate outcomes.
/// </summary>
public sealed partial class ReconciliationTimerFunction
{
    private readonly IRefundStore _store;
    private readonly RefundSaga _saga;
    private readonly ILogger<ReconciliationTimerFunction> _logger;

    public ReconciliationTimerFunction(IRefundStore store, RefundSaga saga, ILogger<ReconciliationTimerFunction> logger)
    {
        _store = store;
        _saga = saga;
        _logger = logger;
    }

    // Every 5 minutes.
    [Function(nameof(ReconciliationTimerFunction))]
    public async Task Run([TimerTrigger("0 */5 * * * *")] TimerInfo timer, CancellationToken cancellationToken)
    {
        var stuck = await _store.GetStuckRefundsAsync(cancellationToken);
        LogSweepFound(stuck.Count);

        foreach (var record in stuck)
        {
            try
            {
                await _saga.ReconcileAsync(record.RefundId, cancellationToken);
            }
            catch (InvalidOperationException ex)
            {
                LogReconciliationFailed(ex, record.RefundId);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Reconciliation sweep found {Count} stuck refund(s).")]
    private partial void LogSweepFound(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Reconciliation failed for refund {RefundId}.")]
    private partial void LogReconciliationFailed(Exception ex, string refundId);
}
