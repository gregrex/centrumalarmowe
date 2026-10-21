using System.Net;

namespace Alarm112.Api.Tests;

/// <summary>
/// Exercises the global fallback in an isolated API host so its per-IP window
/// cannot consume quota for unrelated tests sharing their own test hosts.
/// </summary>
public sealed class GlobalRateLimiterTests(Alarm112ApiFactory factory)
    : IClassFixture<Alarm112ApiFactory>
{
    [Fact]
    public async Task GlobalFallback_LimitsRouteWithoutNamedPolicy_AndLeavesHealthAvailable()
    {
        using var client = factory.CreateClient();
        var tasks = Enumerable.Range(0, 210)
            .Select(_ => client.GetAsync("/api/reference-data"))
            .ToArray();

        var responses = await Task.WhenAll(tasks);

        Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.TooManyRequests);
        Assert.DoesNotContain(responses, response => response.StatusCode == HttpStatusCode.InternalServerError);

        using var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }
}
