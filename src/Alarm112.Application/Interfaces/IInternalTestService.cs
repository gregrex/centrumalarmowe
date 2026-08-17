using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// DEV-ONLY: Zarządza stanem internal test track na Google Play (Google Play Internal Testing, liveops review panel).
/// Nie jest częścią logiki produktowej gry. Może być przeniesiony do DevTools przed wdrożeniem produkcyjnym.
/// </summary>
public interface IInternalTestService
{
    Task<InternalTestPackDto> GetInternalTestPackAsync(CancellationToken cancellationToken);
    Task<GooglePlayInternalTestingDto> GetGooglePlayInternalTestingAsync(CancellationToken cancellationToken);
    Task<LiveopsReviewPanelDto> GetLiveopsReviewPanelAsync(CancellationToken cancellationToken);
    Task<FinalTrailerStoreDemoDto> GetFinalTrailerStoreDemoAsync(CancellationToken cancellationToken);
    Task<ReleaseReadinessV24Dto> GetReleaseReadinessV24Async(CancellationToken cancellationToken);
}
