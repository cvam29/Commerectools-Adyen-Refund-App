using Refunds.Core.Abstractions;

namespace Refunds.Infrastructure.Common;

/// <summary>The production <see cref="IClock"/> — wall-clock UTC.</summary>
public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

/// <summary>The production <see cref="IIdGenerator"/> — a compact GUID.</summary>
public sealed class GuidIdGenerator : IIdGenerator
{
    public string NewId() => Guid.NewGuid().ToString("N");
}
