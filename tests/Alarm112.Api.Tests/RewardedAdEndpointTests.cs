using System.Net;
using System.Net.Http.Json;

namespace Alarm112.Api.Tests;

public sealed class RewardedAdEndpointTests(Alarm112ApiFactory factory)
    : IClassFixture<Alarm112ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task AdMobSsvEndpoint_IsPublicButRejectsMissingSignature()
    {
        var response = await _client.GetAsync("/api/admob/ssv/reward?transaction_id=missing");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AttemptEndpoint_RemainsDisabledWhenProductionAdsAreOff()
    {
        var response = await _client.PostAsJsonAsync("/api/rewarded-ads/attempts", new
        {
            contentKey = "mission.secret",
            anonymousInstallationId = "endpoint-test-installation",
            clientAppVersion = "test",
            consent = new
            {
                isConsentResolved = true,
                canRequestAds = true,
                canRequestPersonalizedAds = false,
                canRequestNonPersonalizedAds = true,
                isPrivacyOptionsRequired = false,
                consentStatus = "GrantedNonPersonalized",
                cmpProvider = "test",
                lastConsentUpdateUtc = DateTimeOffset.UtcNow
            }
        });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }
}
