using Alarm112.Application.Interfaces;
using Alarm112.Contracts;
using Alarm112.Domain;
using Alarm112.Api.Hubs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace Alarm112.Api.Endpoints;

public static class AdminOperationsEndpoints
{
    private static readonly HashSet<string> AllowedRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "CallOperator", "Dispatcher", "OperationsCoordinator", "CrisisOfficer"
    };

    public static WebApplication MapAdminOperationsEndpoints(this WebApplication app)
    {
        app.MapGet("/api/admin/sessions",
            async (int? page, int? pageSize, string? state,
                   [FromServices] ISessionService sessionService,
                   CancellationToken cancellationToken) =>
            {
                if (!string.IsNullOrWhiteSpace(state) && !SessionStateMachine.TryParse(state, out _))
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["state"] = ["State must be Draft, Lobby, Countdown, Active, Recovery, Summary or Archived."]
                    });

                var result = await sessionService.ListActiveSessionsAsync(page ?? 1, pageSize ?? 20, state, cancellationToken);
                return Results.Ok(result);
            })
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("admin-content");

        app.MapGet("/api/admin/sessions/{sessionId}/members",
            async (string sessionId,
                   [FromServices] ISessionService sessionService,
                   [FromServices] ISessionMembershipStore memberships,
                   CancellationToken cancellationToken) =>
            {
                if (!IsValidSessionId(sessionId))
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["sessionId"] = ["SessionId contains invalid characters."]
                    });

                if (await sessionService.GetSnapshotAsync(sessionId, cancellationToken) is null)
                    return Results.NotFound(new { error = "session_not_found" });

                // Keep administration read-only here and expose no invite hashes or revoked records.
                var roster = memberships.GetActiveMembers(sessionId).Select(member => new
                {
                    member.SubjectId,
                    member.Role,
                    member.IsOwner,
                    member.JoinedAt
                });
                return Results.Ok(roster);
            })
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/sessions/{sessionId}/end",
            async (string sessionId,
                   [FromServices] ISessionService sessionService,
                   [FromServices] IHubContext<SessionHub> hub,
                   CancellationToken cancellationToken) =>
            {
                if (!IsValidSessionId(sessionId))
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["sessionId"] = ["SessionId contains invalid characters."]
                    });

                var result = await sessionService.TransitionStateAsync(
                    sessionId, "Summary", "Session ended by an administrator.", cancellationToken);
                if (!result.Success)
                    return Results.BadRequest(result);

                await hub.Clients.Group(sessionId).SendAsync(
                    "session.envelope",
                    new RealtimeEnvelopeDto(
                        Guid.NewGuid().ToString("N"), sessionId, "session.state.changed",
                        DateTimeOffset.UtcNow, "admin", "session_end", "1.0",
                        new { sessionId, fromState = result.FromState, toState = result.ToState, result.Message }),
                    cancellationToken);

                return Results.Ok(result);
            })
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/sessions/{sessionId}/disconnect",
            async (string sessionId, string role,
                   [FromServices] ISessionService sessionService,
                   CancellationToken cancellationToken) =>
            {
                if (!IsValidSessionId(sessionId))
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["sessionId"] = ["SessionId contains invalid characters."]
                    });

                if (!AllowedRoles.Contains(role))
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["role"] = ["Role must be one of: CallOperator, Dispatcher, OperationsCoordinator, CrisisOfficer."]
                    });

                var before = await sessionService.GetSnapshotAsync(sessionId, cancellationToken);
                if (before is null)
                    return Results.NotFound(new { accepted = false, message = "Session was not found." });

                await sessionService.HandlePlayerDisconnectAsync(sessionId, role, cancellationToken);
                var after = await sessionService.GetSnapshotAsync(sessionId, cancellationToken);
                var changed = after is not null &&
                              after.Roles.Any(slot =>
                                  string.Equals(slot.Role, role, StringComparison.OrdinalIgnoreCase) &&
                                  slot.HasBot && !slot.HasHuman);

                return Results.Ok(new
                {
                    accepted = changed,
                    sessionId,
                    role,
                    message = changed
                        ? $"Bot takeover activated for role {role}."
                        : $"No human player was connected to role {role}; no takeover was needed.",
                    snapshot = after
                });
            })
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("fixed");

        return app;
    }

    private static bool IsValidSessionId(string value) =>
        System.Text.RegularExpressions.Regex.IsMatch(value, "^[a-zA-Z0-9\\-_]{1,128}$");
}
