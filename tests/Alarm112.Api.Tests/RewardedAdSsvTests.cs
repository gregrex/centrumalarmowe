using System.Security.Cryptography;
using System.Text;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Alarm112.Application.Services;
using Alarm112.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Alarm112.Api.Tests;

public sealed class RewardedAdSsvTests
{
    [Fact]
    public async Task SsvVerifier_VerifiesRawQueryWithoutReorderingOrReencoding()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        const string signed = "ad_network=Google&custom_data=a%2Bb&ad_unit=unit-1&reward_amount=1&reward_item=content_access&timestamp=1&transaction_id=tx-1&user_id=u1";
        const string payload = signed + "&key_id=k1";
        var signature = key.SignData(Encoding.UTF8.GetBytes(signed), HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        var callback = Parse(payload + "&signature=" + ToBase64Url(signature));
        var verifier = new AdMobSsvVerifier(new FakeKeyProvider(key.ExportSubjectPublicKeyInfoPem()));

        var result = await verifier.VerifyAsync(callback);

        Assert.True(result.IsValid);
        Assert.Equal("k1", result.KeyId);
        Assert.Equal(payload + "&signature=" + callback.Signature, callback.RawQueryString);
    }

    [Fact]
    public async Task SsvVerifier_RejectsTamperedPayload()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var signed = "key_id=k1&reward_amount=1";
        var signature = key.SignData(Encoding.UTF8.GetBytes(signed), HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        var callback = Parse("key_id=k1&reward_amount=2&signature=" + ToBase64Url(signature));
        var verifier = new AdMobSsvVerifier(new FakeKeyProvider(key.ExportSubjectPublicKeyInfoPem()));

        var result = await verifier.VerifyAsync(callback);

        Assert.False(result.IsValid);
        Assert.Equal("invalid_signature", result.Code);
    }

    [Fact]
    public async Task RewardedFlow_ClientRewardDoesNotGrantAndVerifiedSsvDoes()
    {
        var store = new InMemoryRewardedAdStore();
        var service = CreateService(store, new AlwaysValidSsvVerifier());
        var viewer = new RewardedAdViewerContext(
            UserId: null,
            AnonymousInstallationId: "installation-1",
            IsAuthenticated: false,
            Consent: GrantedConsent());
        var issued = await service.CreateAttemptAsync(new CreateAdRewardAttemptRequest(
            null, "installation-1", "mission.secret", "android", "ca-app-pub-test/rew-1", "1.0", "device-hash", viewer));

        Assert.NotNull(issued);
        var clientReported = await service.MarkClientRewardReportedAsync(issued!.Attempt.Id);
        Assert.Equal(AdRewardAttemptStatus.ClientRewardReported, clientReported!.Status);
        Assert.Null(await store.GetGrantAsync(issued.RewardUserId, "mission.secret", DateTimeOffset.UtcNow));

        var result = await service.ProcessSsvAsync(new AdMobSsvCallback(
            "key_id=test&signature=opaque",
            "Google", "ca-app-pub-test/rew-1", issued.CustomData, "test", "1", "content_access", "opaque",
            DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(), "transaction-1", issued.RewardUserId));

        Assert.True(result.Accepted);
        var grant = await store.GetGrantAsync(issued.RewardUserId, "mission.secret", DateTimeOffset.UtcNow);
        Assert.NotNull(grant);
        Assert.Null(await service.ConsumeGrantAsync(grant!.Id, issued.RewardUserId, "other-content"));
        Assert.NotNull(await service.ConsumeGrantAsync(grant.Id, issued.RewardUserId, "mission.secret"));
        Assert.Null(await service.ConsumeGrantAsync(grant.Id, issued.RewardUserId, "mission.secret"));
    }

    [Fact]
    public async Task RewardedFlow_DuplicateTransactionIsIdempotent()
    {
        var store = new InMemoryRewardedAdStore();
        var service = CreateService(store, new AlwaysValidSsvVerifier());
        var viewer = new RewardedAdViewerContext(null, "installation-2", false, Consent: GrantedConsent());
        var issued = await service.CreateAttemptAsync(new CreateAdRewardAttemptRequest(
            null, "installation-2", "mission.secret", "android", "ca-app-pub-test/rew-1", "1.0", null, viewer));
        Assert.NotNull(issued);
        var callback = new AdMobSsvCallback(
            "key_id=test&signature=opaque", "Google", "ca-app-pub-test/rew-1", issued!.CustomData, "test", "1",
            "content_access", "opaque", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(), "transaction-2", issued.RewardUserId);

        var first = await service.ProcessSsvAsync(callback);
        var second = await service.ProcessSsvAsync(callback);

        Assert.True(first.Accepted);
        Assert.True(second.Accepted);
        Assert.True(second.Duplicate);
        Assert.Equal(first.GrantId, second.GrantId);
    }

    [Fact]
    public async Task RewardedFlow_MissingConsentDoesNotCreateAttempt()
    {
        var service = CreateService(new InMemoryRewardedAdStore(), new AlwaysValidSsvVerifier());
        var viewer = new RewardedAdViewerContext(null, "installation-3", false, Consent: null);

        var issued = await service.CreateAttemptAsync(new CreateAdRewardAttemptRequest(
            null, "installation-3", "mission.secret", "android", "ca-app-pub-test/rew-1", null, null, viewer));

        Assert.Null(issued);
    }

    private static RewardedAdAccessService CreateService(IRewardedAdStore store, IAdMobSsvVerifier verifier) =>
        new(
            new FakeAdsConfiguration(),
            new AllowAdsVisibilityService(),
            store,
            verifier,
            TimeProvider.System,
            Options.Create(new AdMobSsvOptions()),
            NullLogger<RewardedAdAccessService>.Instance);

    private static AdvertisingConsentState GrantedConsent() => new(
        true, true, true, true, false, AdvertisingConsentStatus.GrantedNonPersonalized, "test", DateTimeOffset.UtcNow);

    private static AdMobSsvCallback Parse(string raw)
    {
        var values = raw.Split('&')
            .Select(part => part.Split('=', 2))
            .ToDictionary(pair => pair[0], pair => pair.Length == 2 ? Uri.UnescapeDataString(pair[1]) : string.Empty);
        return new AdMobSsvCallback(raw, Get("ad_network"), Get("ad_unit"), Get("custom_data"), Get("key_id"),
            Get("reward_amount"), Get("reward_item"), Get("signature"), Get("timestamp"), Get("transaction_id"), Get("user_id"));

        string? Get(string key) => values.TryGetValue(key, out var value) ? value : null;
    }

    private static string ToBase64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private sealed class FakeKeyProvider(string pem) : IAdMobPublicKeyProvider
    {
        public Task<string?> GetPublicKeyPemAsync(string keyId, CancellationToken cancellationToken = default) => Task.FromResult<string?>(pem);
    }

    private sealed class AlwaysValidSsvVerifier : IAdMobSsvVerifier
    {
        public Task<SsvVerificationResult> VerifyAsync(AdMobSsvCallback callback, CancellationToken cancellationToken = default) =>
            Task.FromResult(SsvVerificationResult.Valid(callback.KeyId ?? "test"));
    }

    private sealed class AllowAdsVisibilityService : IAdsVisibilityService
    {
        public Task<bool> ShouldShowAdsAsync(AdsViewerContext viewer, AdsPageContext page, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class FakeAdsConfiguration : IAdsConfigurationService
    {
        public Task<AdsConfiguration> GetAsync(CancellationToken cancellationToken = default) => Task.FromResult(new AdsConfiguration(
            "test", true, "ca-pub-test", true, true, true, true, [], [], "pub-test",
            new AdMobPlatformConfiguration("ca-app-pub-test~app", "ca-app-pub-test/rew-1"),
            new AdMobPlatformConfiguration(null, null), true, true, true, "content_access", 1, 0, 0,
            "test-cmp", true, true, "KeepContentLocked"));

        public Task<bool> CanRequestAndroidRewardedAdsAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
    }
}
