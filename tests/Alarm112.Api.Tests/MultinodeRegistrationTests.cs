using Alarm112.Application.Interfaces;
using Alarm112.Infrastructure.Cache;
using Alarm112.Infrastructure.Networking;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Alarm112.Api.Tests;

/// <summary>
/// Testy weryfikujące poprawną rejestrację DI dla IDistributedLockService
/// i IDistributedCacheService w zależności od konfiguracji Redis.
/// 
/// Cel: upewnić się, że w konfiguracji bez Redis (dev/test) używany jest InMemory,
/// a gdy Redis:Url jest ustawione — rejestrowane są klasy Redis.
/// </summary>
public sealed class MultinodeRegistrationTests : IClassFixture<Alarm112ApiFactory>
{
    private readonly Alarm112ApiFactory _factory;

    public MultinodeRegistrationTests(Alarm112ApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public void Without_RedisUrl_DistributedLockService_IsInMemory()
    {
        // Default factory has no Redis:Url configured
        using var scope = _factory.Services.CreateScope();
        var lockService = scope.ServiceProvider.GetRequiredService<IDistributedLockService>();

        Assert.IsType<InMemoryDistributedLockService>(lockService);
    }

    [Fact]
    public void Without_RedisUrl_DistributedCacheService_IsInMemory()
    {
        using var scope = _factory.Services.CreateScope();
        var cacheService = scope.ServiceProvider.GetRequiredService<IDistributedCacheService>();

        Assert.IsType<InMemoryDistributedCacheService>(cacheService);
    }

    [Fact]
    public async Task InMemoryDistributedLockService_AcquireAsync_WorksLocally()
    {
        using var scope = _factory.Services.CreateScope();
        var lockService = scope.ServiceProvider.GetRequiredService<IDistributedLockService>();

        await using var handle = await lockService.AcquireAsync(
            "test-key", TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(8), CancellationToken.None);

        Assert.NotNull(handle);
    }

    [Fact]
    public async Task InMemoryDistributedLockService_TryAcquireAsync_ReturnsNonNull_WhenFree()
    {
        using var scope = _factory.Services.CreateScope();
        var lockService = scope.ServiceProvider.GetRequiredService<IDistributedLockService>();

        await using var handle = await lockService.TryAcquireAsync(
            "test-key-try", TimeSpan.FromSeconds(5), CancellationToken.None);

        Assert.NotNull(handle);
    }

    [Fact]
    public async Task InMemoryDistributedLockService_TryAcquireAsync_ReturnsNull_WhenBusy()
    {
        // InMemoryDistributedLockService uses SemaphoreSlim — second TryAcquire while first held returns null
        var lockService = new InMemoryDistributedLockService();

        await using var first = await lockService.AcquireAsync(
            "busy-key", TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(8), CancellationToken.None);
        Assert.NotNull(first);

        // TryAcquireAsync should return null immediately since key is held
        await using var second = await lockService.TryAcquireAsync(
            "busy-key", TimeSpan.FromSeconds(1), CancellationToken.None);

        // InMemory implementation — SemaphoreSlim count is 0, TryAcquireAsync returns null
        Assert.Null(second);
    }

    [Fact]
    public async Task InMemoryDistributedCacheService_IncrementAsync_ReturnsNull()
    {
        // InMemory implementation signals "not supported" by returning null
        // This causes RedisRateLimiterMiddleware to fall through to in-process limiter
        using var scope = _factory.Services.CreateScope();
        var cacheService = scope.ServiceProvider.GetRequiredService<IDistributedCacheService>();

        var result = await cacheService.IncrementAsync("ip:127.0.0.1", TimeSpan.FromSeconds(60));

        // InMemory returns null — rate limiting falls through to in-process fixed window
        Assert.Null(result);
    }

    [Fact]
    public void With_RedisUrl_DistributedLockService_IsRedis()
    {
        // Create a factory with Redis:Url configured (invalid URL — no actual Redis connection)
        // Verifies that the correct type is registered when config is present
        using var factory = new WebApplicationFactory<Alarm112.Api.Program>()
            .WithWebHostBuilder(builder =>
            {
                var solutionRoot = FindSolutionRoot();
                builder.UseSetting("ContentBundles:DataRoot", Path.Combine(solutionRoot, "data"));
                builder.UseSetting("ASPNETCORE_ENVIRONMENT", "Development");
                builder.UseSetting("Security:RequireAuth", "false");
                builder.UseSetting("Security:Jwt:SigningKey", "test-key-exactly-32-chars-minimum!!");
                // Set Redis URL to a non-routable address — abortConnect=false prevents startup failure.
                // DI registration type is what we test here, not actual Redis connectivity.
                builder.UseSetting("Redis:Url", "127.0.0.1:19999,abortConnect=false,connectTimeout=500");
            });

        using var scope = factory.Services.CreateScope();
        var lockService = scope.ServiceProvider.GetRequiredService<IDistributedLockService>();

        Assert.IsType<RedisDistributedLockService>(lockService);
    }

    [Fact]
    public void With_RedisUrl_DistributedCacheService_IsRedis()
    {
        using var factory = new WebApplicationFactory<Alarm112.Api.Program>()
            .WithWebHostBuilder(builder =>
            {
                var solutionRoot = FindSolutionRoot();
                builder.UseSetting("ContentBundles:DataRoot", Path.Combine(solutionRoot, "data"));
                builder.UseSetting("ASPNETCORE_ENVIRONMENT", "Development");
                builder.UseSetting("Security:RequireAuth", "false");
                builder.UseSetting("Security:Jwt:SigningKey", "test-key-exactly-32-chars-minimum!!");
                builder.UseSetting("Redis:Url", "127.0.0.1:19999,abortConnect=false,connectTimeout=500");
            });

        using var scope = factory.Services.CreateScope();
        var cacheService = scope.ServiceProvider.GetRequiredService<IDistributedCacheService>();

        Assert.IsType<RedisDistributedCacheService>(cacheService);
    }

    [Fact]
    public void Without_RedisUrl_ConnectionRegistry_IsInMemory()
    {
        using var scope = _factory.Services.CreateScope();
        Assert.IsType<InMemoryConnectionRegistry>(scope.ServiceProvider.GetRequiredService<IConnectionRegistry>());
    }

    [Fact]
    public void With_RedisUrl_ConnectionRegistry_IsSharedRedis()
    {
        using var factory = new WebApplicationFactory<Alarm112.Api.Program>()
            .WithWebHostBuilder(builder =>
            {
                var solutionRoot = FindSolutionRoot();
                builder.UseSetting("ContentBundles:DataRoot", Path.Combine(solutionRoot, "data"));
                builder.UseSetting("Security:RequireAuth", "false");
                builder.UseSetting("Security:Jwt:SigningKey", "test-key-exactly-32-chars-minimum!!");
                builder.UseSetting("Redis:Url", "127.0.0.1:19999,abortConnect=false,connectTimeout=500");
            });

        using var scope = factory.Services.CreateScope();
        Assert.IsType<RedisConnectionRegistry>(scope.ServiceProvider.GetRequiredService<IConnectionRegistry>());
    }

    [Fact]
    public void InMemoryConnectionRegistry_RefreshRequiresMatchingActiveClaim()
    {
        var registry = new InMemoryConnectionRegistry();
        registry.Register("conn-1", "session-1", "Dispatcher");

        Assert.True(registry.Refresh("conn-1", "session-1", "Dispatcher"));
        Assert.False(registry.Refresh("conn-1", "session-2", "Dispatcher"));
        Assert.False(registry.Refresh("conn-1", "session-1", "CallOperator"));
    }

    private static string FindSolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Alarm112.sln")))
                return dir.FullName;
            dir = dir.Parent!;
        }
        return AppContext.BaseDirectory;
    }
}
