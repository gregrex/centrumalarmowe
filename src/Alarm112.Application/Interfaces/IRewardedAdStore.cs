using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Trwały store prób i grantów. Implementacja produkcyjna musi wykonać SSV + grant
/// w jednej transakcji i zapewnić unikalność transaction_id.
/// </summary>
public interface IRewardedAdStore
{
    Task<AdRewardAttempt> CreateAttemptAsync(AdRewardAttempt attempt, string customData, CancellationToken cancellationToken = default);
    Task<AdRewardAttempt?> GetAttemptAsync(string attemptId, CancellationToken cancellationToken = default);
    Task<AdRewardAttempt?> FindAttemptByCustomDataHashAsync(string customDataHash, CancellationToken cancellationToken = default);
    Task<AdRewardAttempt?> MarkClientRewardReportedAsync(string attemptId, DateTimeOffset now, CancellationToken cancellationToken = default);
    Task<AdRewardAttempt?> CancelAttemptAsync(string attemptId, DateTimeOffset now, CancellationToken cancellationToken = default);
    Task<RewardedAdSsvResult> ProcessVerifiedSsvAsync(
        AdMobSsvCallback callback,
        string customDataHash,
        DateTimeOffset now,
        string auditData,
        CancellationToken cancellationToken = default);
    Task<ContentAccessGrant?> GetGrantAsync(string userId, string contentKey, DateTimeOffset now, CancellationToken cancellationToken = default);
    Task<ContentAccessGrant?> ConsumeGrantAsync(string grantId, string userId, string contentKey, DateTimeOffset now, CancellationToken cancellationToken = default);
}
