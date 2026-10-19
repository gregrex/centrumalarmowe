using Alarm112.Application.Models;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Services;

namespace Alarm112.Api.Tests;

public sealed class AdsConfigurationTests
{
    [Fact]
    public void AndroidConfiguration_WithGoogleAppAndUnitIds_IsComplete()
    {
        var settings = new AdMobPlatformConfiguration(
            "ca-app-pub-3940256099942544~3347511713",
            "ca-app-pub-3940256099942544/5224354917");

        Assert.True(settings.IsComplete);
    }

    [Theory]
    [InlineData("ca-app-pub-3940256099942544~3347511713", "missing-slash")]
    [InlineData("not-an-app-id", "ca-app-pub-3940256099942544/5224354917")]
    [InlineData("", "")]
    public void AndroidConfiguration_WithInvalidIdentifiers_IsNotComplete(string appId, string adUnitId)
    {
        var settings = new AdMobPlatformConfiguration(appId, adUnitId);

        Assert.False(settings.IsComplete);
    }

    [Fact]
    public async Task Visibility_GlobalSwitchAndInternalContextAlwaysWin()
    {
        var service = new AdsVisibilityService(new FakeAdsConfiguration(CreateSettings(
            adsEnabled: true, anonymous: true, authenticated: true)));

        Assert.False(await service.ShouldShowAdsAsync(
            new AdsViewerContext(false), new AdsPageContext("internal", IsInternal: true)));
        Assert.False(await service.ShouldShowAdsAsync(
            new AdsViewerContext(false), new AdsPageContext("disabled", AllowsAds: false)));
        Assert.False(await new AdsVisibilityService(new FakeAdsConfiguration(CreateSettings(
            adsEnabled: false, anonymous: true, authenticated: true))).ShouldShowAdsAsync(
            new AdsViewerContext(false), new AdsPageContext("landing")));
    }

    [Fact]
    public async Task Visibility_UsesAnonymousAndAuthenticatedFlags()
    {
        var service = new AdsVisibilityService(new FakeAdsConfiguration(CreateSettings(
            adsEnabled: true, anonymous: true, authenticated: false)));

        Assert.True(await service.ShouldShowAdsAsync(new AdsViewerContext(false), new AdsPageContext("landing")));
        Assert.False(await service.ShouldShowAdsAsync(new AdsViewerContext(true), new AdsPageContext("landing")));
    }

    [Fact]
    public async Task Visibility_DisablesPaidUsersRolesAndTypes()
    {
        var service = new AdsVisibilityService(new FakeAdsConfiguration(CreateSettings(
            adsEnabled: true, anonymous: true, authenticated: true,
            disabledRoles: ["Dispatcher"], disabledTypes: ["staff"])));

        Assert.False(await service.ShouldShowAdsAsync(
            new AdsViewerContext(true, IsPaidSubscriber: true), new AdsPageContext("landing")));
        Assert.False(await service.ShouldShowAdsAsync(
            new AdsViewerContext(true, Roles: ["dispatcher"]), new AdsPageContext("landing")));
        Assert.False(await service.ShouldShowAdsAsync(
            new AdsViewerContext(true, UserType: "STAFF"), new AdsPageContext("landing")));
    }

    [Fact]
    public async Task Visibility_AllowsEligibleAuthenticatedUser()
    {
        var service = new AdsVisibilityService(new FakeAdsConfiguration(CreateSettings(
            adsEnabled: true, anonymous: false, authenticated: true)));

        Assert.True(await service.ShouldShowAdsAsync(
            new AdsViewerContext(true, UserType: "player", Roles: ["Player"]),
            new AdsPageContext("safe-placement")));
    }

    private static AdsConfiguration CreateSettings(
        bool adsEnabled,
        bool anonymous,
        bool authenticated,
        IReadOnlyCollection<string>? disabledRoles = null,
        IReadOnlyCollection<string>? disabledTypes = null) => new(
        "test", adsEnabled, "ca-pub-test", false, anonymous, authenticated, true,
        disabledRoles ?? [], disabledTypes ?? [], "pub-test",
        new AdMobPlatformConfiguration(null, null), new AdMobPlatformConfiguration(null, null),
        false, false, true, "content_access", 1, 0, 0, "test-cmp", false, true, "KeepContentLocked");

    private sealed class FakeAdsConfiguration(AdsConfiguration value) : IAdsConfigurationService
    {
        public Task<AdsConfiguration> GetAsync(CancellationToken cancellationToken = default) => Task.FromResult(value);
        public Task<bool> CanRequestAndroidRewardedAdsAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);
    }
}
