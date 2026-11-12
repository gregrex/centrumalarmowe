using Alarm112.Game.Scripts.Network;
using Alarm112.Game.Scripts.UI;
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
    [DataMember(40)] public float RoundPollSeconds = 2f;  // tempo pull /round-state + /report (lifecycle = PULL)
    [DataMember(45)] public float RoundStateFallbackSeconds = (float)RoundPullPlanner.RoundStateFallbackSeconds;  // PULL fallback gdy brak pusha round.state (s)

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
    public event Action<BotFill?>? OnBotFillChanged;   // badge/audit for HUD (docs/ai/06)

    // ── Private ───────────────────────────────────────────────────────────────
    private SessionNetworkClient? _network;
    private readonly List<IncidentEntry> _incidents = new();
    private readonly Dictionary<string, string> _playerRoles = new();
    private readonly BotFillTracker _botFill = new();
    private readonly ObjectiveTracker _objectives = new();
    // Progi balansu fallbacku klienta z data/config/round_grading.json (liveops); brak pliku = defaults MVP.
    private readonly RoundFlowModel _round = new(RoundBalanceRules.LoadOrDefault());
    private RoundWireBridge? _roundWire;
    private readonly CriticalIncidentClock _criticalClock = new();
    private readonly RuntimeMapPresentation _runtimeMap = new();
    private DateTimeOffset _nextRoundPullAt;
    private DateTimeOffset _lastRoundStateAt;
    private bool _reportPulled;

    /// <summary>Reflects bot takeover state for HUD badges and bot-action history (docs/ai/06).</summary>
    public BotFillTracker BotFill => _botFill;

    /// <summary>Cele misji + strumien zdarzen dla HUD (docs/ui/39,44). Napeinianie feedu = pkt integracji.</summary>
    public ObjectiveTracker Objectives => _objectives;

    /// <summary>Petla "1 pelny dyzur" (docs/gameplay/18,31; docs/ui/47,51,54). Faza napedzana session.state.changed; gate z raportu = pkt integracji.</summary>
    public RoundFlowModel Round => _round;

    /// <summary>Prezentacja mapy runtime: piny i trasy projektowane wylacznie z geometrii miasta.</summary>
    public RuntimeMapPresentation RuntimeMap => _runtimeMap;

    /// <summary>Id misji dla pulla mapy runtime; null = demo domyslne serwera. Pkt integracji flow misji.</summary>
    public string? RuntimeMissionId { get; set; }

    /// <summary>Cisnienie miasta (0-100) i band: autorytet serwera, klient tylko prezentuje.</summary>
    public int CityPressure => _roundWire?.CityPressure ?? 0;

    public string CityPressureBand => _roundWire?.PressureBand ?? "pressure.stable";

    /// <summary>SLA najpilniejszego otwartego zgloszenia: liczy serwer (IncidentSlaPolicy), drut tylko przenosi.</summary>
    public int? SlaSecondsRemaining => _roundWire?.SlaSecondsRemaining;

    public string? SlaSeverity => _roundWire?.SlaSeverity;

    public bool SlaOverdue => _roundWire?.SlaOverdue == true;

    /// <summary>Liczba naruszen SLA w dyzurze (serwer, docs/implementation/53); zasilaja HUD i przyszly raport.</summary>
    public int SlaBreaches => _roundWire?.SlaBreaches ?? 0;

    /// <summary>
    /// SLA po terminie: najpierw autorytet serwera, a rezerwa CriticalIncidentClock tylko gdy drut milczy
    /// (offline / reconnect / starszy snapshot bez pol SLA). docs/implementation/52.
    /// </summary>
    public bool CriticalIncidentOverdue
    {
        get
        {
            var wire = _roundWire;
            return wire is not null && wire.HasSla ? wire.SlaOverdue : _criticalClock.IsOverdue(DateTime.UtcNow);
        }
    }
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

        _roundWire = new RoundWireBridge(_round, _objectives);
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
        _network.OnRoundState += HandleRoundStatePush;

        // Envelopy przychodza na schedulerze; dodatkowo pull autorytatywnego stanu rundy
        // (lifecycle nie ma envelope w katalogu — PULL GET /round-state + /report).
        _reportPulled = false;
        _nextRoundPullAt = DateTimeOffset.MinValue;
        _lastRoundStateAt = DateTimeOffset.MinValue;
        await Script.NextFrame();
        while (!CancellationToken.IsCancellationRequested)
        {
            await Script.NextFrame();

            if (_network?.IsConnected == true && SessionId is { } sid &&
                DateTimeOffset.UtcNow >= _nextRoundPullAt)
            {
                _nextRoundPullAt = DateTimeOffset.UtcNow.AddSeconds(Math.Clamp(RoundPollSeconds, 1f, 10f));
                try
                {
                    // Push round.state (serwer nadaje co ~3s) = primary. PULL /round-state = fallback
                    // gdy brak swiezego pusha (bootstrap po dolaczeniu, reconnect, utrata grupy).
                    if (RoundPullPlanner.ShouldPullRoundState(_lastRoundStateAt, DateTimeOffset.UtcNow, RoundStateFallbackSeconds))
                        await PullRoundSnapshotAsync(sid);
                    if (RoundPullPlanner.ShouldPullReport(_roundWire?.Phase, _reportPulled))
                        await PullRoundReportAsync(sid);                    // Mapa runtime: geometria miasta (raz) + encje z drutu (co poll) = jedno zrodlo pozycji.
                    await PullRuntimeMapAsync(sid);
                }
                catch (OperationCanceledException)
                {
                    // shutdown lub timeout — nastepna proba w kolejnym oknie
                }
            }
        }
    }

    public async Task JoinSessionAsync(string sessionId)
    {
        if (_network == null) return;
        SessionId = sessionId;
        await _network.JoinSessionAsync(sessionId);
        await _network.ClaimRoleAsync(sessionId, RoleType);
        _reportPulled = false;
        _nextRoundPullAt = DateTimeOffset.MinValue;
        _lastRoundStateAt = DateTimeOffset.MinValue;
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

    // ── Server-authoritative round bridge (RoundStateDto / SessionReportDto) ──
    /// <summary>Odzwierciedla probe stanu rundy (pull /round-state) w lokalnej petli + feedzie.</summary>
    public RoundPhase? ApplyRoundState(RoundStateDto dto)
    {
        if (_roundWire is null || dto is null) return null;
        _lastRoundStateAt = DateTimeOffset.UtcNow;
        var snap = new RoundWireSnapshot(dto.RoundId, dto.Tick, dto.ElapsedSeconds, dto.Phase,
            dto.ActiveHumanPlayers, dto.ActiveBotPlayers, dto.OpenIncidents, dto.SharedActionsPending,
            dto.SharedActionsAwaitingAck, dto.CityPressure, dto.CityPressureBand,
            dto.SlaIncidentId, dto.SlaSeverity, dto.SlaSeconds, dto.SlaSecondsRemaining, dto.SlaOverdue, dto.SlaBreaches);
        _criticalClock.AdoptServerSla(dto.SlaSeconds);
        _roundWire.ApplyRoundState(snap, DateTime.UtcNow);
        return _round.Phase;
    }

    /// <summary>Push round.state (SignalR) = primary; odswieza lokalna petle natychmiast (bez czekania na PULL).</summary>
    private void HandleRoundStatePush(RoundStateDto dto) => ApplyRoundState(dto);

    /// <summary>Zamyka runde ocena z raportu (pull /report).</summary>
    public RoundGrade? ApplyReport(SessionReportDto report)
    {
        if (_roundWire is null || report is null) return null;
        var wire = new RoundReportWire(report.Grade, report.PressurePeak, report.Metrics?.Count ?? 0,
            report.BotTakeovers, ReportMetricValue(report, SlaBreachesMetricId));
        return _roundWire.ApplyReport(wire, DateTime.UtcNow);
    }

    /// <summary>Metryka raportu z licznikiem trwalych naruszen SLA (serwer: SessionReportGrader, docs/implementation/53).</summary>
    public const string SlaBreachesMetricId = "metric.incidents.sla_breaches";

    /// <summary>Licznik z metryk /report; brak metryki albo niecyfrowa wartosc => 0 (serwer bez pol v60).</summary>
    private static int ReportMetricValue(SessionReportDto report, string metricId)
    {
        if (report.Metrics is null)
        {
            return 0;
        }

        foreach (var metric in report.Metrics)
        {
            if (metric is not null && metric.MetricId == metricId && int.TryParse(metric.Value, out var value))
            {
                return value < 0 ? 0 : value;
            }
        }

        return 0;
    }

    /// <summary>Pull + zastosowanie stanu rundy (GET /round-state -> ApplyRoundState).</summary>
    public async Task PullRoundSnapshotAsync(string sessionId)
    {
        if (_network is null) return;
        var dto = await _network.GetRoundStateAsync(sessionId, CancellationToken);
        if (dto is not null) ApplyRoundState(dto);
    }

    /// <summary>Pull + zamkniecie rundy raportem (GET /report -> ApplyReport).</summary>
    public async Task PullRoundReportAsync(string sessionId)
    {
        if (_network is null || _reportPulled) return;
        var report = await _network.GetSessionReportAsync(sessionId, CancellationToken);
        if (report is null) return;
        if (ApplyReport(report) is not null) _reportPulled = true;
    }
    /// <summary>
    /// Pull prezentacji mapy: geometria z GET /city-map (jedno zrodlo wspolrzednych, pobierana raz
    /// i ponawiana az do sukcesu) oraz encje z GET /playable-runtime-map/demo w kazdym oknie polla.
    /// Brak odpowiedzi = brak zmian; klient nigdy nie tworzy wlasnych wezlow ani wspolrzednych.
    /// </summary>
    public async Task PullRuntimeMapAsync(string sessionId)
    {
        if (_network is null) return;
        if (!_runtimeMap.HasGeometry)
        {
            var geometry = await _network.GetCityMapAsync(CancellationToken);
            if (geometry is not null)
                _runtimeMap.SetGeometry(geometry);
        }

        var runtime = await _network.GetRuntimeMapAsync(RuntimeMissionId, CancellationToken);
        if (runtime is not null)
            _runtimeMap.SetRuntime(runtime);
    }

    // ── Envelope router ───────────────────────────────────────────────────────

    private void HandleEnvelope(SessionEnvelopeDto envelope)
    {
        switch (envelope.MessageType)
        {
            case "session.state.changed":
            case "session.state_changed": // compatibility with older preview servers
                var toState = ReadString(envelope.Payload, "toState") ?? ReadString(envelope.Payload, "state");
                if (MapSessionState(toState) is { } s)
                    SetState(s);
                break;

            case "session.player.disconnected":
            {
                var dRole = ReadString(envelope.Payload, "role");
                var takeover = envelope.Payload.TryGetProperty("botTakeover", out var bt) &&
                    bt.ValueKind == JsonValueKind.True;
                if (string.IsNullOrEmpty(dRole))
                {
                    OnSystemAlert?.Invoke("Gracz rozłączył się — bot przejmuje jego rolę.");
                }
                else if (takeover)
                {
                    var fill = _botFill.OnPlayerDisconnected(dRole!, BotFillReason.Disconnect, null, envelope.IssuedAtUtc);
                    OnBotFillChanged?.Invoke(fill);
                    OnSystemAlert?.Invoke($"Rola {dRole} przejęta przez bota (BOT).");
                }
                else
                {
                    OnSystemAlert?.Invoke("Gracz rozłączył się — trwają przygotowania do przejęcia.");
                }
                break;
            }

            case "session.player.joined":
            {
                var jRole = ReadString(envelope.Payload, "role");
                if (!string.IsNullOrEmpty(jRole) && _botFill.IsBotControlled(jRole!))
                {
                    _botFill.OnPlayerRejoined(jRole!);
                    OnBotFillChanged?.Invoke(null);
                    OnSystemAlert?.Invoke($"Gracz odzyskał rolę {jRole} — bot zwolnił stanowisko.");
                }
                else
                {
                    OnSystemAlert?.Invoke("Gracz dołączył do dyżuru.");
                }
                break;
            }

            case "session.snapshot.delta":
                OnSystemAlert?.Invoke("Stan dyżuru został zaktualizowany.");
                break;

            case "incident.created":
                var inc = envelope.Payload.Deserialize<IncidentEntry>();
                if (inc != null)
                {
                    _incidents.Add(inc);
                    _criticalClock.Track(inc.Id, inc.Priority, DateTime.UtcNow);
                    OnIncidentAdded?.Invoke(inc);
                }
                break;

            case "incident.resolved":
                var id = envelope.Payload.GetProperty("incidentId").GetString() ?? "";
                _incidents.RemoveAll(i => i.Id == id);
                _criticalClock.Close(id);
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

    private static string? ReadString(JsonElement payload, string property)
    {
        if (payload.ValueKind == JsonValueKind.Object &&
            payload.TryGetProperty(property, out var value) &&
            value.ValueKind == JsonValueKind.String)
        {
            return value.GetString();
        }
        return null;
    }

    private static ClientSessionState? MapSessionState(string? state) => state switch
    {
        "Draft" => ClientSessionState.Idle,
        "Lobby" => ClientSessionState.InLobby,
        "Countdown" => ClientSessionState.Countdown,
        "Active" => ClientSessionState.Active,
        "Recovery" => ClientSessionState.Recovery,
        "Summary" => ClientSessionState.Summary,
        "Archived" => ClientSessionState.Archived,
        _ => null,
    };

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
    string? Zone,
    string Status);
