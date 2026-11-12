using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Zarządza tablicą operacyjną: aktywne incydenty, filtry mapy, podgląd tras, akcje współdzielone.
/// </summary>
public interface IOperationsBoardService
{
    Task<ActiveIncidentBoardDto> GetActiveIncidentsAsync(string sessionId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<MapFilterDto>> GetMapFiltersAsync(CancellationToken cancellationToken);
    Task<RoutePreviewDto> PreviewRouteAsync(string sessionId, RoutePreviewRequestDto request, CancellationToken cancellationToken);
    Task<SharedActionAckDto> ResolveSharedActionAsync(string sessionId, SharedActionDto action, CancellationToken cancellationToken);
    Task<SharedActionQueueDto> GetSharedActionQueueAsync(string sessionId, CancellationToken cancellationToken);

    // ── V26: Operator + Dispatcher demo views ──────────────────────────────────
    /// <summary>DEV/DEMO: Statyczny widok intake operatora z fiksowanymi danymi.</summary>
    Task<OperatorIntakeStateDto> GetOperatorIntakeStateAsync(string? missionId, CancellationToken cancellationToken);
    /// <summary>DEV/DEMO: Statyczny widok cooldownów dyspozytora z fiksowanymi danymi.</summary>
    Task<DispatcherUnitCooldownsDto> GetDispatcherUnitCooldownsAsync(string? missionId, CancellationToken cancellationToken);

    // ── V26: Operator + Dispatcher session-based views ─────────────────────────
    /// <summary>Zwraca live widok HUD operatora na podstawie aktywnej sesji z <see cref="ISessionStore"/>.</summary>
    Task<OperatorIntakeStateDto> GetOperatorIntakeFromSessionAsync(string sessionId, CancellationToken cancellationToken);
    /// <summary>Zwraca live widok HUD dyspozytora (jednostki + cooldowny z cache) dla aktywnej sesji.</summary>
    Task<DispatcherUnitCooldownsDto> GetDispatcherStatusFromSessionAsync(string sessionId, CancellationToken cancellationToken);
    // ── V26: Coordinator + Crisis Officer session-based views ──────────────────
    /// <summary>Live widok HUD Koordynatora Operacyjnego: eskalacje, łańcuchy incydentów, sygnały z innych ról.</summary>
    Task<CoordinatorStatusDto> GetCoordinatorStatusFromSessionAsync(string sessionId, CancellationToken cancellationToken);
    /// <summary>Live widok HUD Oficera Kryzysowego: procedury specjalne, krytyczne incydenty, backfill botów.</summary>
    Task<CrisisStatusDto> GetCrisisStatusFromSessionAsync(string sessionId, CancellationToken cancellationToken);
}
