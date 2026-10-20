namespace Alarm112.Application.Models;

/// <summary>Approved telemetry retention period. Zero disables telemetry persistence.</summary>
public sealed record TelemetryRetentionOptions(int RetentionDays)
{
    public bool IsEnabled => RetentionDays > 0;
}
