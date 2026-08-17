namespace Alarm112.Contracts;

public sealed record SessionSnapshotDto(
    string SessionId,
    string SessionCode,
    string State,
    IReadOnlyCollection<RoleSlotDto> Roles,
    IReadOnlyCollection<IncidentDto> Incidents,
    IReadOnlyCollection<DispatchUnitDto> Units,
    IReadOnlyCollection<HudAlertDto> Alerts)
{
    /// <summary>Czas utworzenia sesji — używany przez SessionCleanupHostedService do GC.</summary>
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>Czas ostatniej mutacji snapshotu.</summary>
    public DateTimeOffset LastUpdatedAt { get; init; } = DateTimeOffset.UtcNow;
}

