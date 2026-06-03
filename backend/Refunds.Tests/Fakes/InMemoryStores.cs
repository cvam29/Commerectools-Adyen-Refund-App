using System.Collections.Concurrent;
using Refunds.Core.Abstractions;
using Refunds.Core.Models;

namespace Refunds.Tests.Fakes;

/// <summary>In-memory <see cref="IRefundStore"/> with a monotonic ETag.</summary>
public sealed class InMemoryRefundStore : IRefundStore
{
    private readonly ConcurrentDictionary<string, RefundRecord> _byId = new(StringComparer.Ordinal);
    private int _version;

    public Task<RefundRecord?> GetAsync(string refundId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_byId.TryGetValue(refundId, out var record) ? record : null);

    public Task<RefundRecord?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default) =>
        Task.FromResult<RefundRecord?>(_byId.Values.FirstOrDefault(r => r.IdempotencyKey == idempotencyKey));

    public Task<RefundRecord> SaveAsync(RefundRecord record, CancellationToken cancellationToken = default)
    {
        var saved = record with { ETag = Interlocked.Increment(ref _version).ToString(System.Globalization.CultureInfo.InvariantCulture) };
        _byId[record.RefundId] = saved;
        return Task.FromResult(saved);
    }

    public Task<IReadOnlyList<RefundRecord>> GetStuckRefundsAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<RefundRecord> stuck = _byId.Values
            .Where(r => r.State is RefundState.AwaitingWebhook or RefundState.Indeterminate or RefundState.Reconciling)
            .ToList();
        return Task.FromResult(stuck);
    }
}

/// <summary>
/// In-memory <see cref="IIdempotencyStore"/>. The reservation uses
/// <see cref="ConcurrentDictionary{TKey,TValue}.TryAdd"/> — a genuinely atomic insert-or-fail,
/// so the "exactly one concurrent caller wins" test exercises real semantics (6C.2).
/// </summary>
public sealed class InMemoryIdempotencyStore : IIdempotencyStore
{
    private readonly ConcurrentDictionary<string, string> _reservations = new(StringComparer.Ordinal);

    public Task<bool> TryReserveAsync(string idempotencyKey, string refundId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_reservations.TryAdd(idempotencyKey, refundId));

    public Task<string?> GetReservedRefundIdAsync(string idempotencyKey, CancellationToken cancellationToken = default) =>
        Task.FromResult(_reservations.TryGetValue(idempotencyKey, out var id) ? id : null);
}

/// <summary>In-memory append-only <see cref="IAuditLog"/>.</summary>
public sealed class InMemoryAuditLog : IAuditLog
{
    private readonly List<AuditEntry> _entries = [];
    private readonly Lock _gate = new();

    public IReadOnlyList<AuditEntry> Entries
    {
        get
        {
            lock (_gate)
            {
                return _entries.ToList();
            }
        }
    }

    public Task AppendAsync(AuditEntry entry, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _entries.Add(entry);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AuditEntry>> GetForRefundAsync(string refundId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<AuditEntry>>(
                _entries.Where(e => e.RefundId == refundId).ToList());
        }
    }
}

/// <summary>Deterministic, thread-safe <see cref="IIdGenerator"/> for tests.</summary>
public sealed class CountingIdGenerator : IIdGenerator
{
    private readonly string _prefix;
    private int _n;

    public CountingIdGenerator(string prefix = "refund-") => _prefix = prefix;

    public string NewId() =>
        _prefix + Interlocked.Increment(ref _n).ToString(System.Globalization.CultureInfo.InvariantCulture);
}
