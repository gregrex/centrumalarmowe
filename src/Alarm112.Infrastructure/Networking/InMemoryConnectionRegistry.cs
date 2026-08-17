using System.Collections.Concurrent;
using Alarm112.Application.Interfaces;

namespace Alarm112.Infrastructure.Networking;

/// <summary>
/// In-memory implementacja <see cref="IConnectionRegistry"/> oparta na ConcurrentDictionary.
/// Bezpieczna wielowątkowo — rejestrować jako Singleton w DI.
/// </summary>
public sealed class InMemoryConnectionRegistry : IConnectionRegistry
{
    // connectionId → (sessionId, role)
    private readonly ConcurrentDictionary<string, (string SessionId, string Role)> _connections = new();

    public void Register(string connectionId, string sessionId, string role) =>
        _connections[connectionId] = (sessionId, role);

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
        if (_connections.TryGetValue(connectionId, out var entry))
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
            .Where(kv => kv.Value.SessionId == sessionId && kv.Value.Role == role)
            .Select(kv => kv.Key)
            .ToList();
}
