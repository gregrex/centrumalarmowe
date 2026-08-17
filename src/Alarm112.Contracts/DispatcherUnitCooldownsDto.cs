namespace Alarm112.Contracts;

/// <summary>
/// Widok dyspozytora ze stanem jednostek + cooldown badges (V26 Filar B).
/// Używany przez HUD dyspozytora do wizualizacji dostępności i blokad.
/// </summary>
public sealed record DispatcherUnitCooldownsDto(
    string SessionId,
    string MissionId,
    IReadOnlyList<DispatcherUnitStatusDto> Units
);

public sealed record DispatcherUnitStatusDto(
    string UnitId,
    string DisplayName,

    /// <summary>Typ jednostki: ambulance | fire | police | rescue | hazmat</summary>
    string UnitType,

    /// <summary>available | on_route | at_scene | returning | cooldown | blocked</summary>
    string Status,

    /// <summary>Sekundy blokady cooldown. 0 gdy dostępna.</summary>
    int CooldownRemainingSeconds,

    /// <summary>Szacowany czas dotarcia do aktualnego incydentu (sekundy). null gdy bezczynna.</summary>
    int? EtaSeconds,

    /// <summary>ID incydentu, do którego jest przypisana. null gdy wolna.</summary>
    string? AssignedIncidentId,

    /// <summary>Widoczne ostrzeżenie w badge HUD: np. "traffic_delay", "unit_fatigued".</summary>
    string? BadgeWarningCode
);
