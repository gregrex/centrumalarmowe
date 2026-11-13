using System.Net.Http.Json;
using System.Text;
using Alarm112.AdminWeb.Models;
using Alarm112.AdminWeb.Services;
using Alarm112.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace Alarm112.AdminWeb.Endpoints;

internal static class AdminProxyEndpoints
{
    public static IEndpointRouteBuilder MapAdminProxyEndpoints(
        this IEndpointRouteBuilder app,
        Uri apiBaseUri,
        AdminApiAuthOptions adminApiAuth)
    {
        app.MapGet("/api/admin/bot-activity-proxy",
            async (string? sessionId, IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminBotActivity");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);

                if (string.IsNullOrWhiteSpace(sessionId))
                {
                    var ids = await DashboardDataFetcher.FetchSessionIdsAsync(client, logger, cancellationToken);
                    sessionId = ids.FirstOrDefault();
                }

                if (string.IsNullOrWhiteSpace(sessionId))
                    return Results.Ok(new AdminDashboardBotActivityDto("no-sessions", null, [], null));

                var activity = await DashboardDataFetcher.FetchBotActivityAsync(client, logger, [sessionId], cancellationToken);
                return Results.Ok(activity);
            }).RequireRateLimiting("admin");

        app.MapGet("/api/admin/scenarios-proxy",
            async (IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminScenarioCatalog");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.GetAsync("/api/v1/admin/content/scenarios", cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not read scenario catalog.");
                    return Results.Problem("Scenario catalog is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");

        app.MapGet("/api/admin/scenario-workflow-proxy",
            async (IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminScenarioWorkflow");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.GetAsync("/api/v1/admin/content/scenarios/workflow", cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not read scenario workflow.");
                    return Results.Problem("Scenario workflow is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/scenario-drafts-proxy",
            async (AdminScenarioDraftRequestDto request, IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminScenarioWorkflow");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.PostAsJsonAsync("/api/v1/admin/content/scenarios/drafts", request, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not create scenario draft.");
                    return Results.Problem("Scenario draft is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/scenario-workflow/{versionId:long}/transition-proxy/{targetState}",
            async (long versionId, string targetState, AdminContentTransitionRequestDto request,
                IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminScenarioWorkflow");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.PostAsJsonAsync(
                        $"/api/v1/admin/content/scenarios/workflow/{versionId}/transition/{Uri.EscapeDataString(targetState)}",
                        request, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not transition scenario version {VersionId}.", versionId);
                    return Results.Problem("Scenario transition is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/scenario-workflow/{versionId:long}/publish-proxy",
            async (long versionId, AdminContentTransitionRequestDto request,
                IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminScenarioWorkflow");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.PostAsJsonAsync(
                        $"/api/v1/admin/content/scenarios/workflow/{versionId}/publish", request, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not publish scenario version {VersionId}.", versionId);
                    return Results.Problem("Scenario publish is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/scenario-workflow/{versionId:long}/rollback-proxy",
            async (long versionId, AdminContentTransitionRequestDto request,
                IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminScenarioWorkflow");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.PostAsJsonAsync(
                        $"/api/v1/admin/content/scenarios/workflow/{versionId}/rollback", request, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not rollback scenario version {VersionId}.", versionId);
                    return Results.Problem("Scenario rollback is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");


        app.MapGet("/api/admin/bundle-workflow-proxy/{entity}",
            async (string entity, IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminContentBundle");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.GetAsync($"/api/v1/admin/content/{Uri.EscapeDataString(entity)}/workflow", cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not read bundle workflow for {Entity}.", entity);
                    return Results.Problem("Bundle workflow is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/bundle-draft-proxy/{entity}",
            async (string entity, AdminContentDraftRequestDto request, IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminContentBundle");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.PostAsJsonAsync($"/api/v1/admin/content/{Uri.EscapeDataString(entity)}/drafts", request, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not create bundle draft for {Entity}.", entity);
                    return Results.Problem("Bundle draft is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/bundle-workflow-proxy/{entity}/{versionId:long}/transition/{targetState}",
            async (string entity, long versionId, string targetState, AdminContentTransitionRequestDto request,
                IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminContentBundle");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.PostAsJsonAsync(
                        $"/api/v1/admin/content/{Uri.EscapeDataString(entity)}/workflow/{versionId}/transition/{Uri.EscapeDataString(targetState)}",
                        request, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not transition bundle version {VersionId} for {Entity}.", versionId, entity);
                    return Results.Problem("Bundle transition is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/bundle-workflow-proxy/{entity}/{versionId:long}/publish",
            async (string entity, long versionId, AdminContentTransitionRequestDto request,
                IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminContentBundle");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.PostAsJsonAsync(
                        $"/api/v1/admin/content/{Uri.EscapeDataString(entity)}/workflow/{versionId}/publish", request, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not publish bundle version {VersionId} for {Entity}.", versionId, entity);
                    return Results.Problem("Bundle publish is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/bundle-workflow-proxy/{entity}/{versionId:long}/rollback",
            async (string entity, long versionId, AdminContentTransitionRequestDto request,
                IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminContentBundle");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.PostAsJsonAsync(
                        $"/api/v1/admin/content/{Uri.EscapeDataString(entity)}/workflow/{versionId}/rollback", request, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not rollback bundle version {VersionId} for {Entity}.", versionId, entity);
                    return Results.Problem("Bundle rollback is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");        app.MapGet("/api/admin/operations-catalog-proxy",
            async (IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminOperationsCatalog");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.GetAsync("/api/v1/admin/content/operations", cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not read operations catalog.");
                    return Results.Problem("Operations catalog is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");

        app.MapGet("/api/admin/sessions-proxy",
            async (int? page, int? pageSize, string? state,
                IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminSessions");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    var query = new List<string>
                    {
                        $"page={Math.Max(page ?? 1, 1)}",
                        $"pageSize={Math.Clamp(pageSize ?? 20, 1, 100)}"
                    };
                    if (!string.IsNullOrWhiteSpace(state))
                        query.Add($"state={Uri.EscapeDataString(state)}");
                    using var response = await client.GetAsync("/api/v1/admin/sessions?" + string.Join("&", query), cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not list sessions.");
                    return Results.Problem("Session list is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");

        app.MapGet("/api/admin/session-roster-proxy/{sessionId}",
            async (string sessionId,
                IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminSessionRoster");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.GetAsync(
                        $"/api/v1/admin/sessions/{Uri.EscapeDataString(sessionId)}/members", cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not read session roster for {SessionId}.", sessionId);
                    return Results.Problem("Session roster is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/session-end-proxy/{sessionId}",
            async (string sessionId,
                IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminSessions");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.PostAsync(
                        $"/api/v1/admin/sessions/{Uri.EscapeDataString(sessionId)}/end", null, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not end session {SessionId}.", sessionId);
                    return Results.Problem("Session termination is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin");

        app.MapGet("/api/admin/telemetry-runtime-proxy",
            async (IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminRuntimeTelemetry");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.GetAsync("/api/v1/admin/telemetry/runtime", cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not read runtime telemetry.");
                    return Results.Problem("Runtime telemetry is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");

        app.MapGet("/api/admin/telemetry-dashboard-proxy",
            async (DateTimeOffset? fromUtc, DateTimeOffset? toUtc, int? limit,
                IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminTelemetryDashboard");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    var query = new List<string>();
                    if (fromUtc.HasValue) query.Add($"fromUtc={Uri.EscapeDataString(fromUtc.Value.ToString("O"))}");
                    if (toUtc.HasValue) query.Add($"toUtc={Uri.EscapeDataString(toUtc.Value.ToString("O"))}");
                    if (limit.HasValue) query.Add($"limit={Math.Clamp(limit.Value, 1, 5000)}");
                    var path = "/api/v1/admin/telemetry/dashboard" + (query.Count == 0 ? "" : "?" + string.Join("&", query));
                    using var response = await client.GetAsync(path, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not read historical telemetry dashboard.");
                    return Results.Problem("Historical telemetry is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");

        app.MapGet("/api/admin/liveops-feedback-proxy",
            async (string? buildId, string? status, int? limit,
                IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminLiveOpsFeedback");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    var query = new List<string>();
                    if (!string.IsNullOrWhiteSpace(buildId)) query.Add($"buildId={Uri.EscapeDataString(buildId)}");
                    if (!string.IsNullOrWhiteSpace(status)) query.Add($"status={Uri.EscapeDataString(status)}");
                    if (limit.HasValue) query.Add($"limit={Math.Clamp(limit.Value, 1, 500)}");
                    var path = "/api/v1/admin/liveops/feedback" + (query.Count == 0 ? "" : "?" + string.Join("&", query));
                    using var response = await client.GetAsync(path, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not read LiveOps feedback.");
                    return Results.Problem("LiveOps feedback is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/liveops-feedback-proxy",
            async (LiveOpsFeedbackRequestDto request, IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminLiveOpsFeedback");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.PostAsJsonAsync("/api/v1/admin/liveops/feedback", request, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not create LiveOps feedback.");
                    return Results.Problem("LiveOps feedback is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");

        app.MapPut("/api/admin/liveops-feedback-proxy/{id:long}",
            async (long id, LiveOpsFeedbackUpdateDto request, IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminLiveOpsFeedback");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.PutAsJsonAsync($"/api/v1/admin/liveops/feedback/{id}", request, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not update LiveOps feedback {FeedbackId}.", id);
                    return Results.Problem("LiveOps feedback is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin-content");

        app.MapPost("/api/admin/bot-takeover-proxy",
            async (string? sessionId, string? role, IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminBotTakeover");
                if (string.IsNullOrWhiteSpace(role))
                    return Results.ValidationProblem(new Dictionary<string, string[]> { ["role"] = ["Role is required."] });

                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    if (string.IsNullOrWhiteSpace(sessionId))
                    {
                        var ids = await DashboardDataFetcher.FetchSessionIdsAsync(client, logger, cancellationToken);
                        sessionId = ids.FirstOrDefault();
                    }

                    if (string.IsNullOrWhiteSpace(sessionId))
                        return Results.NotFound(new { accepted = false, message = "No active session is available." });

                    using var response = await client.PostAsync(
                        $"/api/v1/admin/sessions/{Uri.EscapeDataString(sessionId)}/disconnect?role={Uri.EscapeDataString(role)}",
                        content: null,
                        cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", Encoding.UTF8,
                        (int)response.StatusCode);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not trigger bot takeover for role {Role}.", role);
                    return Results.Problem("Bot takeover is temporarily unavailable.", statusCode: 503);
                }
            }).RequireRateLimiting("admin");

        app.MapGet("/api/admin/feature-flags-proxy",
            async (IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminFeatureFlags");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                var flags = await DashboardDataFetcher.FetchFeatureFlagsAsync(client, logger, cancellationToken);
                return Results.Ok(flags);
            }).RequireRateLimiting("admin");

        app.MapPost("/api/admin/feature-flags-proxy/{key}",
            async (string key, FeatureFlagOverridePayload body, IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminFeatureFlags");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, adminApiAuth);
                try
                {
                    using var response = await client.PostAsJsonAsync($"/api/v1/admin/feature-flags/{key}", body, cancellationToken);
                    if (!response.IsSuccessStatusCode)
                        return Results.Problem($"API returned {(int)response.StatusCode}");
                    return Results.Ok(new { key, value = body.Value, applied = true });
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "AdminWeb could not set feature flag {Key}", key);
                    return Results.Problem(ex.Message);
                }
            }).RequireRateLimiting("admin");

        return app;
    }
}
