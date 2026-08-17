namespace Alarm112.Contracts;

/// <summary>
/// HUD Koordynatora Operacyjnego — widok eskalacji, łańcuchów incydentów i sygnałów z innych ról.
/// </summary>
public sealed record CoordinatorStatusDto(
    string SessionId,
    int TotalIncidents,
    int EscalatedCount,
    int CriticalCount,
    int AvailableUnits,
    bool ResourceExhausted,
    string CoordinatorSignal,
    IReadOnlyList<EscalatedIncidentSummaryDto> EscalatedIncidents,
    IReadOnlyList<RolePresenceDto> RolePresence);

/// <summary>Skrót eskalowanego incydentu dla widoku koordynatora.</summary>
public sealed record EscalatedIncidentSummaryDto(
    string IncidentId,
    string Title,
    string Category,
    string Severity,
    string Status,
    string? AssignedUnitId);

/// <summary>Obecność roli — gracz lub bot fallback.</summary>
public sealed record RolePresenceDto(
    string Role,
    bool HasHuman,
    bool HasBot,
    string? OccupantId);
