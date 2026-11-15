using Alarm112.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

namespace Alarm112.Web;

/// <summary>
/// Realtime adapter for the shared session hub used by the web vertical slice.
/// The API snapshot remains authoritative; envelopes are a low-latency signal to refresh it.
/// </summary>
public sealed class SessionHubClient(HttpClient http, ILogger<SessionHubClient> logger, PlayerAuthState auth) : IAsyncDisposable
{
    private HubConnection? connection;
    private string? sessionId;
    private string? role;
    private CancellationTokenSource? heartbeatCancellation;
    private Task? heartbeatTask;
    private bool roleClaimed;

    public bool IsConnected => connection?.State == HubConnectionState.Connected;

    public event Func<Task>? SnapshotInvalidated;
    public event Action<bool>? ConnectionStateChanged;

    public async Task ConnectAsync(string newSessionId, string newRole, CancellationToken cancellationToken = default)
    {
        await DisconnectAsync();

        sessionId = newSessionId;
        role = newRole;
        var hubUri = new Uri(http.BaseAddress ?? throw new InvalidOperationException("API base address is not configured."), "hubs/session");

        connection = new HubConnectionBuilder()
            .WithUrl(hubUri,
            options => options.AccessTokenProvider = () => Task.FromResult<string?>(auth.AccessToken))
            .WithAutomaticReconnect(new[]
            {
                TimeSpan.Zero,
                TimeSpan.FromSeconds(2),
                TimeSpan.FromSeconds(5),
                TimeSpan.FromSeconds(15)
            })
            .Build();

        connection.On<RealtimeEnvelopeDto>("session.envelope", OnEnvelopeAsync);
        connection.Reconnecting += OnReconnectingAsync;
        connection.Reconnected += OnReconnectedAsync;
        connection.Closed += OnClosedAsync;

        await connection.StartAsync(cancellationToken);
        await JoinAndClaimAsync(cancellationToken);
        heartbeatCancellation = new CancellationTokenSource();
        heartbeatTask = RunHeartbeatLoopAsync(heartbeatCancellation.Token);
        NotifyConnectionState(true);
    }

    public async Task DisconnectAsync()
    {
        var current = connection;
        connection = null;
        sessionId = null;
        role = null;
        roleClaimed = false;

        var heartbeatStop = heartbeatCancellation;
        var heartbeatWorker = heartbeatTask;
        heartbeatCancellation = null;
        heartbeatTask = null;
        heartbeatStop?.Cancel();
        if (heartbeatWorker is not null)
        {
            try
            {
                await heartbeatWorker;
            }
            catch (OperationCanceledException)
            {
                // Disconnect requested; the heartbeat loop has stopped.
            }
        }
        heartbeatStop?.Dispose();

        if (current is not null)
        {
            try
            {
                await current.StopAsync();
                await current.DisposeAsync();
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "Session hub disconnect failed; the connection is already being discarded.");
            }
        }

        NotifyConnectionState(false);
    }

    public async ValueTask DisposeAsync() => await DisconnectAsync();

    private async Task JoinAndClaimAsync(CancellationToken cancellationToken)
    {
        if (connection is null || sessionId is null || role is null)
            return;

        await connection.InvokeAsync("JoinSession", sessionId, cancellationToken);
        var claimed = await connection.InvokeAsync<bool>("ClaimRole", sessionId, role, cancellationToken);
        if (!claimed)
            throw new InvalidOperationException("The server rejected the requested session role.");
        roleClaimed = true;
    }

    private async Task RunHeartbeatLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            var current = connection;
            var currentSessionId = sessionId;
            var currentRole = role;
            if (current?.State != HubConnectionState.Connected ||
                currentSessionId is null || currentRole is null || !roleClaimed)
                continue;

            try
            {
                await current.InvokeAsync("Heartbeat", currentSessionId, currentRole, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "Session heartbeat failed for {SessionId}.", currentSessionId);
            }
        }
    }

    private async Task OnReconnectedAsync(string? _)
    {
        try
        {
            roleClaimed = false;
            await JoinAndClaimAsync(CancellationToken.None);
            NotifyConnectionState(true);
            await InvalidateSnapshotAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Session hub reconnect handshake failed for {SessionId}.", sessionId);
            NotifyConnectionState(false);
        }
    }

    private Task OnReconnectingAsync(Exception? _)
    {
        roleClaimed = false;
        NotifyConnectionState(false);
        return Task.CompletedTask;
    }

    private Task OnClosedAsync(Exception? exception)
    {
        if (exception is not null)
            logger.LogWarning(exception, "Session hub closed for {SessionId}; automatic reconnect was exhausted.", sessionId);
        NotifyConnectionState(false);
        return Task.CompletedTask;
    }

    private Task OnEnvelopeAsync(RealtimeEnvelopeDto _)
        => InvalidateSnapshotAsync();

    private async Task InvalidateSnapshotAsync()
    {
        var handler = SnapshotInvalidated;
        if (handler is not null)
            await handler.Invoke();
    }

    private void NotifyConnectionState(bool connected)
        => ConnectionStateChanged?.Invoke(connected);
}
