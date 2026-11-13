using Alarm112.Application.Interfaces;
using Alarm112.Application.Services;
using Alarm112.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Alarm112.Api.Endpoints;

public static class AdminContentEndpoints
{
    private static readonly string[] SchemaEntities = ["events", "actions", "bots", "missions", "mission-runtime", "mission-script"];

    public static WebApplication MapAdminContentEndpoints(this WebApplication app)
    {
        app.MapGet("/api/admin/content/scenarios",
            async ([FromServices] IAdminScenarioCatalogService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.GetAsync(cancellationToken)))
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("admin-content");

        app.MapGet("/api/admin/content/operations",
            async ([FromServices] IAdminOperationsCatalogService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.GetAsync(cancellationToken)))
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("admin-content");

        app.MapGet("/api/admin/telemetry/runtime",
            async ([FromServices] IAdminRuntimeTelemetryService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.GetAsync(cancellationToken)))
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("admin-content");

        app.MapGet("/api/admin/content/bundles",
            () => Results.Ok(AdminContentWorkflowService.Bundles.Values
                .OrderBy(definition => definition.Entity, StringComparer.OrdinalIgnoreCase)
                .Select(definition => new
                {
                    entity = definition.Entity,
                    bundle = definition.BundleKey,
                    sourcePath = definition.SourceRelativePath
                })))
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("admin-content");

        app.MapGet("/api/admin/content/scenarios/workflow",
            async ([FromServices] IAdminContentWorkflowService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.GetScenarioWorkflowAsync(cancellationToken)))
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/content/scenarios/drafts",
            async ([FromBody] AdminScenarioDraftRequestDto? request,
                [FromServices] IAdminContentWorkflowService service,
                CancellationToken cancellationToken) =>
            {
                if (request is null || string.IsNullOrWhiteSpace(request.PayloadJson))
                    return Results.ValidationProblem(new Dictionary<string, string[]> { ["payloadJson"] = ["A JSON payload is required."] });
                if (request.PayloadJson.Length > 2_000_000)
                    return Results.ValidationProblem(new Dictionary<string, string[]> { ["payloadJson"] = ["Payload cannot exceed 2 MB."] });

                var result = await service.CreateScenarioDraftAsync(request, cancellationToken);
                if (result.VersionId is null)
                    return Results.BadRequest(result.Validation);
                return Results.Created($"/api/admin/content/scenarios/workflow/{result.VersionId}", new
                {
                    versionId = result.VersionId.Value,
                    validation = result.Validation
                });
            })
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/content/scenarios/workflow/{versionId:long}/transition/{targetState}",
            async (long versionId, string targetState, [FromBody] AdminContentTransitionRequestDto? request,
                [FromServices] IAdminContentWorkflowService service,
                CancellationToken cancellationToken) =>
            {
                request ??= new AdminContentTransitionRequestDto(null, null);
                var accepted = await service.TransitionScenarioAsync(versionId, targetState, request, cancellationToken);
                return accepted
                    ? Results.Ok(new { accepted = true, versionId, targetState })
                    : Results.Conflict(new { accepted = false, versionId, targetState, message = "Invalid lifecycle transition or content validation failed." });
            })
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/content/scenarios/workflow/{versionId:long}/publish",
            async (long versionId, [FromBody] AdminContentTransitionRequestDto? request,
                [FromServices] IAdminContentWorkflowService service,
                CancellationToken cancellationToken) =>
            {
                request ??= new AdminContentTransitionRequestDto(null, null);
                var accepted = await service.PublishScenarioAsync(versionId, request, cancellationToken);
                return accepted
                    ? Results.Ok(new { accepted = true, versionId, lifecycleState = "Released" })
                    : Results.Conflict(new { accepted = false, versionId, message = "Only a validated Approved version can be published." });
            })
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/content/scenarios/workflow/{versionId:long}/rollback",
            async (long versionId, [FromBody] AdminContentTransitionRequestDto? request,
                [FromServices] IAdminContentWorkflowService service,
                CancellationToken cancellationToken) =>
            {
                request ??= new AdminContentTransitionRequestDto(null, null);
                var accepted = await service.RollbackScenarioAsync(versionId, request, cancellationToken);
                return accepted
                    ? Results.Ok(new { accepted = true, versionId, lifecycleState = "Released" })
                    : Results.Conflict(new { accepted = false, versionId, message = "Only a validated archived version can be restored." });
            })
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("admin-content");

        foreach (var entity in SchemaEntities)
        {
            app.MapGet($"/api/admin/content/{entity}/workflow",
                async ([FromServices] IAdminContentWorkflowService service, CancellationToken cancellationToken) =>
                    Results.Ok(await service.GetBundleWorkflowAsync(entity, cancellationToken)))
                .RequireAuthorization("AdminOnly")
                .RequireRateLimiting("admin-content");

            app.MapPost($"/api/admin/content/{entity}/drafts",
                async ([FromBody] AdminContentDraftRequestDto? request,
                    [FromServices] IAdminContentWorkflowService service,
                    CancellationToken cancellationToken) =>
                {
                    if (request is null || string.IsNullOrWhiteSpace(request.PayloadJson))
                        return Results.ValidationProblem(new Dictionary<string, string[]> { ["payloadJson"] = ["A JSON payload is required."] });
                    if (request.PayloadJson.Length > 2_000_000)
                        return Results.ValidationProblem(new Dictionary<string, string[]> { ["payloadJson"] = ["Payload cannot exceed 2 MB."] });

                    var result = await service.CreateBundleDraftAsync(entity, request, cancellationToken);
                    if (result.VersionId is null)
                        return Results.BadRequest(result.Validation);
                    return Results.Created($"/api/admin/content/{entity}/workflow/{result.VersionId}", new
                    {
                        versionId = result.VersionId.Value,
                        validation = result.Validation
                    });
                })
                .RequireAuthorization("AdminOnly")
                .RequireRateLimiting("admin-content");

            app.MapPost("/api/admin/content/" + entity + "/workflow/{versionId:long}/transition/{targetState}",
                async (long versionId, string targetState, [FromBody] AdminContentTransitionRequestDto? request,
                    [FromServices] IAdminContentWorkflowService service,
                    CancellationToken cancellationToken) =>
                {
                    request ??= new AdminContentTransitionRequestDto(null, null);
                    var accepted = await service.TransitionBundleAsync(entity, versionId, targetState, request, cancellationToken);
                    return accepted
                        ? Results.Ok(new { accepted = true, versionId, targetState })
                        : Results.Conflict(new { accepted = false, versionId, targetState, message = "Invalid lifecycle transition or content validation failed." });
                })
                .RequireAuthorization("AdminOnly")
                .RequireRateLimiting("admin-content");

            app.MapPost("/api/admin/content/" + entity + "/workflow/{versionId:long}/publish",
                async (long versionId, [FromBody] AdminContentTransitionRequestDto? request,
                    [FromServices] IAdminContentWorkflowService service,
                    CancellationToken cancellationToken) =>
                {
                    request ??= new AdminContentTransitionRequestDto(null, null);
                    var accepted = await service.PublishBundleAsync(entity, versionId, request, cancellationToken);
                    return accepted
                        ? Results.Ok(new { accepted = true, versionId, lifecycleState = "Released" })
                        : Results.Conflict(new { accepted = false, versionId, message = "Only a validated Approved version can be published." });
                })
                .RequireAuthorization("AdminOnly")
                .RequireRateLimiting("admin-content");

            app.MapPost("/api/admin/content/" + entity + "/workflow/{versionId:long}/rollback",
                async (long versionId, [FromBody] AdminContentTransitionRequestDto? request,
                    [FromServices] IAdminContentWorkflowService service,
                    CancellationToken cancellationToken) =>
                {
                    request ??= new AdminContentTransitionRequestDto(null, null);
                    var accepted = await service.RollbackBundleAsync(entity, versionId, request, cancellationToken);
                    return accepted
                        ? Results.Ok(new { accepted = true, versionId, lifecycleState = "Released" })
                        : Results.Conflict(new { accepted = false, versionId, message = "Only a validated archived version can be restored." });
                })
                .RequireAuthorization("AdminOnly")
                .RequireRateLimiting("admin-content");
        }

        return app;
    }
}