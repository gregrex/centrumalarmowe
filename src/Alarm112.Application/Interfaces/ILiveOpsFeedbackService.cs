using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

public interface ILiveOpsFeedbackService
{
    Task<LiveOpsFeedbackAcceptedDto> CreateAsync(
        LiveOpsFeedbackRequestDto request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<LiveOpsFeedbackDto>> ListAsync(
        string? buildId,
        string? status,
        int limit = 100,
        CancellationToken cancellationToken = default);

    Task<LiveOpsFeedbackAcceptedDto> UpdateAsync(
        long id,
        LiveOpsFeedbackUpdateDto request,
        CancellationToken cancellationToken = default);
}
