using Alarm112.Application.Interfaces;
using Alarm112.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Alarm112.Api.Endpoints;

/// <summary>
/// Trasy pełnego dyżuru vertical slice (docs/implementation/75_FULL_SHIFT_RUNTIME.md):
/// start tworzy sesje dyżuru, state/tick odpowiadają na chronologie i fale zdarzeń.
/// </summary>
public static class FullShiftEndpoints
{
    public static WebApplication MapFullShiftEndpoints(this WebApplication app)
    {
        app.MapPost("/api/full-shift/start",
            async ([FromServices] IFullShiftSessionService svc, FullShiftStartRequestDto? request, CancellationToken ct) =>
            {
                var result = await svc.StartAsync(request?.ShiftId, ct);
                return result is null
                    ? Results.NotFound(new { error = "shift_not_found" })
                    : Results.Ok(result);
            }).RequireRateLimiting("fixed");

        app.MapGet("/api/full-shift/{sessionId}/state",
            async (string sessionId, [FromServices] IFullShiftSessionService svc, CancellationToken ct) =>
            {
                var state = await svc.GetStateAsync(sessionId, ct);
                return state is null
                    ? Results.NotFound(new { error = "session_not_found" })
                    : Results.Ok(state);
            }).RequireRateLimiting("fixed");

        app.MapPost("/api/full-shift/{sessionId}/tick",
            async (string sessionId, [FromServices] IFullShiftSessionService svc, CancellationToken ct) =>
            {
                var tick = await svc.TickAsync(sessionId, ct);
                return tick is null
                    ? Results.NotFound(new { error = "session_not_found" })
                    : Results.Ok(tick);
            }).RequireRateLimiting("fixed");

        app.MapGet("/api/full-shift/{sessionId}/report",
            async (string sessionId, [FromServices] IFullShiftSessionService svc, CancellationToken ct) =>
            {
                var report = await svc.GetReportAsync(sessionId, ct);
                return report is null
                    ? Results.NotFound(new { error = "session_not_found" })
                    : Results.Ok(report);
            }).RequireRateLimiting("fixed");

        return app;
    }

    /// <summary>Opcjonalne corpo startu; brak corpo = dyżur domyślny.</summary>
    public sealed record FullShiftStartRequestDto(string? ShiftId);
}
