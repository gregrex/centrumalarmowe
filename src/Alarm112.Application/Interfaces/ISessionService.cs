using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

public interface ISessionService
{
    Task<SessionSnapshotDto?> GetSnapshotAsync(string sessionId, CancellationToken cancellationToken);
    Task<SessionSnapshotDto> CreateDemoSessionAsync(CancellationToken cancellationToken);
    Task<SessionSnapshotDto> CreateShowcaseSessionAsync(CancellationToken cancellationToken);
    Task<SessionActionResultDto> ApplyActionAsync(string sessionId, SessionActionDto action, CancellationToken cancellationToken);
    Task<SessionActionResultDto> ApplyBotActionAsync(string sessionId, SessionActionDto action, CancellationToken cancellationToken);
    Task<SessionStateTransitionDto> TransitionStateAsync(
        string sessionId,
        string targetState,
        string? reason,
        CancellationToken cancellationToken);
    Task<PaginatedListDto<SessionSnapshotDto>> GetActiveSessionsAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<PaginatedListDto<SessionSnapshotDto>> ListActiveSessionsAsync(
        int page,
        int pageSize,
        string? state,
        CancellationToken cancellationToken);

    /// <summary>
    /// Oznacza rolę gracza jako bot-takeover po rozłączeniu.
    /// Ustawia HasHuman=false, HasBot=true w snapsocie sesji.
    /// </summary>
    Task HandlePlayerDisconnectAsync(string sessionId, string role, CancellationToken cancellationToken);

    /// <summary>
    /// Przywraca rolę ludzkiemu graczowi po reconnect.
    /// Ustawia HasHuman=true, HasBot=false w snapsocie sesji.
    /// </summary>
    Task<bool> HandlePlayerReconnectAsync(string sessionId, string role, string occupantId, CancellationToken cancellationToken);
}

public sealed record PaginatedListDto<T>(
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    IReadOnlyList<T> Items);
