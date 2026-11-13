// Cadence of the live coop lobby: roster polling plus presence heartbeat
// (docs/implementation/61_LOBBY_READY_PRESENCE.md, docs/network/04_RECONNECT_RESUME_RULES.md).
//
// Engine-free on purpose so Alarm112.Game.UI.Tests pins the cadence without Stride, and so the
// Stride renderer, the WinForms fallback and GameSessionManager share one timing rule.
namespace Alarm112.Game.Scripts.UI;

/// <summary>
/// Pure timing policy: the client never floods the lobby endpoints. Polling keeps the roster
/// fresh, the heartbeat keeps the local player inside the server reconnect window.
/// </summary>
public static class CoopLobbyRefreshPolicy
{
    /// <summary>Roster poll step. Kept at 2 s so a joining guest appears quickly on a phone screen.</summary>
    public const double PollIntervalSeconds = 2.0;

    /// <summary>
    /// Presence heartbeat step. Must stay well below Lobby:ReconnectWindowSeconds (60 s default,
    /// 5-600 s clamp) so a foreground client is never marked disconnected.
    /// </summary>
    public const double HeartbeatIntervalSeconds = 15.0;

    public static bool ShouldPoll(double elapsedSeconds, bool lobbyActive)
        => lobbyActive && elapsedSeconds >= PollIntervalSeconds;

    public static bool ShouldHeartbeat(double elapsedSeconds, bool lobbyActive)
        => lobbyActive && elapsedSeconds >= HeartbeatIntervalSeconds;
}