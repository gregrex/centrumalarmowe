namespace Alarm112.Contracts;

public sealed record AdminScenarioCatalogDto(
    string Bundle,
    string LifecycleState,
    string Revision,
    DateTimeOffset LoadedAtUtc,
    bool IsValid,
    IReadOnlyCollection<AdminScenarioChapterDto> Chapters,
    IReadOnlyCollection<ContentValidationIssueDto> Issues);

public sealed record AdminScenarioChapterDto(
    string Id,
    string Title,
    string Theme,
    string Difficulty,
    IReadOnlyCollection<AdminScenarioMissionDto> Missions);

public sealed record AdminScenarioMissionDto(
    string Id,
    string Title,
    int DurationMinutes,
    string Severity,
    IReadOnlyCollection<string> RecommendedRoles,
    string Weather,
    string TimeOfDay);
