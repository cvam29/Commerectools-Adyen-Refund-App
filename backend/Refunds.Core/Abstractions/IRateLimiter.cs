namespace Refunds.Core.Abstractions;

/// <summary>
/// Endpoint rate limiting (SETUP PROMPT 6G.4). <see cref="TryAcquire"/> returns false when the
/// caller (keyed, e.g. by principal or IP) has exceeded the allowed rate.
/// </summary>
public interface IRateLimiter
{
    bool TryAcquire(string key);
}
