using Alarm112.Application.Interfaces;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Tworzy i zwraca lobby gry. W obecnej implementacji lobby jest statyczne (demo/vertical-slice).
/// Docelowo lobby będzie przechowywane w <see cref="ISessionStore"/> i obsługiwać wielu graczy.
/// </summary>
public sealed class LobbyService : ILobbyService
{
    /// <summary>Tworzy statyczne demo-lobby z jednym graczem i trzema botami.</summary>
    /// <param name="cancellationToken">Token anulowania operacji.</param>
    /// <returns>DTO lobby gotowe do wysyłki do klienta Stride.</returns>
    public Task<LobbyDto> CreateDemoLobbyAsync(CancellationToken cancellationToken)
    {
        var lobby = Build("LOBBY-DEMO");
        return Task.FromResult(lobby);
    }

    /// <summary>Zwraca lobby dla podanego identyfikatora. W vertical-slice zwraca dane statyczne.</summary>
    /// <param name="lobbyId">Unikalny identyfikator lobby.</param>
    /// <param name="cancellationToken">Token anulowania operacji.</param>
    /// <returns>DTO lobby z listą graczy i aktualnym statusem.</returns>
    public Task<LobbyDto> GetLobbyAsync(string lobbyId, CancellationToken cancellationToken)
    {
        var lobby = Build(lobbyId);
        return Task.FromResult(lobby);
    }

    private static LobbyDto Build(string lobbyId)
    {
        IReadOnlyCollection<LobbyPlayerDto> players =
        [
            new("player.local", "Gracz lokalny", "role.operator", false, true, true),
            new("bot.dispatcher", "BOT Dispatcher", "role.dispatcher", true, true, true),
            new("bot.coordinator", "BOT Coordinator", "role.coordinator", true, true, true),
            new("bot.crisis", "BOT Crisis", "role.crisis_officer", true, true, true)
        ];

        return new LobbyDto(
            lobbyId,
            "112ABC",
            "WaitingForPlayers",
            "scenario.verticalslice.quickplay",
            players,
            true);
    }
}
