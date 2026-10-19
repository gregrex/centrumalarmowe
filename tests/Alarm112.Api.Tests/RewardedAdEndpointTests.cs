using System.Net;
using System.Net.Http.Json;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Microsoft.Extensions.DependencyInjection;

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

    [Fact]
    public async Task AttemptStatusAndMutations_RequireOwningInstallation()
    {
        var store = factory.Services.GetRequiredService<IRewardedAdStore>();
        var attemptId = Guid.NewGuid().ToString("N");
        var ownerInstallationId = Guid.NewGuid().ToString("N");
        var attempt = CreateAttempt(attemptId, ownerInstallationId);
        await store.CreateAttemptAsync(attempt, "opaque-custom-data");

        using var statusRequest = NewAttemptRequest(
            HttpMethod.Get, $"/api/rewarded-ads/attempts/{attemptId}/status", "other-installation");
        using var statusResponse = await _client.SendAsync(statusRequest);
        Assert.Equal(HttpStatusCode.NotFound, statusResponse.StatusCode);

        using var reportRequest = NewAttemptRequest(
            HttpMethod.Post, $"/api/rewarded-ads/attempts/{attemptId}/client-reward", "other-installation");
        using var reportResponse = await _client.SendAsync(reportRequest);
        Assert.Equal(HttpStatusCode.NotFound, reportResponse.StatusCode);

        using var cancelRequest = NewAttemptRequest(
            HttpMethod.Post, $"/api/rewarded-ads/attempts/{attemptId}/cancel", "other-installation");
        using var cancelResponse = await _client.SendAsync(cancelRequest);
        Assert.Equal(HttpStatusCode.NotFound, cancelResponse.StatusCode);

        var unchanged = await store.GetAttemptAsync(attemptId);
        Assert.Equal(AdRewardAttemptStatus.Created, unchanged?.Status);
    }

    [Fact]
    public async Task AttemptStatus_ReturnsOnlyClientSafeFieldsToOwner()
    {
        var store = factory.Services.GetRequiredService<IRewardedAdStore>();
        var attemptId = Guid.NewGuid().ToString("N");
        var ownerInstallationId = Guid.NewGuid().ToString("N");
        await store.CreateAttemptAsync(CreateAttempt(attemptId, ownerInstallationId), "opaque-custom-data");

        using var request = NewAttemptRequest(
            HttpMethod.Get, $"/api/rewarded-ads/attempts/{attemptId}/status", ownerInstallationId);
        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"status\":\"Created\"", payload, StringComparison.Ordinal);
        Assert.DoesNotContain("anonymousInstallationId", payload, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("customDataNonceHash", payload, StringComparison.OrdinalIgnoreCase);
    }

    private static HttpRequestMessage NewAttemptRequest(HttpMethod method, string path, string installationId)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Anonymous-Installation-Id", installationId);
        return request;
    }

    private static AdRewardAttempt CreateAttempt(string attemptId, string ownerInstallationId)
    {
        var now = DateTimeOffset.UtcNow;
        return new AdRewardAttempt(
            attemptId,
            null,
            ownerInstallationId,
            "mission.secret",
            "android",
            "test-ad-unit",
            AdRewardAttemptStatus.Created,
            now,
            now.AddMinutes(5),
            null,
            null,
            null,
            null,
            null,
            null,
            Guid.NewGuid().ToString("N"),
            "content_access",
            1,
            0,
            0,
            null,
            null,
            "test",
            null);
    }
}
