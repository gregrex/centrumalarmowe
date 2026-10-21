using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Alarm112.Api.Tests;

public sealed class ForwardedHeadersTrustTests : IClassFixture<ForwardedHeadersTrustTests.ApiFactory>
{
    private readonly ApiFactory _factory;

    public ForwardedHeadersTrustTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task UnknownProxyCannotOverrideClientIpOrScheme()
    {
        var context = await _factory.Server.SendAsync(httpContext =>
        {
            httpContext.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.17");
            httpContext.Request.Path = "/health";
            httpContext.Request.Headers["X-Forwarded-For"] = "198.51.100.44";
            httpContext.Request.Headers["X-Forwarded-Proto"] = "https";
        });

        Assert.Equal(HttpStatusCode.OK, (HttpStatusCode)context.Response.StatusCode);
        Assert.Equal(IPAddress.Parse("203.0.113.17"), context.Connection.RemoteIpAddress);
        Assert.Equal("http", context.Request.Scheme);
    }

    [Fact]
    public async Task ConfiguredProxyMayForwardClientIpAndScheme()
    {
        var context = await _factory.Server.SendAsync(httpContext =>
        {
            httpContext.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.41");
            httpContext.Request.Path = "/health";
            httpContext.Request.Headers["X-Forwarded-For"] = "198.51.100.44";
            httpContext.Request.Headers["X-Forwarded-Proto"] = "https";
        });

        Assert.Equal(HttpStatusCode.OK, (HttpStatusCode)context.Response.StatusCode);
        Assert.Equal(IPAddress.Parse("198.51.100.44"), context.Connection.RemoteIpAddress);
        Assert.Equal("https", context.Request.Scheme);
    }

    public sealed class ApiFactory : WebApplicationFactory<Alarm112.Api.Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            var solutionRoot = FindSolutionRoot();
            builder.UseEnvironment("Development");
            builder.UseSetting("ContentBundles:DataRoot", Path.Combine(solutionRoot, "data"));
            builder.UseSetting("ForwardedHeaders:TrustedProxyHost", "192.0.2.41");
            builder.UseSetting("Security:RequireAuth", "false");
            builder.UseSetting("Security:Jwt:SigningKey", "test-key-exactly-32-chars-minimum!!");
        }

        private static string FindSolutionRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "Alarm112.sln")))
                    return directory.FullName;
                directory = directory.Parent!;
            }
            return AppContext.BaseDirectory;
        }
    }
}
