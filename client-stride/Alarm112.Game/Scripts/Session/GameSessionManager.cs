using Alarm112.Game.Scripts.Network;
using Alarm112.Contracts;
using System.Text.Json;
using Stride.Core;
using Stride.Engine;

namespace Alarm112.Game.Scripts.Session;

/// <summary>
/// Central session state machine for the client side.
/// Listens to SessionNetworkClient envelopes and distributes state to UI scripts.
/// Attach once to the GameManager entity in the root scene.
/// </summary>
[DataContract("GameSessionManager")]
[ComponentCategory("112 - Session")]
public class GameSessionManager : AsyncScript
{
    // ── Inspector ─────────────────────────────────────────────────────────────
    /// <summary>Reference to the network client entity (wire in editor).</summary>
    [DataMember(10)] public Entity? NetworkClientEntity;
    [DataMember(20)] public string PlayerId = "player_1";
    [DataMember(30)] public string RoleType = "CallOperator";   // CallOperator | Dispatcher | OperationsCoordinator | CrisisOfficer

    // ── Public state ─────────────────────────────────────────────────────────
    public ClientSessionState State { get; private set; } = ClientSessionState.Idle;
    public string? SessionId { get; private set; }
    public IReadOnlyList<IncidentEntry> ActiveIncidents => _incidents;
    public IReadOnlyDictionary<string, string> PlayerRoles => _playerRoles;
    public bool IsConnected => _network?.IsConnected == true;

    public event Action<ClientSessionState>? OnStateChanged;
    public event Action<IncidentEntry>? OnIncidentAdded;
    public event Action<string>? OnIncidentResolved;
    public event Action<string>? OnSystemAlert;      // toast/HUD alert
    public event Action<bool>? OnConnectionChanged;

    // ── Private ───────────────────────────────────────────────────────────────
    private SessionNetworkClient? _network;
    private readonly List<IncidentEntry> _incidents = new();
    private readonly Dictionary<string, string> _playerRoles = new();

    public override async Task Execute()
    {
        _network = NetworkClientEntity?.Get<SessionNetworkClient>()
            ?? Entity.Scene.Entities
                .Select(e => e.Get<SessionNetworkClient>())
                .FirstOrDefault(c => c != null);

        if (_network == null)
        {
            Log.Error("GameSessionManager: SessionNetworkClient not found.");
            return;
        }

        _network.OnEnvelope += HandleEnvelope;
        _network.OnDisconnected += () =>
        {
            OnConnectionChanged?.Invoke(false);
            OnSystemAlert?.Invoke("Połączenie przerwane…");
        };
        _network.OnConnected += () =>
        {
            OnConnectionChanged?.Invoke(true);
            OnSystemAlert?.Invoke("Połączono z serwerem.");
        };
        _network.OnSessionError += message => OnSystemAlert?.Invoke(message);

        // Wait indefinitely — envelopes arrive on the game thread scheduler
        await Script.NextFrame();
        while (!CancellationToken.IsCancellationRequested)
            await Script.NextFrame();
    }

    public async Task JoinSessionAsync(string sessionId)
    {
        if (_network == null) return;
        SessionId = sessionId;
        await _network.JoinSessionAsync(sessionId);
        await _network.ClaimRoleAsync(sessionId, RoleType);
        SetState(ClientSessionState.InLobby);
    }

    public async Task SendActionAsync(string actionType, object? data = null)
    {
        if (_network == null || SessionId == null) return;

        var dto = new SessionActionDto
        {
            SessionId = SessionId,
            ActorId = PlayerId,
            Role = RoleType,
            ActionType = actionType,
            PayloadJson = data != null ? JsonSerializer.Serialize(data) : null,
            CorrelationId = Guid.NewGuid().ToString("N")
        };

        await _network.SendActionAsync(dto);
    }

    // ── Envelope router ───────────────────────────────────────────────────────

    private void HandleEnvelope(SessionEnvelopeDto envelope)
    {
        switch (envelope.MessageType)
        {
            case "session.state.changed":
            case "session.state_changed": // compatibility with older preview servers
                var stateStr = envelope.Payload.GetProperty("state").GetString();
                if (Enum.TryParse<ClientSessionState>(stateStr, out var s))
                    SetState(s);
                break;

            case "session.player.disconnected":
                OnSystemAlert?.Invoke("Gracz rozłączył się — bot przejmuje jego rolę.");
                break;

            case "session.player.joined":
                OnSystemAlert?.Invoke("Gracz dołączył do dyżuru.");
                break;

            case "session.snapshot.delta":
                OnSystemAlert?.Invoke("Stan dyżuru został zaktualizowany.");
                break;

            case "incident.created":
                var inc = envelope.Payload.Deserialize<IncidentEntry>();
                if (inc != null)
                {
                    _incidents.Add(inc);
                    OnIncidentAdded?.Invoke(inc);
                }
                break;

            case "incident.resolved":
                var id = envelope.Payload.GetProperty("incidentId").GetString() ?? "";
                _incidents.RemoveAll(i => i.Id == id);
                OnIncidentResolved?.Invoke(id);
                break;

            case "player.role_assigned":
                var pid = envelope.Payload.GetProperty("playerId").GetString() ?? "";
                var role = envelope.Payload.GetProperty("role").GetString() ?? "";
                _playerRoles[pid] = role;
                break;

            case "session.alert":
                OnSystemAlert?.Invoke(envelope.Payload.GetProperty("message").GetString() ?? "");
                break;
        }
    }

    private void SetState(ClientSessionState newState)
    {
        if (State == newState) return;
        State = newState;
        Log.Info($"Session state → {newState}");
        OnStateChanged?.Invoke(newState);
    }
}

// ── Enums & lightweight data ──────────────────────────────────────────────────

public enum ClientSessionState
{
    Idle,
    InLobby,
    Countdown,
    Active,
    Recovery,
    Summary,
    Archived
}

public record IncidentEntry(
    string Id,
    string Category,           // Fire | Medical | Police | Rescue | Hazmat …
    string Priority,           // Critical | High | Medium | Low
    string Title,
    string Address,
    float MapX,
    float MapY,
    string Status);
