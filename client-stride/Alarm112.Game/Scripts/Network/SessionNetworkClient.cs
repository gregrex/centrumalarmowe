using Microsoft.AspNetCore.SignalR.Client;
using Alarm112.Contracts;
using Microsoft.Extensions.Logging;
using Stride.Core;
using Stride.Engine;
using System.Text;
using System.Text.Json;
using System.Net.Http;
using Alarm112.Game.Scripts.Telemetry;

namespace Alarm112.Game.Scripts.Network;

/// <summary>
/// Maintains the SignalR connection to the 112 backend (/hubs/session).
/// Runs as AsyncScript so it never blocks the render thread.
/// Raises C# events that UI / session scripts subscribe to.
/// </summary>
[DataContract("SessionNetworkClient")]
[ComponentCategory("112 - Network")]
public class SessionNetworkClient : AsyncScript
{
    // ── Inspector ─────────────────────────────────────────────────────────────
    [DataMember(10)] public string HubUrl = "https://api.centrumalarmowe.gbcom.pl/hubs/session";
    [DataMember(20)] public float ReconnectDelaySeconds = 3f;
    [DataMember(30)] public bool VerboseLogging = false;
    [DataMember(40)] public string TelemetryUrl = "https://api.centrumalarmowe.gbcom.pl/api/v1/telemetry/events";
    [DataMember(50)] public string ClientBuildId = "client-dev";
    [DataMember(60)] public bool TelemetryConsentGranted = false;
    [DataMember(70)] public string? ApiBaseUrl;   // optional; derived from HubUrl (.../hubs/session -> .../api/v1)

    // ── Public events (subscribed by other scripts) ───────────────────────────
    public event Action<SessionEnvelopeDto>? OnEnvelope;
    public event Action? OnConnected;
    public event Action? OnDisconnected;
    public event Action<string>? OnSessionJoined;
    public event Action<JsonElement>? OnActionAcknowledged;
    public event Action<JsonElement>? OnActionRejected;
    public event Action<string>? OnSessionError;
    public event Action<RoundStateDto>? OnRoundState;

    public bool IsConnected => _connection?.State == HubConnectionState.Connected;
    public string? CurrentSessionId { get; private set; }

    // ── Private ───────────────────────────────────────────────────────────────
    private HubConnection? _connection;
    private ClientTelemetryClient? _telemetry;
    private readonly CancellationTokenSource _cts = new();
    private string? _claimedRole;
    private bool _roleClaimed;
    private DateTimeOffset _nextHeartbeatAt;
    private HttpClient? _http;
    private static readonly JsonSerializerOptions _pullJson = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public override async Task Execute()
    {
        _telemetry = new ClientTelemetryClient(TelemetryUrl, ClientBuildId);
        await BuildConnection();
        await ConnectWithRetry(_cts.Token);

        // Keep alive — reconnect on unexpected drops
        while (!_cts.IsCancellationRequested)
        {
            await Script.NextFrame();

            if (IsConnected && _roleClaimed && CurrentSessionId is { } sessionId && _claimedRole is { } role &&
                DateTimeOffset.UtcNow >= _nextHeartbeatAt)
            {
                _nextHeartbeatAt = DateTimeOffset.UtcNow.AddSeconds(1);
                try
                {
                    await _connection!.InvokeAsync("Heartbeat", sessionId, role, _cts.Token);
                }
                catch (OperationCanceledException) when (_cts.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Log.Warning($"Session heartbeat failed: {ex.Message}");
                }
            }

            if (_connection?.State == HubConnectionState.Disconnected)
            {
                Log.Warning("SignalR disconnected — reconnecting…");
                await Task.Delay(TimeSpan.FromSeconds(ReconnectDelaySeconds), _cts.Token);
                await ConnectWithRetry(_cts.Token);
            }
        }
    }

    // ── Public API ────────────────────────────────────────────────────────────

    public async Task JoinSessionAsync(string sessionId)
    {
        if (_connection == null || !IsConnected)
            throw new InvalidOperationException("Not connected to hub.");

        CurrentSessionId = sessionId;
        await _connection.InvokeAsync("JoinSession", sessionId, _cts.Token);
        _ = TrackAsync("client.session.joined", actionContext: "join");
        Log.Info($"Joined session {sessionId}");
    }

    public async Task ClaimRoleAsync(string sessionId, string role)
    {
        if (_connection == null || !IsConnected)
            throw new InvalidOperationException("Not connected to hub.");
        var claimed = await _connection.InvokeAsync<bool>("ClaimRole", sessionId, role, _cts.Token);
        if (!claimed)
            throw new InvalidOperationException("The server rejected the requested session role.");
        _claimedRole = role;
        _roleClaimed = true;
        _nextHeartbeatAt = DateTimeOffset.UtcNow.AddSeconds(1);
    }

    public async Task SendActionAsync(SessionActionDto action)
    {
        if (!IsConnected) return;
        await _connection!.InvokeAsync("PlayerAction", action, _cts.Token);
        _ = TrackAsync("client.action.sent", action.Role, "session", action.ActionType);
    }

    // -- Server-authoritative round pull (round lifecycle = PULL GET, brak envelope w katalogu) --
    /// <summary>Pull stanu rundy (GET /api/v1/sessions/{id}/round-state). Null gdy niedostepne.</summary>
    public async Task<RoundStateDto?> GetRoundStateAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) return null;
        var http = _http ??= new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        var url = $"{ResolveApiBase()}/sessions/{Uri.EscapeDataString(sessionId)}/round-state";
        try
        {
            using var response = await http.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                Log.Warning($"round-state pull failed: {(int)response.StatusCode} {response.ReasonPhrase}");
                return null;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<RoundStateDto>(stream, _pullJson, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Warning($"round-state pull error: {ex.Message}");
            return null;
        }
    }

    /// <summary>Pull raportu/oceny (GET /api/v1/sessions/{id}/report). Null gdy niedostepne.</summary>
    public async Task<SessionReportDto?> GetSessionReportAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) return null;
        var http = _http ??= new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        var url = $"{ResolveApiBase()}/sessions/{Uri.EscapeDataString(sessionId)}/report";
        try
        {
            using var response = await http.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                Log.Warning($"report pull failed: {(int)response.StatusCode} {response.ReasonPhrase}");
                return null;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<SessionReportDto>(stream, _pullJson, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Warning($"report pull error: {ex.Message}");
            return null;
        }
    }

    /// <summary>Pull geometrii mapy miasta (GET /api/v1/city-map). Null gdy niedostepne.</summary>
    public async Task<CityMapDto?> GetCityMapAsync(CancellationToken cancellationToken = default)
    {
        var http = _http ??= new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        var url = $"{ResolveApiBase()}/city-map";
        try
        {
            using var response = await http.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                Log.Warning($"city-map pull failed: {(int)response.StatusCode} {response.ReasonPhrase}");
                return null;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<CityMapDto>(stream, _pullJson, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Warning($"city-map pull error: {ex.Message}");
            return null;
        }
    }

    /// <summary>Pull mapy runtime (GET /api/v1/playable-runtime-map/demo?missionId=). Null gdy niedostepne.</summary>
    public async Task<PlayableRuntimeMapDto?> GetRuntimeMapAsync(string? missionId = null, CancellationToken cancellationToken = default)
    {
        var http = _http ??= new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        var query = string.IsNullOrWhiteSpace(missionId)
            ? string.Empty
            : $"?missionId={Uri.EscapeDataString(missionId)}";
        var url = $"{ResolveApiBase()}/playable-runtime-map/demo{query}";
        try
        {
            using var response = await http.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                Log.Warning($"playable-runtime-map pull failed: {(int)response.StatusCode} {response.ReasonPhrase}");
                return null;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<PlayableRuntimeMapDto>(stream, _pullJson, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Warning($"playable-runtime-map pull error: {ex.Message}");
            return null;
        }
    }
    // -- Shared coop actions: kolejka potwierdzen (docs/implementation/62_COOP_SHARED_ACTIONS.md, docs/network/08) --
    /// <summary>Pull kolejki wspolnych akcji (GET /api/v1/sessions/{id}/shared-actions). Null gdy niedostepne.</summary>
    public async Task<SharedActionQueueDto?> GetSharedActionQueueAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) return null;
        var http = _http ??= new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        var url = $"{ResolveApiBase()}/sessions/{Uri.EscapeDataString(sessionId)}/shared-actions";
        try
        {
            using var response = await http.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                Log.Warning($"shared-actions pull failed: {(int)response.StatusCode} {response.ReasonPhrase}");
                return null;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<SharedActionQueueDto>(stream, _pullJson, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Warning($"shared-actions pull error: {ex.Message}");
            return null;
        }
    }

    /// <summary>Request albo ACK wspolnej akcji (POST /api/v1/sessions/{id}/shared-actions). Ten sam
    /// SharedActionId = idempotentne retry; serwer wyznacza ACK po RequestedByRole (docs/network/08).</summary>
    public async Task<SharedActionAckDto?> SubmitSharedActionAsync(
        string sessionId,
        SharedActionDto action,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || action is null) return null;
        return await PostJsonAsync<SharedActionAckDto>(
            $"sessions/{Uri.EscapeDataString(sessionId)}/shared-actions",
            action,
            "shared-action submit",
            cancellationToken);
    }

    // ── Uzupełnienie botsów: roster sesji + audyt akcji AI (docs/ai/06, docs/implementation/63)
    //   Autorytet: GET /api/v1/sessions/{id} (Roles: HasHuman/HasBot) i GET /api/v1/bot-activity/{id}.
    //   Klient buduje z tego badge BOT, powód przejęcia i licznik akcji AI - nigdy nie odgaduje decyzji serwera.

    /// <summary>Pełny snapshot sesji (RoleSlotDto) — źródło prawdy dla badge’a BOT i wskazówki stabilizacji.</summary>
    public async Task<SessionSnapshotDto?> GetSessionSnapshotAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) return null;
        var http = _http ??= new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        try
        {
            using var response = await http.GetAsync($"{ResolveApiBase()}/sessions/{Uri.EscapeDataString(sessionId)}", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                Log.Warning($"session roster pull failed: {(int)response.StatusCode} {response.ReasonPhrase}");
                return null;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<SessionSnapshotDto>(stream, _pullJson, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Warning($"session roster pull error: {ex.Message}");
            return null;
        }
    }

    /// <summary>Audyt ostatnich akcji botów (GET /api/v1/bot-activity/{id}) — historia dla HUD i logu.</summary>
    public async Task<BotActivityFeedDto?> GetBotActivityAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) return null;
        var http = _http ??= new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        try
        {
            using var response = await http.GetAsync($"{ResolveApiBase()}/bot-activity/{Uri.EscapeDataString(sessionId)}", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                Log.Warning($"bot activity pull failed: {(int)response.StatusCode} {response.ReasonPhrase}");
                return null;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<BotActivityFeedDto>(stream, _pullJson, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Warning($"bot activity pull error: {ex.Message}");
            return null;
        }
    }

    // ── Panel dyspozycji: status jednostek + akcja (docs/implementation/65_DISPATCH_PANEL.md)
    //   Autorytet: GET /api/v1/dispatcher-status/{id} (DispatcherUnitCooldownsDto) i
    //   POST /api/v1/sessions/{id}/dispatch-action (DispatchActionService: cooldowny, idempotency,
    //   autoryzacja roli). Klient nie dubluje reguly serwera - tylko sklada request i projektuje wynik.

    /// <summary>Status jednostek z cooldownami (GET /api/v1/dispatcher-status/{id}) - rails "JEDNOSTKI".</summary>
    public async Task<DispatcherUnitCooldownsDto?> GetDispatcherStatusAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) return null;
        var http = _http ??= new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        try
        {
            using var response = await http.GetAsync($"{ResolveApiBase()}/dispatcher-status/{Uri.EscapeDataString(sessionId)}", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                Log.Warning($"dispatcher status pull failed: {(int)response.StatusCode} {response.ReasonPhrase}");
                return null;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<DispatcherUnitCooldownsDto>(stream, _pullJson, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Warning($"dispatcher status pull error: {ex.Message}");
            return null;
        }
    }

    /// <summary>Polecenie dyspozytora (POST /api/v1/sessions/{id}/dispatch-action). Ten sam
    /// CorrelationId = idempotentne retry; serwer zwraca DispatchActionResultDto i drut envelope.</summary>
    public async Task<DispatchActionResultDto?> SubmitDispatchActionAsync(
        string sessionId,
        DispatchActionDto action,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || action is null) return null;
        return await PostJsonAsync<DispatchActionResultDto>(
            $"sessions/{Uri.EscapeDataString(sessionId)}/dispatch-action",
            action,
            "dispatch-action submit",
            cancellationToken);
    }

    // ── Panel zgloszen operatora: migawka intake + akcja eskalacji
    //   (docs/implementation/66_OPERATOR_INTAKE_PANEL.md).
    //   Autorytet: GET /api/v1/operator-intake/{id} (OperationsBoardService) i
    //   POST /api/v1/sessions/{id}/actions (SessionService.ApplyEscalation: idempotentnosc,
    //   autoryzacja roli, bramka stanu sesji). Klient nie dubluje reguly serwera - tylko sklada
    //   request i projektuje wynik.

    /// <summary>Migawka zgloszen operatora (GET /api/v1/operator-intake/{id}) - rail "ZGLOSZEN".</summary>
    public async Task<OperatorIntakeStateDto?> GetOperatorIntakeAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) return null;
        var http = _http ??= new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        try
        {
            using var response = await http.GetAsync($"{ResolveApiBase()}/operator-intake/{Uri.EscapeDataString(sessionId)}", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                Log.Warning($"operator intake pull failed: {(int)response.StatusCode} {response.ReasonPhrase}");
                return null;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<OperatorIntakeStateDto>(stream, _pullJson, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Warning($"operator intake pull error: {ex.Message}");
            return null;
        }
    }

    /// <summary>Akcja sesji (POST /api/v1/sessions/{id}/actions). Ten sam CorrelationId = idempotentne
    /// retry. Odmowa ApplyEscalation wrocila jako 400 z cialem SessionActionResultDto, dlatego to
    /// body czytamy jak potwierdzenie dla gracza, a nie blad transportu.</summary>
    public async Task<SessionActionResultDto?> SubmitSessionActionAsync(
        string sessionId,
        SessionActionDto action,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || action is null) return null;
        var http = _http ??= new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        try
        {
            using var content = new StringContent(JsonSerializer.Serialize(action), Encoding.UTF8, "application/json");
            using var response = await http.PostAsync($"{ResolveApiBase()}/sessions/{Uri.EscapeDataString(sessionId)}/actions", content, cancellationToken);
            var status = (int)response.StatusCode;
            var isResultBody = response.IsSuccessStatusCode || status == 400;
            if (!isResultBody)
            {
                Log.Warning($"session action submit failed: {status} {response.ReasonPhrase}");
                return null;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var result = await JsonSerializer.DeserializeAsync<SessionActionResultDto>(stream, _pullJson, cancellationToken);
            if (result is null)
            {
                Log.Warning($"session action submit shape mismatch: {status} {response.ReasonPhrase}");
            }
            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Warning($"session action submit error: {ex.Message}");
            return null;
        }
    }

    // ── Coop lobby REST (docs/implementation/60_COOP_LOBBY_REAL.md) ──────────────────
    // Lobby autoryzuje serwer: create/join/start/leave przez POST/DELETE na kanonie
    // /api/v1/lobbies. Klient tylko projektuje otrzymany LobbyDto (CoopLobbyModel).

    /// <summary>POST /api/v1/lobbies — host zaklada lobby i dostaje 6-znakowy kod dolaczenia.</summary>
    public async Task<LobbyDto?> CreateLobbyAsync(
        string role,
        string displayName,
        string? playerId = null,
        CancellationToken cancellationToken = default)
        => await PostJsonAsync<LobbyDto>(
            "lobbies",
            new CreateCoopLobbyRequestDto { HostRole = role, HostDisplayName = displayName, HostPlayerId = playerId },
            "lobby create",
            cancellationToken);

    /// <summary>POST /api/v1/lobbies/{code}/join — gosc zajmuje wskazana role.</summary>
    public async Task<LobbyDto?> JoinLobbyAsync(
        string lobbyCode,
        string playerId,
        string displayName,
        string role,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(lobbyCode)) return null;
        return await PostJsonAsync<LobbyDto>(
            $"lobbies/{Uri.EscapeDataString(lobbyCode.Trim())}/join",
            new JoinCoopLobbyRequestDto { PlayerId = playerId, DisplayName = displayName, Role = role },
            "lobby join",
            cancellationToken);
    }

    /// <summary>GET /api/v1/lobbies/{idOrCode} — odswiezony roster lobby.</summary>
    public async Task<LobbyDto?> GetLobbyAsync(string lobbyIdOrCode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(lobbyIdOrCode)) return null;
        var http = _http ??= new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        var url = $"{ResolveApiBase()}/lobbies/{Uri.EscapeDataString(lobbyIdOrCode.Trim())}";
        try
        {
            using var response = await http.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                Log.Warning($"lobby pull failed: {(int)response.StatusCode} {response.ReasonPhrase}");
                return null;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<LobbyDto>(stream, _pullJson, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Warning($"lobby pull error: {ex.Message}");
            return null;
        }
    }

    /// <summary>POST /api/v1/lobbies/{code}/start — host startuje sesje; wolne role obsadza AI.</summary>
    public async Task<CoopLobbyStartResultDto?> StartLobbyAsync(string lobbyCode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(lobbyCode)) return null;
        return await PostJsonAsync<CoopLobbyStartResultDto>(
            $"lobbies/{Uri.EscapeDataString(lobbyCode.Trim())}/start",
            new { },
            "lobby start",
            cancellationToken);
    }

    /// <summary>POST /api/v1/lobbies/{code}/ready — flaga gotowki; serwer liczy ReadyCheck (docs/implementation/61).</summary>
    public async Task<LobbyDto?> SetLobbyReadyAsync(
        string lobbyCode,
        string playerId,
        bool isReady,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(lobbyCode) || string.IsNullOrWhiteSpace(playerId)) return null;
        return await PostJsonAsync<LobbyDto>(
            $"lobbies/{Uri.EscapeDataString(lobbyCode.Trim())}/ready",
            new LobbyReadyRequestDto { PlayerId = playerId, IsReady = isReady },
            "lobby ready",
            cancellationToken);
    }

    /// <summary>POST /api/v1/lobbies/{code}/heartbeat — utrzymuje gracza w oknie reconnectu serwera.</summary>
    public async Task<LobbyDto?> HeartbeatLobbyAsync(
        string lobbyCode,
        string playerId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(lobbyCode) || string.IsNullOrWhiteSpace(playerId)) return null;
        return await PostJsonAsync<LobbyDto>(
            $"lobbies/{Uri.EscapeDataString(lobbyCode.Trim())}/heartbeat",
            new LobbyHeartbeatRequestDto { PlayerId = playerId },
            "lobby heartbeat",
            cancellationToken);
    }

    /// <summary>DELETE /api/v1/lobbies/{lobbyId}/players/{playerId} — opuszczenie lobby (rola wrota do puli).</summary>
    public async Task<LobbyDto?> LeaveLobbyAsync(string lobbyId, string playerId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(lobbyId) || string.IsNullOrWhiteSpace(playerId)) return null;
        var http = _http ??= new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        var url = $"{ResolveApiBase()}/lobbies/{Uri.EscapeDataString(lobbyId)}/players/{Uri.EscapeDataString(playerId)}";
        try
        {
            using var response = await http.DeleteAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                Log.Warning($"lobby leave failed: {(int)response.StatusCode} {response.ReasonPhrase}");
                return null;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<LobbyDto>(stream, _pullJson, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Warning($"lobby leave error: {ex.Message}");
            return null;
        }
    }

    private async Task<T?> PostJsonAsync<T>(string path, object body, string label, CancellationToken cancellationToken)
    {
        var http = _http ??= new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        var url = $"{ResolveApiBase()}/{path}";
        try
        {
            using var content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
            using var response = await http.PostAsync(url, content, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                Log.Warning($"{label} failed: {(int)response.StatusCode} {response.ReasonPhrase}");
                return default;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<T>(stream, _pullJson, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Warning($"{label} error: {ex.Message}");
            return default;
        }
    }

    private string ResolveApiBase()
    {
        if (!string.IsNullOrWhiteSpace(ApiBaseUrl))
            return ApiBaseUrl.TrimEnd('/');
        if (Uri.TryCreate(HubUrl, UriKind.Absolute, out var uri))
        {
            var path = uri.AbsolutePath;
            var hubs = path.IndexOf("/hubs/", StringComparison.OrdinalIgnoreCase);
            // Kanon wejscia = /api/v1/<zasob>; aliasy /api i /api/v26 sa tylko dla obcych klientow
            // (docs/network/10_API_VERSIONING.md, straznik ApiClientCanonicalChannelTests).
            var apiPath = hubs >= 0 ? path.Substring(0, hubs).TrimEnd('/') + "/api/v1" : "/api/v1";
            return $"{uri.Scheme}://{uri.Authority}{apiPath}";
        }
        return "/api/v1";
    }

    /// <summary>Called by the platform consent flow after UMP/CMP has resolved.</summary>
    public void SetTelemetryConsent(bool granted) => TelemetryConsentGranted = granted;

    private Task TrackAsync(string eventName, string? role = null, string? screen = null, string? actionContext = null)
        => _telemetry?.TrackAsync(eventName, TelemetryConsentGranted, sessionId: CurrentSessionId,
            role: role, screen: screen, actionContext: actionContext) ?? Task.CompletedTask;

    // ── Setup ─────────────────────────────────────────────────────────────────

    private Task BuildConnection()
    {
        _connection = new HubConnectionBuilder()
            .WithUrl(HubUrl)
            .WithAutomaticReconnect(new[] { TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5) })
            .ConfigureLogging(logging =>
            {
                if (VerboseLogging)
                    logging.SetMinimumLevel(LogLevel.Debug);
            })
            .Build();

        _connection.On<SessionEnvelopeDto>("session.envelope", dto =>
            Script.Scheduler.Add(() => { OnEnvelope?.Invoke(dto); return Task.CompletedTask; }));

        _connection.On<JsonElement>("session.heartbeat.ack", _ =>
        { /* keep alive — no UI update needed */ });

        _connection.On<string>("session.joined", sessionId =>
            Script.Scheduler.Add(() => { OnSessionJoined?.Invoke(sessionId); return Task.CompletedTask; }));
        _connection.On<JsonElement>("session.action.ack", payload =>
            Script.Scheduler.Add(() => { OnActionAcknowledged?.Invoke(payload); return Task.CompletedTask; }));
        _connection.On<JsonElement>("session.action.rejected", payload =>
            Script.Scheduler.Add(() => { OnActionRejected?.Invoke(payload); return Task.CompletedTask; }));
        _connection.On<JsonElement>("session.error", payload =>
            Script.Scheduler.Add(() =>
            {
                var message = payload.TryGetProperty("message", out var value) ? value.GetString() : null;
                OnSessionError?.Invoke(message ?? "Błąd połączenia z sesją.");
                return Task.CompletedTask;
            }));

        _connection.On<RoundStateDto>("round.state", dto =>
            Script.Scheduler.Add(() => { OnRoundState?.Invoke(dto); return Task.CompletedTask; }));

        _connection.Reconnecting += _ =>
        {
            _roleClaimed = false;
            OnDisconnected?.Invoke();
            return Task.CompletedTask;
        };
        _connection.Closed += _ => { _roleClaimed = false; OnDisconnected?.Invoke(); return Task.CompletedTask; };
        _connection.Reconnected += async _ =>
        {
            try
            {
                await RejoinCurrentSessionAsync(_cts.Token);
                OnConnected?.Invoke();
            }
            catch (Exception ex)
            {
                Log.Warning($"Session rejoin after reconnect failed: {ex.Message}");
                OnSessionError?.Invoke("Nie udało się ponownie dołączyć do sesji.");
            }
        };

        return Task.CompletedTask;
    }

    private async Task ConnectWithRetry(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await _connection!.StartAsync(ct);
                Log.Info($"Connected to {HubUrl}");
                OnConnected?.Invoke();
                return;
            }
            catch (Exception ex)
            {
                Log.Warning($"Connection failed: {ex.Message} — retry in {ReconnectDelaySeconds}s");
                await Task.Delay(TimeSpan.FromSeconds(ReconnectDelaySeconds), ct);
            }
        }
    }

    private async Task RejoinCurrentSessionAsync(CancellationToken cancellationToken)
    {
        if (_connection?.State != HubConnectionState.Connected ||
            CurrentSessionId is not { } sessionId || _claimedRole is not { } role)
            return;

        _roleClaimed = false;
        await _connection.InvokeAsync("JoinSession", sessionId, cancellationToken);
        var claimed = await _connection.InvokeAsync<bool>("ClaimRole", sessionId, role, cancellationToken);
        if (!claimed)
            throw new InvalidOperationException("The server rejected the requested session role.");
        _roleClaimed = true;
        _nextHeartbeatAt = DateTimeOffset.UtcNow.AddSeconds(1);
    }

    public override void Cancel()
    {
        _cts.Cancel();
        _http?.Dispose();
        _telemetry?.Dispose();
        _connection?.DisposeAsync().AsTask().Wait(500);
        base.Cancel();
    }
}

// Transport view of RealtimeEnvelopeDto. Payload is JsonElement because the
// server intentionally carries role-specific anonymous payloads.
public sealed record SessionEnvelopeDto(
    string MessageType,
    JsonElement Payload,
    DateTimeOffset IssuedAtUtc);

// Projection of GET /api/v1/bot-activity/{sessionId} (HudEndpoints). Entries arrive newest-last
// from the server, so the client only de-duplicates and trims (BotFillTracker.MergeServerHistory).
public sealed record BotActivityFeedDto(
    string? SessionId,
    IReadOnlyList<BotActionLogEntry>? Entries);
