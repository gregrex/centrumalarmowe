using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Alarm112.Api.Tests;

public sealed class ProductionSecurityStartupTests
{
    [Theory]
    [InlineData("false", "false", "false", "Security:RequireAuth must be true in production")]
    [InlineData("true", "true", "false", "Security:EnableDevTokenEndpoint must be false in production")]
    [InlineData("true", "false", "true", "Security:AllowAnonymousDemoSessions must be false in production")]
    public void ProductionStartup_RejectsUnsafeAuthenticationSettings(
        string requireAuth, string enableDevToken, string allowAnonymousDemoSessions, string expectedMessage)
    {
        using var factory = new UnsafeProductionApiFactory(requireAuth, enableDevToken, allowAnonymousDemoSessions);

        var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains(expectedMessage, exception.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("http://example.com")]
    [InlineData("*")]
    [InlineData("https://example.com/api")]
    [InlineData("https://valid.example, http://insecure.example")]
    public void ProductionStartup_RejectsInvalidCorsOrigins(string origins)
    {
        using var factory = new InvalidCorsProductionApiFactory(origins);

        var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains(
            "Cors:AllowedOrigins must contain only absolute HTTPS origins without wildcards or paths in production",
            exception.ToString(),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("https://example.com, https://api.example.com")]
    public void ProductionStartup_AcceptsHttpsOrigins(string origins)
    {
        using var factory = new InvalidCorsProductionApiFactory(origins);

        var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.DoesNotContain("Cors:AllowedOrigins", exception.ToString(), StringComparison.Ordinal);
        Assert.Contains("Postgres:ConnectionString", exception.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ProductionStartup_RejectsMissingTrustedForwardedProxy()
    {
        using var factory = new ProductionForwardedProxyFactory(null);

        var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains(
            "ForwardedHeaders:TrustedProxyHost must name the trusted reverse proxy in production",
            exception.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void ProductionStartup_RejectsPermissiveForwardedHeadersSwitch()
    {
        using var factory = new ProductionForwardedProxyFactory("127.0.0.1", permissiveForwardedHeaders: true);

        var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains(
            "Forwarded headers cannot be enabled with unrestricted proxy trust in production",
            exception.ToString(),
            StringComparison.Ordinal);
    }

    private sealed class UnsafeProductionApiFactory(
        string requireAuth, string enableDevToken, string allowAnonymousDemoSessions)
        : WebApplicationFactory<Alarm112.Api.Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Security:RequireAuth", requireAuth);
            builder.UseSetting("Security:EnableDevTokenEndpoint", enableDevToken);
            builder.UseSetting("Security:AllowAnonymousDemoSessions", allowAnonymousDemoSessions);
            builder.UseSetting("Security:Jwt:SigningKey", "test-key-exactly-32-chars-minimum!!");
            builder.UseSetting("ConnectionStrings:Main", "");
            builder.UseSetting("ForwardedHeaders:TrustedProxyHost", "127.0.0.1");
        }
    }

    private sealed class InvalidCorsProductionApiFactory(string origins)
        : WebApplicationFactory<Alarm112.Api.Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Security:RequireAuth", "true");
            builder.UseSetting("Security:EnableDevTokenEndpoint", "false");
            builder.UseSetting("Security:AllowAnonymousDemoSessions", "false");
            builder.UseSetting("Security:Jwt:SigningKey", "test-key-exactly-32-chars-minimum!!");
            builder.UseSetting("Cors:AllowedOrigins", origins);
            builder.UseSetting("ConnectionStrings:Main", "");
            builder.UseSetting("ForwardedHeaders:TrustedProxyHost", "127.0.0.1");
        }
    }

    private sealed class ProductionForwardedProxyFactory(
        string? trustedProxyHost, bool permissiveForwardedHeaders = false)
        : WebApplicationFactory<Alarm112.Api.Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Security:RequireAuth", "true");
            builder.UseSetting("Security:EnableDevTokenEndpoint", "false");
            builder.UseSetting("Security:AllowAnonymousDemoSessions", "false");
            builder.UseSetting("Security:Jwt:SigningKey", "test-key-exactly-32-chars-minimum!!");
            builder.UseSetting("Cors:AllowedOrigins", "https://example.com");
            builder.UseSetting("ConnectionStrings:Main", "");
            if (permissiveForwardedHeaders)
                builder.UseSetting("ASPNETCORE_FORWARDEDHEADERS_ENABLED", "true");
            if (trustedProxyHost is not null)
                builder.UseSetting("ForwardedHeaders:TrustedProxyHost", trustedProxyHost);
        }
    }
}
