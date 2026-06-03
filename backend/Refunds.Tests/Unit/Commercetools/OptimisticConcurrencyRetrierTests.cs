using Refunds.Infrastructure.Commercetools;

namespace Refunds.Tests.Unit;

/// <summary>
/// Covers SETUP PROMPT 6C.4 — a commercetools 409 version conflict is resolved by
/// refetch → reapply → capped backoff. The retrier re-invokes the operation (which refetches
/// and reapplies); a persistent conflict throws after the attempt cap.
/// </summary>
public class OptimisticConcurrencyRetrierTests
{
    private sealed class ConflictException : Exception;

    private readonly OptimisticConcurrencyRetrier _retrier =
        new(maxAttempts: 4, delay: (_, _) => Task.CompletedTask);

    private static bool IsConflict(Exception ex) => ex is ConflictException;

    [Fact]
    public async Task Succeeds_on_first_attempt_without_retrying()
    {
        var attempts = 0;

        var result = await _retrier.ExecuteAsync(
            _ =>
            {
                attempts++;
                return Task.FromResult("ok");
            },
            IsConflict);

        Assert.Equal("ok", result);
        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task Retries_after_a_conflict_then_succeeds()   // 6C.4
    {
        var attempts = 0;

        var result = await _retrier.ExecuteAsync(
            _ =>
            {
                attempts++;
                if (attempts == 1)
                {
                    throw new ConflictException();
                }

                return Task.FromResult("ok");
            },
            IsConflict);

        Assert.Equal("ok", result);
        Assert.Equal(2, attempts);
    }

    [Fact]
    public async Task Throws_after_exhausting_attempts_on_persistent_conflict()
    {
        var attempts = 0;

        await Assert.ThrowsAsync<ConflictException>(() =>
            _retrier.ExecuteAsync<string>(
                _ =>
                {
                    attempts++;
                    throw new ConflictException();
                },
                IsConflict));

        Assert.Equal(4, attempts);   // maxAttempts
    }

    [Fact]
    public async Task Non_conflict_exception_is_not_retried()
    {
        var attempts = 0;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _retrier.ExecuteAsync<string>(
                _ =>
                {
                    attempts++;
                    throw new InvalidOperationException("boom");
                },
                IsConflict));

        Assert.Equal(1, attempts);
    }
}
