using Alarm112.Application.Interfaces;
using Alarm112.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Alarm112.Api.Endpoints;

public static class TelemetryEndpoints
{
    public static WebApplication MapTelemetryEndpoints(this WebApplication app)
    {
        app.MapPost("/api/telemetry/events",
            async ([FromBody] TelemetryEventRequestDto? request,
                [FromServices] ITelemetryService service,
                CancellationToken cancellationToken) =>
            {
                if (request is null)
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["body"] = ["Telemetry event body is required."]
                    });

                var result = await service.IngestAsync(request, cancellationToken);
                return result.Accepted
                    ? Results.Accepted("/api/telemetry/events", result)
                    : Results.Accepted("/api/telemetry/events", result);
            })
            .RequireRateLimiting("fixed");

        app.MapGet("/api/admin/telemetry/dashboard",
            async (DateTimeOffset? fromUtc, DateTimeOffset? toUtc, int? limit,
                [FromServices] ITelemetryService service,
                CancellationToken cancellationToken) =>
                Results.Ok(await service.GetDashboardAsync(fromUtc, toUtc, limit ?? 500, cancellationToken)))
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("admin-content");

        app.MapGet("/api/admin/liveops/feedback",
            async (string? buildId, string? status, int? limit,
                [FromServices] ILiveOpsFeedbackService service,
                CancellationToken cancellationToken) =>
                Results.Ok(await service.ListAsync(buildId, status, limit ?? 100, cancellationToken)))
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/liveops/feedback",
            async ([FromBody] LiveOpsFeedbackRequestDto? request,
                [FromServices] ILiveOpsFeedbackService service,
                CancellationToken cancellationToken) =>
            {
                if (request is null)
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["body"] = ["Feedback body is required."]
                    });
                var result = await service.CreateAsync(request, cancellationToken);
                return result.Accepted ? Results.Created($"/api/admin/liveops/feedback/{result.Feedback?.Id}", result)
                    : Results.BadRequest(result);
            })
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("admin-content");

        app.MapPut("/api/admin/liveops/feedback/{id:long}",
            async (long id, [FromBody] LiveOpsFeedbackUpdateDto? request,
                [FromServices] ILiveOpsFeedbackService service,
                CancellationToken cancellationToken) =>
            {
                if (request is null)
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["body"] = ["Feedback update body is required."]
                    });
                var result = await service.UpdateAsync(id, request, cancellationToken);
                return result.Accepted ? Results.Ok(result) : Results.BadRequest(result);
            })
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("admin-content");

        return app;
    }
}
