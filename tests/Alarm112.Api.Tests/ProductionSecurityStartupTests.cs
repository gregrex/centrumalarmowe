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
        }
    }
}
