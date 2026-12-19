using System.Collections.Concurrent;
using ChatApp.Api.Configuration;

namespace ChatApp.Api.RateLimiting;

public sealed class InMemoryRateLimitService : IRateLimitService
{
    private readonly ConcurrentDictionary<string, WindowCounter> _counters = new();
    private readonly object _gate = new();

    public RateLimitDecision TryAcquire(string policyName, RateLimitRule rule, IReadOnlyCollection<string> keys)
    {
        var now = DateTimeOffset.UtcNow;
        var windowStart = now.Ticks - (now.Ticks % TimeSpan.FromSeconds(rule.WindowSeconds).Ticks);
        var counterKeys = keys.Distinct(StringComparer.Ordinal)
            .Select(key => $"{policyName}:{key}")
            .ToArray();

        lock (_gate)
        {
            var counters = counterKeys
                .Select(key => _counters.GetOrAdd(key, _ => new WindowCounter()))
                .ToArray();

            foreach (var counter in counters)
            {
                if (counter.WindowStartTicks != windowStart)
                {
                    counter.WindowStartTicks = windowStart;
                    counter.Count = 0;
                }
            }

            var rejected = counters.Where(counter => counter.Count >= rule.PermitLimit).ToArray();
            if (rejected.Length > 0)
            {
                var retryAt = new DateTimeOffset(windowStart, TimeSpan.Zero).AddSeconds(rule.WindowSeconds);
                return new RateLimitDecision(false, Math.Max(1, (int)Math.Ceiling((retryAt - now).TotalSeconds)));
            }

            foreach (var counter in counters)
            {
                counter.Count++;
            }

            return RateLimitDecision.Allow();
        }
    }

    private sealed class WindowCounter
    {
        public long WindowStartTicks { get; set; }
        public int Count { get; set; }
    }
}
