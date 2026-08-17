namespace Alarm112.Contracts;

/// <summary>
/// HUD Oficera Kryzysowego — procedury specjalne, krytyczne incydenty, backfill botów, poziom kryzysu.
/// </summary>
public sealed record CrisisStatusDto(
    string SessionId,
    string CrisisLevel,
    bool CrisisProtocolActive,
    string ActiveProtocolType,
    int CriticalIncidentCount,
    int BotBackfillCount,
    bool HighBotBackfill,
    IReadOnlyList<CriticalIncidentDto> CriticalIncidents,
    IReadOnlyList<string> ActiveProcedures);

/// <summary>Skrót krytycznego incydentu dla widoku oficera kryzysowego.</summary>
public sealed record CriticalIncidentDto(
    string IncidentId,
    string Title,
    string Category,
    string Zone,
    string Status,
    string? AssignedUnitId);
