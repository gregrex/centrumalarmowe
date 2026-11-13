using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Alarm112.AdminWeb.Models;
using Alarm112.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace Alarm112.AdminWeb.Services;

internal static class DashboardDataFetcher
{
    public static void ApplyApiTokenIfConfigured(HttpClient client, AdminApiAuthOptions options)
    {
        if (TryCreateApiAccessToken(options) is { } accessToken)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
    }

    public static string? TryCreateApiAccessToken(AdminApiAuthOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.SigningKey) || options.SigningKey.Length < 32)
            return null;

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            options.Issuer,
            options.Audience,
            [
                new Claim(JwtRegisteredClaimNames.Sub, options.Subject),
                new Claim(ClaimTypes.Name, options.Subject),
                new Claim(ClaimTypes.Role, options.Role)
            ],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public static async Task<AdminDashboardApiDto> FetchHealthAsync(
        HttpClient client,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            using var backendResponse = await client.GetAsync("/health/backend", cancellationToken);
            if (backendResponse.IsSuccessStatusCode)
            {
                var backendPayload = await backendResponse.Content.ReadFromJsonAsync<AdminBackendHealthResponseDto>(cancellationToken);
                return new AdminDashboardApiDto(
                    "online",
                    backendPayload?.Version ?? "v26",
                    backendPayload?.Service ?? "Alarm112.Api",
                    backendPayload?.Store,
                    null,
                    backendPayload?.ActiveSessions,
                    backendPayload?.SessionGcEnabled);
            }

            using var response = await client.GetAsync("/health", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new AdminDashboardApiDto(
                    "offline",
                    null,
                    $"HTTP {(int)response.StatusCode}",
                    null,
                    $"Backend returned {(int)response.StatusCode}.",
                    null,
                    null);
            }

            var payload = await response.Content.ReadFromJsonAsync<AdminHealthResponseDto>(cancellationToken);
            return new AdminDashboardApiDto(
                "online",
                payload?.Version ?? "v26",
                payload?.Service ?? "Alarm112.Api",
                payload?.Store,
                null,
                null,
                null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Dashboard could not read API health.");
            return new AdminDashboardApiDto("offline", null, null, null, ex.Message, null, null);
        }
    }

    public static async Task<UserDashboardHomeDto> FetchHomeHubAsync(
        HttpClient client,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync("/api/v1/home-hub", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new UserDashboardHomeDto("unavailable", null, null, null, [], $"HTTP {(int)response.StatusCode}");
            }

            var payload = await response.Content.ReadFromJsonAsync<HomeHubDto>(cancellationToken);
            return new UserDashboardHomeDto(
                "ok",
                payload?.DefaultScreen,
                payload?.ContinueSummary,
                payload?.ContinueSessionId,
                payload?.Cards ?? [],
                null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "User dashboard could not read home hub.");
            return new UserDashboardHomeDto("unavailable", null, null, null, [], ex.Message);
        }
    }

    public static async Task<UserDashboardChaptersDto> FetchCampaignChaptersAsync(
        HttpClient client,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync("/api/v1/campaign-chapters/demo", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new UserDashboardChaptersDto("unavailable", null, null, [], $"HTTP {(int)response.StatusCode}");
            }

            var payload = await response.Content.ReadFromJsonAsync<IReadOnlyCollection<CampaignChapterDto>>(cancellationToken);
            var chapters = payload ?? [];
            var missionCount = chapters.Sum(chapter => chapter.Nodes.Count);

            return new UserDashboardChaptersDto(
                "ok",
                chapters.Count,
                missionCount,
                chapters,
                null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "User dashboard could not read campaign chapters.");
            return new UserDashboardChaptersDto("unavailable", null, null, [], ex.Message);
        }
    }

    public static async Task<UserDashboardMissionEntryDto> FetchMissionEntryAsync(
        HttpClient client,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync("/api/v1/mission-entry/demo", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new UserDashboardMissionEntryDto("unavailable", null, null, null, null, [], $"HTTP {(int)response.StatusCode}");
            }

            var payload = await response.Content.ReadFromJsonAsync<CampaignMissionEntryDto>(cancellationToken);
            return new UserDashboardMissionEntryDto(
                "ok",
                payload?.MissionId,
                payload?.TitleKey,
                payload?.Difficulty,
                payload?.RecommendedRole,
                payload?.RiskTags ?? [],
                null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "User dashboard could not read mission entry.");
            return new UserDashboardMissionEntryDto("unavailable", null, null, null, null, [], ex.Message);
        }
    }

    public static async Task<UserDashboardBriefingDto> FetchMissionBriefingAsync(
        HttpClient client,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync("/api/v1/mission-briefing/demo", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new UserDashboardBriefingDto("unavailable", null, null, null, [], [], $"HTTP {(int)response.StatusCode}");
            }

            var payload = await response.Content.ReadFromJsonAsync<MissionBriefingDto>(cancellationToken);
            return new UserDashboardBriefingDto(
                "ok",
                payload?.TitleKey,
                payload?.Difficulty,
                payload?.EstimatedMinutes,
                payload?.PrimaryObjectives ?? [],
                payload?.RecommendedRoles ?? [],
                null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "User dashboard could not read mission briefing.");
            return new UserDashboardBriefingDto("unavailable", null, null, null, [], [], ex.Message);
        }
    }

    public static async Task<UserDashboardQuickPlayDto> FetchQuickPlayBootstrapAsync(
        HttpClient client,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync("/api/v1/quickplay/bootstrap", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new UserDashboardQuickPlayDto("unavailable", null, null, null, null, [], $"HTTP {(int)response.StatusCode}");
            }

            var payload = await response.Content.ReadFromJsonAsync<QuickPlayBootstrapDto>(cancellationToken);
            return new UserDashboardQuickPlayDto(
                "ok",
                payload?.ScenarioId,
                payload?.Difficulty,
                payload?.PreferredRole,
                payload?.IncidentIds.Count,
                payload?.RecommendedRoles ?? [],
                null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "User dashboard could not read quick play bootstrap.");
            return new UserDashboardQuickPlayDto("unavailable", null, null, null, null, [], ex.Message);
        }
    }

    public static async Task<UserDashboardShowcaseDto> FetchShowcaseMissionAsync(
        HttpClient client,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync("/api/v1/showcase-mission/demo", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new UserDashboardShowcaseDto("unavailable", null, null, null, [], $"HTTP {(int)response.StatusCode}");
            }

            var payload = await response.Content.ReadFromJsonAsync<ShowcaseMissionDto>(cancellationToken);
            return new UserDashboardShowcaseDto(
                "ok",
                payload?.MissionId,
                payload?.Title,
                payload?.RecommendedRole,
                payload?.Steps ?? [],
                null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "User dashboard could not read showcase mission.");
            return new UserDashboardShowcaseDto("unavailable", null, null, null, [], ex.Message);
        }
    }

    public static async Task<AdminDashboardSessionsDto> FetchSessionsAsync(
        HttpClient client,
        ILogger logger,
        IReadOnlyCollection<string> sessionIds,
        CancellationToken cancellationToken)
    {
        if (sessionIds.Count == 0)
            return new AdminDashboardSessionsDto("ok", 0, "Brak aktywnych sesji.", "Role: H0/B0", 0, null);

        try
        {
            var totalCount = sessionIds.Count;
            using (var totalResponse = await client.GetAsync("/api/v1/sessions?page=1&pageSize=1", cancellationToken))
            {
                if (totalResponse.IsSuccessStatusCode)
                {
                    var totalPayload = await totalResponse.Content.ReadFromJsonAsync<AdminSessionsResponseDto>(cancellationToken);
                    if (totalPayload is not null)
                        totalCount = totalPayload.TotalCount;
                }
            }

            var roleSummary = (string?)null;
            var botBackfillCount = (int?)null;

            var snapshotResponses = await Task.WhenAll(sessionIds.Select(async sessionId =>
            {
                using var response = await client.GetAsync($"/api/v1/sessions/{sessionId}", cancellationToken);
                if (!response.IsSuccessStatusCode)
                    return null;
                return await response.Content.ReadFromJsonAsync<SessionSnapshotDto>(cancellationToken);
            }));

            var roles = snapshotResponses
                .Where(snapshot => snapshot is not null)
                .SelectMany(snapshot => snapshot!.Roles)
                .ToList();

            if (roles.Count > 0)
            {
                var humanCount = roles.Count(role => role.HasHuman);
                var botCount = roles.Count(role => role.HasBot);
                roleSummary = $"Role: H{humanCount}/B{botCount}";
                botBackfillCount = roles.Count(role => role.HasBot && !role.HasHuman);
            }

            return new AdminDashboardSessionsDto(
                "ok",
                totalCount,
                "Aktywne sesje z API.",
                roleSummary,
                botBackfillCount,
                null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Admin dashboard could not read session summary.");
            return new AdminDashboardSessionsDto("unavailable", null, null, null, null, ex.Message);
        }
    }

    public static async Task<AdminDashboardContentDto> FetchContentAsync(
        HttpClient client,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync("/api/v1/content/validate", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new AdminDashboardContentDto(
                    "unavailable",
                    null,
                    $"HTTP {(int)response.StatusCode}",
                    $"Content validation returned {(int)response.StatusCode}.");
            }

            var payload = await response.Content.ReadFromJsonAsync<ContentValidationResultDto>(cancellationToken);
            var status = payload?.IsValid == true ? "valid" : "invalid";
            var summary = payload?.IsValid == true
                ? "Brak problemow walidacji."
                : "Wykryto problemy wymagajace reakcji.";

            return new AdminDashboardContentDto(status, payload?.Issues.Count ?? 0, summary, null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Admin dashboard could not read content validation summary.");
            return new AdminDashboardContentDto("unavailable", null, null, ex.Message);
        }
    }

    public static async Task<IReadOnlyCollection<string>> FetchSessionIdsAsync(
        HttpClient client,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var sessionIds = new List<string>();
        var page = 1;
        var totalPages = 1;

        try
        {
            while (page <= totalPages)
            {
                using var response = await client.GetAsync($"/api/v1/sessions?page={page}&pageSize=100", cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("Admin dashboard could not enumerate sessions. HTTP {StatusCode}", (int)response.StatusCode);
                    return [];
                }

                var payload = await response.Content.ReadFromJsonAsync<AdminSessionsResponseDto>(cancellationToken);
                if (payload is null)
                    return [];

                sessionIds.AddRange(payload.Items);
                totalPages = Math.Max(payload.TotalPages, 1);
                page++;
            }

            return sessionIds;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Admin dashboard could not enumerate sessions.");
            return [];
        }
    }

    public static async Task<AdminDashboardIncidentsDto> FetchIncidentsAsync(
        HttpClient client,
        ILogger logger,
        IReadOnlyCollection<string> sessionIds,
        CancellationToken cancellationToken)
    {
        if (sessionIds.Count == 0)
            return new AdminDashboardIncidentsDto("ok", 0, 0, "Brak aktywnych sesji.", null);

        try
        {
            var boards = await Task.WhenAll(sessionIds.Select(async sessionId =>
            {
                using var response = await client.GetAsync($"/api/v1/sessions/{sessionId}/active-incidents", cancellationToken);
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadFromJsonAsync<ActiveIncidentBoardDto>(cancellationToken);
            }));

            var totalCount = boards.Sum(board => board?.ActiveCount ?? 0);
            var criticalCount = boards.Sum(board => board?.CriticalCount ?? 0);
            var summary = criticalCount > 0
                ? $"{totalCount} aktywne / {criticalCount} krytyczne."
                : $"{totalCount} aktywne / brak krytycznych.";

            return new AdminDashboardIncidentsDto("ok", totalCount, criticalCount, summary, null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Admin dashboard could not aggregate incident metrics.");
            return new AdminDashboardIncidentsDto("unavailable", null, null, null, ex.Message);
        }
    }

    public static async Task<AdminDashboardUnitsDto> FetchUnitsAsync(
        HttpClient client,
        ILogger logger,
        IReadOnlyCollection<string> sessionIds,
        CancellationToken cancellationToken)
    {
        if (sessionIds.Count == 0)
            return new AdminDashboardUnitsDto("ok", 0, 0, 0, "Brak aktywnych sesji.", null);

        try
        {
            var unitsPerSession = await Task.WhenAll(sessionIds.Select(async sessionId =>
            {
                using var response = await client.GetAsync($"/api/v1/sessions/{sessionId}/units/runtime", cancellationToken);
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadFromJsonAsync<IReadOnlyCollection<UnitRuntimeDto>>(cancellationToken);
            }));

            var units = unitsPerSession
                .Where(collection => collection is not null)
                .SelectMany(collection => collection!)
                .ToList();

            var totalCount = units.Count;
            var availableCount = units.Count(unit => unit.Available);
            var botBackfillCount = units.Count(unit => unit.IsBotBackfilled);
            var summary = $"{availableCount} dostepne z {totalCount} runtime, boty: {botBackfillCount}.";

            return new AdminDashboardUnitsDto("ok", totalCount, availableCount, botBackfillCount, summary, null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Admin dashboard could not aggregate unit metrics.");
            return new AdminDashboardUnitsDto("unavailable", null, null, null, null, ex.Message);
        }
    }

    public static async Task<AdminDashboardBotActivityDto> FetchBotActivityAsync(
        HttpClient client,
        ILogger logger,
        IReadOnlyCollection<string> sessionIds,
        CancellationToken cancellationToken)
    {
        if (sessionIds.Count == 0)
            return new AdminDashboardBotActivityDto("no-sessions", null, [], null);

        var sessionId = sessionIds.First();
        try
        {
            using var response = await client.GetAsync($"/api/v1/bot-activity/{sessionId}", cancellationToken);
            if (!response.IsSuccessStatusCode)
                return new AdminDashboardBotActivityDto("unavailable", sessionId, [],
                    $"HTTP {(int)response.StatusCode}");

            var payload = await response.Content.ReadFromJsonAsync<BotActivityResponseDto>(cancellationToken);
            var entries = payload?.Entries?
                .Select(e => new BotActionEntryDto(e.Role, e.ActionType, e.Reason, e.Timestamp))
                .ToList() ?? [];

            return new AdminDashboardBotActivityDto("ok", sessionId, entries, null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Admin dashboard could not read bot activity for session {SessionId}", sessionId);
            return new AdminDashboardBotActivityDto("unavailable", sessionId, [], ex.Message);
        }
    }

    public static async Task<AdminDashboardFeatureFlagsDto> FetchFeatureFlagsAsync(
        HttpClient client,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync("/api/v1/admin/feature-flags", cancellationToken);
            if (!response.IsSuccessStatusCode)
                return new AdminDashboardFeatureFlagsDto("unavailable", 0, 0, [],
                    $"HTTP {(int)response.StatusCode}");

            var payload = await response.Content.ReadFromJsonAsync<IReadOnlyCollection<FeatureFlagEntryDto>>(cancellationToken);
            var flags = payload ?? [];
            var enabledCount = flags.Count(f => f.Value);
            return new AdminDashboardFeatureFlagsDto("ok", flags.Count, enabledCount, flags.ToList(), null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Admin dashboard could not read feature flags.");
            return new AdminDashboardFeatureFlagsDto("unavailable", 0, 0, [], ex.Message);
        }
    }

    public static async Task<AdminDashboardLegalDto> FetchLegalReadinessAsync(
        HttpClient client,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync("/api/v1/admin/legal/readiness", cancellationToken);
            if (!response.IsSuccessStatusCode)
                return new AdminDashboardLegalDto("unavailable", null, null, [], $"HTTP {(int)response.StatusCode}");

            var payload = await response.Content.ReadFromJsonAsync<LegalReadinessResponseDto>(cancellationToken);
            return payload is null
                ? new AdminDashboardLegalDto("unavailable", null, null, [], "Empty legal readiness response.")
                : new AdminDashboardLegalDto("ok", payload.IsProductionReady, payload.ShortName, payload.MissingRequirements ?? [], null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Admin dashboard could not read legal readiness.");
            return new AdminDashboardLegalDto("unavailable", null, null, [], ex.Message);
        }
    }

    public static async Task<AdminDashboardAdsDto> FetchAdsReadinessAsync(
        HttpClient client,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync("/api/v1/admin/ads/readiness", cancellationToken);
            if (!response.IsSuccessStatusCode)
                return new AdminDashboardAdsDto("unavailable", false, false, false, false, false, null, false, false, false, false, null, $"HTTP {(int)response.StatusCode}");

            var payload = await response.Content.ReadFromJsonAsync<AdsReadinessResponseDto>(cancellationToken);
            return payload is null
                ? new AdminDashboardAdsDto("unavailable", false, false, false, false, false, null, false, false, false, false, null, "Empty ads readiness response.")
                : new AdminDashboardAdsDto(
                    "ok",
                    payload.AdsEnabled,
                    payload.AdSenseAutoAdsEnabled,
                    payload.RewardedAdsEnabled,
                    payload.RewardedSsvEnabled,
                    payload.RewardedSsvStrictMode,
                    payload.CmpProvider,
                    payload.CmpConfiguredForProduction,
                    payload.AndroidIdsConfigured,
                    payload.IosIdsConfigured,
                    payload.CanRequestAndroidRewardedAds,
                    payload.AdsDisabledAccessPolicy,
                    null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Admin dashboard could not read ads readiness.");
            return new AdminDashboardAdsDto("unavailable", false, false, false, false, false, null, false, false, false, false, null, ex.Message);
        }
    }
}
