namespace Alarm112.Contracts;

/// <summary>Telemetry event submitted by a client or by a server-side gameplay service.</summary>
public sealed record TelemetryEventRequestDto(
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
    bool ConsentGranted);

public sealed record TelemetryEventAcceptedDto(
    bool Accepted,
    string? EventId,
    string Message);

public sealed record TelemetryEventDto(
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
    DateTimeOffset CreatedAtUtc);

public sealed record TelemetryEventAggregateDto(
    string EventName,
    int Count,
    int SuccessCount,
    int FailureCount,
    double? AverageDurationMs);

public sealed record TelemetryScreenAggregateDto(
    string Screen,
    int Count,
    int FailureCount);

public sealed record AdminTelemetryDashboardDto(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    int TotalEvents,
    int SuccessfulEvents,
    int FailedEvents,
    double? AverageDurationMs,
    IReadOnlyCollection<TelemetryEventAggregateDto> EventsByName,
    IReadOnlyCollection<TelemetryScreenAggregateDto> EventsByScreen,
    IReadOnlyCollection<TelemetryEventDto> RecentEvents,
    IReadOnlyCollection<LiveOpsFeedbackDto> Feedback);
