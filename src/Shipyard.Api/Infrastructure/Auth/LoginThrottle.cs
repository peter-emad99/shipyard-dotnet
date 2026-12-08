using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;

namespace Shipyard.Api.Infrastructure.Auth;

/// <summary>
/// Counts failed logins per email + IP (Laravel: RateLimiter::hit / tooManyAttempts in the login request).
/// Stored in the distributed cache (Redis) so it works across instances.
/// </summary>
public sealed class LoginThrottle(IDistributedCache cache, TimeProvider clock)
{
    private const int MaxAttempts = 5;
    private static readonly TimeSpan Decay = TimeSpan.FromMinutes(1);

    private sealed record Bucket(int Attempts, DateTimeOffset ResetsAt);

    public async Task<int?> RetryAfterSecondsAsync(string key, CancellationToken ct)
    {
        var bucket = await ReadAsync(key, ct);
        if (bucket is null || bucket.Attempts < MaxAttempts)
        {
            return null;
        }

        return Math.Max((int)Math.Ceiling((bucket.ResetsAt - clock.GetUtcNow()).TotalSeconds), 1);
    }

    public async Task HitAsync(string key, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var bucket = await ReadAsync(key, ct) ?? new Bucket(0, now + Decay);
        bucket = bucket with { Attempts = bucket.Attempts + 1 };
        await cache.SetStringAsync(CacheKey(key), JsonSerializer.Serialize(bucket),
            new DistributedCacheEntryOptions { AbsoluteExpiration = bucket.ResetsAt }, ct);
    }

    public Task ClearAsync(string key, CancellationToken ct) => cache.RemoveAsync(CacheKey(key), ct);

    private async Task<Bucket?> ReadAsync(string key, CancellationToken ct)
    {
        var raw = await cache.GetStringAsync(CacheKey(key), ct);
        var bucket = raw is null ? null : JsonSerializer.Deserialize<Bucket>(raw);
        return bucket is not null && bucket.ResetsAt > clock.GetUtcNow() ? bucket : null;
    }

    private static string CacheKey(string key) => "login-throttle:" + key;
}
