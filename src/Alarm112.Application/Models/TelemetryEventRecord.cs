namespace Alarm112.Application.Models;

public sealed record TelemetryEventRecord(
    string Id,
    string EventName,
    string? PlayerId,
    string? SessionId,
    string? Role,
    string? Screen,
    string? ActionContext,
    bool? Success,
    int? DurationMs,
    string? BuildId,
    string? PayloadJson,
    bool ConsentGranted,
    DateTimeOffset CreatedAtUtc);
