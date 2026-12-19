namespace ChatApp.Api.RateLimiting;

using ChatApp.Api.Configuration;

public interface IRateLimitService
{
    RateLimitDecision TryAcquire(string policyName, RateLimitRule rule, IReadOnlyCollection<string> keys);
}

public sealed record RateLimitDecision(bool Allowed, int RetryAfterSeconds)
{
    public static RateLimitDecision Allow() => new(true, 0);
}
