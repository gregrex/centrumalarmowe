namespace Alarm112.Contracts;

public sealed record LiveOpsFeedbackRequestDto(
    string BuildId,
    string Title,
    string Severity,
    string Description,
    string RecommendedAction,
    string Owner,
    string Status,
    string? SessionId);

public sealed record LiveOpsFeedbackUpdateDto(
    string? Severity,
    string? RecommendedAction,
    string? Owner,
    string? Status,
    string? Description);

public sealed record LiveOpsFeedbackDto(
    long Id,
    string BuildId,
    string Title,
    string Severity,
    string Description,
    string RecommendedAction,
    string Owner,
    string Status,
    string? SessionId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record LiveOpsFeedbackAcceptedDto(
    bool Accepted,
    LiveOpsFeedbackDto? Feedback,
    string Message);
