using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Runtime pełnego dyżuru vertical slice: waliduje katalog zdarzen i definicje dyżuru
/// oraz buduje deterministyczna chronologie 20-30 zdarzen w jednym mieście.
/// Zrodla: docs/implementation/01_VERTICAL_SLICE_SCOPE.md, docs/implementation/75_FULL_SHIFT_RUNTIME.md.
/// </summary>
public interface IFullShiftRuntimeService
{
    /// <summary>Waliduje katalog (20-30 typow) i definicje dyżuru (odwolania, harmonogram). Brak plikow = IsValid=false, bez wyjatku.</summary>
    Task<FullShiftValidationDto> ValidateAsync(CancellationToken cancellationToken = default);

    /// <summary>Buduje chronologie pełnego dyżuru o danym id; null gdy definicja lub katalog sa nieprawidlowe.</summary>
    Task<FullShiftTimelineDto?> GetTimelineAsync(string shiftId, CancellationToken cancellationToken = default);

    /// <summary>Stan dyżuru w elapsedMinutes: wypluczone zdarzenia, oczekujace i faza (Active/Completed).</summary>
    Task<FullShiftStateDto?> GetStateAsync(string shiftId, int elapsedMinutes, CancellationToken cancellationToken = default);
}
