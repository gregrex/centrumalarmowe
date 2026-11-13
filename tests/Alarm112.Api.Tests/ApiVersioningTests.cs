using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Alarm112.Api.Middleware;
using Microsoft.Extensions.Configuration;

namespace Alarm112.Api.Tests;

/// <summary>
/// Versioning sciezki /api bez usuwania starych tras.
/// Kanon publiczny: /api/v1/&lt;zasob&gt;. Aliasy: /api/&lt;zasob&gt; oraz /api/v26/&lt;zasob&gt;.
/// Aliasy ida do produkcyjnej obslugi, ale dostaja Deprecation (RFC 9745), Sunset (RFC 8594)
/// i Link z rel="successor-version". Nieznana wersja to 400 application/problem+json.
/// </summary>
public sealed class ApiVersioningTests(Alarm112ApiFactory factory)
    : IClassFixture<Alarm112ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task CanonicalV1_ReferenceData_SucceedsWithoutDeprecationHeaders()
    {
        using var response = await _client.GetAsync("/api/v1/reference-data");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("v1", Header(response, ApiVersioningRoutes.VersionHeader));
        Assert.Null(Header(response, ApiVersioningRoutes.DeprecationHeader));
        Assert.Null(Header(response, ApiVersioningRoutes.SunsetHeader));
        Assert.Null(Header(response, ApiVersioningRoutes.LinkHeader));
    }

    [Fact]
    public async Task UnversionedAlias_ReferenceData_IsAnnotatedWithSunsetAndSuccessor()
    {
        using var response = await _client.GetAsync("/api/reference-data");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(Header(response, ApiVersioningRoutes.VersionHeader));

        var deprecation = Header(response, ApiVersioningRoutes.DeprecationHeader);
        Assert.NotNull(deprecation);
        Assert.StartsWith("@", deprecation);
        Assert.True(long.TryParse(deprecation!.Substring(1), out var sunsetUnix));
        Assert.True(sunsetUnix > 0);

        var link = Header(response, ApiVersioningRoutes.LinkHeader);
        Assert.NotNull(link);
        Assert.Contains("rel=\"successor-version\"", link);
        Assert.Contains("/api/v1/reference-data", link);
    }

    [Fact]
    public async Task HistoricalAliasV26_ReferenceData_RewritesToInternalRouteAndIsDeprecated()
    {
        using var response = await _client.GetAsync("/api/v26/reference-data");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("v26", Header(response, ApiVersioningRoutes.VersionHeader));
        Assert.NotNull(Header(response, ApiVersioningRoutes.DeprecationHeader));
        Assert.NotNull(Header(response, ApiVersioningRoutes.SunsetHeader));
    }

    [Theory]
    [InlineData("/api/v1/operator-intake/demo")]
    [InlineData("/api/v26/operator-intake/demo")]
    [InlineData("/api/operator-intake/demo")]
    [InlineData("/api/v1/dispatcher-units-cooldown/demo")]
    [InlineData("/api/dispatcher-units-cooldown/demo")]
    public async Task HudDemoSnapshots_AreServedInEverySupportedForm(string path)
    {
        using var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(Header(response, ApiVersioningRoutes.DeprecationHeader)
            ?? Header(response, ApiVersioningRoutes.VersionHeader));
    }

    [Fact]
    public async Task UnknownVersion_IsRejectedAsProblemDetailsWithSupportedVersions()
    {
        using var response = await _client.GetAsync("/api/v99/sessions");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var supported = Header(response, ApiVersioningRoutes.SupportedVersionsHeader);
        Assert.NotNull(supported);
        Assert.Contains("v1", supported);
        Assert.Equal("v1", Header(response, ApiVersioningRoutes.LatestVersionHeader));
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Unsupported API version", json.GetProperty("title").GetString());
        Assert.Equal(400, json.GetProperty("status").GetInt32());
        Assert.Equal("v99", json.GetProperty("requestedVersion").GetString());
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/health/ready")]
    public async Task RoutesOutsideApi_AreNotVersionAnnotated(string path)
    {
        using var response = await _client.GetAsync(path);

        Assert.True(response.IsSuccessStatusCode);
        Assert.Null(Header(response, ApiVersioningRoutes.DeprecationHeader));
        Assert.Null(Header(response, ApiVersioningRoutes.VersionHeader));
    }

    [Fact]
    public async Task OptionsPreflight_IsNotRewrittenOrVersionAnnotated()
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/v26/reference-data");
        request.Headers.Add("Origin", "https://alarm112.example");
        request.Headers.Add("Access-Control-Request-Method", "GET");
        using var response = await _client.SendAsync(request);

        Assert.Null(Header(response, ApiVersioningRoutes.DeprecationHeader));
        Assert.Null(Header(response, ApiVersioningRoutes.VersionHeader));
    }

    [Fact]
    public void InvalidVersioningConfig_FailsFastInsteadOfHalfCorrectPolicy()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ApiVersioning:SunsetUtc"] = "nie-do-ogarniecia"
            })
            .Build();

        Assert.Throws<InvalidOperationException>(() => ApiVersioningOptions.From(config));
    }

    [Fact]
    public void Defaults_KeepCanonicalV1AndHistoricalV26Accepted()
    {
        var options = ApiVersioningOptions.From(new ConfigurationBuilder().Build());

        Assert.Equal("v1", options.CanonicalVersion);
        Assert.True(options.AcceptedVersions.Contains("v1"));
        Assert.True(options.AcceptedVersions.Contains("v26"));
        Assert.True(options.IsAccepted("V26"));
        Assert.False(options.IsAccepted("v99"));
    }

    private static string? Header(HttpResponseMessage response, string name)
    {
        return response.Headers.TryGetValues(name, out var values) ? values.SingleOrDefault() : null;
    }
}

/// <summary>
/// Rewersja sciezki nie moze ominac autoryzacji: kanoniczny zasob pozostaje chroniony
/// w kazdej formie wejscia (kanon, alias historyczny, alias bez wersji).
/// </summary>
public sealed class ApiVersioningAuthTests(Alarm112ApiFactoryWithAuth factory)
    : IClassFixture<Alarm112ApiFactoryWithAuth>
{
    [Theory]
    [InlineData("/api/v1/sessions")]
    [InlineData("/api/v26/sessions")]
    [InlineData("/api/sessions")]
    public async Task AdminOnlyResource_StaysProtectedInEveryVersionForm(string path)
    {
        using var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}