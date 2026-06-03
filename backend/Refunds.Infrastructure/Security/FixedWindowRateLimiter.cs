using System.Collections.Concurrent;
using Refunds.Core.Abstractions;

namespace Refunds.Infrastructure.Security;

/// <summary>
/// A per-key fixed-window rate limiter (SETUP PROMPT 6G.4). Time comes from <see cref="IClock"/>
/// so the window behaviour is testable. In-memory per instance; a distributed deployment would
/// back this with a shared store.
/// </summary>
public sealed class FixedWindowRateLimiter : IRateLimiter
{
    private readonly int _maxRequests;
    private readonly TimeSpan _window;
    private readonly IClock _clock;
    private readonly Lock _gate = new();
    private readonly ConcurrentDictionary<string, Window> _windows = new(StringComparer.Ordinal);

    public FixedWindowRateLimiter(int maxRequests, TimeSpan window, IClock clock)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxRequests, 1);
        ArgumentNullException.ThrowIfNull(clock);
        _maxRequests = maxRequests;
        _window = window;
        _clock = clock;
    }

    public bool TryAcquire(string key)
    {
        lock (_gate)
        {
            var now = _clock.UtcNow;

            if (!_windows.TryGetValue(key, out var window) || now - window.Start >= _window)
            {
                _windows[key] = new Window(now, 1);
                return true;
            }

            if (window.Count >= _maxRequests)
            {
                return false;
            }

            _windows[key] = window with { Count = window.Count + 1 };
            return true;
        }
    }

    private readonly record struct Window(DateTimeOffset Start, int Count);
}
