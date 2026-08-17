using Alarm112.Application.Interfaces;
using StackExchange.Redis;

namespace Alarm112.Infrastructure.Cache;

/// <summary>
/// Redis-backed distributed lock używający SET NX PX (atomic SET if Not eXists).
/// Bezpieczny w środowisku multi-node — gwarantuje wyłączność między węzłami.
/// </summary>
public sealed class RedisDistributedLockService : IDistributedLockService
{
    private readonly IConnectionMultiplexer _redis;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(50);

    public RedisDistributedLockService(IConnectionMultiplexer redis) => _redis = redis;

    /// <inheritdoc />
    public async Task<IAsyncDisposable?> TryAcquireAsync(string key, TimeSpan ttl, CancellationToken cancellationToken)
    {
        var db = _redis.GetDatabase();
        var token = Guid.NewGuid().ToString("N");
        var lockKey = $"lock:{key}";

        var acquired = await db.StringSetAsync(lockKey, token, ttl, When.NotExists);
        if (!acquired) return null;

        return new RedisLockReleaser(db, lockKey, token);
    }

    /// <inheritdoc />
    public async Task<IAsyncDisposable> AcquireAsync(string key, TimeSpan ttl, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var handle = await TryAcquireAsync(key, ttl, cancellationToken);
            if (handle is not null) return handle;
            await Task.Delay(RetryDelay, cancellationToken);
        }
        throw new TimeoutException($"Could not acquire Redis lock for key '{key}' within {timeout.TotalSeconds:F1}s.");
    }

    /// <summary>
    /// Zwalnia lock tylko jeśli token odpowiada — zabezpieczenie przed usunięciem cudzego locka.
    /// </summary>
    private sealed class RedisLockReleaser(IDatabase db, string lockKey, string token) : IAsyncDisposable
    {
        // Lua script: delete only if value matches our token
        private const string UnlockScript =
            "if redis.call('get', KEYS[1]) == ARGV[1] then " +
            "  return redis.call('del', KEYS[1]) " +
            "else " +
            "  return 0 " +
            "end";

        public async ValueTask DisposeAsync()
        {
            await db.ScriptEvaluateAsync(UnlockScript,
                keys: [new RedisKey(lockKey)],
                values: [new RedisValue(token)]);
        }
    }
}
