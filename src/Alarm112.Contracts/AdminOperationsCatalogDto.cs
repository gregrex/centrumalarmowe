namespace Alarm112.Contracts;

/// <summary>
/// Read-only administrative view of the event and role/bot content bundles.
/// </summary>
public sealed record AdminOperationsCatalogDto(
    string Revision,
    string LifecycleState,
    DateTimeOffset LoadedAtUtc,
    bool IsValid,
    IReadOnlyCollection<AdminIncidentTypeDto> IncidentTypes,
    IReadOnlyCollection<AdminIncidentActionDto> Actions,
    IReadOnlyCollection<AdminRoleDto> Roles,
    IReadOnlyCollection<AdminBotProfileDto> BotProfiles,
    IReadOnlyCollection<ContentValidationIssueDto> Issues);

public sealed record AdminIncidentTypeDto(
    string Id,
    string Category,
    string Severity,
    string DefaultStatus,
    string Zone);

public sealed record AdminIncidentActionDto(
    string ActionId,
    string LabelKey,
    IReadOnlyCollection<string> AllowedUnitTypes);

public sealed record AdminRoleDto(
    string Id,
    string Name,
    string Hud,
    string Bot);

public sealed record AdminBotProfileDto(
    string Id,
    string Style,
    int CooldownMs,
    double RiskTolerance);
