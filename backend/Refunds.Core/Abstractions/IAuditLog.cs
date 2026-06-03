using Refunds.Core.Models;

namespace Refunds.Core.Abstractions;

/// <summary>
/// Append-only, immutable audit log. One entry is written per state transition, recording
/// who/what/when/amount/mode/correlation-id (SETUP PROMPT 6G.5). Implementations must never
/// expose mutation or deletion.
/// </summary>
public interface IAuditLog
{
    Task AppendAsync(AuditEntry entry, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AuditEntry>> GetForRefundAsync(string refundId, CancellationToken cancellationToken = default);
}
