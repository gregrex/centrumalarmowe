namespace Alarm112.Contracts;

/// <summary>
/// Stan lobby coop. WaitingForPlayers pozwala dolaczac graczy, InMatch blokuje dolaczenia
/// i oznacza, ze sesja zostala utworzona (docs/network/06, docs/ui/30).
/// </summary>
public static class LobbyStates
{
    public const string WaitingForPlayers = "WaitingForPlayers";
    public const string ReadyCheck = "ReadyCheck";
    public const string InMatch = "InMatch";
}