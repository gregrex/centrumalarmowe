using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

public interface IRewardedAdAccessService
{
    Task<RewardedAdAccessDecision> GetAccessAsync(
        string contentKey,
        RewardedAdViewerContext viewer,
        CancellationToken cancellationToken = default);

    Task<AdRewardAttemptIssued?> CreateAttemptAsync(
        CreateAdRewardAttemptRequest request,
        CancellationToken cancellationToken = default);

    Task<AdRewardAttempt?> GetAttemptAsync(string attemptId, CancellationToken cancellationToken = default);
    Task<AdRewardAttempt?> MarkClientRewardReportedAsync(string attemptId, CancellationToken cancellationToken = default);
    Task<AdRewardAttempt?> CancelAttemptAsync(string attemptId, CancellationToken cancellationToken = default);
    Task<RewardedAdSsvResult> ProcessSsvAsync(AdMobSsvCallback callback, CancellationToken cancellationToken = default);
    Task<ContentAccessGrant?> ConsumeGrantAsync(string grantId, string userId, string contentKey, CancellationToken cancellationToken = default);
}
