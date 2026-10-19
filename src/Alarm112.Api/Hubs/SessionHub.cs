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
    private const string JoinedSessionItem = "Alarm112.JoinedSession";
    private const string ClaimedRoleItem = "Alarm112.ClaimedRole";
    private static readonly HashSet<string> ValidRoles =
        ["CallOperator", "Dispatcher", "OperationsCoordinator", "CrisisOfficer"];
    private static readonly System.Text.RegularExpressions.Regex SessionIdRegex =
        new(@"^[a-zA-Z0-9\-_]{1,128}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    private readonly ISessionService _sessionService;
    private readonly IConnectionRegistry _registry;
    private readonly ISessionMembershipStore _memberships;

    public SessionHub(ISessionService sessionService, IConnectionRegistry registry, ISessionMembershipStore memberships)
    {
        _sessionService = sessionService;
        _registry = registry;
        _memberships = memberships;
    }

    public async Task JoinSession(string sessionId)
    {
        if (!IsValidSessionId(sessionId))
        {
            await Clients.Caller.SendAsync("session.error",
                new { code = "invalid_session_id", message = "SessionId contains invalid characters." });
            return;
        }
        if (_registry.TryGet(Context.ConnectionId, out var claimedSession, out _) && claimedSession != sessionId)
        {
            await SendErrorAsync("session_already_claimed", "Leave the current session before joining another one.");
            return;
        }

        // Joining alone does not subscribe the connection to session broadcasts.
        // The caller must successfully claim an authorized role first.
        Context.Items[JoinedSessionItem] = sessionId;
        await Clients.Caller.SendAsync("session.joined", sessionId);
    }

    /// <summary>
    /// Rejestruje gracza pod daną rolą w sesji i odpowiada bot-takeover-release
    /// jeśli ta rola była obsadzona przez bota. Zwraca false przy odrzuceniu claimu;
    /// klient wywołuje tę metodę po JoinSession i nie uznaje roli za aktywną bez true.
    /// </summary>
    public async Task<bool> ClaimRole(string sessionId, string role)
    {
        if (!IsValidSessionId(sessionId))
        {
            await Clients.Caller.SendAsync("session.error",
                new { code = "invalid_session_id", message = "SessionId contains invalid characters." });
            return false;
        }

        if (!ValidRoles.Contains(role))
        {
            await SendErrorAsync("invalid_role", "The requested role is not valid.");
            return false;
        }
        if (!HasJoinedSession(sessionId))
        {
            await SendErrorAsync("session_not_joined", "Join the session before claiming a role.");
            return false;
        }
        if (Context.User?.Identity?.IsAuthenticated == true && !Context.User.IsInRole(role))
        {
            await SendErrorAsync("role_not_authorized", "The authenticated account cannot claim this role.");
            return false;
        }
        var occupantId = Context.UserIdentifier;
        if (Context.User?.Identity?.IsAuthenticated == true && string.IsNullOrWhiteSpace(occupantId))
        {
            await SendErrorAsync("identity_not_authorized", "A stable authenticated subject is required to claim a session role.");
            return false;
        }
        if (_registry.TryGet(Context.ConnectionId, out var existingSession, out var existingRole) &&
            (existingSession != sessionId || existingRole != role))
        {
            await SendErrorAsync("role_already_claimed", "This connection already holds a different session role.");
            return false;
        }

        if (await _sessionService.GetSnapshotAsync(sessionId, Context.ConnectionAborted) is null)
        {
            await SendErrorAsync("session_not_found", "The requested session does not exist.");
            return false;
        }
        if (Context.User?.Identity?.IsAuthenticated == true &&
            !_memberships.IsActiveMember(sessionId, occupantId!, role))
        {
            await SendErrorAsync("session_membership_required", "Accept an invitation before claiming this role.");
            return false;
        }

        occupantId ??= Context.ConnectionId;
        if (!await _sessionService.HandlePlayerReconnectAsync(sessionId, role, occupantId, Context.ConnectionAborted))
        {
            await SendErrorAsync("role_occupied", "The requested role is held by another player.");
            return false;
        }

        _registry.Register(Context.ConnectionId, sessionId, role);
        await Groups.AddToGroupAsync(Context.ConnectionId, sessionId);
        Context.Items[ClaimedRoleItem] = (sessionId, role);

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
        return true;
    }

    public async Task LeaveSession(string sessionId)
    {
        if (_registry.TryGet(Context.ConnectionId, out var claimedSession, out var role) && claimedSession == sessionId)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, sessionId);
            if (_registry.Unregister(Context.ConnectionId, out _, out _) &&
                _registry.GetConnectionsForRole(sessionId, role).Count == 0)
                await _sessionService.HandlePlayerDisconnectAsync(sessionId, role, Context.ConnectionAborted);
        }
        else if (HasJoinedSession(sessionId))
        {
            Context.Items.Remove(JoinedSessionItem);
        }
        if (HasJoinedSession(sessionId))
            Context.Items.Remove(JoinedSessionItem);
        if (WasClaimedRole(sessionId, role))
            Context.Items.Remove(ClaimedRoleItem);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, sessionId);
        await Clients.Caller.SendAsync("session.left", sessionId);
    }

    public async Task Heartbeat(string sessionId, string role)
    {
        if (!HasClaimedRole(sessionId, role) || !_registry.Refresh(Context.ConnectionId, sessionId, role))
        {
            // The connection-local proof is set only after ClaimRole succeeds. It
            // allows a still-open SignalR connection to reclaim its lease after a
            // Redis outage/expiry, without making Heartbeat an alternate claim API.
            if (!WasClaimedRole(sessionId, role) || !HasJoinedSession(sessionId))
            {
                await SendErrorAsync("role_not_claimed", "Claim this session role before sending a heartbeat.");
                return;
            }
            if (!await ClaimRole(sessionId, role))
                return;
        }
        await Clients.Caller.SendAsync("session.heartbeat.ack", new { sessionId, role, utc = DateTimeOffset.UtcNow });
    }

    /// <summary>
    /// Accepts a player action from the Stride client over WebSocket.
    /// Processes via ISessionService and broadcasts the result envelope to the session group.
    /// Idempotent: duplicate CorrelationId results are returned to caller only (no broadcast).
    /// </summary>
    public async Task PlayerAction(SessionActionDto action)
    {
        if (action is null)
        {
            await SendErrorAsync("invalid_action", "An action payload is required.");
            return;
        }
        if (!IsValidSessionId(action.SessionId))
        {
            await Clients.Caller.SendAsync("session.error",
                new { code = "invalid_session_id", message = "SessionId contains invalid characters." });
            return;
        }

        if (!HasClaimedRole(action.SessionId, action.Role))
        {
            await Clients.Caller.SendAsync("session.action.rejected",
                new { action.CorrelationId, resultCode = "role_not_claimed", message = "Claim this session role before sending actions." });
            return;
        }
        if (Context.User?.Identity?.IsAuthenticated == true &&
            !_memberships.IsActiveMember(action.SessionId, Context.UserIdentifier ?? string.Empty, action.Role))
        {
            await Clients.Caller.SendAsync("session.action.rejected",
                new { action.CorrelationId, resultCode = "membership_revoked", message = "Session membership is no longer active." });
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

    private bool HasClaimedRole(string sessionId, string role) =>
        ValidRoles.Contains(role) &&
        _registry.TryGet(Context.ConnectionId, out var claimedSession, out var claimedRole) &&
        claimedSession == sessionId && claimedRole == role &&
        (Context.User?.Identity?.IsAuthenticated != true || Context.User.IsInRole(role));

    private bool HasJoinedSession(string sessionId) =>
        Context.Items.TryGetValue(JoinedSessionItem, out var joinedSession) &&
        joinedSession is string joined && joined == sessionId;

    private bool WasClaimedRole(string sessionId, string role) =>
        Context.Items.TryGetValue(ClaimedRoleItem, out var value) &&
        value is ValueTuple<string, string> claimed &&
        claimed.Item1 == sessionId && claimed.Item2 == role;

    private Task SendErrorAsync(string code, string message) =>
        Clients.Caller.SendAsync("session.error", new { code, message });
}
