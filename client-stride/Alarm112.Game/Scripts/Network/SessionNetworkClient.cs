using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Logging;
using Stride.Core;
using Stride.Engine;
using System.Text.Json;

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
    [DataMember(10)] public string HubUrl = "http://localhost:5080/hubs/session";
    [DataMember(20)] public float ReconnectDelaySeconds = 3f;
    [DataMember(30)] public bool VerboseLogging = false;

    // ── Public events (subscribed by other scripts) ───────────────────────────
    public event Action<SessionEnvelopeDto>? OnEnvelope;
    public event Action? OnConnected;
    public event Action? OnDisconnected;

    public bool IsConnected => _connection?.State == HubConnectionState.Connected;
    public string? CurrentSessionId { get; private set; }

    // ── Private ───────────────────────────────────────────────────────────────
    private HubConnection? _connection;
    private readonly CancellationTokenSource _cts = new();

    public override async Task Execute()
    {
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
        Log.Info($"Joined session {sessionId}");
    }

    public async Task SendActionAsync(SessionActionDto action)
    {
        if (!IsConnected) return;
        await _connection!.InvokeAsync("PlayerAction", action, _cts.Token);
    }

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
        _connection?.DisposeAsync().AsTask().Wait(500);
        base.Cancel();
    }
}

// ── Minimal DTOs mirroring Alarm112.Contracts ─────────────────────────────────
// These must be kept in sync with the backend Alarm112.Contracts project.

public record SessionEnvelopeDto(string EventType, JsonElement Payload, DateTimeOffset Timestamp);

public record SessionActionDto(
    string SessionId,
    string PlayerId,
    string RoleType,
    string ActionType,
    string ActionId,          // idempotency key (GUID)
    JsonElement? Data = null);
