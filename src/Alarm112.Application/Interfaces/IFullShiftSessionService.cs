using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Sesyjny runtime pełnego dyżuru: uruchamia sesje z chronologia zdarzen z
/// <see cref="IFullShiftRuntimeService"/>, wypluwa fale zdarzen do migawki sesji
/// i zwraca stan dyzuru liczony od startu sesji.
/// Zrodlo: docs/implementation/75_FULL_SHIFT_RUNTIME.md.
/// </summary>
public interface IFullShiftSessionService
{
    /// <summary>Uruchamia pełny dyżur: tworzy sesje z fala zero i zwraca chronologie oraz stan. Null gdy dyżur nie istnieje.</summary>
    Task<FullShiftStartResultDto?> StartAsync(string? shiftId = null, CancellationToken cancellationToken = default);

    /// <summary>Stan dyżuru dla sesji (elapse liczony od startu sesji). Null gdy sesja nie jest dyżurem.</summary>
    Task<FullShiftStateDto?> GetStateAsync(string sessionId, CancellationToken cancellationToken = default);

    /// <summary>Raport dyżuru: ocena i metryki liczone z migawki sesji; null gdy sesja nie jest dyżurem.</summary>
    Task<SessionReportDto?> GetReportAsync(string sessionId, CancellationToken cancellationToken = default);

    /// <summary>Tyknięcie: wypluwa nowe fale zdarzen do migawki sesji (idempotentnie) i zwraca stan.</summary>
    Task<FullShiftTickResultDto?> TickAsync(string sessionId, CancellationToken cancellationToken = default);
}
