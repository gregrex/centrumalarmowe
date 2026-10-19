using System.Collections.Concurrent;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;

namespace Alarm112.Infrastructure.Persistence;

/// <summary>Deterministyczny store dla testów i środowiska bez PostgreSQL.</summary>
public sealed class InMemoryRewardedAdStore : IRewardedAdStore
{
    private readonly ConcurrentDictionary<string, AdRewardAttempt> _attempts = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, string> _customDataToAttempt = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, ContentAccessGrant> _grants = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, string> _transactions = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public Task<AdRewardAttempt> CreateAttemptAsync(AdRewardAttempt attempt, string customData, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        lock (_gate)
        {
            if (!_attempts.TryAdd(attempt.Id, attempt) ||
                !_customDataToAttempt.TryAdd(attempt.CustomDataNonceHash, attempt.Id))
                throw new InvalidOperationException("Reward attempt identifier already exists.");
        }
        return Task.FromResult(attempt);
    }

    public Task<AdRewardAttempt?> GetAttemptAsync(string attemptId, CancellationToken cancellationToken = default)
        => Task.FromResult(_attempts.TryGetValue(attemptId, out var attempt) ? UpdateExpired(attempt) : null);

    public Task<AdRewardAttempt?> FindAttemptByCustomDataHashAsync(string customDataHash, CancellationToken cancellationToken = default)
        => Task.FromResult(_customDataToAttempt.TryGetValue(customDataHash, out var id) && _attempts.TryGetValue(id, out var attempt)
            ? UpdateExpired(attempt)
            : null);

    public Task<AdRewardAttempt?> MarkClientRewardReportedAsync(string attemptId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_attempts.TryGetValue(attemptId, out var current)) return Task.FromResult<AdRewardAttempt?>(null);
            current = UpdateExpired(current, now);
            if (current.Status is AdRewardAttemptStatus.Cancelled or AdRewardAttemptStatus.Expired or
                AdRewardAttemptStatus.Failed or AdRewardAttemptStatus.Rejected or AdRewardAttemptStatus.Consumed)
                return Task.FromResult<AdRewardAttempt?>(current);

            var updated = current with
            {
                Status = AdRewardAttemptStatus.ClientRewardReported,
                ClientRewardReportedAtUtc = now
            };
            _attempts[attemptId] = updated;
            return Task.FromResult<AdRewardAttempt?>(updated);
        }
    }

    public Task<AdRewardAttempt?> CancelAttemptAsync(string attemptId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_attempts.TryGetValue(attemptId, out var current)) return Task.FromResult<AdRewardAttempt?>(null);
            current = UpdateExpired(current, now);
            if (current.Status is AdRewardAttemptStatus.AccessGranted or AdRewardAttemptStatus.Consumed)
                return Task.FromResult<AdRewardAttempt?>(current);
            var updated = current with { Status = AdRewardAttemptStatus.Cancelled, FailedAtUtc = null };
            _attempts[attemptId] = updated;
            return Task.FromResult<AdRewardAttempt?>(updated);
        }
    }

    public Task<RewardedAdSsvResult> ProcessVerifiedSsvAsync(
        AdMobSsvCallback callback,
        string customDataHash,
        DateTimeOffset now,
        string auditData,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_customDataToAttempt.TryGetValue(customDataHash, out var attemptId) ||
                !_attempts.TryGetValue(attemptId, out var attempt))
                return Task.FromResult(new RewardedAdSsvResult(false, false, "attempt_not_found"));

            if (!string.IsNullOrWhiteSpace(callback.TransactionId) && _transactions.TryGetValue(callback.TransactionId, out var grantId))
                return Task.FromResult(new RewardedAdSsvResult(true, true, "duplicate", attemptId, grantId));

            attempt = UpdateExpired(attempt, now);
            if (attempt.Status is AdRewardAttemptStatus.Cancelled or AdRewardAttemptStatus.Expired or
                AdRewardAttemptStatus.Failed or AdRewardAttemptStatus.Rejected or AdRewardAttemptStatus.Consumed)
                return Task.FromResult(new RewardedAdSsvResult(false, false, "attempt_rejected", attemptId));

            if (string.IsNullOrWhiteSpace(attempt.UserId) ||
                !string.Equals(attempt.UserId, callback.UserId, StringComparison.Ordinal) ||
                string.IsNullOrWhiteSpace(callback.TransactionId))
                return Task.FromResult(new RewardedAdSsvResult(false, false, "callback_mismatch", attemptId));

            var grantIdValue = Guid.NewGuid().ToString("N");
            var hasExpiry = attempt.RewardUnlockDurationMinutes > 0;
            var expires = hasExpiry ? now.AddMinutes(attempt.RewardUnlockDurationMinutes) : (DateTimeOffset?)null;
            var remainingUses = attempt.RewardUnlockUsageLimit > 0
                ? attempt.RewardUnlockUsageLimit
                : hasExpiry ? 0 : 1;
            var grant = new ContentAccessGrant(
                grantIdValue,
                attempt.UserId,
                attempt.ContentKey,
                ContentAccessGrantSource.RewardedAd,
                attempt.Id,
                callback.TransactionId,
                now,
                expires,
                remainingUses,
                null,
                null,
                "admob-ssv",
                auditData);

            _grants[grant.Id] = grant;
            _transactions[callback.TransactionId] = grant.Id;
            _attempts[attempt.Id] = attempt with
            {
                Status = AdRewardAttemptStatus.AccessGranted,
                SsvReceivedAtUtc = now,
                VerifiedAtUtc = now,
                CompletedAtUtc = now,
                AdMobTransactionId = callback.TransactionId,
                AdNetworkId = callback.AdNetwork
            };
            return Task.FromResult(new RewardedAdSsvResult(true, false, "access_granted", attempt.Id, grant.Id));
        }
    }

    public Task<ContentAccessGrant?> GetGrantAsync(string userId, string contentKey, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        var grant = _grants.Values
            .Where(candidate => candidate.UserId == userId && candidate.ContentKey == contentKey)
            .OrderByDescending(candidate => candidate.GrantedAtUtc)
            .FirstOrDefault(candidate => IsUsable(candidate, now));
        return Task.FromResult(grant);
    }

    public Task<ContentAccessGrant?> ConsumeGrantAsync(string grantId, string userId, string contentKey, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_grants.TryGetValue(grantId, out var grant) ||
                grant.UserId != userId || grant.ContentKey != contentKey || !IsUsable(grant, now))
                return Task.FromResult<ContentAccessGrant?>(null);

            var uses = grant.RemainingUses;
            var consumed = grant.ConsumedAtUtc;
            if (uses > 0)
            {
                uses--;
                if (uses == 0) consumed = now;
            }

            var updated = grant with { RemainingUses = uses, ConsumedAtUtc = consumed };
            _grants[grantId] = updated;
            if (uses == 0 && updated.ExpiresAtUtc is null)
                return Task.FromResult<ContentAccessGrant?>(updated);
            return Task.FromResult<ContentAccessGrant?>(updated);
        }
    }

    private AdRewardAttempt UpdateExpired(AdRewardAttempt attempt, DateTimeOffset? now = null)
    {
        var currentTime = now ?? DateTimeOffset.UtcNow;
        if (attempt.ExpiresAtUtc > currentTime || attempt.Status is AdRewardAttemptStatus.AccessGranted or AdRewardAttemptStatus.Consumed)
            return attempt;
        var expired = attempt with { Status = AdRewardAttemptStatus.Expired, FailedAtUtc = currentTime };
        _attempts[attempt.Id] = expired;
        return expired;
    }

    private static bool IsUsable(ContentAccessGrant grant, DateTimeOffset now) =>
        grant.RevokedAtUtc is null && grant.ConsumedAtUtc is null &&
        (grant.ExpiresAtUtc is null || grant.ExpiresAtUtc > now) &&
        (grant.RemainingUses > 0 || grant.ExpiresAtUtc is not null);
}
