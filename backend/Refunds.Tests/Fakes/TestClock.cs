using Refunds.Core.Abstractions;

namespace Refunds.Tests.Fakes;

/// <summary>A controllable <see cref="IClock"/> for deterministic time in tests.</summary>
public sealed class TestClock : IClock
{
    public TestClock(DateTimeOffset now) => UtcNow = now;

    public TestClock()
        : this(DateTimeOffset.UnixEpoch)
    {
    }

    public DateTimeOffset UtcNow { get; set; }

    public void Advance(TimeSpan by) => UtcNow = UtcNow.Add(by);
}
