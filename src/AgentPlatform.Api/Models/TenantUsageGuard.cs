using Microsoft.Extensions.Configuration;

namespace AgentPlatform.Api.Models;

public sealed record TenantUsageDecision(bool Allowed, string? Reason = null);

public sealed record TenantUsageSnapshot(int RequestsInLastMinute, long TokensToday);

public sealed class TenantRateLimitExceededException(string message) : Exception(message);

public interface ITenantUsageGuard
{
    TenantUsageDecision TryAcquireRequest(string tenantKey);
    void RecordUsage(string tenantKey, int promptTokens, int completionTokens);
    TenantUsageSnapshot GetUsage(string tenantKey);
}

/// <summary>
/// Thread-safe in-memory per-tenant request rate and daily token budget guard.
/// Designed to be replaced by a PostgreSQL-backed ledger in Sprint Slice 3.
/// </summary>
public sealed class InMemoryTenantUsageGuard : ITenantUsageGuard
{
    private readonly int maxRequestsPerMinute;
    private readonly long maxDailyTokensPerTenant;
    private readonly TimeProvider timeProvider;
    private readonly object sync = new();
    private readonly Dictionary<string, TenantBucket> buckets = new(StringComparer.Ordinal);

    public InMemoryTenantUsageGuard(
        int maxRequestsPerMinute = 60,
        long maxDailyTokensPerTenant = 250_000,
        TimeProvider? timeProvider = null)
    {
        if (maxRequestsPerMinute <= 0) throw new ArgumentOutOfRangeException(nameof(maxRequestsPerMinute), "Requests per minute limit must be positive.");
        if (maxDailyTokensPerTenant <= 0) throw new ArgumentOutOfRangeException(nameof(maxDailyTokensPerTenant), "Daily token limit must be positive.");
        this.maxRequestsPerMinute = maxRequestsPerMinute;
        this.maxDailyTokensPerTenant = maxDailyTokensPerTenant;
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    public static InMemoryTenantUsageGuard FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection("UsageLimits");
        var rpm = 60;
        if (int.TryParse(section["RequestsPerMinute"], out var configuredRpm))
        {
            if (configuredRpm <= 0) throw new InvalidOperationException("UsageLimits:RequestsPerMinute must be greater than zero.");
            rpm = configuredRpm;
        }

        long dailyTokens = 250_000;
        if (long.TryParse(section["DailyTokensPerTenant"], out var configuredDaily))
        {
            if (configuredDaily <= 0) throw new InvalidOperationException("UsageLimits:DailyTokensPerTenant must be greater than zero.");
            dailyTokens = configuredDaily;
        }

        return new InMemoryTenantUsageGuard(rpm, dailyTokens);
    }

    public TenantUsageDecision TryAcquireRequest(string tenantKey)
    {
        var key = NormalizeKey(tenantKey);
        var now = timeProvider.GetUtcNow();
        var windowStart = now.AddMinutes(-1);
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        lock (sync)
        {
            var bucket = GetOrCreateBucket(key, today);
            PruneOldRequests(bucket, windowStart);

            if (bucket.TokensToday >= maxDailyTokensPerTenant)
            {
                return new TenantUsageDecision(false, "Tenant daily token budget exceeded.");
            }

            if (bucket.RequestTimestamps.Count >= maxRequestsPerMinute)
            {
                return new TenantUsageDecision(false, "Tenant per-minute request rate limit exceeded.");
            }

            bucket.RequestTimestamps.Enqueue(now);
            return new TenantUsageDecision(true);
        }
    }

    public void RecordUsage(string tenantKey, int promptTokens, int completionTokens)
    {
        var added = Math.Max(0, promptTokens) + Math.Max(0, completionTokens);
        if (added == 0) return;

        var key = NormalizeKey(tenantKey);
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        lock (sync)
        {
            var bucket = GetOrCreateBucket(key, today);
            bucket.TokensToday += added;
        }
    }

    public TenantUsageSnapshot GetUsage(string tenantKey)
    {
        var key = NormalizeKey(tenantKey);
        var now = timeProvider.GetUtcNow();
        var windowStart = now.AddMinutes(-1);
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        lock (sync)
        {
            if (!buckets.TryGetValue(key, out var bucket))
            {
                return new TenantUsageSnapshot(0, 0);
            }

            if (bucket.Day != today)
            {
                bucket.Day = today;
                bucket.TokensToday = 0;
            }

            PruneOldRequests(bucket, windowStart);
            return new TenantUsageSnapshot(bucket.RequestTimestamps.Count, bucket.TokensToday);
        }
    }

    private TenantBucket GetOrCreateBucket(string key, DateOnly today)
    {
        if (!buckets.TryGetValue(key, out var bucket))
        {
            bucket = new TenantBucket(today);
            buckets[key] = bucket;
        }
        else if (bucket.Day != today)
        {
            bucket.Day = today;
            bucket.TokensToday = 0;
        }

        return bucket;
    }

    private static void PruneOldRequests(TenantBucket bucket, DateTimeOffset windowStart)
    {
        while (bucket.RequestTimestamps.Count > 0 && bucket.RequestTimestamps.Peek() <= windowStart)
        {
            bucket.RequestTimestamps.Dequeue();
        }
    }

    private static string NormalizeKey(string tenantKey) =>
        string.IsNullOrWhiteSpace(tenantKey) ? "anonymous-tenant" : tenantKey.Trim();

    private sealed class TenantBucket(DateOnly day)
    {
        public DateOnly Day { get; set; } = day;
        public long TokensToday { get; set; }
        public Queue<DateTimeOffset> RequestTimestamps { get; } = new();
    }
}
