using System.Text.Json;
using Alarm112.Application.Interfaces;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Alarm112.Infrastructure.Cache;

/// <summary>
/// <see cref="ISharedActionStateStore"/> oparty na Redis (StackExchange.Redis).
/// Rejestrowany gdy REDIS_URL jest ustawione - dzieki temu wiele wezlow API widzi te sama
/// kolejke shared actions. Walidacja klucza (prefix + sessionId) jest zgodna z konwencja cache.
/// </summary>
public sealed class RedisSharedActionStateStore(IConnectionMultiplexer redis, ILogger<RedisSharedActionStateStore> logger)
    : ISharedActionStateStore
{
    private const string Prefix = "sharedactions:state:";

    private readonly IDatabase _db = redis.GetDatabase();
    private readonly ILogger<RedisSharedActionStateStore> _logger = logger;

    /// <inheritdoc />
    public async Task<IReadOnlyList<SharedActionEntryState>> LoadSessionAsync(string sessionId, CancellationToken cancellationToken)
    {
        var value = await _db.StringGetAsync(Prefix + sessionId);
        if (!value.HasValue)
            return Array.Empty<SharedActionEntryState>();

        try
        {
            var snapshot = JsonSerializer.Deserialize<SessionSnapshot>((string)value!);
            return snapshot?.Entries ?? Array.Empty<SharedActionEntryState>();
        }
        catch (JsonException exception)
        {
            _logger.LogWarning(exception, "SharedActionStateStore: nieudana deserializacja kolejki sesji {SessionId}", sessionId);
            return Array.Empty<SharedActionEntryState>();
        }
    }

    /// <inheritdoc />
    public async Task SaveSessionAsync(string sessionId, IReadOnlyList<SharedActionEntryState> entries, TimeSpan ttl, CancellationToken cancellationToken)
    {
        if (entries.Count == 0)
        {
            await _db.KeyDeleteAsync(Prefix + sessionId);
            return;
        }

        var json = JsonSerializer.Serialize(new SessionSnapshot(entries));
        await _db.StringSetAsync(Prefix + sessionId, json, ttl);
    }

    private sealed record SessionSnapshot(IReadOnlyList<SharedActionEntryState> Entries);
}
