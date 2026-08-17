using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// DEV-ONLY: Śledzi wewnętrzny code review build (test build deploy, store shot mocks, playtest feedback).
/// Nie jest częścią logiki produktowej gry. Może być przeniesiony do DevTools przed wdrożeniem produkcyjnym.
/// </summary>
public interface IReviewBuildService
{
    Task<ReviewBuildPackageDto> GetReviewBuildPackageAsync(CancellationToken cancellationToken);
    Task<TestBuildDeployDto> GetTestBuildDeployAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<StoreShotMockDto>> GetStoreShotMocksAsync(CancellationToken cancellationToken);
    Task<PlaytestFeedbackFormDto> GetPlaytestFeedbackFormAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<ReviewBuildChecklistItemDto>> GetReviewBuildChecklistAsync(CancellationToken cancellationToken);
}
