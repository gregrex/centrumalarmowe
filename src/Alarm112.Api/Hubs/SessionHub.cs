namespace Alarm112.Api.Hubs;

using Alarm112.Application.Interfaces;
using Alarm112.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

/// <summary>
/// Real-time session hub.
/// When RequireAuth=true the hub requires an authenticated user (JWT Bearer).
/// In development (RequireAuth=false) the [Authorize] policy allows all via the permissive default policy.
/// </summary>
[Authorize]
public sealed class SessionHub : Hub
{
    private static readonly System.Text.RegularExpressions.Regex SessionIdRegex =
        new(@"^[a-zA-Z0-9\-_]{1,128}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    private readonly ISessionService _sessionService;
    private readonly IConnectionRegistry _registry;

    public SessionHub(ISessionService sessionService, IConnectionRegistry registry)
    {
        _sessionService = sessionService;
        _registry = registry;
    }

    public async Task JoinSession(string sessionId)
    {
        if (!IsValidSessionId(sessionId))
        {
            await Clients.Caller.SendAsync("session.error",
                new { code = "invalid_session_id", message = "SessionId contains invalid characters." });
            return;
        }
        await Groups.AddToGroupAsync(Context.ConnectionId, sessionId);
        await Clients.Caller.SendAsync("session.joined", sessionId);
    }

    /// <summary>
    /// Rejestruje gracza pod daną rolą w sesji i odpowiada bot-takeover-release
    /// jeśli ta rola była obsadzona przez bota. Klient powinien wywołać ClaimRole
    /// natychmiast po JoinSession, podając swoją rolę.
    /// </summary>
    public async Task ClaimRole(string sessionId, string role)
    {
        if (!IsValidSessionId(sessionId))
        {
            await Clients.Caller.SendAsync("session.error",
                new { code = "invalid_session_id", message = "SessionId contains invalid characters." });
            return;
        }

        var occupantId = Context.UserIdentifier ?? Context.ConnectionId;
        _registry.Register(Context.ConnectionId, sessionId, role);

        await _sessionService.HandlePlayerReconnectAsync(sessionId, role, occupantId, Context.ConnectionAborted);

        await Clients.Caller.SendAsync("session.role.claimed", new { sessionId, role, occupantId });
        await Clients.Group(sessionId).SendAsync("session.envelope",
            new RealtimeEnvelopeDto(
                Guid.NewGuid().ToString("N"),
                sessionId,
                "session.player.joined",
                DateTimeOffset.UtcNow,
                role,
                "claim_role",
                "1.0",
                new { sessionId, role, occupantId }));
    }

    public async Task LeaveSession(string sessionId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, sessionId);
        await Clients.Caller.SendAsync("session.left", sessionId);
    }

    public Task Heartbeat(string sessionId, string role)
    {
        return Clients.Caller.SendAsync("session.heartbeat.ack", new { sessionId, role, utc = DateTimeOffset.UtcNow });
    }

    /// <summary>
    /// Accepts a player action from the Stride client over WebSocket.
    /// Processes via ISessionService and broadcasts the result envelope to the session group.
    /// Idempotent: duplicate CorrelationId results are returned to caller only (no broadcast).
    /// </summary>
    public async Task PlayerAction(SessionActionDto action)
    {
        if (!IsValidSessionId(action.SessionId))
        {
            await Clients.Caller.SendAsync("session.error",
                new { code = "invalid_session_id", message = "SessionId contains invalid characters." });
            return;
        }

        var result = await _sessionService.ApplyActionAsync(action.SessionId, action, default);

        if (!result.Success)
        {
            await Clients.Caller.SendAsync("session.action.rejected",
                new { action.CorrelationId, resultCode = "rejected", result.Message });
            return;
        }

        if (result.Duplicate)
        {
            await Clients.Caller.SendAsync("session.action.ack",
                new { action.CorrelationId, duplicate = true });
            return;
        }

        var envelope = new RealtimeEnvelopeDto(
            Guid.NewGuid().ToString("N"),
            action.SessionId,
            "session.snapshot.delta",
            DateTimeOffset.UtcNow,
            action.Role,
            action.ActionType,
            "1.0",
            new { action.SessionId, actionType = action.ActionType, action.CorrelationId });

        await Clients.Group(action.SessionId).SendAsync("session.envelope", envelope);
        await Clients.Caller.SendAsync("session.action.ack",
            new { action.CorrelationId, duplicate = false });
    }

    /// <summary>
    /// Wywoływany automatycznie przez SignalR po rozłączeniu gracza.
    /// Aktywuje bot-takeover dla roli zarejestrowanej w <see cref="IConnectionRegistry"/>.
    /// </summary>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (_registry.Unregister(Context.ConnectionId, out var sessionId, out var role)
            && !string.IsNullOrEmpty(sessionId))
        {
            // Sprawdź czy ktoś inny jeszcze trzyma tę samą rolę w tej sesji
            var stillConnected = _registry.GetConnectionsForRole(sessionId, role);
            if (stillConnected.Count == 0)
            {
                await _sessionService.HandlePlayerDisconnectAsync(sessionId, role, default);

                await Clients.Group(sessionId).SendAsync("session.envelope",
                    new RealtimeEnvelopeDto(
                        Guid.NewGuid().ToString("N"),
                        sessionId,
                        "session.player.disconnected",
                        DateTimeOffset.UtcNow,
                        role,
                        "disconnect",
                        "1.0",
                        new { sessionId, role, botTakeover = true }));
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    private static bool IsValidSessionId(string? id) =>
        !string.IsNullOrWhiteSpace(id) && SessionIdRegex.IsMatch(id);
}
