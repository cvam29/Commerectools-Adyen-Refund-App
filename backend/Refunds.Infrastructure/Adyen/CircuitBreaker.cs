using Refunds.Core.Abstractions;

namespace Refunds.Infrastructure.Adyen;

/// <summary>
/// A minimal consecutive-failure circuit breaker. After <c>threshold</c> consecutive
/// failures the circuit opens for <c>cooldown</c>; while open, callers should fail fast and
/// park the refund for reconciliation rather than hammer a struggling gateway (SETUP PROMPT 6D.7).
/// Time comes from <see cref="IClock"/> so the behaviour is testable.
/// </summary>
public sealed class CircuitBreaker
{
    private readonly int _threshold;
    private readonly TimeSpan _cooldown;
    private readonly IClock _clock;
    private readonly Lock _gate = new();

    private int _consecutiveFailures;
    private DateTimeOffset? _openUntil;

    public CircuitBreaker(int threshold, TimeSpan cooldown, IClock clock)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(threshold);
        ArgumentNullException.ThrowIfNull(clock);
        _threshold = threshold;
        _cooldown = cooldown;
        _clock = clock;
    }

    public bool IsOpen
    {
        get
        {
            lock (_gate)
            {
                return _openUntil is { } until && _clock.UtcNow < until;
            }
        }
    }

    public void RecordSuccess()
    {
        lock (_gate)
        {
            _consecutiveFailures = 0;
            _openUntil = null;
        }
    }

    public void RecordFailure()
    {
        lock (_gate)
        {
            _consecutiveFailures++;
            if (_consecutiveFailures >= _threshold)
            {
                _openUntil = _clock.UtcNow + _cooldown;
            }
        }
    }
}
