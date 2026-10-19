using System.Text.Json.Serialization;

namespace Alarm112.Application.Models;

/// <summary>Lifecycle próby odblokowania treści przez reklamę nagradzaną.</summary>
public enum AdRewardAttemptStatus
{
    Created,
    AdLoading,
    AdLoaded,
    AdPresented,
    ClientRewardReported,
    AwaitingSsv,
    SsvReceived,
    SsvVerified,
    AccessGranted,
    Consumed,
    Expired,
    Cancelled,
    Failed,
    Rejected
}

/// <summary>Źródło uprawnienia do treści.</summary>
public enum ContentAccessGrantSource
{
    RewardedAd,
    PaidSubscription,
    UserRole,
    UserType,
    Administrator,
    Promotion,
    ManualGrant
}

/// <summary>Stan zwracany aplikacji przed udostępnieniem chronionej treści.</summary>
public enum RewardedAdAccessStatus
{
    AccessGranted,
    SubscriptionRequired,
    RewardedAdAvailable,
    RewardedAdDisabled,
    ContentUnavailable,
    AwaitingSsv
}

/// <summary>Stan zgody pochodzący z rzeczywistego CMP/UMP, nigdy z domyślnego założenia.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AdvertisingConsentStatus
{
    Unknown,
    NotRequired,
    Required,
    Obtained,
    GrantedPersonalized,
    GrantedNonPersonalized,
    Denied,
    Error
}

public sealed record AdvertisingConsentState(
    bool IsConsentResolved,
    bool CanRequestAds,
    bool CanRequestPersonalizedAds,
    bool CanRequestNonPersonalizedAds,
    bool IsPrivacyOptionsRequired,
    AdvertisingConsentStatus ConsentStatus,
    string? CmpProvider,
    DateTimeOffset? LastConsentUpdateUtc);

/// <summary>Techniczny kontekst widza używany przed utworzeniem próby reklamowej.</summary>
public sealed record RewardedAdViewerContext(
    string? UserId,
    string? AnonymousInstallationId,
    bool IsAuthenticated,
    bool IsPaidSubscriber = false,
    bool IsAdFree = false,
    string? UserType = null,
    IReadOnlyCollection<string>? Roles = null,
    AdvertisingConsentState? Consent = null);

public sealed record CreateAdRewardAttemptRequest(
    string? UserId,
    string? AnonymousInstallationId,
    string ContentKey,
    string Platform,
    string AdUnitId,
    string? ClientAppVersion,
    string? DeviceInstallationIdHash,
    RewardedAdViewerContext Viewer);

/// <summary>Rekord przechowywany po stronie serwera; CustomDataNonceHash nie jest sekretem logowanym.</summary>
public sealed record AdRewardAttempt(
    string Id,
    string? UserId,
    string? AnonymousInstallationId,
    string ContentKey,
    string Platform,
    string AdUnitId,
    AdRewardAttemptStatus Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset? ClientRewardReportedAtUtc,
    DateTimeOffset? SsvReceivedAtUtc,
    DateTimeOffset? VerifiedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    DateTimeOffset? FailedAtUtc,
    string? FailureReason,
    string CustomDataNonceHash,
    string ExpectedRewardType,
    int ExpectedRewardAmount,
    int RewardUnlockDurationMinutes,
    int RewardUnlockUsageLimit,
    string? AdMobTransactionId,
    string? AdNetworkId,
    string? ClientAppVersion,
    string? DeviceInstallationIdHash);

public sealed record AdRewardAttemptIssued(
    AdRewardAttempt Attempt,
    string CustomData,
    string RewardUserId);

public sealed record ContentAccessGrant(
    string Id,
    string UserId,
    string ContentKey,
    ContentAccessGrantSource Source,
    string AdRewardAttemptId,
    string AdMobTransactionId,
    DateTimeOffset GrantedAtUtc,
    DateTimeOffset? ExpiresAtUtc,
    int RemainingUses,
    DateTimeOffset? ConsumedAtUtc,
    DateTimeOffset? RevokedAtUtc,
    string CreatedBy,
    string AuditData);

public sealed record RewardedAdAccessDecision(
    RewardedAdAccessStatus Status,
    string ContentKey,
    string? AttemptId = null,
    DateTimeOffset? AttemptExpiresAtUtc = null,
    ContentAccessGrant? Grant = null);

/// <summary>Callback AdMob wraz z niezmodyfikowanym query stringiem do weryfikacji podpisu.</summary>
public sealed record AdMobSsvCallback(
    string RawQueryString,
    string? AdNetwork,
    string? AdUnit,
    string? CustomData,
    string? KeyId,
    string? RewardAmount,
    string? RewardItem,
    string? Signature,
    string? Timestamp,
    string? TransactionId,
    string? UserId);

public sealed record SsvVerificationResult(
    bool IsValid,
    string Code,
    string? KeyId = null)
{
    public static SsvVerificationResult Valid(string keyId) => new(true, "ok", keyId);
    public static SsvVerificationResult Invalid(string code, string? keyId = null) => new(false, code, keyId);
}

public sealed record RewardedAdSsvResult(
    bool Accepted,
    bool Duplicate,
    string Code,
    string? AttemptId = null,
    string? GrantId = null);
