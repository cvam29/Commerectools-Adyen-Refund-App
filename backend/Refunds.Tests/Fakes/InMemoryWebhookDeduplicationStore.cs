using System.Collections.Concurrent;
using Refunds.Core.Abstractions;

namespace Refunds.Tests.Fakes;

/// <summary>In-memory webhook dedupe store; atomic via <see cref="ConcurrentDictionary{TKey,TValue}.TryAdd"/>.</summary>
public sealed class InMemoryWebhookDeduplicationStore : IWebhookDeduplicationStore
{
    private readonly ConcurrentDictionary<string, byte> _seen = new(StringComparer.Ordinal);

    public Task<bool> TryMarkProcessedAsync(string deduplicationKey, CancellationToken cancellationToken = default) =>
        Task.FromResult(_seen.TryAdd(deduplicationKey, 0));
}
