namespace Alarm112.Contracts;

public sealed record LocalizedTextBundleDto(
    string Culture,
    string FallbackCulture,
    IReadOnlyDictionary<string, string> Entries);

public sealed record LocalizedKeyTextDto(
    string Key,
    string Text);

public sealed record LocalizedHomeCardDto(
    string Id,
    string Type,
    string LabelKey,
    string Label,
    string State,
    string Route);

public sealed record LocalizedHomeHubDto(
    string DefaultScreen,
    string? ContinueSessionId,
    string ContinueLabelKey,
    string ContinueLabel,
    string ContinueSummaryKey,
    string ContinueSummary,
    IReadOnlyList<LocalizedHomeCardDto> Cards);

public sealed record LocalizedCampaignMissionNodeDto(
    string MissionId,
    string NodeType,
    string State,
    double PositionX,
    double PositionY,
    string TitleKey,
    string Title);

public sealed record LocalizedCampaignChapterDto(
    string ChapterId,
    string TitleKey,
    string Title,
    string ThemeId,
    double Progress,
    IReadOnlyList<LocalizedCampaignMissionNodeDto> Nodes);

public sealed record LocalizedCampaignMissionEntryDto(
    string MissionId,
    string TitleKey,
    string Title,
    string ChapterId,
    string ChapterTitle,
    int EstimatedMinutes,
    string Difficulty,
    string RecommendedRole,
    string RecommendedRoleLabel,
    string WeatherPreset,
    string TimeOfDay,
    IReadOnlyList<string> StartingUnits,
    IReadOnlyList<LocalizedKeyTextDto> RiskTags,
    IReadOnlyList<string> Rewards,
    int AvailableSlots,
    string DefaultBotFillMode);

public sealed record LocalizedMissionBriefingDto(
    string MissionId,
    string TitleKey,
    string Title,
    string Difficulty,
    int EstimatedMinutes,
    string WeatherPreset,
    string TimeOfDay,
    IReadOnlyList<LocalizedKeyTextDto> PrimaryObjectives,
    IReadOnlyList<LocalizedKeyTextDto> SecondaryObjectives,
    IReadOnlyList<LocalizedKeyTextDto> RiskTags,
    IReadOnlyList<LocalizedKeyTextDto> RecommendedRoles,
    IReadOnlyList<string> SuggestedUnits,
    string SpeakerPortraitId,
    string SpeakerLineKey,
    string SpeakerLine,
    IReadOnlyList<string> Hotspots);

public sealed record LocalizedQuickPlayBootstrapDto(
    string ScenarioId,
    string Difficulty,
    string PreferredRole,
    string PreferredRoleLabel,
    bool AutoFillBots,
    IReadOnlyCollection<string> IncidentIds,
    IReadOnlyCollection<LocalizedKeyTextDto> RecommendedRoles);

public sealed record LocalizedShowcaseMissionStepDto(
    string StepId,
    string TitleKey,
    string Title,
    string DescriptionKey,
    string Description,
    int Order,
    bool IsMandatory);

public sealed record LocalizedShowcaseMissionDto(
    string MissionId,
    string TitleKey,
    string Title,
    string RecommendedRole,
    string RecommendedRoleLabel,
    int EstimatedDurationSeconds,
    IReadOnlyList<LocalizedShowcaseMissionStepDto> Steps);
