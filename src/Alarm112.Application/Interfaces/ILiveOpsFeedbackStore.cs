using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

public interface ILiveOpsFeedbackStore
{
    Task<LiveOpsFeedbackRecord> CreateAsync(
        LiveOpsFeedbackRecord record,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LiveOpsFeedbackRecord>> ListAsync(
        string? buildId,
        string? status,
        int limit,
        CancellationToken cancellationToken = default);

    Task<LiveOpsFeedbackRecord?> UpdateAsync(
        long id,
        LiveOpsFeedbackRecord update,
        CancellationToken cancellationToken = default);
}
