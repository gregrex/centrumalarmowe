using System.Collections.Concurrent;
using System.Text.Json;
using Alarm112.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace Alarm112.Infrastructure.Cache;

/// <summary>
/// Implementacja <see cref="IDistributedCacheService"/> oparta na słowniku in-process.
/// Używana w środowisku deweloperskim i testowym gdy Redis nie jest dostępny.
/// UWAGA: Nie nadaje się do wdrożeń wielowęzłowych.
/// </summary>
public sealed class InMemoryDistributedCacheService : IDistributedCacheService
{
    private sealed record CacheEntry(string Json, DateTimeOffset ExpiresAt);

    private readonly ConcurrentDictionary<string, CacheEntry> _store = new(StringComparer.Ordinal);
    private readonly ILogger<InMemoryDistributedCacheService> _logger;

    public InMemoryDistributedCacheService(ILogger<InMemoryDistributedCacheService> logger)
    {
        _logger = logger;
    }

    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) where T : class
    {
        if (_store.TryGetValue(key, out var entry) && entry.ExpiresAt > DateTimeOffset.UtcNow)
        {
            var value = JsonSerializer.Deserialize<T>(entry.Json);
            return Task.FromResult<T?>(value);
        }
        _store.TryRemove(key, out _);
        return Task.FromResult<T?>(null);
    }

    public Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken = default) where T : class
    {
        var json = JsonSerializer.Serialize(value);
        _store[key] = new CacheEntry(json, DateTimeOffset.UtcNow.Add(ttl));
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        _store.TryRemove(key, out _);
        return Task.CompletedTask;
    }

    public async Task<T> GetOrSetAsync<T>(string key, Func<Task<T>> factory, TimeSpan ttl, CancellationToken cancellationToken = default) where T : class
    {
        var existing = await GetAsync<T>(key, cancellationToken);
        if (existing is not null) return existing;

        var value = await factory();
        await SetAsync(key, value, ttl, cancellationToken);
        _logger.LogDebug("Cache miss — stored key={Key} ttl={Ttl}", key, ttl);
        return value;
    }

    /// <summary>
    /// InMemory nie wspiera atomicznego INCR — zwraca <c>null</c> aby middleware przełączył się na in-process rate limiter.
    /// </summary>
    public Task<long?> IncrementAsync(string key, TimeSpan ttl, CancellationToken cancellationToken = default)
        => Task.FromResult<long?>(null);
}
