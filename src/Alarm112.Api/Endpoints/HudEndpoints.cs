using Alarm112.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Alarm112.Api.Endpoints;

public static class HudEndpoints
{
    public static WebApplication MapHudEndpoints(this WebApplication app)
    {
        // Playable runtime
        app.MapGet("/api/playable-runtime-map/demo",
            async (string? missionId, [FromServices] IPlayableRuntimeService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetPlayableRuntimeMapAsync(missionId, ct)));

        app.MapGet("/api/objective-state-machine/demo",
            async (string? missionId, [FromServices] IPlayableRuntimeService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetObjectiveStateMachineAsync(missionId, ct)));

        app.MapGet("/api/dispatcher-loop/demo",
            async (string? missionId, [FromServices] IPlayableRuntimeService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetDispatcherLoopAsync(missionId, ct)));

        app.MapGet("/api/city-pressure-runtime/demo",
            async (string? missionId, [FromServices] IPlayableRuntimeService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetCityPressureRuntimeAsync(missionId, ct)));

        app.MapGet("/api/report-progression/demo",
            async (string? missionId, [FromServices] IPlayableRuntimeService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetReportProgressionAsync(missionId, ct)));

        // Runtime polish
        app.MapGet("/api/live-route-runtime/demo",
            async (string? missionId, [FromServices] IRuntimePolishService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetLiveRouteRuntimeAsync(missionId, ct)));

        app.MapGet("/api/round-timer/demo",
            async (string? missionId, [FromServices] IRuntimePolishService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetRoundTimerAsync(missionId, ct)));

        app.MapGet("/api/chain-escalation-runtime/demo",
            async (string? missionId, [FromServices] IRuntimePolishService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetChainEscalationRuntimeAsync(missionId, ct)));

        app.MapGet("/api/demo-mission-polish/demo",
            async (string? missionId, [FromServices] IRuntimePolishService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetDemoMissionPolishAsync(missionId, ct)));

        // HUD UI flow
        app.MapGet("/api/runtime-hud/demo",
            async (string? missionId, [FromServices] IRuntimeUiFlowService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetRuntimeHudAsync(missionId, ct)));

        app.MapGet("/api/recovery-hud-triggers/demo",
            async (string? missionId, [FromServices] IRuntimeUiFlowService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetRecoveryHudTriggersAsync(missionId, ct)));

        app.MapGet("/api/fail-retry-next/demo",
            async (string? missionId, string? resultState, [FromServices] IRuntimeUiFlowService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetFailRetryNextFlowAsync(missionId, resultState, ct)));

        app.MapGet("/api/mission-slice-polish/demo",
            async (string? missionId, [FromServices] IRuntimeUiFlowService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetMissionSlicePolishAsync(missionId, ct)));

        // Near-final slice
        app.MapGet("/api/runtime-scoreboard/demo",
            async (string? missionId, [FromServices] INearFinalSliceService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetRuntimeScoreboardAsync(missionId, ct)));

        app.MapGet("/api/reward-reveal/demo",
            async (string? missionId, [FromServices] INearFinalSliceService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetRewardRevealStatesAsync(missionId, ct)));

        app.MapGet("/api/retry-preparation/demo",
            async (string? missionId, [FromServices] INearFinalSliceService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetRetryPreparationAsync(missionId, ct)));

        app.MapGet("/api/next-mission-handoff/demo",
            async (string? missionId, [FromServices] INearFinalSliceService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetNextMissionHandoffAsync(missionId, ct)));

        app.MapGet("/api/near-final-slice-flow/demo",
            async ([FromServices] INearFinalSliceService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetNearFinalSliceFlowAsync(ct)));

        // ── V26: Operator intake + Dispatcher unit cooldowns ──────────────────
        app.MapGet("/api/v26/operator-intake/demo",
            async (string? missionId, [FromServices] IOperationsBoardService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetOperatorIntakeStateAsync(missionId, ct)));

        app.MapGet("/api/v26/dispatcher-units-cooldown/demo",
            async (string? missionId, [FromServices] IOperationsBoardService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetDispatcherUnitCooldownsAsync(missionId, ct)));

        // ── V26: Session-based HUD endpoints (live data from session store) ───
        app.MapGet("/api/v26/operator-intake/{sessionId}",
            async (HttpContext context, string sessionId, [FromServices] IOperationsBoardService svc,
                   [FromServices] ISessionService sessionService, CancellationToken ct) =>
            {
                if (await SessionEndpoints.SessionReadAuthorizationFailureAsync(context, sessionId, sessionService, ct) is { } failure)
                    return failure;
                return Results.Ok(await svc.GetOperatorIntakeFromSessionAsync(sessionId, ct));
            });

        app.MapGet("/api/v26/dispatcher-status/{sessionId}",
            async (HttpContext context, string sessionId, [FromServices] IOperationsBoardService svc,
                   [FromServices] ISessionService sessionService, CancellationToken ct) =>
            {
                if (await SessionEndpoints.SessionReadAuthorizationFailureAsync(context, sessionId, sessionService, ct) is { } failure)
                    return failure;
                return Results.Ok(await svc.GetDispatcherStatusFromSessionAsync(sessionId, ct));
            });

        // ── V26: Showcase session start ───────────────────────────────────────
        app.MapPost("/api/v26/showcase/start",
            async (HttpContext context, [FromServices] ISessionService sessionSvc,
                   [FromServices] ISessionMembershipStore memberships, CancellationToken ct) =>
            {
                var snapshot = await sessionSvc.CreateShowcaseSessionAsync(ct);
                var subject = context.User.FindFirst("sub")?.Value ?? context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (subject is not null) memberships.RegisterOwner(snapshot.SessionId, subject, "CallOperator");
                return Results.Ok(new
                {
                    sessionId    = snapshot.SessionId,
                    sessionCode  = snapshot.SessionCode,
                    state        = snapshot.State,
                    incidentCount = snapshot.Incidents.Count,
                    unitCount    = snapshot.Units.Count,
                    operatorHudUrl      = $"/api/v26/operator-intake/{snapshot.SessionId}",
                    dispatcherHudUrl    = $"/api/v26/dispatcher-status/{snapshot.SessionId}",
                    coordinatorHudUrl   = $"/api/v26/coordinator-status/{snapshot.SessionId}",
                    crisisHudUrl        = $"/api/v26/crisis-status/{snapshot.SessionId}"
                });
            }).RequireRateLimiting("fixed");

        // ── V26: Coordinator + Crisis Officer session-based views ─────────────
        app.MapGet("/api/v26/coordinator-status/{sessionId}",
            async (HttpContext context, string sessionId, [FromServices] IOperationsBoardService svc,
                   [FromServices] ISessionService sessionService, CancellationToken ct) =>
            {
                if (await SessionEndpoints.SessionReadAuthorizationFailureAsync(context, sessionId, sessionService, ct) is { } failure)
                    return failure;
                return Results.Ok(await svc.GetCoordinatorStatusFromSessionAsync(sessionId, ct));
            });

        app.MapGet("/api/v26/crisis-status/{sessionId}",
            async (HttpContext context, string sessionId, [FromServices] IOperationsBoardService svc,
                   [FromServices] ISessionService sessionService, CancellationToken ct) =>
            {
                if (await SessionEndpoints.SessionReadAuthorizationFailureAsync(context, sessionId, sessionService, ct) is { } failure)
                    return failure;
                return Results.Ok(await svc.GetCrisisStatusFromSessionAsync(sessionId, ct));
            });

        // ── V26: Bot activity log ─────────────────────────────────────────────
        app.MapGet("/api/v26/bot-activity/{sessionId}",
            async (HttpContext context, string sessionId, [FromServices] IBotActionLog log,
                   [FromServices] ISessionService sessionService, CancellationToken ct) =>
            {
                if (await SessionEndpoints.SessionReadAuthorizationFailureAsync(context, sessionId, sessionService, ct) is { } failure)
                    return failure;
                var entries = await log.GetRecentAsync(sessionId, 10, ct);
                return Results.Ok(new { sessionId, entries });
            });

        // ── V26: Bugfix freeze — live status ──────────────────────────────────
        app.MapGet("/api/v26/bugfix-freeze",
            async ([FromServices] IRealAndroidBuildService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetBugfixFreezeAsync(ct)));

        return app;
    }
}
