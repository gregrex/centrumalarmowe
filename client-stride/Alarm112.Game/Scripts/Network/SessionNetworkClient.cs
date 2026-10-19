using Microsoft.AspNetCore.SignalR.Client;
using Alarm112.Contracts;
using Microsoft.Extensions.Logging;
using Stride.Core;
using Stride.Engine;
using System.Text.Json;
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

    // ── Public events (subscribed by other scripts) ───────────────────────────
    public event Action<SessionEnvelopeDto>? OnEnvelope;
    public event Action? OnConnected;
    public event Action? OnDisconnected;
    public event Action<string>? OnSessionJoined;
    public event Action<JsonElement>? OnActionAcknowledged;
    public event Action<JsonElement>? OnActionRejected;
    public event Action<string>? OnSessionError;

    public bool IsConnected => _connection?.State == HubConnectionState.Connected;
    public string? CurrentSessionId { get; private set; }

    // ── Private ───────────────────────────────────────────────────────────────
    private HubConnection? _connection;
    private ClientTelemetryClient? _telemetry;
    private readonly CancellationTokenSource _cts = new();

    public override async Task Execute()
    {
        _telemetry = new ClientTelemetryClient(TelemetryUrl, ClientBuildId);
        await BuildConnection();
        await ConnectWithRetry(_cts.Token);

        // Keep alive — reconnect on unexpected drops
        while (!_cts.IsCancellationRequested)
        {
            await Script.NextFrame();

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
        await _connection.InvokeAsync("ClaimRole", sessionId, role, _cts.Token);
    }

    public async Task SendActionAsync(SessionActionDto action)
    {
        if (!IsConnected) return;
        await _connection!.InvokeAsync("PlayerAction", action, _cts.Token);
        _ = TrackAsync("client.action.sent", action.Role, "session", action.ActionType);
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

        _connection.On("session.heartbeat.ack", () =>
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

        _connection.Closed += _ => { OnDisconnected?.Invoke(); return Task.CompletedTask; };
        _connection.Reconnected += _ => { OnConnected?.Invoke(); return Task.CompletedTask; };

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

    public override void Cancel()
    {
        _cts.Cancel();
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
