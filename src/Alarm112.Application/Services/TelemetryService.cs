using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Alarm112.Contracts;
using Microsoft.Extensions.Logging;

namespace Alarm112.Application.Services;

public sealed class TelemetryService(
    ITelemetryStore store,
    ILiveOpsFeedbackService feedbackService,
    ITelemetryRetentionService retentionService,
    TimeProvider clock,
    ILogger<TelemetryService> logger) : ITelemetryService
{
    public async Task<TelemetryEventAcceptedDto> IngestAsync(
        TelemetryEventRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var validationError = Validate(request);
        if (validationError is not null)
            return new TelemetryEventAcceptedDto(false, null, validationError);

        if (!request.ConsentGranted)
            return new TelemetryEventAcceptedDto(false, null, "Telemetry requires user consent.");
        if (!retentionService.IsEnabled)
            return new TelemetryEventAcceptedDto(false, null, "Telemetry is disabled until a retention period is configured.");

        var record = new TelemetryEventRecord(
            Guid.NewGuid().ToString(), request.EventName.Trim(), Clean(request.PlayerId), Clean(request.SessionId),
            Clean(request.Role), Clean(request.Screen), Clean(request.ActionContext), request.Success,
            request.DurationMs, Clean(request.BuildId), null, true, clock.GetUtcNow());

        try
        {
            await store.AppendAsync(record, cancellationToken);
            return new TelemetryEventAcceptedDto(true, record.Id, "Telemetry event accepted.");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Telemetry event could not be persisted: {EventName}", request.EventName);
            return new TelemetryEventAcceptedDto(false, null, "Telemetry is temporarily unavailable.");
        }
    }

    public async Task<AdminTelemetryDashboardDto> GetDashboardAsync(
        DateTimeOffset? fromUtc = null,
        DateTimeOffset? toUtc = null,
        int limit = 500,
        CancellationToken cancellationToken = default)
    {
        var to = toUtc ?? clock.GetUtcNow();
        var from = fromUtc ?? to.AddHours(-24);
        if (from > to) (from, to) = (to, from);
        var events = await store.GetSinceAsync(from, to, Math.Clamp(limit, 1, 5000), cancellationToken);
        var feedback = await feedbackService.ListAsync(null, null, 100, cancellationToken);
        var successful = events.Count(item => item.Success == true);
        var failed = events.Count(item => item.Success == false);
        var durations = events.Where(item => item.DurationMs.HasValue).Select(item => item.DurationMs!.Value).ToArray();

        var eventsByName = events
            .GroupBy(item => item.EventName, StringComparer.OrdinalIgnoreCase)
            .Select(group => new TelemetryEventAggregateDto(
                group.Key,
                group.Count(),
                group.Count(item => item.Success == true),
                group.Count(item => item.Success == false),
                Average(group.Where(item => item.DurationMs.HasValue).Select(item => item.DurationMs!.Value))))
            .OrderByDescending(item => item.Count)
            .Take(30)
            .ToArray();

        var eventsByScreen = events
            .Where(item => !string.IsNullOrWhiteSpace(item.Screen))
            .GroupBy(item => item.Screen!, StringComparer.OrdinalIgnoreCase)
            .Select(group => new TelemetryScreenAggregateDto(
                group.Key, group.Count(), group.Count(item => item.Success == false)))
            .OrderByDescending(item => item.Count)
            .Take(20)
            .ToArray();

        return new AdminTelemetryDashboardDto(
            from, to, events.Count, successful, failed, Average(durations), eventsByName, eventsByScreen,
            events.Take(50).Select(ToDto).ToArray(), feedback);
    }

    private static string? Validate(TelemetryEventRequestDto request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.EventName)) return "EventName is required.";
        if (request.EventName.Length > 120) return "EventName cannot exceed 120 characters.";
        if (request.DurationMs is < 0 or > 900_000) return "DurationMs must be between 0 and 900000.";
        foreach (var value in new[] { request.PlayerId, request.SessionId, request.Role, request.Screen, request.ActionContext, request.BuildId })
            if (value?.Length > 120) return "Telemetry dimensions cannot exceed 120 characters.";
        if (!string.IsNullOrWhiteSpace(request.PayloadJson))
            return "PayloadJson is not accepted until an allowlisted telemetry schema is approved.";
        return null;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static double? Average(IEnumerable<int> values)
    {
        var array = values.ToArray();
        return array.Length == 0 ? null : Math.Round(array.Average(), 2);
    }

    private static TelemetryEventDto ToDto(TelemetryEventRecord item) => new(
        item.Id, item.EventName, item.PlayerId, item.SessionId, item.Role, item.Screen,
        item.ActionContext, item.Success, item.DurationMs, item.BuildId, item.CreatedAtUtc);
}
