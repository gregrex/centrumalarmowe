using System.Collections.Concurrent;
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
    [DataMember(25)] public string PlayerDisplayName = "Gracz";  // nazwa w rosterze lobby (1-48 znakow)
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
            await TickCoopLobbyAsync();
            TickSharedActions();
            TickBotFills();
            TickDispatch();
            TickIntake();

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
        _lastSharedActionPullAt = DateTimeOffset.MinValue;
        Interlocked.Exchange(ref _sharedActionPullNow, 0);
        _botFill.Reset();
        _activeEvents.Reset();
        _lastBotFillPullAt = DateTimeOffset.MinValue;
        Interlocked.Exchange(ref _botFillPullNow, 0);
        _dispatch.Reset();
        _lastSessionIncidents = null;
        _lastDispatchPullAt = DateTimeOffset.MinValue;
        Interlocked.Exchange(ref _dispatchPullNow, 0);
        _intake.Reset();
        _lastIntakePullAt = DateTimeOffset.MinValue;
        Interlocked.Exchange(ref _intakePullNow, 0);
        SetState(ClientSessionState.InLobby);
    }

    // ── Lobby coop: kolejka zadan + presence (docs/implementation/60, 61) ───────────
    // Lobby autoryzuje serwer (POST /api/v1/lobbies, .../ready, .../heartbeat, .../start).
    // Menedzer jest tylko operatorem HTTP: watki tla wrzucaja odpowiedzi do kolejki, a
    // petla Execute() aplikuje je w watku gry i podaje dalej do MenuFlowController,
    // ktory pozostaje jedynym modelem widoku lobby (rg: MenuFlowController.CoopLobby).

    private readonly ConcurrentQueue<LobbyDto?> _lobbySnapshots = new();
    private readonly ConcurrentQueue<CoopLobbyStartResultDto> _lobbyStarts = new();
    private int _lobbyPending;
    private DateTimeOffset _lastLobbyPollAt = DateTimeOffset.MinValue;
    private DateTimeOffset _lastLobbyHeartbeatAt = DateTimeOffset.MinValue;

    /// <summary>Id/kod aktywnego lobby; serwer jest autorytetem rosteru i stanu.</summary>
    public string? CoopLobbyId { get; private set; }
    public string? CoopLobbyCode { get; private set; }
    public bool IsCoopLobbyOpen => !string.IsNullOrWhiteSpace(CoopLobbyId);

    /// <summary>True while a lobby request is still in flight; the HUD dims repeated taps.</summary>
    public bool IsCoopLobbyBusy => Volatile.Read(ref _lobbyPending) > 0;

    /// <summary>Snapshot lobby for the menu view. Raised only on the game thread.</summary>
    public event Action<LobbyDto?>? OnLobbyChanged;

    /// <summary>Host tworzy lobby i zajmuje role z inspektora; kod wraca snapshotem.</summary>
    public void RequestCreateCoopLobby()
    {
        if (_network == null || IsCoopLobbyOpen) return;
        QueueLobbyRequest(() => _network.CreateLobbyAsync(RoleType, PlayerDisplayName, PlayerId), "create");
    }

    /// <summary>Gosc dolacza sie kodem; UI tel nie ma jeszcze pola tekstowego (ograniczenie MVP).</summary>
    public void RequestJoinCoopLobby(string lobbyCode, string? role = null)
    {
        if (_network == null || IsCoopLobbyOpen || string.IsNullOrWhiteSpace(lobbyCode)) return;
        QueueLobbyRequest(
            () => _network.JoinLobbyAsync(lobbyCode, PlayerId, PlayerDisplayName, role ?? RoleType),
            "join");
    }

    /// <summary>Flaga gotowki gracza; serwer przelicza WaitingForPlayers / ReadyCheck.</summary>
    public void RequestCoopLobbyReady(bool isReady)
    {
        if (_network == null || !IsCoopLobbyOpen) return;
        var key = CoopLobbyCode ?? CoopLobbyId!;
        QueueLobbyRequest(() => _network.SetLobbyReadyAsync(key, PlayerId, isReady), "ready");
    }

    /// <summary>Host startuje sesje; dolaczenie do huba nastepuje w watku gry po starcie.</summary>
    public void RequestStartCoopLobby()
    {
        if (_network == null || string.IsNullOrWhiteSpace(CoopLobbyCode)) return;
        var code = CoopLobbyCode!;
        Interlocked.Increment(ref _lobbyPending);
        _ = Task.Run(async () =>
        {
            try
            {
                var started = await _network.StartLobbyAsync(code);
                if (started is not null) _lobbyStarts.Enqueue(started);
            }
            catch (OperationCanceledException)
            {
                // shutdown lub cancel - sesja pozostaje do nastepnego polla
            }
            catch (Exception ex)
            {
                Log.Warning($"lobby start failed: {ex.Message}");
            }
            finally
            {
                Interlocked.Decrement(ref _lobbyPending);
            }
        });
    }

    /// <summary>Opuszczenie lobby; null w kolejce = wyczysc widok, nawet gdy HTTP zwolni role bezcialowo.</summary>
    public void RequestLeaveCoopLobby()
    {
        if (_network == null || string.IsNullOrWhiteSpace(CoopLobbyId)) return;
        var id = CoopLobbyId!;
        Interlocked.Increment(ref _lobbyPending);
        _ = Task.Run(async () =>
        {
            try
            {
                await _network.LeaveLobbyAsync(id, PlayerId);
            }
            catch (OperationCanceledException)
            {
                // shutdown lub cancel
            }
            catch (Exception ex)
            {
                Log.Warning($"lobby leave failed: {ex.Message}");
            }
            finally
            {
                _lobbySnapshots.Enqueue(null);
                Interlocked.Decrement(ref _lobbyPending);
            }
        });
    }

    /// <summary>HTTP na watku tla; wynik trafia do kolejki, aby model widoku mutowal wylacznie watek gry.</summary>
    private void QueueLobbyRequest(Func<Task<LobbyDto?>> request, string label)
    {
        Interlocked.Increment(ref _lobbyPending);
        _ = Task.Run(async () =>
        {
            try
            {
                var lobby = await request();
                if (lobby is not null) _lobbySnapshots.Enqueue(lobby);
            }
            catch (OperationCanceledException)
            {
                // shutdown lub cancel
            }
            catch (Exception ex)
            {
                Log.Warning($"lobby {label} failed: {ex.Message}");
            }
            finally
            {
                Interlocked.Decrement(ref _lobbyPending);
            }
        });
    }

    /// <summary>
    /// Tick lobby w watku gry: drazenie odpowiedzi, potem poll rosteru i heartbeat presence
    /// w tempie z CoopLobbyRefreshPolicy (2 s / 15 s < okno reconnectu serwera).
    /// </summary>
    private async Task TickCoopLobbyAsync()
    {
        while (_lobbySnapshots.TryDequeue(out var lobby))
        {
            if (lobby is null)
            {
                CoopLobbyId = null;
                CoopLobbyCode = null;
                OnLobbyChanged?.Invoke(null);
                continue;
            }

            CoopLobbyId = lobby.LobbyId;
            CoopLobbyCode = lobby.LobbyCode;
            OnLobbyChanged?.Invoke(lobby);
        }

        while (_lobbyStarts.TryDequeue(out var started))
        {
            if (started.Lobby is not null)
            {
                CoopLobbyId = started.Lobby.LobbyId;
                CoopLobbyCode = started.Lobby.LobbyCode;
                OnLobbyChanged?.Invoke(started.Lobby);
            }

            if (started.Session is { } session) await JoinSessionAsync(session.SessionId);
        }

        if (_network == null || !IsCoopLobbyOpen || IsCoopLobbyBusy) return;
        var now = DateTimeOffset.UtcNow;
        var key = CoopLobbyCode ?? CoopLobbyId!;
        if (CoopLobbyRefreshPolicy.ShouldPoll((now - _lastLobbyPollAt).TotalSeconds, lobbyActive: true))
        {
            _lastLobbyPollAt = now;
            QueueLobbyRequest(() => _network.GetLobbyAsync(key), "poll");
        }

        if (CoopLobbyRefreshPolicy.ShouldHeartbeat((now - _lastLobbyHeartbeatAt).TotalSeconds, lobbyActive: true))
        {
            _lastLobbyHeartbeatAt = now;
            QueueLobbyRequest(() => _network.HeartbeatLobbyAsync(key, PlayerId), "heartbeat");
        }
    }

    // ── Wspólne akcje coop: kolejka potwierdzeń (docs/implementation/62_COOP_SHARED_ACTIONS.md, docs/network/08)
    //   Autorytetem jest serwer (SharedActionCoordinator): akcja jest "resolved" dopiero gdy
    //   quorum = wszystkie RequiredRoles potwierdzi. Klient trzyma tylko projekcję HUD i koryguje
    //   ją pulllem GET; rozstrzygnięcie przychodzi envelopeem "session.shared-action.*".

    private readonly CoopSharedActionModel _sharedActions = new();
    private readonly ConcurrentQueue<SharedActionQueueDto> _sharedActionSnapshots = new();
    private int _sharedActionPending;
    private int _sharedActionPullNow;
    private DateTimeOffset _lastSharedActionPullAt = DateTimeOffset.MinValue;

    // Kody wyniku wyznacza serwer (Alarm112.Application.SharedActionCoordinator); klient
    // mirroruje je jako literały, bo nie referencuje warstwy Application.
    private const string SharedCodeResolved = "shared-action.resolved";
    private const string SharedCodeConflict = "shared-action.conflict";
    private const string SharedCodeExpired = "shared-action.expired";
    private const string SharedCodeRoleNotRequired = "shared-action.role-not-required";

    /// <summary>Projekcja kolejki wspólnych akcji dla HUDu; mutuje wyłącznie wątek gry.</summary>
    public CoopSharedActionModel SharedActions => _sharedActions;

    /// <summary>True gdy request/ACK/pull jest w drodze; HUD tłumi ponowne dotknięcia.</summary>
    public bool IsSharedActionBusy => Volatile.Read(ref _sharedActionPending) > 0;

    /// <summary>Zmiana kolejki wspólnych akcji; podnoszona wyłącznie w wątku gry.</summary>
    public event Action? OnSharedActionsChanged;

    /// <summary>Inicjator otwiera wspólną akcję; quorum musi zawierać rolę inną niż własna.</summary>
    public void RequestSharedAction(string actionType, string incidentId, IReadOnlyList<string>? requiredRoles = null)
    {
        if (_network is null || string.IsNullOrWhiteSpace(SessionId))
            return;
        var sid = SessionId!;
        var request = _sharedActions.BuildRequest(actionType, incidentId, RoleType, requiredRoles);
        if (request is null)
        {
            OnSystemAlert?.Invoke(_sharedActions.IsOpenForIncident(incidentId)
                ? "Wspólna akcja dla tego zgłoszenia już czeka na potwierdzenie."
                : "Ta akcja wymaga potwierdzenia drugiej roli — sam jej nie zamkniesz.");
            return;
        }
        QueueSharedActionSubmit(sid, request, "submit");
    }

    /// <summary>ACK akcji oczekującej na rolę tego gracza; ten sam SharedActionId = idempotentne retry.</summary>
    public void AckSharedAction(string sharedActionId)
    {
        if (_network is null || string.IsNullOrWhiteSpace(SessionId))
            return;
        var sid = SessionId!;
        var view = _sharedActions.Items.FirstOrDefault(item =>
            string.Equals(item.SharedActionId, sharedActionId, StringComparison.Ordinal));
        var ack = _sharedActions.BuildAck(view, RoleType);
        if (ack is null)
        {
            OnSystemAlert?.Invoke("Tej akcji nie możesz teraz potwierdzić.");
            return;
        }
        QueueSharedActionSubmit(sid, ack, "ack");
    }

    /// <summary>Serwerowa kolejka → projekcja HUD. Wołane wyłącznie w wątku gry.</summary>
    public void ApplySharedActionQueue(SharedActionQueueDto? queue)
    {
        _sharedActions.Apply(queue, RoleType);
        OnSharedActionsChanged?.Invoke();
    }

    /// <summary>POST na wątku tła; sukces wymusza szybką korektę pulllem (stan i tak niesie envelope).</summary>
    private void QueueSharedActionSubmit(string sessionId, SharedActionDto action, string label)
    {
        Interlocked.Increment(ref _sharedActionPending);
        _ = Task.Run(async () =>
        {
            try
            {
                var ack = await _network!.SubmitSharedActionAsync(sessionId, action);
                if (ack is not null)
                    Interlocked.Exchange(ref _sharedActionPullNow, 1);
            }
            catch (OperationCanceledException)
            {
                // shutdown lub cancel - kolejka serwera zostaje nietknięta
            }
            catch (Exception ex)
            {
                Log.Warning($"shared action {label} failed: {ex.Message}");
            }
            finally
            {
                Interlocked.Decrement(ref _sharedActionPending);
            }
        });
    }

    /// <summary>Pull korekty na wątku tła; snapshot aplikuje wyłącznie wątek gry.</summary>
    private void QueueSharedActionPoll(string sessionId)
    {
        Interlocked.Increment(ref _sharedActionPending);
        _ = Task.Run(async () =>
        {
            try
            {
                var queue = await _network!.GetSharedActionQueueAsync(sessionId);
                if (queue is not null)
                    _sharedActionSnapshots.Enqueue(queue);
            }
            catch (OperationCanceledException)
            {
                // shutdown lub cancel
            }
            catch (Exception ex)
            {
                Log.Warning($"shared actions poll failed: {ex.Message}");
            }
            finally
            {
                Interlocked.Decrement(ref _sharedActionPending);
            }
        });
    }

    /// <summary>
    /// Tick kolejki wspólnych akcji w wątku gry: najpierw aplikuje odebrane snapshoty, potem
    /// pilnuje kadencji pulla (4 s; korekta 0,5 s po envelope lub własnym ACK).
    /// </summary>
    private void TickSharedActions()
    {
        while (_sharedActionSnapshots.TryDequeue(out var queue))
            ApplySharedActionQueue(queue);

        if (_network is null || _roundWire is null || string.IsNullOrWhiteSpace(SessionId))
            return;
        if (IsSharedActionBusy)
            return;

        var elapsed = (DateTimeOffset.UtcNow - _lastSharedActionPullAt).TotalSeconds;
        if (Volatile.Read(ref _sharedActionPullNow) == 1)
        {
            if (elapsed < CoopSharedActionRefreshPolicy.EnvelopeCorrectionSeconds)
                return;
            Interlocked.Exchange(ref _sharedActionPullNow, 0);
        }
        else if (!CoopSharedActionRefreshPolicy.ShouldPoll(elapsed, roundActive: true))
        {
            return;
        }

        _lastSharedActionPullAt = DateTimeOffset.UtcNow;
        QueueSharedActionPoll(SessionId!);
    }
    // ── Uzupełnienie botsów w trakcie dyżuru: badge BOT, powód, audyt akcji AI, wskazówka stabilizacji
    //   (docs/ai/06 reg.1-5, docs/implementation/63_BOT_FILL_CLIENT.md).
    //   Autorytetem jest serwer (SessionPresenceReaper + BotDirector) - on decyduje KIEDY bot przejmuje rolę.
    //   Klient projektuje tę decyzję z rosteru GET /sessions/{id} (RoleSlotDto) i audytu GET /bot-activity/{id};
    //   envelope "session.player.*" / "session.snapshot.delta" tylko przyspiesza korektę (0,5 s).

    // ── Rail aktywnych zdarzen w HUD: projekcja otwartych zgloszen z tego samego snapshotu ─
    //   (docs/ui/00 "Panel aktywnych zdarzen", docs/implementation/64_ACTIVE_EVENTS_PANEL.md).
    //   Autorytet: serwer - IncidentDto w GET /sessions/{id} oraz drut round.state (IncidentSlaPolicy).
    //   Klient nie tworzy i nie zamyka zdarzen; ActiveEventsBoard tylko układa rail wg pilnosci.

    private readonly ActiveEventsBoard _activeEvents = new();

    /// <summary>Progi SLA na kliencie: defaulty MVP + progi przejęte drutem (AdoptFromWire).</summary>
    private ActiveEventThresholds _activeEventThresholds = new();

    /// <summary>Rail aktywnych zdarzen dla renderu HUD; stan mutuje wylacznie watek gry.</summary>
    public ActiveEventsBoard ActiveEvents => _activeEvents;

    /// <summary>Projekcja zgloszen ze snapshotu sesji. Wolane wylacznie w watku gry.</summary>
    public void ApplyActiveEvents(SessionSnapshotDto? snapshot)
    {
        if (snapshot is null)
            return;
        // Licznik liczymy od zegara klienta miedzy pullami (rezerwa); autorytetem progu jest drut serwera.
        _lastSessionIncidents = snapshot.Incidents;
        _activeEvents.Apply(snapshot.Incidents, _activeEventThresholds, DateTimeOffset.UtcNow);
    }


    // ── Panel dyspozycji w trakcie dyżuru: selekcja jednostki, celu i akcji (docs/ui/00 "Panel
    //   dyspozycji", docs/implementation/65_DISPATCH_PANEL.md).
    //   Autorytetem jest serwer (DispatchActionService): weryfikuje stan sesji, cooldowny i idempotencje.
    //   Klient nie dubluje regul serwera - sklada request (lustrzane DTO), liczy lokalne odliczanie
    //   cooldownu (UX) i projektuje skutek z GET /dispatcher-status/{id} oraz drutu envelope.

    private readonly DispatchPanelModel _dispatch = new();

    /// <summary>Panel dyspozycji dla renderu HUD; stan mutuje wylacznie watek gry.</summary>
    public DispatchPanelModel Dispatch => _dispatch;

    /// <summary>Autor akcji: gracz w roli, ktora serwer autoryzuje (AllowedValues w DispatchActionDto).</summary>
    public string DispatchActorId { get; set; } = "client-local";

    private readonly ConcurrentQueue<DispatcherUnitCooldownsDto?> _dispatcherStatuses = new();
    private readonly ConcurrentQueue<DispatchActionResultDto?> _dispatchResults = new();
    private int _dispatchPending;
    private int _dispatchPullNow;
    private DateTimeOffset _lastDispatchPullAt = DateTimeOffset.MinValue;

    /// <summary>True gdy pull statusu jednostek lub akcja dyspozytora jest w drodze.</summary>
    public bool IsDispatchBusy => Volatile.Read(ref _dispatchPending) > 0;

    /// <summary>Status jednostek z serwera → rail "JEDNOSTKI". Wołane wyłacznie w wątku gry.</summary>
    public void ApplyDispatcherStatus(DispatcherUnitCooldownsDto? status)
    {
        // null = pull nie dotarl: zachowujemy ostatnia kadre, ale nie kasujemy celow z migawki sesji.
        _dispatch.Apply(status, _lastSessionIncidents);
    }

    /// <summary>Skutek akcji (odpowiedz POST lub drut envelope) → komunikat HUD + lokalny cooldown.</summary>
    public void ApplyDispatchResult(DispatchActionResultDto? result)
    {
        if (result is null)
            return;
        _dispatch.ApplyResult(result);
        if (!result.Duplicate)
            OnSystemAlert?.Invoke(_dispatch.DetailText);
    }

    /// <summary>Wysyla polecenie dyspozytora na wątku tła; wynik aplikuje wyłącznie wątek gry.</summary>
    public void RequestDispatchAction(DispatchActionKind kind)
    {
        if (_network is null || string.IsNullOrWhiteSpace(SessionId))
            return;
        var request = _dispatch.BuildRequest(SessionId, DispatchActorId, RoleType, kind);
        if (request is null)
        {
            OnSystemAlert?.Invoke(_dispatch.DetailText);
            return;
        }

        Interlocked.Increment(ref _dispatchPending);
        var sessionId = SessionId;
        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _network.SubmitDispatchActionAsync(sessionId, request);
                if (result is not null)
                    _dispatchResults.Enqueue(result);
            }
            catch (OperationCanceledException)
            {
                // shutdown lub cancel - panel zostaje w ostatnio znanym stanie
            }
            catch (Exception ex)
            {
                Log.Warning($"dispatch action submit failed: {ex.Message}");
            }
            finally
            {
                Interlocked.Decrement(ref _dispatchPending);
            }
        });
    }

    /// <summary>Pull korekty statusu jednostek na wątku tła; aplikuje wyłącznie wątek gry.</summary>
    private void QueueDispatchPoll(string sessionId)
    {
        Interlocked.Increment(ref _dispatchPending);
        _ = Task.Run(async () =>
        {
            try
            {
                var status = await _network!.GetDispatcherStatusAsync(sessionId);
                _dispatcherStatuses.Enqueue(status);
            }
            catch (OperationCanceledException)
            {
                // shutdown lub cancel - projekcja zostaje w ostatnio znanym stanie
            }
            catch (Exception ex)
            {
                Log.Warning($"dispatcher status poll failed: {ex.Message}");
            }
            finally
            {
                Interlocked.Decrement(ref _dispatchPending);
            }
        });
    }

    /// <summary>
    /// Tick panelu dyspozycji w wątku gry: najpierw aplikuje odebrany status i skutki akcji, potem
    /// pilnuje kadencji pulla (5 s; korekta 0,5 s gdy przyszło potwierdzenie akcji lub delta stanu).
    /// </summary>
    private void TickDispatch()
    {
        while (_dispatcherStatuses.TryDequeue(out var status))
            ApplyDispatcherStatus(status);
        while (_dispatchResults.TryDequeue(out var result))
            ApplyDispatchResult(result);

        if (_network is null || _roundWire is null || string.IsNullOrWhiteSpace(SessionId))
            return;
        if (IsDispatchBusy)
            return;

        _dispatch.Tick(DateTimeOffset.UtcNow);

        var elapsed = (DateTimeOffset.UtcNow - _lastDispatchPullAt).TotalSeconds;
        if (Volatile.Read(ref _dispatchPullNow) == 1)
        {
            if (elapsed < DispatchRefreshPolicy.EnvelopeCorrectionSeconds)
                return;
            Interlocked.Exchange(ref _dispatchPullNow, 0);
        }
        else if (!DispatchRefreshPolicy.ShouldPoll(elapsed, sessionJoined: true))
        {
            return;
        }

        _lastDispatchPullAt = DateTimeOffset.UtcNow;
        QueueDispatchPoll(SessionId!);
    }


    // ── Panel zgloszen operatora w trakcie dyzuru: selekcja zgloszenia i eskalacja (docs/ui/00
    //   "Panel zgloszen", docs/implementation/66_OPERATOR_INTAKE_PANEL.md).
    //   Autorytetem jest serwer (SessionService.ApplyEscalation): weryfikuje stan sesji, istnienie
    //   zgloszenia i idempotencje po CorrelationId. Klient nie dubluje regul serwera - sklada
    //   request (lustrzane DTO), liczy lokalny sekundnik do eskalacji (UX) i projektuje skutek z
    //   GET /operator-intake/{id} oraz drutu envelope.
    private readonly OperatorIntakePanelModel _intake = new();

    /// <summary>Panel zgloszen dla renderu HUD; stan mutuje wylacznie watek gry.</summary>
    public OperatorIntakePanelModel Intake => _intake;

    /// <summary>Autor eskalacji: gracz w roli CallOperator, ktorej serwer nie odmawia w tej akcji.</summary>
    public string IntakeActorId { get; set; } = "client-local";

    private readonly ConcurrentQueue<OperatorIntakeStateDto?> _intakeStates = new();
    private readonly ConcurrentQueue<SessionActionResultDto?> _intakeResults = new();
    private int _intakePending;
    private int _intakePullNow;
    private DateTimeOffset _lastIntakePullAt = DateTimeOffset.MinValue;

    /// <summary>True gdy pull migawki operatora lub akcja eskalacji jest w drodze.</summary>
    public bool IsIntakeBusy => Volatile.Read(ref _intakePending) > 0;

    /// <summary>Migawka zgloszen z serwera -> rail "ZGLOSZEN". Wołane wyłącznie w wątku gry.</summary>
    public void ApplyOperatorIntake(OperatorIntakeStateDto? state)
    {
        // null = pull nie dotarl: ostatnia kadra zostaje na ekranie, zeby rail nie gasl przy bledzie HTTP.
        _intake.Apply(state);
    }

    /// <summary>Skutek eskalacji (odpowiedz POST) -> komunikat HUD + przestawienie stanu karty.</summary>
    public void ApplyIntakeResult(SessionActionResultDto? result)
    {
        if (result is null)
            return;
        _intake.ApplyResult(result);
        if (!result.Duplicate)
            OnSystemAlert?.Invoke(_intake.DetailText);
    }

    /// <summary>Wysyla eskalacje na watku tla; wynik aplikuje wylacznie watek gry.</summary>
    public void RequestIntakeAction(IntakeActionKind kind)
    {
        if (_network is null || string.IsNullOrWhiteSpace(SessionId))
            return;
        var request = _intake.BuildRequest(SessionId, IntakeActorId, RoleType, kind);
        if (request is null)
        {
            OnSystemAlert?.Invoke(_intake.DetailText);
            return;
        }

        Interlocked.Increment(ref _intakePending);
        var sessionId = SessionId;
        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _network.SubmitSessionActionAsync(sessionId, request);
                if (result is not null)
                    _intakeResults.Enqueue(result);
            }
            catch (OperationCanceledException)
            {
                // shutdown lub cancel - panel zostaje w ostatnio znanym stanie
            }
            catch (Exception ex)
            {
                Log.Warning($"intake action submit failed: {ex.Message}");
            }
            finally
            {
                Interlocked.Decrement(ref _intakePending);
            }
        });
    }

    /// <summary>Pull korekty migawki operatora na watku tla; aplikuje wylacznie watek gry.</summary>
    private void QueueIntakePoll(string sessionId)
    {
        Interlocked.Increment(ref _intakePending);
        _ = Task.Run(async () =>
        {
            try
            {
                var state = await _network!.GetOperatorIntakeAsync(sessionId);
                _intakeStates.Enqueue(state);
            }
            catch (OperationCanceledException)
            {
                // shutdown lub cancel - projekcja zostaje w ostatnio znanym stanie
            }
            catch (Exception ex)
            {
                Log.Warning($"operator intake poll failed: {ex.Message}");
            }
            finally
            {
                Interlocked.Decrement(ref _intakePending);
            }
        });
    }

    /// <summary>
    /// Tick panelu zgloszen w watku gry: najpierw aplikuje odebrana migawke i skutki eskalacji, potem
    /// pilnuje kadencji pulla (7 s; korekta 0,5 s gdy przyszla delta stanu sesji).
    /// </summary>
    private void TickIntake()
    {
        while (_intakeStates.TryDequeue(out var state))
            ApplyOperatorIntake(state);
        while (_intakeResults.TryDequeue(out var result))
            ApplyIntakeResult(result);

        if (_network is null || _roundWire is null || string.IsNullOrWhiteSpace(SessionId))
            return;
        if (IsIntakeBusy)
            return;

        _intake.Tick(DateTimeOffset.UtcNow);

        var elapsed = (DateTimeOffset.UtcNow - _lastIntakePullAt).TotalSeconds;
        if (Volatile.Read(ref _intakePullNow) == 1)
        {
            if (elapsed < OperatorIntakeRefreshPolicy.EnvelopeCorrectionSeconds)
                return;
            Interlocked.Exchange(ref _intakePullNow, 0);
        }
        else if (!OperatorIntakeRefreshPolicy.ShouldPoll(elapsed, sessionJoined: true))
        {
            return;
        }

        _lastIntakePullAt = DateTimeOffset.UtcNow;
        QueueIntakePoll(SessionId!);
    }

    /// <summary>Ostatnie zgloszenia z migawki sesji - cel akcji panelu dyspozycji (ten sam snapshot).</summary>
    private IReadOnlyCollection<IncidentDto>? _lastSessionIncidents;
    private readonly ConcurrentQueue<SessionSnapshotDto> _botRosterSnapshots = new();
    private readonly ConcurrentQueue<BotActivityFeedDto> _botActivitySnapshots = new();
    private int _botFillPending;
    private int _botFillPullNow;
    private DateTimeOffset _lastBotFillPullAt = DateTimeOffset.MinValue;

    /// <summary>True gdy pull rosteru lub audytu akcji AI jest w drodze.</summary>
    public bool IsBotFillBusy => Volatile.Read(ref _botFillPending) > 0;

    /// <summary>Roster sesji → projekcja przejęć BOT. Wołane wyłącznie w wątku gry.</summary>
    public void ApplyBotRoster(SessionSnapshotDto? snapshot)
    {
        if (snapshot is null)
            return;
        var at = snapshot.LastUpdatedAt == default ? DateTimeOffset.UtcNow : snapshot.LastUpdatedAt;
        foreach (var change in _botFill.ApplyRoleSlots(snapshot.Roles, at))
        {
            OnBotFillChanged?.Invoke(change.Activated ? change.Fill : null);
            OnSystemAlert?.Invoke(change.Activated
                ? $"Rola {change.Role} trafiła pod opiekę AI (BOT)."
                : $"Gracz odzyskał rolę {change.Role} — bot zwolnił stanowisko.");
        }
    }

    /// <summary>Serwerowy audyt akcji AI → lokalna historia (docs/ai/06 reg.4). Wołane w wątku gry.</summary>
    public void ApplyBotActivity(BotActivityFeedDto? feed)
    {
        if (feed is null)
            return;
        _botFill.MergeServerHistory(feed.Entries);
    }

    /// <summary>Pull korekty na wątku tła; roster i audyt aplikuje wyłącznie wątek gry.</summary>
    private void QueueBotFillPoll(string sessionId)
    {
        Interlocked.Increment(ref _botFillPending);
        _ = Task.Run(async () =>
        {
            try
            {
                var snapshot = await _network!.GetSessionSnapshotAsync(sessionId);
                if (snapshot is not null)
                    _botRosterSnapshots.Enqueue(snapshot);
                var feed = await _network.GetBotActivityAsync(sessionId);
                if (feed is not null)
                    _botActivitySnapshots.Enqueue(feed);
            }
            catch (OperationCanceledException)
            {
                // shutdown lub cancel - projekcja zostaje w ostatnio znanym stanie
            }
            catch (Exception ex)
            {
                Log.Warning($"bot fill poll failed: {ex.Message}");
            }
            finally
            {
                Interlocked.Decrement(ref _botFillPending);
            }
        });
    }

    /// <summary>
    /// Tick przejęć BOT w wątku gry: najpierw aplikuje odebrane roster i audyt, potem pilnuje kadencji
    /// pulla (6 s; korekta 0,5 s gdy przyszedł envelope o graczu albo delta stanu dyżuru).
    /// </summary>
    private void TickBotFills()
    {
        while (_botRosterSnapshots.TryDequeue(out var snapshot))
        {
            ApplyBotRoster(snapshot);
            ApplyActiveEvents(snapshot);
        }
        while (_botActivitySnapshots.TryDequeue(out var feed))
            ApplyBotActivity(feed);

        if (_network is null || _roundWire is null || string.IsNullOrWhiteSpace(SessionId))
            return;
        if (IsBotFillBusy)
            return;

        var elapsed = (DateTimeOffset.UtcNow - _lastBotFillPullAt).TotalSeconds;
        if (Volatile.Read(ref _botFillPullNow) == 1)
        {
            if (elapsed < BotFillRefreshPolicy.EnvelopeCorrectionSeconds)
                return;
            Interlocked.Exchange(ref _botFillPullNow, 0);
        }
        else if (!BotFillRefreshPolicy.ShouldPoll(elapsed, roundActive: true))
        {
            return;
        }

        _lastBotFillPullAt = DateTimeOffset.UtcNow;
        QueueBotFillPoll(SessionId!);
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
        // Prog SLA z drutu (serwer) przejmujemy atomowo: immutable record, wiec watek gry odczyta
        // spójna wartosc przy nastepnej projekcji raila. Sam rail przeliczamy tylko w watku gry.
        _activeEventThresholds = _activeEventThresholds.AdoptFromWire(dto.SlaSeverity, dto.SlaSeconds);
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
            report.BotTakeovers, ReportMetricValue(report, SlaBreachesMetricId),
            report.BestMoment, report.BiggestRisk);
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
                Interlocked.Exchange(ref _botFillPullNow, 1);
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
                Interlocked.Exchange(ref _botFillPullNow, 1);
                break;
            }

            case "session.snapshot.delta":
            {
                // Serwer sygnalizuje te delte po kazdej akcji sesji (POST /sessions/{id}/actions).
                // Eskalacja trafia do panelu zgloszen, wiec dodatkowo podnosimy komunikat kierunkowy.
                var deltaAction = ReadString(envelope.Payload, "action") ?? string.Empty;
                if (string.Equals(deltaAction, "escalate", StringComparison.OrdinalIgnoreCase))
                    OnSystemAlert?.Invoke("Zgloszenie eskalowane - przekazane dalej do dyspozytora.");
                OnSystemAlert?.Invoke("Stan dyżuru został zaktualizowany.");
                Interlocked.Exchange(ref _botFillPullNow, 1);
                Interlocked.Exchange(ref _dispatchPullNow, 1);
                Interlocked.Exchange(ref _intakePullNow, 1);
                break;
            }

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

            case "session.shared-action.pending":
            case "session.shared-action.resolved":
            case "session.shared-action.rejected":
            case "session.shared-action.expired":
            {
                var outcome = ReadString(envelope.Payload, "resultCode") ?? string.Empty;
                OnSystemAlert?.Invoke(outcome switch
                {
                    SharedCodeResolved => "Wspólna akcja zatwierdzona: cały zespół potwierdził.",
                    SharedCodeConflict => "Konflikt: to zgłoszenie już ma inną wspólną akcję w toku.",
                    SharedCodeRoleNotRequired => "Twoja rola nie wchodzi w skład tej wspólnej akcji.",
                    SharedCodeExpired => "Wspólna akcja wygasła — zabrakło potwierdzenia roli.",
                    _ => "Wspólna akcja czeka na potwierdzenie drugiej roli.",
                });
                Interlocked.Exchange(ref _sharedActionPullNow, 1);
                break;
            }

            case "session.dispatch-action.result":
            {
                var dispatchCode = ReadString(envelope.Payload, "resultCode") ?? string.Empty;
                OnSystemAlert?.Invoke(dispatchCode switch
                {
                    "ok" => "Polecenie dyspozytora przyjete przez serwer.",
                    "cooldown_active" => "Jednostka jest w cooldownie — odczekaj do odblokowania.",
                    "unit_busy" => "Jednostka jest zajeta — wybierz inna lub zmien cel.",
                    "incident_closed" => "Zgłoszenie jest juz zamknięte — cel wyleciał z raila.",
                    _ => "Serwer odrzucil polecenie dyspozytora.",
                });
                Interlocked.Exchange(ref _dispatchPullNow, 1);
                break;
            }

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
