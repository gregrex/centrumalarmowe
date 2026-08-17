using Alarm112.Contracts;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// DEV-ONLY: Śledzi wewnętrzny proces wydawniczy (RC checklist, bug bash, release notes, Android RC pipeline).
/// Nie jest częścią logiki produktowej gry. Może być przeniesiony do DevTools przed wdrożeniem produkcyjnym.
/// </summary>
public interface IReleaseCandidateService
{
    Task<ReleaseCandidatePackageDto> GetReleaseCandidatePackageAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<BugBashChecklistItemDto>> GetBugBashChecklistAsync(CancellationToken cancellationToken);
    Task<ReleaseNotesDraftDto> GetReleaseNotesDraftAsync(CancellationToken cancellationToken);
    Task<AndroidRcPipelineDto> GetAndroidRcPipelineAsync(CancellationToken cancellationToken);
    Task<FinalPromoMediaDto> GetFinalPromoMediaAsync(CancellationToken cancellationToken);
}
