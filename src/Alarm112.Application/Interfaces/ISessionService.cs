using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

public interface ISessionService
{
    Task<SessionSnapshotDto?> GetSnapshotAsync(string sessionId, CancellationToken cancellationToken);
    Task<SessionSnapshotDto> CreateDemoSessionAsync(CancellationToken cancellationToken);
    Task<SessionActionResultDto> ApplyActionAsync(string sessionId, SessionActionDto action, CancellationToken cancellationToken);
    Task<PaginatedListDto<SessionSnapshotDto>> GetActiveSessionsAsync(int page, int pageSize, CancellationToken cancellationToken);
}

public sealed record PaginatedListDto<T>(
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    IReadOnlyList<T> Items);
