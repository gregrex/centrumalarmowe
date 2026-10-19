using Alarm112.Application.Interfaces;
using Alarm112.Api.Hubs;
using Alarm112.Contracts;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Mvc;

namespace Alarm112.Api.Endpoints;

public static class SessionEndpoints
{
    private static readonly System.Text.RegularExpressions.Regex SessionIdRegex =
        new(@"^[a-zA-Z0-9\-_]{1,128}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    private static bool IsValidSessionId(string id) => SessionIdRegex.IsMatch(id);

    public static WebApplication MapSessionEndpoints(this WebApplication app)
    {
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
            async ([FromServices] ISessionService sessionService, CancellationToken cancellationToken) =>
            {
                var snapshot = await sessionService.CreateDemoSessionAsync(cancellationToken);
                return Results.Ok(snapshot);
            }).RequireRateLimiting("fixed");

        app.MapGet("/api/sessions/{sessionId}",
            async (string sessionId, [FromServices] ISessionService sessionService, CancellationToken cancellationToken) =>
            {
                if (!IsValidSessionId(sessionId))
                    return InvalidSessionIdResult();
                var snapshot = await sessionService.GetSnapshotAsync(sessionId, cancellationToken);
                if (snapshot is null)
                    return Results.Problem(
                        title: "Session not found.",
                        detail: $"Session '{sessionId}' was not found.",
                        statusCode: StatusCodes.Status404NotFound);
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

                if (RoleAuthorizationFailure(context, action.Role) is { } roleFailure)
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
            async (string sessionId, [FromServices] ICityMapService cityMapService, CancellationToken cancellationToken) =>
            {
                var payload = await cityMapService.GetTimelineAsync(sessionId, cancellationToken);
                return Results.Ok(payload);
            });

        app.MapPost("/api/sessions/{sessionId}/dispatch",
            async (HttpContext context, string sessionId, DispatchCommandDto command, [FromServices] ICityMapService cityMapService,
                   [FromServices] IHubContext<SessionHub> hub, CancellationToken cancellationToken) =>
            {
                if (!IsValidSessionId(sessionId))
                    return InvalidSessionIdResult();

                if (RoleAuthorizationFailure(context, command.ActorRole) is { } roleFailure)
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
            async (string sessionId, [FromServices] IOperationsBoardService ops, CancellationToken cancellationToken) =>
            {
                var payload = await ops.GetActiveIncidentsAsync(sessionId, cancellationToken);
                return Results.Ok(payload);
            });

        app.MapPost("/api/sessions/{sessionId}/route-preview",
            async (string sessionId, RoutePreviewRequestDto request,
                   [FromServices] IOperationsBoardService ops, CancellationToken cancellationToken) =>
            {
                var payload = await ops.PreviewRouteAsync(sessionId, request, cancellationToken);
                return Results.Ok(payload);
            }).RequireRateLimiting("fixed");

        app.MapPost("/api/sessions/{sessionId}/shared-actions",
            async (HttpContext context, string sessionId, SharedActionDto action, [FromServices] IOperationsBoardService ops,
                   [FromServices] IHubContext<SessionHub> hub, CancellationToken cancellationToken) =>
            {
                if (RoleAuthorizationFailure(context, action.RequestedByRole) is { } roleFailure)
                    return roleFailure;

                var payload = await ops.ResolveSharedActionAsync(sessionId, action, cancellationToken);
                var envelope = new RealtimeEnvelopeDto(
                    Guid.NewGuid().ToString("N"), sessionId, "session.shared-action.resolved",
                    DateTimeOffset.UtcNow, payload.Role, action.ActionType, "1.0",
                    new { sessionId, action.SharedActionId, payload.ResultCode, payload.Accepted, payload.IsBot });
                await hub.Clients.Group(sessionId).SendAsync("session.envelope", envelope, cancellationToken);
                return Results.Ok(payload);
            }).RequireRateLimiting("fixed");

        app.MapGet("/api/sessions/{sessionId}/route-overlay",
            async (string sessionId, string incidentId, string unitId,
                   [FromServices] IRoundRuntimeService rrt, CancellationToken cancellationToken) =>
                Results.Ok(await rrt.GetRouteOverlayAsync(sessionId, incidentId, unitId, cancellationToken)));

        app.MapGet("/api/sessions/{sessionId}/round-state",
            async (string sessionId, [FromServices] IRoundRuntimeService rrt, CancellationToken cancellationToken) =>
                Results.Ok(await rrt.GetRoundStateAsync(sessionId, cancellationToken)));

        app.MapGet("/api/sessions/{sessionId}/live-deltas",
            async (string sessionId, [FromServices] IRoundRuntimeService rrt, CancellationToken cancellationToken) =>
                Results.Ok(await rrt.GetLiveDeltasAsync(sessionId, cancellationToken)));

        app.MapGet("/api/sessions/{sessionId}/units/runtime",
            async (string sessionId, [FromServices] IRoundRuntimeService rrt, CancellationToken cancellationToken) =>
                Results.Ok(await rrt.GetUnitsRuntimeAsync(sessionId, cancellationToken)));

        app.MapGet("/api/sessions/{sessionId}/report",
            async (string sessionId, [FromServices] IQuickPlayService qp, CancellationToken cancellationToken) =>
                Results.Ok(await qp.GetReportAsync(sessionId, cancellationToken)));

        // ── V26: Operator + Dispatcher action flow ────────────────────────────
        app.MapPost("/api/sessions/{sessionId}/dispatch-action",
            async (HttpContext context, string sessionId, DispatchActionDto? action, [FromServices] IDispatchActionService dispatchSvc,
                   [FromServices] IHubContext<SessionHub> hub, CancellationToken cancellationToken) =>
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

                if (RoleAuthorizationFailure(context, action.ActorRole) is { } roleFailure)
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

    private static IResult? RoleAuthorizationFailure(HttpContext context, string requestedRole) =>
        context.User.Identity?.IsAuthenticated == true && !context.User.IsInRole(requestedRole)
            ? Results.Forbid()
            : null;
}
