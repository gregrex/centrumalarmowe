namespace Alarm112.Contracts;

/// <summary>
/// Wynik walidacji katalogu zdarzen i definicji pełnego dyżuru
/// (vertical slice: 20-30 typow zdarzen; docs/implementation/01_VERTICAL_SLICE_SCOPE.md).
/// </summary>
public sealed record FullShiftValidationDto(
    bool IsValid,
    int CatalogSize,
    int ScheduledEvents,
    IReadOnlyList<string> Issues);

/// <summary>Jedno zaplanowane zdarzenie pełnego dyżuru na chronologii (minuta startu dyżuru).</summary>
public sealed record FullShiftEventDto(
    string InstanceId,
    string IncidentId,
    string Title,
    string Category,
    string Severity,
    string Zone,
    int AtMinute,
    IReadOnlyList<string> RequiredUnits);

/// <summary>Chronologia pełnego dyżuru: jedno miasto, role, fale zdarzen i czas trwania.</summary>
public sealed record FullShiftTimelineDto(
    string ShiftId,
    string Name,
    string City,
    int DurationMinutes,
    IReadOnlyList<string> Roles,
    bool BotFillEmptySlots,
    string DirectorProfile,
    IReadOnlyList<FullShiftEventDto> Events);

/// <summary>Stan pełnego dyżuru w danej minucie: co wypluły fale, co jeszcze czeka, czy dyżur sie skonczyl.</summary>
public sealed record FullShiftStateDto(
    string ShiftId,
    int ElapsedMinutes,
    string Phase,
    int TotalEvents,
    int SpawnedEvents,
    int PendingEvents,
    bool IsComplete,
    IReadOnlyList<FullShiftEventDto> Spawned,
    IReadOnlyList<FullShiftEventDto> Pending);

/// <summary>Wynik uruchomienia pełnego dyżuru: nowa sesja + chronologia + stan na starcie.</summary>
public sealed record FullShiftStartResultDto(
    string SessionId,
    string SessionCode,
    FullShiftTimelineDto Timeline,
    FullShiftStateDto State);

/// <summary>Wynik tyknięcia dyżuru: zaktualizowany stan i nowo wyplucowe zgloszenia (do HUDu).</summary>
public sealed record FullShiftTickResultDto(
    FullShiftStateDto State,
    IReadOnlyList<IncidentDto> SpawnedIncidents);
