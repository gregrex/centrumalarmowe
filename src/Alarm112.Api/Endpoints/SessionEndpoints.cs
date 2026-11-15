using Alarm112.Application.Interfaces;
using Alarm112.Application.Services;
using Alarm112.Api.Hubs;
using Alarm112.Contracts;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Alarm112.Api.Endpoints;

public static class SessionEndpoints
{
    private static readonly System.Text.RegularExpressions.Regex SessionIdRegex =
        new(@"^[a-zA-Z0-9\-_]{1,128}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    private static bool IsValidSessionId(string id) => SessionIdRegex.IsMatch(id);

    public static WebApplication MapSessionEndpoints(this WebApplication app)
    {
        app.MapGet("/api/sessions/{sessionId}/members", (HttpContext context, string sessionId, ISessionMembershipStore memberships) =>
        {
            var subject = GetStableSubject(context);
            if (subject is null || memberships.GetMember(sessionId, subject) is not { IsOwner: true }) return Results.Forbid();
            return Results.Ok(memberships.GetActiveMembers(sessionId));
        });

        app.MapPost("/api/sessions/{sessionId}/invites", (HttpContext context, string sessionId, CreateSessionInviteRequest request, ISessionMembershipStore memberships) =>
        {
            var subject = GetStableSubject(context);
            if (subject is null || memberships.GetMember(sessionId, subject) is not { IsOwner: true }) return Results.Forbid();
            if (!ValidMembershipRole(request.Role)) return Results.ValidationProblem(new Dictionary<string, string[]> { ["role"] = ["Role is invalid."] });
            var code = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code))).ToLowerInvariant();
            var invite = memberships.CreateInvite(sessionId, subject, request.Role, hash, DateTimeOffset.UtcNow.AddHours(24));
            return invite is null ? Results.Conflict(new { error = "role_unavailable" }) : Results.Ok(new { invite.InviteId, code, invite.Role, invite.ExpiresAt });
        }).RequireRateLimiting("fixed");

        app.MapPost("/api/sessions/{sessionId}/invites/accept", (HttpContext context, string sessionId, AcceptSessionInviteRequest request, ISessionMembershipStore memberships) =>
        {
            var subject = GetStableSubject(context);
            var requestedRole = request.Role;
            if (!IsValidInviteCode(request.Code) || !ValidMembershipRole(requestedRole))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["invite"] = ["A valid invite code and role are required."] });
            if (subject is null || !context.User.IsInRole(requestedRole)) return Results.Forbid();
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(request.Code))).ToLowerInvariant();
            var member = memberships.AcceptInvite(sessionId, hash, subject, requestedRole, DateTimeOffset.UtcNow);
            return member is null ? Results.Conflict(new { error = "invite_invalid_or_role_mismatch" }) : Results.Ok(member);
        }).RequireRateLimiting("fixed");

        app.MapDelete("/api/sessions/{sessionId}/invites/{inviteId:guid}", (HttpContext context, string sessionId, Guid inviteId, ISessionMembershipStore memberships) =>
        {
            var subject = GetStableSubject(context);
            return subject is not null && memberships.RevokeInvite(sessionId, inviteId, subject, DateTimeOffset.UtcNow) ? Results.NoContent() : Results.Forbid();
        });

        app.MapDelete("/api/sessions/{sessionId}/members/{subjectId}", async (HttpContext context, string sessionId, string subjectId,
            ISessionMembershipStore memberships, ISessionService sessionService, CancellationToken cancellationToken) =>
        {
            var subject = GetStableSubject(context);
            if (subject is null) return Results.Forbid();
            var member = memberships.GetMember(sessionId, subjectId);
            if (member is null || !memberships.RevokeMember(sessionId, subjectId, subject, DateTimeOffset.UtcNow)) return Results.Forbid();
            await sessionService.HandlePlayerDisconnectAsync(sessionId, member.Role, cancellationToken);
            return Results.NoContent();
        });

        app.MapGet("/api/sessions",
            async ([FromServices] ISessionService sessionService, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default) =>
            {
                var result = await sessionService.GetActiveSessionsAsync(page, pageSize, cancellationToken);
                // The tests expect a list of IDs in 'items'
                return Results.Ok(new
                {
                    result.Page,
                    result.PageSize,
                    result.TotalCount,
                    result.TotalPages,
                    Items = result.Items.Select(s => s.SessionId).ToList()
                });
            }).RequireAuthorization("AdminOnly");

        app.MapPost("/api/sessions/demo",
            async (HttpContext context, CreateDemoSessionRequest? request,
                   [FromServices] ISessionService sessionService,
                   [FromServices] ISessionMembershipStore memberships, CancellationToken cancellationToken) =>
            {
                if (request?.Role is not null && !ValidMembershipRole(request.Role))
                    return Results.ValidationProblem(new Dictionary<string, string[]> { ["role"] = ["Role is invalid."] });

                var snapshot = await sessionService.CreateDemoSessionAsync(cancellationToken);
                var subject = GetStableSubject(context);
                var ownerRole = request?.Role
                    ?? context.User.FindFirst("role")?.Value
                    ?? context.User.FindFirst(ClaimTypes.Role)?.Value;
                if (subject is not null && ownerRole is not null && ValidMembershipRole(ownerRole))
                    memberships.RegisterOwner(snapshot.SessionId, subject, ownerRole);
                return Results.Ok(snapshot);
            }).RequireRateLimiting("fixed");

        app.MapGet("/api/sessions/{sessionId}",
            async (HttpContext context, string sessionId, [FromServices] ISessionService sessionService, CancellationToken cancellationToken) =>
            {
                if (!IsValidSessionId(sessionId))
                    return InvalidSessionIdResult();
                var snapshot = await sessionService.GetSnapshotAsync(sessionId, cancellationToken);
                if (snapshot is null)
                    return Results.Problem(
                        title: "Session not found.",
                        detail: $"Session '{sessionId}' was not found.",
                        statusCode: StatusCodes.Status404NotFound);
                if (SessionReadAuthorizationFailure(context, snapshot, context.RequestServices.GetRequiredService<ISessionMembershipStore>()) is { } accessFailure)
                    return accessFailure;
                return Results.Ok(snapshot);
            });

        app.MapPost("/api/sessions/{sessionId}/state",
            async (string sessionId, SessionStateTransitionRequest? request,
                   [FromServices] ISessionService sessionService,
                   [FromServices] IHubContext<SessionHub> hub,
                   CancellationToken cancellationToken) =>
            {
                if (request is null)
                    return Results.Problem(
                        title: "Request body is required.",
                        detail: "Provide targetState and optionally reason.",
                        statusCode: StatusCodes.Status400BadRequest);
                if (!IsValidSessionId(sessionId))
                    return InvalidSessionIdResult();

                var validationResults = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
                var context = new System.ComponentModel.DataAnnotations.ValidationContext(request);
                if (!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(request, context, validationResults, true))
                {
                    var errors = validationResults
                        .GroupBy(v => v.MemberNames.FirstOrDefault() ?? "general")
                        .ToDictionary(g => g.Key, g => g.Select(v => v.ErrorMessage ?? "Invalid value.").ToArray());
                    return Results.ValidationProblem(errors);
                }

                var result = await sessionService.TransitionStateAsync(
                    sessionId, request.TargetState, request.Reason, cancellationToken);
                if (!result.Success)
                    return Results.BadRequest(result);

                await hub.Clients.Group(sessionId).SendAsync(
                    "session.envelope",
                    new RealtimeEnvelopeDto(
                        Guid.NewGuid().ToString("N"), sessionId, "session.state.changed",
                        DateTimeOffset.UtcNow, "session-lifecycle", "state_transition", "1.0",
                        new { sessionId, fromState = result.FromState, toState = result.ToState, result.Message }),
                    cancellationToken);

                return Results.Ok(result);
            }).RequireAuthorization("AdminOnly");

        app.MapPost("/api/sessions/{sessionId}/actions",
            async (HttpContext context, string sessionId, SessionActionDto? action, [FromServices] ISessionService sessionService,
                   [FromServices] IHubContext<SessionHub> hub, CancellationToken cancellationToken) =>
            {
                if (action is null)
                    return Results.Problem(
                        title: "Request body is required.",
                        detail: "Provide a valid SessionActionDto JSON body.",
                        statusCode: StatusCodes.Status400BadRequest);
                if (!IsValidSessionId(sessionId))
                    return InvalidSessionIdResult();

                var validationResults = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
                var ctx = new System.ComponentModel.DataAnnotations.ValidationContext(action);
                if (!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(action, ctx, validationResults, true))
                {
                    var errors = validationResults
                        .GroupBy(v => v.MemberNames.FirstOrDefault() ?? "general")
                        .ToDictionary(g => g.Key, g => g.Select(v => v.ErrorMessage ?? "Invalid value.").ToArray());
                    return Results.ValidationProblem(errors);
                }

                if (!string.Equals(action.SessionId, sessionId, StringComparison.Ordinal))
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["sessionId"] = ["SessionId in the request body must match the route sessionId."]
                    });
                }

                if (await RoleAuthorizationFailureAsync(context, sessionId, action.Role, sessionService, cancellationToken) is { } roleFailure)
                    return roleFailure;

                var result = await sessionService.ApplyActionAsync(sessionId, action, cancellationToken);

                if (!result.Success)
                    return Results.BadRequest(result);

                if (!result.Duplicate)
                {
                    var envelope = new RealtimeEnvelopeDto(
                        Guid.NewGuid().ToString("N"), sessionId, "session.snapshot.delta",
                        DateTimeOffset.UtcNow, action.Role, action.ActionType, "1.0",
                        new { sessionId, action = action.ActionType, action.CorrelationId });
                    await hub.Clients.Group(sessionId).SendAsync("session.envelope", envelope, cancellationToken);
                }

                return Results.Ok(result);
            }).RequireRateLimiting("fixed");

        app.MapGet("/api/sessions/{sessionId}/timeline",
            async (HttpContext context, string sessionId, [FromServices] ICityMapService cityMapService,
                   [FromServices] ISessionService sessionService, CancellationToken cancellationToken) =>
            {
                if (await SessionReadAuthorizationFailureAsync(context, sessionId, sessionService, cancellationToken) is { } accessFailure)
                    return accessFailure;
                var payload = await cityMapService.GetTimelineAsync(sessionId, cancellationToken);
                return Results.Ok(payload);
            });

        app.MapPost("/api/sessions/{sessionId}/dispatch",
            async (HttpContext context, string sessionId, DispatchCommandDto command, [FromServices] ICityMapService cityMapService,
                   [FromServices] ISessionService sessionService, [FromServices] IHubContext<SessionHub> hub, CancellationToken cancellationToken) =>
            {
                if (!IsValidSessionId(sessionId))
                    return InvalidSessionIdResult();

                if (await RoleAuthorizationFailureAsync(context, sessionId, command.ActorRole, sessionService, cancellationToken) is { } roleFailure)
                    return roleFailure;

                var payload = await cityMapService.DispatchAsync(sessionId, command, cancellationToken);
                var envelope = new RealtimeEnvelopeDto(
                    Guid.NewGuid().ToString("N"), sessionId, "session.dispatch.result",
                    DateTimeOffset.UtcNow, command.ActorRole, command.ActionId, "1.0",
                    new { sessionId, command.IncidentId, command.UnitId, payload.ResultCode });
                await hub.Clients.Group(sessionId).SendAsync("session.envelope", envelope, cancellationToken);
                return Results.Ok(payload);
            }).RequireRateLimiting("fixed");

        app.MapGet("/api/sessions/{sessionId}/active-incidents",
            async (HttpContext context, string sessionId, [FromServices] IOperationsBoardService ops,
                   [FromServices] ISessionService sessionService, CancellationToken cancellationToken) =>
            {
                if (await SessionReadAuthorizationFailureAsync(context, sessionId, sessionService, cancellationToken) is { } accessFailure)
                    return accessFailure;
                var payload = await ops.GetActiveIncidentsAsync(sessionId, cancellationToken);
                return Results.Ok(payload);
            });

        app.MapPost("/api/sessions/{sessionId}/route-preview",
            async (HttpContext context, string sessionId, RoutePreviewRequestDto request,
                   [FromServices] IOperationsBoardService ops, [FromServices] ISessionService sessionService,
                   CancellationToken cancellationToken) =>
            {
                if (await SessionReadAuthorizationFailureAsync(context, sessionId, sessionService, cancellationToken) is { } accessFailure)
                    return accessFailure;
                var payload = await ops.PreviewRouteAsync(sessionId, request, cancellationToken);
                return Results.Ok(payload);
            }).RequireRateLimiting("fixed");

        app.MapPost("/api/sessions/{sessionId}/shared-actions",
            async (HttpContext context, string sessionId, SharedActionDto action, [FromServices] IOperationsBoardService ops,
                   [FromServices] ISessionService sessionService, [FromServices] IHubContext<SessionHub> hub, CancellationToken cancellationToken) =>
            {
                if (await RoleAuthorizationFailureAsync(context, sessionId, action.RequestedByRole, sessionService, cancellationToken) is { } roleFailure)
                    return roleFailure;

                var payload = await ops.ResolveSharedActionAsync(sessionId, action, cancellationToken);
                var messageType = payload.ResultCode switch
                {
                    SharedActionCoordinator.CodeResolved => "session.shared-action.resolved",
                    SharedActionCoordinator.CodeConflict => "session.shared-action.rejected",
                    SharedActionCoordinator.CodeRoleNotRequired => "session.shared-action.rejected",
                    SharedActionCoordinator.CodeExpired => "session.shared-action.expired",
                    _ => "session.shared-action.pending"
                };
                var envelope = new RealtimeEnvelopeDto(
                    Guid.NewGuid().ToString("N"), sessionId, messageType,
                    DateTimeOffset.UtcNow, payload.Role, action.ActionType, "1.0",
                    new { sessionId, action.SharedActionId, payload.ResultCode, payload.Accepted, payload.IsBot, payload.Duplicate });
                await hub.Clients.Group(sessionId).SendAsync("session.envelope", envelope, cancellationToken);
                return Results.Ok(payload);
            }).RequireRateLimiting("fixed");

        app.MapGet("/api/sessions/{sessionId}/shared-actions",
            async (HttpContext context, string sessionId, [FromServices] IOperationsBoardService ops,
                   [FromServices] ISessionService sessionService, CancellationToken cancellationToken) =>
            {
                if (await SessionReadAuthorizationFailureAsync(context, sessionId, sessionService, cancellationToken) is { } accessFailure)
                    return accessFailure;
                return Results.Ok(await ops.GetSharedActionQueueAsync(sessionId, cancellationToken));
            });

        app.MapGet("/api/sessions/{sessionId}/route-overlay",
            async (HttpContext context, string sessionId, string incidentId, string unitId,
                   [FromServices] IRoundRuntimeService rrt, [FromServices] ISessionService sessionService,
                   CancellationToken cancellationToken) =>
            {
                if (await SessionReadAuthorizationFailureAsync(context, sessionId, sessionService, cancellationToken) is { } accessFailure)
                    return accessFailure;
                return Results.Ok(await rrt.GetRouteOverlayAsync(sessionId, incidentId, unitId, cancellationToken));
            });

        app.MapGet("/api/sessions/{sessionId}/round-state",
            async (HttpContext context, string sessionId, [FromServices] IRoundRuntimeService rrt,
                   [FromServices] ISessionService sessionService, CancellationToken cancellationToken) =>
            {
                if (await SessionReadAuthorizationFailureAsync(context, sessionId, sessionService, cancellationToken) is { } accessFailure)
                    return accessFailure;
                return Results.Ok(await rrt.GetRoundStateAsync(sessionId, cancellationToken));
            });

        app.MapGet("/api/sessions/{sessionId}/live-deltas",
            async (HttpContext context, string sessionId, [FromServices] IRoundRuntimeService rrt,
                   [FromServices] ISessionService sessionService, CancellationToken cancellationToken) =>
            {
                if (await SessionReadAuthorizationFailureAsync(context, sessionId, sessionService, cancellationToken) is { } accessFailure)
                    return accessFailure;
                return Results.Ok(await rrt.GetLiveDeltasAsync(sessionId, cancellationToken));
            });

        app.MapGet("/api/sessions/{sessionId}/units/runtime",
            async (HttpContext context, string sessionId, [FromServices] IRoundRuntimeService rrt,
                   [FromServices] ISessionService sessionService, CancellationToken cancellationToken) =>
            {
                if (await SessionReadAuthorizationFailureAsync(context, sessionId, sessionService, cancellationToken) is { } accessFailure)
                    return accessFailure;
                return Results.Ok(await rrt.GetUnitsRuntimeAsync(sessionId, cancellationToken));
            });

        app.MapGet("/api/sessions/{sessionId}/report",
            async (HttpContext context, string sessionId, [FromServices] IQuickPlayService qp,
                   [FromServices] ISessionService sessionService, CancellationToken cancellationToken) =>
            {
                if (await SessionReadAuthorizationFailureAsync(context, sessionId, sessionService, cancellationToken) is { } accessFailure)
                    return accessFailure;
                return Results.Ok(await qp.GetReportAsync(sessionId, cancellationToken));
            });

        // ── V26: Operator + Dispatcher action flow ────────────────────────────
        app.MapPost("/api/sessions/{sessionId}/dispatch-action",
            async (HttpContext context, string sessionId, DispatchActionDto? action, [FromServices] IDispatchActionService dispatchSvc,
                   [FromServices] ISessionService sessionService, [FromServices] IHubContext<SessionHub> hub, CancellationToken cancellationToken) =>
            {
                if (action is null)
                    return Results.Problem(
                        title: "Request body is required.",
                        detail: "Provide a valid DispatchActionDto JSON body.",
                        statusCode: StatusCodes.Status400BadRequest);

                if (!IsValidSessionId(sessionId))
                    return InvalidSessionIdResult();

                var validationResults = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
                var ctx = new System.ComponentModel.DataAnnotations.ValidationContext(action);
                if (!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(action, ctx, validationResults, true))
                {
                    var errors = validationResults
                        .GroupBy(v => v.MemberNames.FirstOrDefault() ?? "general")
                        .ToDictionary(g => g.Key, g => g.Select(v => v.ErrorMessage ?? "Invalid value.").ToArray());
                    return Results.ValidationProblem(errors, statusCode: StatusCodes.Status422UnprocessableEntity);
                }

                if (!string.Equals(action.SessionId, sessionId, StringComparison.Ordinal))
                {
                    return Results.ValidationProblem(
                        new Dictionary<string, string[]>
                        {
                            ["sessionId"] = ["SessionId in body must match the route sessionId."]
                        },
                        statusCode: StatusCodes.Status422UnprocessableEntity);
                }

                if (await RoleAuthorizationFailureAsync(context, sessionId, action.ActorRole, sessionService, cancellationToken) is { } roleFailure)
                    return roleFailure;

                var result = await dispatchSvc.ExecuteAsync(sessionId, action, cancellationToken);

                if (!result.Duplicate)
                {
                    var envelope = new RealtimeEnvelopeDto(
                        Guid.NewGuid().ToString("N"), sessionId, "session.dispatch-action.result",
                        DateTimeOffset.UtcNow, action.ActorRole, action.ActionType, "1.0",
                        new
                        {
                            sessionId,
                            action.UnitId,
                            action.IncidentId,
                            result.ResultCode,
                            result.OutcomeMessage,
                            result.CooldownSeconds,
                            result.Accepted
                        });
                    await hub.Clients.Group(sessionId).SendAsync("session.envelope", envelope, cancellationToken);
                }

                return result.Accepted
                    ? Results.Ok(result)
                    : Results.BadRequest(result);
            }).RequireRateLimiting("fixed");

        return app;
    }

    private static IResult InvalidSessionIdResult() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["sessionId"] = ["SessionId contains invalid characters."]
        });

    internal static IResult? SessionReadAuthorizationFailure(HttpContext context, SessionSnapshotDto snapshot, ISessionMembershipStore memberships)
    {
        if (context.User.Identity?.IsAuthenticated != true || context.User.IsInRole("Admin"))
            return null;

        var subject = GetStableSubject(context);
        return subject is not null && memberships.GetMember(snapshot.SessionId, subject) is not null
            ? null
            : Results.Forbid();
    }

    internal static async Task<IResult?> SessionReadAuthorizationFailureAsync(
        HttpContext context,
        string sessionId,
        ISessionService sessionService,
        CancellationToken cancellationToken)
    {
        if (context.User.Identity?.IsAuthenticated != true || context.User.IsInRole("Admin"))
            return null;

        var snapshot = await sessionService.GetSnapshotAsync(sessionId, cancellationToken);
        return snapshot is null
            ? Results.NotFound()
            : SessionReadAuthorizationFailure(context, snapshot, context.RequestServices.GetRequiredService<ISessionMembershipStore>());
    }

    private static async Task<IResult?> RoleAuthorizationFailureAsync(
        HttpContext context,
        string sessionId,
        string requestedRole,
        ISessionService sessionService,
        CancellationToken cancellationToken)
    {
        if (context.User.Identity?.IsAuthenticated != true)
            return null;
        if (!context.User.IsInRole(requestedRole))
            return Results.Forbid();

        var subject = GetStableSubject(context);
        if (subject is null)
            return Results.Forbid();

        var snapshot = await sessionService.GetSnapshotAsync(sessionId, cancellationToken);
        if (snapshot is null)
            return Results.NotFound();

        var ownsRole = context.RequestServices.GetRequiredService<ISessionMembershipStore>()
            .IsActiveMember(sessionId, subject, requestedRole);
        return ownsRole ? null : Results.Forbid();
    }

    private static string? GetStableSubject(HttpContext context) =>
        context.User.FindFirst("sub")?.Value ??
        context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    private static bool ValidMembershipRole(string role) =>
        new[] { "CallOperator", "Dispatcher", "OperationsCoordinator", "CrisisOfficer" }
            .Contains(role, StringComparer.OrdinalIgnoreCase);

    private static bool IsValidInviteCode(string code) =>
        code is { Length: 43 } && code.All(character =>
            character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_');

    public sealed record CreateSessionInviteRequest(string Role);
    public sealed record AcceptSessionInviteRequest(string Code, string Role);
    public sealed record CreateDemoSessionRequest(string? Role);
}
