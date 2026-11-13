// Real coop lobby roster for the CoopSelect screen (docs/implementation/60_COOP_LOBBY_REAL.md).
//
// Engine-free on purpose (no Stride.Engine reference) so MenuFlowController, the Stride
// renderer, the WinForms fallback and the plain unit tests share one lobby view.
// The lobby authority is the backend (POST /api/v1/lobbies, .../join, .../start);
// this model only projects LobbyDto onto the four role slots of docs/ui/30.
using System;
using System.Collections.Generic;
using System.Linq;
using Alarm112.Contracts;

namespace Alarm112.Game.Scripts.UI;

/// <summary>One role slot projected from the live coop lobby roster (docs/ui/30).</summary>
public sealed record CoopLobbySlot(
    string RoleType,
    SlotState State,
    string Occupant,
    string BotProfile,
    bool IsHost,
    bool IsSelf,
    bool IsReady = false);

/// <summary>
/// Client view of a coop lobby: join code, host, roster, ready flags and the derived slot states.
/// Never mutates lobby state locally - every change comes from a LobbyDto response.
/// </summary>
public sealed class CoopLobbyModel
{
    private readonly List<CoopLobbySlot> _slots = new();

    public string? LobbyId { get; private set; }
    public string? LobbyCode { get; private set; }
    public string? LobbyState { get; private set; }
    public string? HostPlayerId { get; private set; }
    public string? SessionId { get; private set; }
    public string? SelfPlayerId { get; private set; }

    /// <summary>Backend flag: free roles become AI bots at start (docs/ai/06, AGENTS.md rule 8).</summary>
    public bool BotFillEnabled { get; private set; } = true;

    public IReadOnlyList<CoopLobbySlot> Slots => _slots;

    public bool HasLobby => !string.IsNullOrEmpty(LobbyId);
    public bool IsWaiting => LobbyState == LobbyStates.WaitingForPlayers;
    public bool IsReadyCheck => LobbyState == LobbyStates.ReadyCheck;
    public bool IsStarted => LobbyState == LobbyStates.InMatch;

    public bool IsHost => HasLobby
        && !string.IsNullOrEmpty(SelfPlayerId)
        && string.Equals(HostPlayerId, SelfPlayerId, StringComparison.Ordinal);

    public int HumanCount => _slots.Count(static slot => slot.State == SlotState.PlayerAssigned);
    public int ReconnectCount => _slots.Count(static slot => slot.State == SlotState.ReconnectPending);
    public bool AllRolesFilled => _slots.Count == RoleType.All.Count && _slots.All(static slot => slot.State != SlotState.Open);

    /// <summary>Ready flags only count humans; bots never block a start (docs/implementation/61).</summary>
    public int ReadyCount => _slots.Count(static slot => slot.State == SlotState.PlayerAssigned && slot.IsReady);
    public int NotReadyCount => _slots.Count(static slot => slot.State == SlotState.PlayerAssigned && !slot.IsReady);
    public bool AllHumansReady => HumanCount > 0 && NotReadyCount == 0;
    public bool SelfIsReady => _slots.FirstOrDefault(static slot => slot.IsSelf)?.IsReady ?? false;

    /// <summary>Host may start a waiting or ready lobby; the server enforces the same rule.</summary>
    public bool CanStart => IsHost && (IsWaiting || IsReadyCheck);

    /// <summary>Join code grouped for a phone screen: "K7H 2QX".</summary>
    public string JoinCodeDisplay => string.IsNullOrEmpty(LobbyCode) || LobbyCode.Length != 6
        ? LobbyCode ?? string.Empty
        : LobbyCode.Substring(0, 3) + " " + LobbyCode.Substring(3);

    public string StatusText => Describe();

    /// <summary>Projects a server lobby snapshot; keeps the previous self id when none is given.</summary>
    public void Apply(LobbyDto? lobby, string? selfPlayerId = null)
    {
        if (lobby is null)
        {
            Clear();
            return;
        }

        LobbyId = lobby.LobbyId;
        LobbyCode = lobby.LobbyCode;
        LobbyState = lobby.State;
        HostPlayerId = lobby.HostPlayerId;
        SessionId = lobby.SessionId;
        BotFillEnabled = lobby.BotFillEnabled;
        if (!string.IsNullOrWhiteSpace(selfPlayerId))
        {
            SelfPlayerId = selfPlayerId;
        }

        _slots.Clear();
        foreach (var role in RoleType.All)
        {
            var player = lobby.Players.FirstOrDefault(candidate => RoleMatches(candidate.RoleId, role));
            if (player is null)
            {
                _slots.Add(new CoopLobbySlot(role, SlotState.Open, string.Empty, string.Empty, false, false));
                continue;
            }

            var state = player.IsBot
                ? SlotState.BotAssigned
                : player.IsConnected ? SlotState.PlayerAssigned : SlotState.ReconnectPending;
            var isSelf = !string.IsNullOrEmpty(SelfPlayerId)
                && string.Equals(player.PlayerId, SelfPlayerId, StringComparison.Ordinal);
            _slots.Add(new CoopLobbySlot(
                role,
                state,
                player.DisplayName,
                player.IsBot ? RoleType.BotProfileFor(role) : string.Empty,
                string.Equals(lobby.HostPlayerId, player.PlayerId, StringComparison.Ordinal),
                isSelf,
                player.IsReady));
        }
    }

    public void Clear()
    {
        LobbyId = null;
        LobbyCode = null;
        LobbyState = null;
        HostPlayerId = null;
        SessionId = null;
        SelfPlayerId = null;
        BotFillEnabled = true;
        _slots.Clear();
    }

    /// <summary>Server role ids arrive canonically or as legacy role.* aliases (docs/network/06).</summary>
    private static bool RoleMatches(string? rawRole, string canonical)
        => RoleType.TryNormalizeRole(rawRole, out var normalized)
        && string.Equals(normalized, canonical, StringComparison.Ordinal);

    private string Describe()
    {
        if (!HasLobby)
        {
            return "COOP — utwórz lobby albo dołącz kodem.";
        }

        if (IsStarted)
        {
            return $"LOBBY {JoinCodeDisplay} — START, sesja gotowa.";
        }

        var waiting = $"LOBBY {JoinCodeDisplay} — gracze {HumanCount}/{RoleType.All.Count}.";
        if (HumanCount > 0)
        {
            waiting += $" Gotowi {ReadyCount}/{HumanCount}.";
        }

        if (ReconnectCount > 0)
        {
            waiting += " Czekamy na reconnect gracza.";
        }

        return IsHost
            ? waiting + " Udostępnij kod albo wystartuj z botami."
            : waiting + " Czekamy na start hosta.";
    }
}