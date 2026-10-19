using System.Collections.Concurrent;
using Alarm112.Application.Interfaces;

namespace Alarm112.Infrastructure.Networking;

/// <summary>
/// In-memory implementacja <see cref="IConnectionRegistry"/> oparta na ConcurrentDictionary.
/// Bezpieczna wielowątkowo — rejestrować jako Singleton w DI.
/// </summary>
public sealed class InMemoryConnectionRegistry : IConnectionRegistry
{
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromSeconds(30);
    // connectionId → (sessionId, role)
    private readonly ConcurrentDictionary<string, (string SessionId, string Role, DateTimeOffset ExpiresAt)> _connections = new();

    public void Register(string connectionId, string sessionId, string role) =>
        _connections[connectionId] = (sessionId, role, DateTimeOffset.UtcNow.Add(LeaseDuration));

    public bool Refresh(string connectionId, string sessionId, string role)
    {
        while (_connections.TryGetValue(connectionId, out var entry))
        {
            if (entry.SessionId != sessionId || entry.Role != role)
                return false;
            if (_connections.TryUpdate(connectionId,
                    (entry.SessionId, entry.Role, DateTimeOffset.UtcNow.Add(LeaseDuration)), entry))
                return true;
        }
        return false;
    }

    public bool Unregister(string connectionId, out string sessionId, out string role)
    {
        if (_connections.TryRemove(connectionId, out var entry))
        {
            sessionId = entry.SessionId;
            role      = entry.Role;
            return true;
        }
        sessionId = string.Empty;
        role      = string.Empty;
        return false;
    }

    public bool TryGet(string connectionId, out string sessionId, out string role)
    {
        if (_connections.TryGetValue(connectionId, out var entry) && entry.ExpiresAt > DateTimeOffset.UtcNow)
        {
            sessionId = entry.SessionId;
            role      = entry.Role;
            return true;
        }
        sessionId = string.Empty;
        role      = string.Empty;
        return false;
    }

    public IReadOnlyList<string> GetConnectionsForRole(string sessionId, string role) =>
        _connections
            .Where(kv => kv.Value.ExpiresAt > DateTimeOffset.UtcNow && kv.Value.SessionId == sessionId && kv.Value.Role == role)
            .Select(kv => kv.Key)
            .ToList();
}
