namespace Refunds.Infrastructure.Commercetools;

/// <summary>
/// Resolves optimistic-concurrency (HTTP 409) conflicts by re-running an operation that
/// refetches the resource, reapplies the change against the fresh version, and saves — with
/// a capped number of attempts and backoff between them (SETUP PROMPT 6C.4 / Phase 5). The
/// caller's <c>operation</c> owns the refetch+reapply; the retrier owns the loop and backoff.
/// </summary>
public sealed class OptimisticConcurrencyRetrier
{
    private readonly int _maxAttempts;
    private readonly Func<int, CancellationToken, Task> _delay;

    public OptimisticConcurrencyRetrier(int maxAttempts = 5, Func<int, CancellationToken, Task>? delay = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAttempts, 1);
        _maxAttempts = maxAttempts;
        _delay = delay ?? DefaultBackoff;
    }

    public async Task<T> ExecuteAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        Func<Exception, bool> isConflict,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(isConflict);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await operation(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (isConflict(ex) && attempt < _maxAttempts)
            {
                await _delay(attempt, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static Task DefaultBackoff(int attempt, CancellationToken cancellationToken) =>
        Task.Delay(TimeSpan.FromMilliseconds(50 * Math.Pow(2, attempt - 1)), cancellationToken);
}
