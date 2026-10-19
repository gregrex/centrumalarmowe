using System.ComponentModel.DataAnnotations;
using System.Net.Http.Headers;
using Alarm112.AdminWeb.Mail;
using Alarm112.AdminWeb.Models;
using Alarm112.AdminWeb.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace Alarm112.AdminWeb.Endpoints;

internal static class DashboardEndpoints
{
    public static IEndpointRouteBuilder MapDashboardEndpoints(
        this IEndpointRouteBuilder app,
        Uri apiBaseUri,
        AdminApiAuthOptions adminApiAuth,
        AdminApiAuthOptions demoUserApiAuth)
    {
        app.MapPost("/api/public/contact",
            async (ContactLeadRequestDto request, ILoggerFactory loggerFactory, IContactMailSender mailSender, CancellationToken cancellationToken) =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (string.IsNullOrWhiteSpace(request.Name) ||
                    string.IsNullOrWhiteSpace(request.Email) ||
                    string.IsNullOrWhiteSpace(request.Message))
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["general"] = ["Name, email and message are required."]
                    });
                }

                if (request.Name.Length > 120 || request.Email.Length > 200 || request.Company?.Length > 120 || request.Message.Length > 2000)
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["general"] = ["One or more fields exceed the allowed length."]
                    });
                }

                if (!new EmailAddressAttribute().IsValid(request.Email))
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["email"] = ["Email must be a valid email address."]
                    });
                }

                var logger = loggerFactory.CreateLogger("LandingContact");
                logger.LogInformation("Landing contact lead captured for {Email} from {Company}", request.Email, request.Company ?? "n/a");

                if (mailSender.Enabled)
                {
                    if (!mailSender.IsConfigured)
                    {
                        logger.LogError("SMTP is enabled but its configuration is incomplete.");
                        return Results.Problem("Kontakt chwilowo niedostępny. Spróbuj ponownie później.", statusCode: StatusCodes.Status503ServiceUnavailable);
                    }

                    try
                    {
                        await mailSender.SendAsync(request.Name, request.Email, request.Company, request.Message, cancellationToken);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        logger.LogError(exception, "SMTP delivery failed for contact lead.");
                        return Results.Problem("Nie udało się wysłać wiadomości. Spróbuj ponownie później.", statusCode: StatusCodes.Status503ServiceUnavailable);
                    }
                }

                return Results.Accepted("/app", new ContactLeadResponseDto(
                    "accepted",
                    "Dziekujemy. Zgloszenie demo zostalo zapisane do follow-up.",
                    DateTimeOffset.UtcNow));
            }).RequireRateLimiting("contact");

        app.MapGet("/api/user/dashboard",
            async (IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("UserDashboard");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);

                var health = await DashboardDataFetcher.FetchHealthAsync(client, logger, cancellationToken);
                DashboardDataFetcher.ApplyApiTokenIfConfigured(client, demoUserApiAuth);

                var home = await DashboardDataFetcher.FetchHomeHubAsync(client, logger, cancellationToken);
                var chapters = await DashboardDataFetcher.FetchCampaignChaptersAsync(client, logger, cancellationToken);
                var missionEntry = await DashboardDataFetcher.FetchMissionEntryAsync(client, logger, cancellationToken);
                var briefing = await DashboardDataFetcher.FetchMissionBriefingAsync(client, logger, cancellationToken);
                var quickPlay = await DashboardDataFetcher.FetchQuickPlayBootstrapAsync(client, logger, cancellationToken);
                var showcase = await DashboardDataFetcher.FetchShowcaseMissionAsync(client, logger, cancellationToken);

                return Results.Ok(new UserDashboardSummaryDto(
                    health,
                    home,
                    chapters,
                    missionEntry,
                    briefing,
                    quickPlay,
                    showcase,
                    new UserDashboardCallToActionDto(
                        "Uruchom demo",
                        "/app",
                        "Otworz panel operatora i scenariusz showcase od razu po starcie stacka.")));
            }).RequireRateLimiting("public");

        app.MapGet("/api/ops/dashboard", () => Results.Ok(new
        {
            city = "Nowogród",
            updatedAt = "09:42",
            status = "SIEĆ STABILNA",
            incidents = new[]
            {
                new { id = "ZGŁ. 01", location = "UL. RZECZNA", type = "WYPAD. DROGOWY", priority = 1, x = 52, y = 53 },
                new { id = "ZGŁ. 02", location = "OS. PÓŁNOC", type = "ZADYMIENIE", priority = 2, x = 32, y = 27 },
                new { id = "ZGŁ. 03", location = "PARK MIEJSKI", type = "POMOC PATROLU", priority = 3, x = 72, y = 68 }
            },
            units = new[]
            {
                new { id = "ZRM-02", role = "MEDYCZNA", eta = "1 MIN", state = "W DRODZE", marker = "M", color = "medical", x = 29, y = 72 },
                new { id = "JRG-1", role = "STRAŻ", eta = "2 MIN", state = "W DRODZE", marker = "S", color = "fire", x = 69, y = 69 },
                new { id = "PATROL-4", role = "POLICJA", eta = "3 MIN", state = "W DRODZE", marker = "P", color = "police", x = 80, y = 35 },
                new { id = "BOT-OPS", role = "WSPARCIE AI", eta = "GOTOWY", state = "ONLINE", marker = "B", color = "bot", x = 61, y = 31 }
            }
        })).RequireRateLimiting("public");

        app.MapGet("/api/admin/dashboard",
            async (IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
            {
                var logger = loggerFactory.CreateLogger("AdminDashboard");
                using var client = httpClientFactory.CreateClient();
                client.BaseAddress = apiBaseUri;
                client.Timeout = TimeSpan.FromSeconds(5);

                var health = await DashboardDataFetcher.FetchHealthAsync(client, logger, cancellationToken);

                if (DashboardDataFetcher.TryCreateApiAccessToken(adminApiAuth) is not { } accessToken)
                {
                    return Results.Ok(new AdminDashboardSummaryDto(
                        health,
                        new AdminDashboardSessionsDto("auth-not-configured", null, "Skonfiguruj ApiAuth:Jwt:* w AdminWeb.", null, null, null),
                        new AdminDashboardContentDto("auth-not-configured", null, "Skonfiguruj ApiAuth:Jwt:* w AdminWeb.", null),
                        new AdminDashboardIncidentsDto("auth-not-configured", null, null, "Skonfiguruj ApiAuth:Jwt:* w AdminWeb.", null),
                        new AdminDashboardUnitsDto("auth-not-configured", null, null, null, "Skonfiguruj ApiAuth:Jwt:* w AdminWeb.", null),
                        new AdminDashboardBotActivityDto("auth-not-configured", null, [], null),
                        new AdminDashboardFeatureFlagsDto("auth-not-configured", 0, 0, [], null),
                        new AdminDashboardLegalDto("auth-not-configured", null, null, [], null),
                        new AdminDashboardAdsDto("auth-not-configured", false, false, false, false, false, null, false, false, false, false, "KeepContentLocked", null)));
                }

                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

                var sessionIds = await DashboardDataFetcher.FetchSessionIdsAsync(client, logger, cancellationToken);
                var sessions = await DashboardDataFetcher.FetchSessionsAsync(client, logger, sessionIds, cancellationToken);
                var content = await DashboardDataFetcher.FetchContentAsync(client, logger, cancellationToken);
                var incidents = await DashboardDataFetcher.FetchIncidentsAsync(client, logger, sessionIds, cancellationToken);
                var units = await DashboardDataFetcher.FetchUnitsAsync(client, logger, sessionIds, cancellationToken);
                var botActivity = await DashboardDataFetcher.FetchBotActivityAsync(client, logger, sessionIds, cancellationToken);
                var featureFlags = await DashboardDataFetcher.FetchFeatureFlagsAsync(client, logger, cancellationToken);
                var legal = await DashboardDataFetcher.FetchLegalReadinessAsync(client, logger, cancellationToken);
                var ads = await DashboardDataFetcher.FetchAdsReadinessAsync(client, logger, cancellationToken);

                return Results.Ok(new AdminDashboardSummaryDto(health, sessions, content, incidents, units, botActivity, featureFlags, legal, ads));
            }).RequireRateLimiting("admin");

        return app;
    }
}
