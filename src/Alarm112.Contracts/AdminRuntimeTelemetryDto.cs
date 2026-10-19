namespace Alarm112.Contracts;

/// <summary>
/// Runtime aggregates calculated from the current session store.
/// This contract intentionally distinguishes sampled data from historical BI telemetry.
/// </summary>
public sealed record AdminRuntimeTelemetryDto(
    DateTimeOffset GeneratedAtUtc,
    int ActiveSessions,
    int SessionsSampled,
    bool IsSampled,
    int HumanRoles,
    int BotRoles,
    int TotalIncidents,
    int OpenIncidents,
    int CriticalIncidents,
    int TotalUnits,
    int AvailableUnits,
    IReadOnlyDictionary<string, int> StateCounts);
