using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Alarm112.Application.Services;
using Alarm112.Infrastructure.Cache;
using Alarm112.Infrastructure.Logging;
using Alarm112.Infrastructure.Networking;
using Alarm112.Infrastructure.Persistence;
using Alarm112.Infrastructure.Advertising;
using Alarm112.Api.Localization;
using Alarm112.Infrastructure.Relay;
using Alarm112.Api.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Alarm112.Api;

internal static class ServiceCollectionExtensions
{
    public static bool AddAlarm112Services(this IServiceCollection services, IConfiguration configuration, string contentRootPath)
    {
        var dataRoot = Path.GetFullPath(
            Path.Combine(contentRootPath, configuration["ContentBundles:DataRoot"] ?? "../../data"));
        services.AddSingleton<IContentBundleLoader>(sp => new JsonContentBundleLoader(dataRoot, sp.GetService<IAdminContentWorkflowStore>()));

        var pgConnStr = configuration.GetConnectionString("Main");
        var usingPostgres = !string.IsNullOrWhiteSpace(pgConnStr);
        if (usingPostgres)
        {
            services.AddSingleton<ISessionStore>(sp =>
                new PostgresSessionStore(pgConnStr!, sp.GetRequiredService<ILogger<PostgresSessionStore>>()));
            services.AddSingleton<ISessionMembershipStore>(_ => new PostgresSessionMembershipStore(pgConnStr!));
            services.AddSingleton<IAdminContentWorkflowStore>(sp =>
                new PostgresAdminContentWorkflowStore(pgConnStr!));
            services.AddSingleton<ITelemetryStore>(_ => new PostgresTelemetryStore(pgConnStr!));
            services.AddSingleton<ILiveOpsFeedbackStore>(_ => new PostgresLiveOpsFeedbackStore(pgConnStr!));
        }
        else
        {
            services.AddSingleton<ISessionStore, InMemorySessionStore>();
            services.AddSingleton<ISessionMembershipStore, InMemorySessionMembershipStore>();
            services.AddSingleton<IAdminContentWorkflowStore, InMemoryAdminContentWorkflowStore>();
            services.AddSingleton<ITelemetryStore, InMemoryTelemetryStore>();
            services.AddSingleton<ILiveOpsFeedbackStore, InMemoryLiveOpsFeedbackStore>();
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
        if (hasRedis)
            services.AddSingleton<IConnectionRegistry, RedisConnectionRegistry>();
        else
            services.AddSingleton<IConnectionRegistry, InMemoryConnectionRegistry>();
        services.AddSingleton<IReferenceDataService, ReferenceDataService>();
        services.AddSingleton<ILobbyStore, InMemoryLobbyStore>();
        services.AddSingleton(new LobbyPresenceOptions(configuration.GetValue("Lobby:ReconnectWindowSeconds", LobbyPresenceOptions.DefaultReconnectWindowSeconds)));
        services.AddSingleton<ILobbyService, LobbyService>();
        services.AddSingleton<IContentValidationService, ContentValidationService>();
        services.AddSingleton<AdminScenarioCatalogService>();
        services.AddSingleton<IAdminScenarioCatalogService>(sp => sp.GetRequiredService<AdminScenarioCatalogService>());
        services.AddSingleton<IAdminOperationsCatalogService>(sp => new AdminOperationsCatalogService(sp.GetRequiredService<IContentBundleLoader>(), sp.GetService<IAdminContentWorkflowStore>()));
        services.AddSingleton<IAdminRuntimeTelemetryService, AdminRuntimeTelemetryService>();
        services.AddSingleton<AdminContentWorkflowService>();
        services.AddSingleton<IAdminContentWorkflowService>(sp => sp.GetRequiredService<AdminContentWorkflowService>());
        services.AddSingleton<ILiveOpsFeedbackService, LiveOpsFeedbackService>();
        var telemetryRetentionDays = configuration.GetValue<int>("Telemetry:RetentionDays");
        if (telemetryRetentionDays < 0)
            throw new InvalidOperationException("Telemetry:RetentionDays cannot be negative.");
        services.AddSingleton(new TelemetryRetentionOptions(telemetryRetentionDays));
        services.AddSingleton<ITelemetryRetentionService, TelemetryRetentionService>();
        services.AddSingleton<ITelemetryService, TelemetryService>();
        services.AddSingleton<IQuickPlayService, QuickPlayService>();
        services.AddSingleton<ICityMapService, CityMapService>();
        services.AddSingleton<IIncidentCategoryCatalog>(sp => new IncidentCategoryCatalog(sp.GetRequiredService<IContentBundleLoader>()));
        services.AddSingleton<IFullShiftRuntimeService, FullShiftRuntimeService>(sp => new FullShiftRuntimeService(sp.GetRequiredService<IContentBundleLoader>()));
        services.AddSingleton<IFullShiftSessionService>(sp => new FullShiftSessionService(
            sp.GetRequiredService<IFullShiftRuntimeService>(),
            sp.GetRequiredService<ISessionStore>(),
            configLoader: sp.GetRequiredService<IContentBundleLoader>()));
        services.AddSingleton<IOperationsBoardService, OperationsBoardService>();
        if (hasRedis)
            services.AddSingleton<ISharedActionStateStore, RedisSharedActionStateStore>();
        else
            services.AddSingleton<ISharedActionStateStore, InMemorySharedActionStateStore>();
        services.AddSingleton<ISharedActionCoordinator, SharedActionCoordinator>();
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
        services.AddSingleton<IAdsVisibilityService, AdsVisibilityService>();
        services.AddSingleton<ILegalComplianceService, LegalComplianceService>();
        services.AddOptions<AdMobSsvOptions>()
            .Bind(configuration.GetSection(AdMobSsvOptions.SectionName));
        services.AddSingleton<TimeProvider>(TimeProvider.System);
        if (usingPostgres)
            services.AddSingleton<IRewardedAdStore>(_ => new PostgresRewardedAdStore(pgConnStr!));
        else
            services.AddSingleton<IRewardedAdStore, InMemoryRewardedAdStore>();
        // Monetyzacja i uprawnienia: te same dwa tryby co store reklam; weryfikator
        // Play jest domyslnie niedostepny, wiec sprzedaz pozostaje zablokowana.
        if (usingPostgres)
            services.AddSingleton<IEntitlementStore>(_ => new PostgresEntitlementStore(pgConnStr!));
        else
            services.AddSingleton<IEntitlementStore, InMemoryEntitlementStore>();
        services.AddSingleton<IMonetizationConfigurationService, MonetizationConfigurationService>();
        services.AddSingleton<IPurchaseVerifier, UnavailablePurchaseVerifier>();
        services.AddSingleton<IEntitlementService, EntitlementService>();
        services.AddSingleton<IEntitlementContextService, EntitlementContextService>();
        // Konta graczy: ten sam tryb dwutorowy co store reklam i uprawnien. Token konta
        // korzysta z klucza JWT pilnowanego przez straz produkcyjna.
        if (usingPostgres)
            services.AddSingleton<IPlayerAccountStore>(_ => new PostgresPlayerAccountStore(pgConnStr!));
        else
            services.AddSingleton<IPlayerAccountStore, InMemoryPlayerAccountStore>();
        services.AddSingleton<IPlayerAccountService, PlayerAccountService>();
        services.AddSingleton<AuthTokenIssuer>();
        services.AddSingleton<IAdMobSsvVerifier, AdMobSsvVerifier>();
        services.AddSingleton<IRewardedAdAccessService, RewardedAdAccessService>();
        services.AddHttpClient<IAdMobPublicKeyProvider, AdMobPublicKeyProvider>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Alarm112-SSV/1.0");
        });
        services.AddOptions<RelayOptions>().Configure(options =>
        {
            options.BaseUrl = configuration["RELAY_BASE_URL"] ??
                              configuration["Relay:BaseUrl"] ??
                              "https://serwerai1.gbcom.pl";
            options.ApiKey = configuration["RELAY_API_KEY"] ?? configuration["Relay:ApiKey"];
            options.PollIntervalSeconds = configuration.GetValue("Relay:PollIntervalSeconds", 2);
            options.PollTimeoutSeconds = configuration.GetValue("Relay:PollTimeoutSeconds", 300);
            options.MaxRetries = configuration.GetValue("Relay:MaxRetries", 2);
        });
        services.AddHttpClient<IRelayClient, RelayClient>((serviceProvider, client) =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<RelayOptions>>().Value;
            if (Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var baseUri))
                client.BaseAddress = baseUri;
            client.Timeout = Timeout.InfiniteTimeSpan;
        });
        // V26 live freeze endpoint is used by the release smoke gate in every
        // environment. Keep the read-only checklist available even when the
        // broader internal review-build endpoints remain DevTools-only.
        services.AddSingleton<IRealAndroidBuildService, RealAndroidBuildService>();
        services.AddSingleton<ApiVersionUsageTracker>();
        services.AddHostedService<ApiVersionUsageReportHostedService>();
        services.AddHostedService<BotTickHostedService>();
        services.AddHostedService<SessionCleanupHostedService>();
        services.AddHostedService<TelemetryRetentionHostedService>();
        services.AddHostedService<RoundStateBroadcastHostedService>();
        services.AddHostedService<ExpiredActionSweepHostedService>();
        services.AddHostedService(sp => new SessionPresenceReaper(
            sp.GetRequiredService<ISessionStore>(),
            sp.GetRequiredService<IConnectionRegistry>(),
            (sessionId, role, cancellationToken) => sp.GetRequiredService<ISessionService>()
                .HandlePlayerDisconnectAsync(sessionId, role, cancellationToken),
            sp.GetRequiredService<ILogger<SessionPresenceReaper>>()));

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
        return services;
    }
}
