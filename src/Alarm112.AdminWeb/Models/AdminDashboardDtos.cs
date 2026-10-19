using Alarm112.Contracts;

namespace Alarm112.AdminWeb.Models;

internal sealed record AdminApiAuthOptions(
    string? SigningKey,
    string Issuer,
    string Audience,
    string Subject,
    string Role);

internal sealed record AdminDashboardSummaryDto(
    AdminDashboardApiDto Api,
    AdminDashboardSessionsDto Sessions,
    AdminDashboardContentDto Content,
    AdminDashboardIncidentsDto Incidents,
    AdminDashboardUnitsDto Units,
    AdminDashboardBotActivityDto BotActivity,
    AdminDashboardFeatureFlagsDto FeatureFlags,
    AdminDashboardLegalDto Legal,
    AdminDashboardAdsDto Ads);

internal sealed record UserDashboardSummaryDto(
    AdminDashboardApiDto Api,
    UserDashboardHomeDto Home,
    UserDashboardChaptersDto Chapters,
    UserDashboardMissionEntryDto MissionEntry,
    UserDashboardBriefingDto Briefing,
    UserDashboardQuickPlayDto QuickPlay,
    UserDashboardShowcaseDto Showcase,
    UserDashboardCallToActionDto CallToAction);

internal sealed record UserDashboardHomeDto(
    string Status,
    string? DefaultScreen,
    string? ContinueSummary,
    string? ContinueSessionId,
    IReadOnlyCollection<HomeCardDto> Cards,
    string? Error);

internal sealed record UserDashboardChaptersDto(
    string Status,
    int? ChapterCount,
    int? MissionNodeCount,
    IReadOnlyCollection<CampaignChapterDto> Chapters,
    string? Error);

internal sealed record UserDashboardMissionEntryDto(
    string Status,
    string? MissionId,
    string? TitleKey,
    string? Difficulty,
    string? RecommendedRole,
    IReadOnlyCollection<string> RiskTags,
    string? Error);

internal sealed record UserDashboardBriefingDto(
    string Status,
    string? TitleKey,
    string? Difficulty,
    int? EstimatedMinutes,
    IReadOnlyCollection<string> PrimaryObjectives,
    IReadOnlyCollection<string> RecommendedRoles,
    string? Error);

internal sealed record UserDashboardQuickPlayDto(
    string Status,
    string? ScenarioId,
    string? Difficulty,
    string? PreferredRole,
    int? IncidentCount,
    IReadOnlyCollection<string> RecommendedRoles,
    string? Error);

internal sealed record UserDashboardShowcaseDto(
    string Status,
    string? MissionId,
    string? Title,
    string? RecommendedRole,
    IReadOnlyCollection<ShowcaseMissionStepDto> Steps,
    string? Error);

internal sealed record UserDashboardCallToActionDto(
    string Label,
    string Href,
    string Description);

internal sealed record AdminDashboardApiDto(
    string Status,
    string? Version,
    string? Service,
    string? Store,
    string? Error,
    int? ActiveSessions,
    bool? SessionGcEnabled);

internal sealed record AdminDashboardSessionsDto(
    string Status,
    int? TotalCount,
    string? Summary,
    string? RoleSummary,
    int? BotBackfillCount,
    string? Error);

internal sealed record AdminDashboardContentDto(
    string Status,
    int? IssueCount,
    string? Summary,
    string? Error);

internal sealed record AdminDashboardIncidentsDto(
    string Status,
    int? TotalCount,
    int? CriticalCount,
    string? Summary,
    string? Error);

internal sealed record AdminDashboardUnitsDto(
    string Status,
    int? TotalCount,
    int? AvailableCount,
    int? BotBackfillCount,
    string? Summary,
    string? Error);

internal sealed record AdminHealthResponseDto(
    bool Ok,
    string Service,
    string Version,
    string Store);

internal sealed record AdminBackendHealthResponseDto(
    bool Ok,
    string Service,
    string Version,
    string Store,
    int ActiveSessions,
    bool SessionGcEnabled);

internal sealed record AdminSessionsResponseDto(
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    IReadOnlyCollection<string> Items);

internal sealed record ContactLeadRequestDto(
    string Name,
    string Email,
    string? Company,
    string Message);

internal sealed record ContactLeadResponseDto(
    string Status,
    string Message,
    DateTimeOffset ReceivedAt);

internal sealed record FeatureFlagOverridePayload(bool Value);

internal sealed record BotActivityResponseDto(
    string SessionId,
    IReadOnlyCollection<BotActivityEntryApiDto> Entries);

internal sealed record BotActivityEntryApiDto(
    string Role,
    string ActionType,
    string Reason,
    DateTimeOffset Timestamp);

internal sealed record AdminDashboardBotActivityDto(
    string Status,
    string? SessionId,
    IReadOnlyCollection<BotActionEntryDto> Entries,
    string? Error);

internal sealed record BotActionEntryDto(
    string Role,
    string ActionType,
    string Reason,
    DateTimeOffset Timestamp);

internal sealed record AdminDashboardFeatureFlagsDto(
    string Status,
    int TotalCount,
    int EnabledCount,
    IReadOnlyCollection<FeatureFlagEntryDto> Flags,
    string? Error);

internal sealed record AdminDashboardLegalDto(
    string Status,
    bool? ProductionReady,
    string? ShortName,
    IReadOnlyCollection<string> MissingRequirements,
    string? Error);

internal sealed record AdminDashboardAdsDto(
    string Status,
    bool AdsEnabled,
    bool AdSenseAutoAdsEnabled,
    bool RewardedAdsEnabled,
    bool RewardedSsvEnabled,
    bool RewardedSsvStrictMode,
    string? CmpProvider,
    bool CmpConfiguredForProduction,
    bool AndroidIdsConfigured,
    bool IosIdsConfigured,
    bool CanRequestAndroidRewardedAds,
    string? AdsDisabledAccessPolicy,
    string? Error);

internal sealed record LegalReadinessResponseDto(
    bool IsProductionReady,
    string ShortName,
    IReadOnlyCollection<string> MissingRequirements);

internal sealed record AdsReadinessResponseDto(
    bool AdsEnabled,
    bool AdSenseAutoAdsEnabled,
    bool RewardedAdsEnabled,
    bool RewardedSsvEnabled,
    bool RewardedSsvStrictMode,
    string? CmpProvider,
    bool CmpConfiguredForProduction,
    bool AndroidIdsConfigured,
    bool IosIdsConfigured,
    bool CanRequestAndroidRewardedAds,
    string AdsDisabledAccessPolicy);

internal sealed record FeatureFlagEntryDto(
    string Key,
    bool Value,
    string Description,
    bool IsServerSourced);
