using System.Text.Json;
using Alarm112.Application.Interfaces;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Alarm112.Infrastructure.Cache;

/// <summary>
/// Implementacja <see cref="IDistributedCacheService"/> oparta na Redis (StackExchange.Redis).
/// Rejestrowana jako Singleton gdy <c>REDIS_URL</c> jest ustawione.
/// Bezpieczna dla wdrożeń wielowęzłowych — stan cache żyje poza procesem.
/// </summary>
public sealed class RedisDistributedCacheService : IDistributedCacheService
{
    private readonly IDatabase _db;
    private readonly ILogger<RedisDistributedCacheService> _logger;

    public RedisDistributedCacheService(IConnectionMultiplexer redis, ILogger<RedisDistributedCacheService> logger)
    {
        _db = redis.GetDatabase();
        _logger = logger;
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) where T : class
    {
        var value = await _db.StringGetAsync(key);
        if (!value.HasValue) return null;

        try
        {
            return JsonSerializer.Deserialize<T>((string)value!);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to deserialize cache key={Key}", key);
            return null;
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken = default) where T : class
    {
        var json = JsonSerializer.Serialize(value);
        await _db.StringSetAsync(key, json, ttl);
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        await _db.KeyDeleteAsync(key);
    }

    public async Task<T> GetOrSetAsync<T>(string key, Func<Task<T>> factory, TimeSpan ttl, CancellationToken cancellationToken = default) where T : class
    {
        var existing = await GetAsync<T>(key, cancellationToken);
        if (existing is not null) return existing;

        var value = await factory();
        await SetAsync(key, value, ttl, cancellationToken);
        _logger.LogDebug("Redis cache miss — stored key={Key} ttl={Ttl}", key, ttl);
        return value;
    }

    /// <summary>
    /// Atomicznie inkrementuje licznik w Redis i ustawia TTL przy pierwszym wywołaniu (INCR + EXPIRE).
    /// Używane przez <c>RedisRateLimiterMiddleware</c> do distributed rate limiting.
    /// </summary>
    public async Task<long?> IncrementAsync(string key, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        var count = await _db.StringIncrementAsync(key);
        if (count == 1)
            await _db.KeyExpireAsync(key, ttl);
        return count;
    }
}
