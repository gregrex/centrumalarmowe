using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// DEV-ONLY: Śledzi stan realnego buildu Android (bugfix freeze, operator/dispatcher showcase, final polish pack).
/// Nie jest częścią logiki produktowej gry. Może być przeniesiony do DevTools przed wdrożeniem produkcyjnym.
/// </summary>
public interface IRealAndroidBuildService
{
    Task<RealAndroidBuildDto> GetRealAndroidBuildAsync(CancellationToken cancellationToken);
    Task<BugfixFreezeDto> GetBugfixFreezeAsync(CancellationToken cancellationToken);
    Task<OperatorDispatcherShowcaseDto> GetOperatorDispatcherShowcaseAsync(CancellationToken cancellationToken);
    Task<FinalPolishPackDto> GetFinalPolishPackAsync(CancellationToken cancellationToken);
    Task<ReleaseFeedbackLoopV2Dto> GetReleaseFeedbackLoopV2Async(CancellationToken cancellationToken);
}
