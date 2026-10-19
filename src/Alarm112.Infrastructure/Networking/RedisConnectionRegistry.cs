using Alarm112.Application.Interfaces;
using StackExchange.Redis;

namespace Alarm112.Infrastructure.Networking;

/// <summary>
/// Shared SignalR presence registry. All keys share a Redis hash tag so the atomic
/// scripts also work on Redis Cluster. Heartbeats renew a short presence lease.
/// </summary>
public sealed class RedisConnectionRegistry(IConnectionMultiplexer redis) : IConnectionRegistry
{
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromSeconds(30);
    private const string Prefix = "{alarm112:presence}";
    private const string RegisterScript = """
        local old = redis.call('GET', KEYS[1])
        if old then
          local split = string.find(old, '|', 1, true)
          local oldSession = string.sub(old, 1, split - 1)
          local oldRole = string.sub(old, split + 1)
          redis.call('SREM', ARGV[1] .. oldSession .. ':' .. oldRole, ARGV[2])
        end
        redis.call('SET', KEYS[1], ARGV[3], 'PX', ARGV[4])
        redis.call('SADD', KEYS[2], ARGV[2])
        return 1
        """;
    private const string UnregisterScript = """
        local value = redis.call('GET', KEYS[1])
        if not value then return nil end
        local split = string.find(value, '|', 1, true)
        local session = string.sub(value, 1, split - 1)
        local role = string.sub(value, split + 1)
        redis.call('SREM', ARGV[1] .. session .. ':' .. role, ARGV[2])
        redis.call('DEL', KEYS[1])
        return value
        """;

    private static string ConnectionKey(string connectionId) => $"{Prefix}:connection:{connectionId}";
    private static string RoleKey(string sessionId, string role) => $"{Prefix}:role:{sessionId}:{role}";

    public void Register(string connectionId, string sessionId, string role)
    {
        var db = redis.GetDatabase();
        db.ScriptEvaluate(RegisterScript,
            [ConnectionKey(connectionId), RoleKey(sessionId, role)],
            [Prefix + ":role:", connectionId, sessionId + "|" + role, (long)LeaseDuration.TotalMilliseconds]);
    }

    public bool Refresh(string connectionId, string sessionId, string role)
    {
        var db = redis.GetDatabase();
        var key = (RedisKey)ConnectionKey(connectionId);
        var expected = sessionId + "|" + role;
        var current = db.StringGet(key);
        if (!current.HasValue || current != expected)
            return false;
        return db.KeyExpire(key, LeaseDuration);
    }

    public bool Unregister(string connectionId, out string sessionId, out string role)
    {
        var result = redis.GetDatabase().ScriptEvaluate(UnregisterScript,
            [ConnectionKey(connectionId)], [Prefix + ":role:", connectionId]);
        if (result.IsNull)
        {
            sessionId = string.Empty;
            role = string.Empty;
            return false;
        }

        var value = (string?)result;
        var split = value?.IndexOf('|') ?? -1;
        if (split < 0)
        {
            sessionId = string.Empty;
            role = string.Empty;
            return false;
        }
        sessionId = value![..split];
        role = value[(split + 1)..];
        return true;
    }

    public bool TryGet(string connectionId, out string sessionId, out string role)
    {
        var value = redis.GetDatabase().StringGet(ConnectionKey(connectionId));
        if (!value.HasValue)
        {
            sessionId = string.Empty;
            role = string.Empty;
            return false;
        }
        var text = (string)value!;
        var split = text.IndexOf('|');
        if (split < 0)
        {
            sessionId = string.Empty;
            role = string.Empty;
            return false;
        }
        sessionId = text[..split];
        role = text[(split + 1)..];
        return true;
    }

    public IReadOnlyList<string> GetConnectionsForRole(string sessionId, string role)
    {
        var db = redis.GetDatabase();
        var roleKey = (RedisKey)RoleKey(sessionId, role);
        var connections = db.SetMembers(roleKey);
        var active = new List<string>(connections.Length);
        foreach (var connection in connections)
        {
            var id = (string)connection!;
            if (TryGet(id, out var foundSession, out var foundRole) &&
                foundSession == sessionId && foundRole == role)
                active.Add(id);
            else
                db.SetRemove(roleKey, connection);
        }
        if (active.Count == 0)
            db.KeyDelete(roleKey);
        return active;
    }
}
