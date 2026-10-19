using Alarm112.Application.Interfaces;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Computes bounded runtime telemetry from authoritative session snapshots.
/// Historical event storage, tracing and BI remain outside this read-only slice.
/// </summary>
public sealed class AdminRuntimeTelemetryService(ISessionStore sessionStore) : IAdminRuntimeTelemetryService
{
    private const int MaxSampleSize = 200;

    public Task<AdminRuntimeTelemetryDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var sessionIds = sessionStore.GetActiveSessionIds();
        var sampledIds = sessionIds.Take(MaxSampleSize).ToArray();
        var stateCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var humanRoles = 0;
        var botRoles = 0;
        var totalIncidents = 0;
        var openIncidents = 0;
        var criticalIncidents = 0;
        var totalUnits = 0;
        var availableUnits = 0;

        foreach (var sessionId in sampledIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var snapshot = sessionStore.TryGet(sessionId);
            if (snapshot is null) continue;

            var state = string.IsNullOrWhiteSpace(snapshot.State) ? "Unknown" : snapshot.State;
            stateCounts[state] = stateCounts.TryGetValue(state, out var stateCount) ? stateCount + 1 : 1;
            humanRoles += snapshot.Roles.Count(role => role.HasHuman);
            botRoles += snapshot.Roles.Count(role => role.HasBot);
            totalIncidents += snapshot.Incidents.Count;
            openIncidents += snapshot.Incidents.Count(incident =>
                !incident.Status.Equals("Resolved", StringComparison.OrdinalIgnoreCase) &&
                !incident.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase));
            criticalIncidents += snapshot.Incidents.Count(incident =>
                incident.Severity.Equals("Critical", StringComparison.OrdinalIgnoreCase));
            totalUnits += snapshot.Units.Count;
            availableUnits += snapshot.Units.Count(unit =>
                unit.Status.Equals("Available", StringComparison.OrdinalIgnoreCase) ||
                unit.Status.Equals("Idle", StringComparison.OrdinalIgnoreCase));
        }

        return Task.FromResult(new AdminRuntimeTelemetryDto(
            DateTimeOffset.UtcNow,
            sessionIds.Count,
            sampledIds.Length,
            sessionIds.Count > sampledIds.Length,
            humanRoles,
            botRoles,
            totalIncidents,
            openIncidents,
            criticalIncidents,
            totalUnits,
            availableUnits,
            stateCounts));
    }
}
