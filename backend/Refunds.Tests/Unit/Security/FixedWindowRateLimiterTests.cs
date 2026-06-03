using Refunds.Infrastructure.Security;
using Refunds.Tests.Fakes;

namespace Refunds.Tests.Unit;

/// <summary>Covers SETUP PROMPT 6G.4: endpoint rate-limiting.</summary>
public class FixedWindowRateLimiterTests
{
    [Fact]
    public void Allows_up_to_the_limit_then_blocks()
    {
        var clock = new TestClock();
        var limiter = new FixedWindowRateLimiter(maxRequests: 3, window: TimeSpan.FromMinutes(1), clock);

        Assert.True(limiter.TryAcquire("caller-1"));
        Assert.True(limiter.TryAcquire("caller-1"));
        Assert.True(limiter.TryAcquire("caller-1"));
        Assert.False(limiter.TryAcquire("caller-1"));   // 4th in the window → blocked
    }

    [Fact]
    public void Tracks_each_key_independently()
    {
        var clock = new TestClock();
        var limiter = new FixedWindowRateLimiter(maxRequests: 1, window: TimeSpan.FromMinutes(1), clock);

        Assert.True(limiter.TryAcquire("caller-1"));
        Assert.True(limiter.TryAcquire("caller-2"));   // different key
        Assert.False(limiter.TryAcquire("caller-1"));
    }

    [Fact]
    public void Resets_after_the_window_elapses()
    {
        var clock = new TestClock();
        var limiter = new FixedWindowRateLimiter(maxRequests: 1, window: TimeSpan.FromMinutes(1), clock);

        Assert.True(limiter.TryAcquire("caller-1"));
        Assert.False(limiter.TryAcquire("caller-1"));

        clock.Advance(TimeSpan.FromMinutes(1));

        Assert.True(limiter.TryAcquire("caller-1"));   // new window
    }
}
