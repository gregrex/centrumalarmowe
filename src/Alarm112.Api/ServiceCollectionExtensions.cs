using Alarm112.Application.Interfaces;
using Alarm112.Application.Services;
using Alarm112.Infrastructure.Cache;
using Alarm112.Infrastructure.Logging;
using Alarm112.Infrastructure.Networking;
using Alarm112.Infrastructure.Persistence;
using Alarm112.Api.Localization;
using Microsoft.AspNetCore.SignalR;
using StackExchange.Redis;

namespace Alarm112.Api;

internal static class ServiceCollectionExtensions
{
    public static bool AddAlarm112Services(this IServiceCollection services, IConfiguration configuration, string contentRootPath)
    {
        var dataRoot = Path.GetFullPath(
            Path.Combine(contentRootPath, configuration["ContentBundles:DataRoot"] ?? "../../data"));
        services.AddSingleton<IContentBundleLoader>(_ => new JsonContentBundleLoader(dataRoot));

        var pgConnStr = configuration.GetConnectionString("Main");
        var usingPostgres = !string.IsNullOrWhiteSpace(pgConnStr);
        if (usingPostgres)
        {
            services.AddSingleton<ISessionStore>(sp =>
                new PostgresSessionStore(pgConnStr!, sp.GetRequiredService<ILogger<PostgresSessionStore>>()));
        }
        else
        {
            services.AddSingleton<ISessionStore, InMemorySessionStore>();
        }

        // Distributed cache + distributed lock: Redis gdy dostępny, InMemory jako fallback (dev/test)
        var redisUrl = configuration["Redis:Url"] ?? configuration["REDIS_URL"];
        var hasRedis = !string.IsNullOrWhiteSpace(redisUrl);
        if (hasRedis)
        {
            services.AddSingleton<IConnectionMultiplexer>(_ =>
            {
                var opts = ConfigurationOptions.Parse(redisUrl!);
                opts.AbortOnConnectFail = false; // nie przerywa startu gdy Redis chwilowo niedostępny
                opts.ConnectTimeout = 3000;
                opts.SyncTimeout = 3000;
                return ConnectionMultiplexer.Connect(opts);
            });
            services.AddSingleton<IDistributedCacheService, RedisDistributedCacheService>();
            services.AddSingleton<IDistributedLockService, RedisDistributedLockService>();
        }
        else
        {
            services.AddSingleton<IDistributedCacheService, InMemoryDistributedCacheService>();
            services.AddSingleton<IDistributedLockService, InMemoryDistributedLockService>();
        }

        // SignalR — Redis backplane dla multi-node gdy Redis dostępny
        var signalR = services.AddSignalR();
        if (hasRedis)
            signalR.AddStackExchangeRedis(redisUrl!);

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();
        services.AddOutputCache();
        services.AddSingleton<IUiLocalizationService, UiLocalizationService>();

        services.AddSingleton<ISessionService, SessionService>();
        services.AddSingleton<IBotDirector, BotDirector>();
        services.AddSingleton<IConnectionRegistry, InMemoryConnectionRegistry>();
        services.AddSingleton<IReferenceDataService, ReferenceDataService>();
        services.AddSingleton<ILobbyService, LobbyService>();
        services.AddSingleton<IContentValidationService, ContentValidationService>();
        services.AddSingleton<IQuickPlayService, QuickPlayService>();
        services.AddSingleton<ICityMapService, CityMapService>();
        services.AddSingleton<IOperationsBoardService, OperationsBoardService>();
        services.AddSingleton<IRoundRuntimeService, RoundRuntimeService>();
        services.AddSingleton<IThemePackService, ThemePackService>();
        services.AddSingleton<IHomeFlowService, HomeFlowService>();
        services.AddSingleton<ICampaignEntryService, CampaignEntryService>();
        services.AddSingleton<IRuntimeBootstrapService, RuntimeBootstrapService>();
        services.AddSingleton<IMissionFlowService, MissionFlowService>();
        services.AddSingleton<IMissionRuntimeService, MissionRuntimeService>();
        services.AddSingleton<IPlayableRuntimeService, PlayableRuntimeService>();
        services.AddSingleton<IRuntimePolishService, RuntimePolishService>();
        services.AddSingleton<IQuasiProductionDemoService, QuasiProductionDemoService>();
        services.AddSingleton<IRuntimeUiFlowService, RuntimeUiFlowService>();
        services.AddSingleton<INearFinalSliceService, NearFinalSliceService>();
        services.AddSingleton<IShowcaseDemoService, ShowcaseDemoService>();
        services.AddSingleton<IDispatchActionService, DispatchActionService>();
        services.AddSingleton<IBotActionLog, InMemoryBotActionLog>();
        services.AddSingleton<IFeatureFlagService, FeatureFlagService>();
        services.AddSingleton<IAdsConfigurationService, AdsConfigurationService>();
        services.AddHostedService<BotTickHostedService>();
        services.AddHostedService<SessionCleanupHostedService>();

        // DEV-ONLY serwisy: rejestrowane tylko gdy DevTools:Enabled=true (domyślnie off w produkcji)
        var devToolsEnabled = configuration.GetValue<bool>("DevTools:Enabled");
        if (devToolsEnabled)
            services.AddDevToolsServices();

        return usingPostgres;
    }

    /// <summary>
    /// Serwisy przeznaczone wyłącznie do wewnętrznych buildów, review i testów.
    /// NIE rejestrować w produkcji — aktywować przez DevTools:Enabled=true w appsettings.Development.json.
    /// </summary>
    internal static IServiceCollection AddDevToolsServices(this IServiceCollection services)
    {
        services.AddSingleton<IReviewBuildService, ReviewBuildService>();
        services.AddSingleton<IReleaseCandidateService, ReleaseCandidateService>();
        services.AddSingleton<IAndroidPreviewService, AndroidPreviewService>();
        services.AddSingleton<IInternalTestService, InternalTestService>();
        services.AddSingleton<IFinalHandoffService, FinalHandoffService>();
        services.AddSingleton<IRealAndroidBuildService, RealAndroidBuildService>();
        return services;
    }
}
