using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Alarm112.Application.Services;

/// <summary>
/// Centralna bramka dostępu. Callback klienta tylko zmienia stan próby; grant powstaje
/// dopiero po zweryfikowanym kryptograficznie SSV.
/// </summary>
public sealed class RewardedAdAccessService(
    IAdsConfigurationService configuration,
    IAdsVisibilityService visibility,
    IRewardedAdStore store,
    IAdMobSsvVerifier ssvVerifier,
    TimeProvider timeProvider,
    IOptions<AdMobSsvOptions> ssvOptions,
    ILogger<RewardedAdAccessService> logger) : IRewardedAdAccessService
{
    private static readonly TimeSpan AttemptLifetime = TimeSpan.FromMinutes(5);

    public async Task<RewardedAdAccessDecision> GetAccessAsync(
        string contentKey,
        RewardedAdViewerContext viewer,
        CancellationToken cancellationToken = default)
    {
        if (!IsSafeKey(contentKey) || viewer is null)
            return new(RewardedAdAccessStatus.ContentUnavailable, contentKey);

        var now = timeProvider.GetUtcNow();
        var userId = BuildRewardUserId(viewer);
        var grant = await store.GetGrantAsync(userId, contentKey, now, cancellationToken);
        if (grant is not null)
            return new(RewardedAdAccessStatus.AccessGranted, contentKey, Grant: grant);

        if (viewer.IsPaidSubscriber || viewer.IsAdFree || HasAccessRole(viewer.Roles))
            return new(RewardedAdAccessStatus.AccessGranted, contentKey);

        var settings = await configuration.GetAsync(cancellationToken);
        if (!settings.AdsEnabled || !settings.RewardedAdsEnabled ||
            !settings.RewardedSsvEnabled || !settings.RewardedSsvStrictMode ||
            !settings.CmpConfiguredForProduction || !settings.Android.IsComplete)
            return new(RewardedAdAccessStatus.RewardedAdDisabled, contentKey);

        if (viewer.Consent is null || !viewer.Consent.IsConsentResolved || !viewer.Consent.CanRequestAds)
            return new(RewardedAdAccessStatus.RewardedAdDisabled, contentKey);

        var canShow = await visibility.ShouldShowAdsAsync(
            new AdsViewerContext(viewer.IsAuthenticated, viewer.IsPaidSubscriber, viewer.IsAdFree,
                viewer.UserType, viewer.Roles),
            new AdsPageContext($"rewarded:{contentKey}"),
            cancellationToken);
        return canShow
            ? new(RewardedAdAccessStatus.RewardedAdAvailable, contentKey)
            : new(RewardedAdAccessStatus.RewardedAdDisabled, contentKey);
    }

    public async Task<AdRewardAttemptIssued?> CreateAttemptAsync(
        CreateAdRewardAttemptRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IsSafeKey(request.ContentKey) || !IsSafePlatform(request.Platform) || request.Viewer is null)
            return null;

        var settings = await configuration.GetAsync(cancellationToken);
        if (!settings.AdsEnabled || !settings.RewardedAdsEnabled ||
            !settings.RewardedSsvEnabled || !settings.RewardedSsvStrictMode ||
            !settings.CmpConfiguredForProduction || !settings.Android.IsComplete ||
            !string.Equals(request.Platform, "android", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(request.AdUnitId, settings.Android.RewardedAdUnitId, StringComparison.Ordinal))
            return null;

        var access = await GetAccessAsync(request.ContentKey, request.Viewer, cancellationToken);
        if (access.Status != RewardedAdAccessStatus.RewardedAdAvailable)
            return null;

        var now = timeProvider.GetUtcNow();
        var customData = ToBase64Url(RandomNumberGenerator.GetBytes(32));
        var rewardUserId = BuildRewardUserId(request.Viewer);
        var attempt = new AdRewardAttempt(
            Guid.NewGuid().ToString("N"),
            rewardUserId,
            HashOptional(request.Viewer.AnonymousInstallationId),
            request.ContentKey,
            "android",
            request.AdUnitId,
            AdRewardAttemptStatus.Created,
            now,
            now.Add(AttemptLifetime),
            null, null, null, null, null, null,
            Sha256(customData),
            settings.RewardType,
            settings.RewardAmount,
            settings.RewardUnlockDurationMinutes,
            settings.RewardUnlockUsageLimit,
            null, null,
            request.ClientAppVersion,
            request.DeviceInstallationIdHash);

        await store.CreateAttemptAsync(attempt, customData, cancellationToken);
        return new(attempt, customData, rewardUserId);
    }

    public Task<AdRewardAttempt?> GetAttemptAsync(string attemptId, CancellationToken cancellationToken = default) =>
        store.GetAttemptAsync(attemptId, cancellationToken);

    public Task<AdRewardAttempt?> MarkClientRewardReportedAsync(string attemptId, CancellationToken cancellationToken = default) =>
        store.MarkClientRewardReportedAsync(attemptId, timeProvider.GetUtcNow(), cancellationToken);

    public Task<AdRewardAttempt?> CancelAttemptAsync(string attemptId, CancellationToken cancellationToken = default) =>
        store.CancelAttemptAsync(attemptId, timeProvider.GetUtcNow(), cancellationToken);

    public async Task<RewardedAdSsvResult> ProcessSsvAsync(
        AdMobSsvCallback callback,
        CancellationToken cancellationToken = default)
    {
        var verification = await ssvVerifier.VerifyAsync(callback, cancellationToken);
        if (!verification.IsValid)
            return new(false, false, verification.Code);

        var settings = await configuration.GetAsync(cancellationToken);
        if (!settings.RewardedAdsEnabled || !settings.RewardedSsvEnabled ||
            !settings.RewardedSsvStrictMode || !settings.CmpConfiguredForProduction ||
            !settings.Android.IsComplete)
            return new(false, false, "rewarded_ads_disabled");

        var now = timeProvider.GetUtcNow();
        var maxSkewSeconds = Math.Clamp(ssvOptions.Value.MaxTimestampSkewSeconds, 60, 3600);
        if (!TryParseTimestamp(callback.Timestamp, out var callbackTime) ||
            (now - callbackTime).Duration() > TimeSpan.FromSeconds(maxSkewSeconds))
            return new(false, false, "invalid_timestamp");

        if (!int.TryParse(callback.RewardAmount, out var rewardAmount) ||
            rewardAmount != settings.RewardAmount ||
            !string.Equals(callback.RewardItem, settings.RewardType, StringComparison.Ordinal) ||
            !string.Equals(callback.AdUnit, settings.Android.RewardedAdUnitId, StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(callback.TransactionId) ||
            string.IsNullOrWhiteSpace(callback.CustomData) ||
            string.IsNullOrWhiteSpace(callback.UserId))
            return new(false, false, "callback_payload_mismatch");

        var customDataHash = Sha256(callback.CustomData);
        var attempt = await store.FindAttemptByCustomDataHashAsync(customDataHash, cancellationToken);
        if (attempt is null)
            return new(false, false, "attempt_not_found");

        if (!string.Equals(attempt.UserId, callback.UserId, StringComparison.Ordinal) ||
            !string.Equals(attempt.AdUnitId, callback.AdUnit, StringComparison.Ordinal) ||
            attempt.ExpiresAtUtc <= now ||
            attempt.Status is AdRewardAttemptStatus.Cancelled or AdRewardAttemptStatus.Expired or
                AdRewardAttemptStatus.Failed or AdRewardAttemptStatus.Rejected or AdRewardAttemptStatus.Consumed)
            return new(false, false, "attempt_rejected", attempt.Id);

        var auditData = JsonSerializer.Serialize(new
        {
            source = "admob-ssv",
            keyId = verification.KeyId,
            receivedAtUtc = now
        });
        var result = await store.ProcessVerifiedSsvAsync(
            callback, customDataHash, now, auditData, cancellationToken);
        logger.LogInformation("Rewarded SSV processed: code={Code} duplicate={Duplicate}", result.Code, result.Duplicate);
        return result with { AttemptId = result.AttemptId ?? attempt.Id };
    }

    public Task<ContentAccessGrant?> ConsumeGrantAsync(
        string grantId,
        string userId,
        string contentKey,
        CancellationToken cancellationToken = default) =>
        store.ConsumeGrantAsync(grantId, userId, contentKey, timeProvider.GetUtcNow(), cancellationToken);

    private static bool HasAccessRole(IReadOnlyCollection<string>? roles) =>
        roles is not null && roles.Any(role => role.Equals("CallOperator", StringComparison.OrdinalIgnoreCase) ||
            role.Equals("Dispatcher", StringComparison.OrdinalIgnoreCase) ||
            role.Equals("OperationsCoordinator", StringComparison.OrdinalIgnoreCase) ||
            role.Equals("CrisisOfficer", StringComparison.OrdinalIgnoreCase));

    private static string BuildRewardUserId(RewardedAdViewerContext viewer)
    {
        var subject = !string.IsNullOrWhiteSpace(viewer.UserId)
            ? $"user:{viewer.UserId}"
            : $"installation:{viewer.AnonymousInstallationId}";
        return $"u_{Sha256(subject)[..32]}";
    }

    private static bool IsSafeKey(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 200 &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or ':');

    private static bool IsSafePlatform(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 32 &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    private static string? HashOptional(string? value) => string.IsNullOrWhiteSpace(value) ? null : Sha256(value);

    private static string Sha256(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static string ToBase64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static bool TryParseTimestamp(string? value, out DateTimeOffset timestamp)
    {
        if (long.TryParse(value, out var numeric))
        {
            try
            {
                timestamp = numeric > 10_000_000_000
                    ? DateTimeOffset.FromUnixTimeMilliseconds(numeric)
                    : DateTimeOffset.FromUnixTimeSeconds(numeric);
                return true;
            }
            catch (ArgumentOutOfRangeException) { }
        }

        return DateTimeOffset.TryParse(value, out timestamp);
    }
}
