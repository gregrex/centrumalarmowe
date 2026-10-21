using System.Net;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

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

    [Fact]
    public async Task GlobalFallback_LimitsProtectedBackendHealthEndpoint()
    {
        await using var isolatedFactory = new Alarm112ApiFactoryWithAuth();
        using var client = isolatedFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", CreateAdminToken());

        var tasks = Enumerable.Range(0, 210)
            .Select(_ => client.GetAsync("/health/backend"))
            .ToArray();

        var responses = await Task.WhenAll(tasks);

        Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.TooManyRequests);
        Assert.DoesNotContain(responses, response => response.StatusCode == HttpStatusCode.InternalServerError);
    }

    private static string CreateAdminToken()
    {
        const string key = "test-key-exactly-32-chars-minimum!!";
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: "Alarm112.Api",
            audience: "Alarm112.Client",
            claims: [new Claim(ClaimTypes.Role, "Admin"), new Claim(JwtRegisteredClaimNames.Sub, "rate-limit-test")],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
