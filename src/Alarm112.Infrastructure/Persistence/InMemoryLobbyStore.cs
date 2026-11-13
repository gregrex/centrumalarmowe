using Alarm112.Application.Interfaces;
using Alarm112.Contracts;
using System.Collections.Concurrent;

namespace Alarm112.Infrastructure.Persistence;

/// <summary>
/// Magazyn lobby w pamieci procesu. Lobby zyciowo krotsze niz sesja, a start meczu
/// przenosi autorytet do ISessionStore, wiec MVP nie wymaga trwalosci lobby (docs/network/06).
/// </summary>
public sealed class InMemoryLobbyStore : ILobbyStore
{
    private readonly ConcurrentDictionary<string, LobbyDto> _lobbies = new(StringComparer.Ordinal);

    public LobbyDto? FindById(string lobbyId) =>
        _lobbies.TryGetValue(lobbyId, out var lobby) ? lobby : null;

    public LobbyDto? FindByCode(string lobbyCode)
    {
        foreach (var lobby in _lobbies.Values)
        {
            if (string.Equals(lobby.LobbyCode, lobbyCode, StringComparison.OrdinalIgnoreCase))
                return lobby;
        }

        return null;
    }

    public bool CodeExists(string lobbyCode) => FindByCode(lobbyCode) is not null;

    public void Save(LobbyDto lobby) => _lobbies[lobby.LobbyId] = lobby;
}