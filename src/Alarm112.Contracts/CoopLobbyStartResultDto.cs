namespace Alarm112.Contracts;

/// <summary>
/// Wynik startu lobby coop: lobby z obsada oraz snapshot sesji, ktora powstala
/// dla wszystkich zajetych rol. Braki obsady domykaja boty (AGENTS.md pkt 8).
/// </summary>
public sealed record CoopLobbyStartResultDto(
    LobbyDto Lobby,
    SessionSnapshotDto Session);