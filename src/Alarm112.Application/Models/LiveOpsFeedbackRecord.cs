namespace Alarm112.Application.Models;

public sealed record LiveOpsFeedbackRecord(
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
