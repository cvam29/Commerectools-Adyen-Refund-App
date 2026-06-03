namespace Refunds.Core.Abstractions;

/// <summary>
/// Abstracts "now" so time-dependent logic (webhook timeout thresholds, signature
/// tolerance windows, audit timestamps) is deterministic and testable. SETUP PROMPT 6F.7.
/// </summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
