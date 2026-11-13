namespace Alarm112.Contracts;

public sealed record AdminContentVersionDto(
    long Id,
    string Bundle,
    string Revision,
    string LifecycleState,
    string? Notes,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc,
    string? ReviewedBy,
    DateTimeOffset? ReviewedAtUtc,
    string? ReleasedBy,
    DateTimeOffset? ReleasedAtUtc,
    DateTimeOffset? ArchivedAtUtc,
    string? PayloadJson);

public sealed record AdminScenarioWorkflowDto(
    string Bundle,
    AdminContentVersionDto? ActiveVersion,
    AdminContentVersionDto? WorkingVersion,
    IReadOnlyCollection<AdminContentVersionDto> History,
    IReadOnlyCollection<ContentValidationIssueDto> Issues);

public sealed record AdminScenarioDraftRequestDto(
    string PayloadJson,
    string? Notes,
    string? Actor);

public sealed record AdminContentTransitionRequestDto(
    string? Notes,
    string? Actor);

public sealed record AdminContentWorkflowDto(
    string Bundle,
    AdminContentVersionDto? ActiveVersion,
    AdminContentVersionDto? WorkingVersion,
    IReadOnlyCollection<AdminContentVersionDto> History,
    IReadOnlyCollection<ContentValidationIssueDto> Issues);

public sealed record AdminContentDraftRequestDto(
    string PayloadJson,
    string? Notes,
    string? Actor);
