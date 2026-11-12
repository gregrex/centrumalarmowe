using Microsoft.AspNetCore.SignalR.Client;
using Alarm112.Contracts;
using Microsoft.Extensions.Logging;
using Stride.Core;
using Stride.Engine;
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
    [DataMember(40)] public string TelemetryUrl = "https://api.centrumalarmowe.gbcom.pl/api/telemetry/events";
    [DataMember(50)] public string ClientBuildId = "client-dev";
    [DataMember(60)] public bool TelemetryConsentGranted = false;
    [DataMember(70)] public string? ApiBaseUrl;   // optional; derived from HubUrl (.../hubs/session -> .../api)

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
    /// <summary>Pull stanu rundy (GET /api/sessions/{id}/round-state). Null gdy niedostepne.</summary>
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

    /// <summary>Pull raportu/oceny (GET /api/sessions/{id}/report). Null gdy niedostepne.</summary>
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

    /// <summary>Pull geometrii mapy miasta (GET /api/city-map). Null gdy niedostepne.</summary>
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

    /// <summary>Pull mapy runtime (GET /api/playable-runtime-map/demo?missionId=). Null gdy niedostepne.</summary>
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
    private string ResolveApiBase()
    {
        if (!string.IsNullOrWhiteSpace(ApiBaseUrl))
            return ApiBaseUrl.TrimEnd('/');
        if (Uri.TryCreate(HubUrl, UriKind.Absolute, out var uri))
        {
            var path = uri.AbsolutePath;
            var hubs = path.IndexOf("/hubs/", StringComparison.OrdinalIgnoreCase);
            var apiPath = hubs >= 0 ? path.Substring(0, hubs).TrimEnd('/') + "/api" : "/api";
            return $"{uri.Scheme}://{uri.Authority}{apiPath}";
        }
        return "/api";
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
