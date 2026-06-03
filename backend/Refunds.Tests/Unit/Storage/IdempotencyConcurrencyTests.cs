using Refunds.Tests.Fakes;

namespace Refunds.Tests.Unit;

public class IdempotencyConcurrencyTests
{
    [Fact]
    public async Task Atomic_reserve_lets_exactly_one_concurrent_caller_win()   // 6C.2 (store)
    {
        var store = new InMemoryIdempotencyStore();
        const string key = "race-key";

        // 64 callers race to reserve the same key on the thread pool.
        var results = await Task.WhenAll(
            Enumerable.Range(0, 64).Select(i => Task.Run(() => store.TryReserveAsync(key, $"refund-{i}"))));

        Assert.Equal(1, results.Count(won => won));   // exactly one wins the atomic insert-or-fail

        // Every loser can resolve the single winning refund id.
        var reserved = await store.GetReservedRefundIdAsync(key);
        Assert.NotNull(reserved);
    }
}
