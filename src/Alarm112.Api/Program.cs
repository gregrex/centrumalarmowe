
using Alarm112.Application.Interfaces;
using Alarm112.Application.Services;
using Alarm112.Api;
using Alarm112.Api.Endpoints;
using Alarm112.Api.Hubs;
using Alarm112.Api.Middleware;
using Alarm112.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using Serilog.Formatting.Compact;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

var trustedForwardedProxyHost = builder.Configuration["ForwardedHeaders:TrustedProxyHost"];
var trustedForwardedProxyAddresses = ResolveTrustedProxyAddresses(trustedForwardedProxyHost);
var permissiveForwardedHeadersEnabled =
    IsEnabled(builder.Configuration["ASPNETCORE_FORWARDEDHEADERS_ENABLED"]) ||
    IsEnabled(builder.Configuration["DOTNET_FORWARDEDHEADERS_ENABLED"]) ||
    IsEnabled(Environment.GetEnvironmentVariable("ASPNETCORE_FORWARDEDHEADERS_ENABLED")) ||
    IsEnabled(Environment.GetEnvironmentVariable("DOTNET_FORWARDEDHEADERS_ENABLED")) ||
    builder.Configuration.GetValue<bool>("ForwardedHeaders:Enabled");
if (builder.Environment.IsProduction() && string.IsNullOrWhiteSpace(trustedForwardedProxyHost))
    throw new InvalidOperationException(
        "ForwardedHeaders:TrustedProxyHost must name the trusted reverse proxy in production.");
if (builder.Environment.IsProduction() && permissiveForwardedHeadersEnabled)
    throw new InvalidOperationException(
        "Forwarded headers cannot be enabled with unrestricted proxy trust in production.");

var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "artifacts", "data-protection", "Alarm112.Api");
Directory.CreateDirectory(dataProtectionKeysPath);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath))
    .SetApplicationName("Alarm112");

builder.Host.UseSerilog((context, services, loggerConfiguration) =>
{
    loggerConfiguration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext();

    if (context.HostingEnvironment.IsProduction())
    {
        loggerConfiguration.WriteTo.Console(new CompactJsonFormatter());
    }
    else
    {
        loggerConfiguration.WriteTo.Console();
    }
});

var usingPostgres = builder.Services.AddAlarm112Services(
    builder.Configuration,
    builder.Environment.ContentRootPath);

// Security (optional): JWT auth can be enabled per-environment via configuration.
var requireAuth = builder.Configuration.GetValue<bool>("Security:RequireAuth");
var allowAnonymousDemoSessions = builder.Configuration.GetValue<bool>("Security:AllowAnonymousDemoSessions");

// IMPORTANT: Always register authorization policies and services, even when auth is disabled.
// This allows endpoints to use .RequireAuthorization() without errors.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        var jwtIssuer = builder.Configuration["Security:Jwt:Issuer"] ?? "Alarm112.Api";
        var jwtAudience = builder.Configuration["Security:Jwt:Audience"] ?? "Alarm112.Client";
        // If no key is configured (dev/test), generate a random one per startup.
        // This avoids any hardcoded known key in source. Production requires an env var key ≥32 chars.
        var configuredKey = builder.Configuration["Security:Jwt:SigningKey"] ?? string.Empty;
        var jwtSigningKey = configuredKey.Length >= 32
            ? configuredKey
            : Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSigningKey))
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(accessToken) &&
                    context.Request.Path.StartsWithSegments("/hubs"))
                    context.Token = accessToken;
                return Task.CompletedTask;
            }
        };
    });

// RBAC policies for the 4 roles — always registered
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("DispatcherOnly", policy =>
        policy.RequireClaim(ClaimTypes.Role, "Dispatcher"));

    options.AddPolicy("CoordinatorOrAbove", policy =>
        policy.RequireClaim(ClaimTypes.Role, "OperationsCoordinator", "CrisisOfficer"));

    options.AddPolicy("AdminOperations", policy =>
        policy.RequireClaim(ClaimTypes.Role, "CallOperator"));

    options.AddPolicy("Authenticated", policy =>
        policy.RequireAuthenticatedUser());
    options.AddPolicy("AdminOnly", policy =>
    {
        if (requireAuth)
            policy.RequireRole("Admin");
        else
            policy.RequireAssertion(_ => true);
    });
    // Default policy for development: allow everything when auth is disabled
    // This allows .RequireAuthorization() calls on endpoints without breaking tests
    if (!requireAuth)
    {
        options.DefaultPolicy = new AuthorizationPolicyBuilder()
            .RequireAssertion(_ => true)
            .Build();
    }
});
// CORS — allow Stride client and admin panel cross-origin access
var allowedOrigins = builder.Configuration["Cors:AllowedOrigins"]?.Split(
        ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    ?? new[] { "http://localhost:3000", "http://localhost:5081", "http://localhost:5090" };
var allowedMethods = builder.Configuration["Cors:AllowedMethods"]?.Split(
        ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    ?? ["GET", "POST"]; // safe default for browser clients and admin panel
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        var p = policy.WithOrigins(allowedOrigins)
                      .AllowAnyHeader()
                      .AllowCredentials();
        if (allowedMethods.Length > 0)
            p.WithMethods(allowedMethods);
    });
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto |
        ForwardedHeaders.XForwardedHost;
    foreach (var address in trustedForwardedProxyAddresses)
        options.KnownProxies.Add(address);
});

// Rate limiting — 200 requests per 10 seconds per IP
builder.Services.AddRateLimiter(options =>
{
    // Always keep a per-process safety limit, including routes that do not
    // opt into a named endpoint policy. The Redis middleware adds the shared
    // cross-node limit when available; this global limiter remains the
    // fail-safe for single-node, development and Redis-outage cases.
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        var requestPath = context.Request.Path.Value;
        if (string.Equals(requestPath, "/health", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(requestPath, "/health/live", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(requestPath, "/health/ready", StringComparison.OrdinalIgnoreCase))
            return RateLimitPartition.GetNoLimiter("health");

        var partitionKey = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            AutoReplenishment = true,
            PermitLimit = 200,
            QueueLimit = 0,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            Window = TimeSpan.FromSeconds(10)
        });
    });
    options.AddFixedWindowLimiter("fixed", limiter =>
    {
        limiter.Window = TimeSpan.FromSeconds(10);
        limiter.PermitLimit = 200;
        limiter.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        limiter.QueueLimit = 10;
    });
    options.AddFixedWindowLimiter("admin-content", limiter =>
    {
        limiter.Window = TimeSpan.FromSeconds(10);
        // The admin dashboard may fan out several read-only probes in parallel.
        // Keep this separate from session mutations while allowing one dashboard
        // refresh and its E2E/browser workers to complete without false 429s.
        limiter.PermitLimit = 120;
        limiter.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        limiter.QueueLimit = 5;
    });
    options.RejectionStatusCode = 429;
});

// Problem details for structured error responses
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = ctx =>
    {
        if (ctx.Exception is Microsoft.AspNetCore.Http.BadHttpRequestException badReq)
        {
            ctx.ProblemDetails.Status = badReq.StatusCode;
            ctx.HttpContext.Response.StatusCode = badReq.StatusCode;
        }
    };
});
var app = builder.Build();

// Log which session store is active (visible in container logs and dev output)
var startupLogger = app.Services.GetRequiredService<ILogger<Microsoft.AspNetCore.Builder.WebApplication>>();
startupLogger.LogInformation("Session store: {StoreType}",
    usingPostgres ? "PostgresSessionStore" : "InMemorySessionStore");

// Startup validation — fail fast if production config is incomplete
var isProduction = app.Environment.IsProduction();
var jwtKeyAtRuntime = app.Configuration["Security:Jwt:SigningKey"];
if (isProduction && (allowedOrigins.Length == 0 ||
                     allowedOrigins.Any(origin => !IsValidProductionCorsOrigin(origin))))
    throw new InvalidOperationException(
        "Cors:AllowedOrigins must contain only absolute HTTPS origins without wildcards or paths in production.");
if (isProduction && !requireAuth)
    throw new InvalidOperationException(
        "Security:RequireAuth must be true in production. Set Security__RequireAuth=true.");
if (isProduction && allowAnonymousDemoSessions)
    throw new InvalidOperationException(
        "Security:AllowAnonymousDemoSessions must be false in production until session ownership is enforced.");
if (isProduction && app.Configuration.GetValue<bool>("Security:EnableDevTokenEndpoint"))
    throw new InvalidOperationException(
        "Security:EnableDevTokenEndpoint must be false in production.");
if (isProduction && string.IsNullOrWhiteSpace(jwtKeyAtRuntime))
    throw new InvalidOperationException(
        "Security:Jwt:SigningKey is required in production. Set the Security__Jwt__SigningKey environment variable.");
if (isProduction && (jwtKeyAtRuntime?.Length ?? 0) < 32)
    throw new InvalidOperationException(
        "Security:Jwt:SigningKey must be at least 32 characters in production.");

// DT-3 guard: InMemorySessionStore is for development only.
// In production, PostgreSQL must be configured to prevent silent data loss on restart.
if (isProduction && !usingPostgres)
    throw new InvalidOperationException(
        "Postgres:ConnectionString (ConnectionStrings__Main) is required in production. " +
        "InMemorySessionStore must not be used in a production environment.");

// Security headers — must be first in pipeline
app.UseForwardedHeaders();
app.UseSecurityHeaders();

// Correlation ID — assign/propagate X-Correlation-Id for every request
app.UseCorrelationId();

// Versioning API: kanon /api/v1/<zasob>, aliasy /api/v26 i sciezki bez wersji dostaja naglowki deprecacji.
app.UseApiVersioning();

// Routing musi isc DOPIERO po versioningu: w trybie minimal hosting UseRouting jest
// dokladany automatycznie na sam poczatek rurociagu, przez co przepisana sciezka
// /api/v1/<zasob> nie zostalaby jeszcze dopasowana do trasy /api/<zasob>.
// Jawne UseRouting ustawia routing w wlasciwym miejscu (przed CORS, limiterem i auth).
app.UseRouting();

// Audit logging for all mutating requests (POST/PUT/PATCH/DELETE)
app.UseAuditLogging();

// Global error handler — structured ProblemDetails responses
app.UseExceptionHandler();
app.UseStatusCodePages();

// Swagger — only in Development (not production)
if (app.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseRateLimiter();

// Redis-backed distributed rate limiter — działa w środowisku multi-node gdy Redis skonfigurowany.
// Gdy Redis niedostępny, InMemoryDistributedCacheService zwraca null i middleware przepuszcza żądanie
// do istniejącego in-process fixed-window limiter powyżej.
app.UseMiddleware<Alarm112.Api.Middleware.RedisRateLimiterMiddleware>();

app.UseOutputCache();

// Always enable auth/authz services (but only enforce if requireAuth=true)
app.UseAuthentication();
app.UseAuthorization();

if (requireAuth)
{
    app.Use(async (context, next) =>
    {
        var path = context.Request.Path.Value ?? string.Empty;
        var isPublicHealthProbe =
            path.Equals("/health", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/health/live", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/health/ready", StringComparison.OrdinalIgnoreCase);
        var isPrivilegedHealthPath = IsPathOrChild(path, "/health") && !isPublicHealthProbe;

        // Keep only the public probe routes open. Other health routes are admin-only.
        var isPublicPath =
            isPublicHealthProbe ||
            IsPathOrChild(path, "/swagger") ||
            path.Equals("/auth/dev-token", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/api/accounts/register", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/api/accounts/login", StringComparison.OrdinalIgnoreCase) ||
            (allowAnonymousDemoSessions && path.Equals("/api/sessions/demo", StringComparison.OrdinalIgnoreCase)) ||
            path.Equals("/api/admob/ssv/reward", StringComparison.OrdinalIgnoreCase) ||
            IsPathOrChild(path, "/api/rewarded-ads") ||
            (allowAnonymousDemoSessions && IsAnonymousDemoSessionPath(context.Request));

        var requiresAuthPath =
            path.StartsWith("/api", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/hubs", StringComparison.OrdinalIgnoreCase) ||
            IsPathOrChild(path, "/auth") ||
            IsPathOrChild(path, "/health");

        if (requiresAuthPath && !isPublicPath && context.User.Identity?.IsAuthenticated != true)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "Unauthorized" });
            return;
        }

        if (isPrivilegedHealthPath && !context.User.IsInRole("Admin"))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new { error = "Forbidden" });
            return;
        }

        await next();
    });
}

app.MapGet("/health/live", () =>
    Results.Ok(OperationalHealth.CreateLivenessReport()));

app.MapGet("/health/ready", (ISessionStore store, IContentBundleLoader contentBundleLoader) =>
{
    var report = OperationalHealth.CreateReadinessReport(store, contentBundleLoader);
    var publicReport = OperationalHealth.ToPublicReport(report);
    return report.Ok
        ? Results.Ok(publicReport)
        : Results.Json(publicReport, statusCode: StatusCodes.Status503ServiceUnavailable);
});

app.MapGet("/health", (ISessionStore store, IContentBundleLoader contentBundleLoader) =>
{
    var report = OperationalHealth.CreateReadinessReport(store, contentBundleLoader);
    var publicReport = OperationalHealth.ToPublicReport(report);
    return report.Ok
        ? Results.Ok(publicReport)
        : Results.Json(publicReport, statusCode: StatusCodes.Status503ServiceUnavailable);
});

app.MapGet("/health/backend", async (
    ISessionStore store,
    IContentBundleLoader contentBundleLoader,
    IFeatureFlagService featureFlags,
    CancellationToken cancellationToken) =>
{
    var report = OperationalHealth.CreateReadinessReport(store, contentBundleLoader);
    var sessionCount = store.GetActiveSessionIds().Count;
    var gcEnabled = await featureFlags.IsEnabledAsync("session_gc_enabled", defaultValue: true, cancellationToken);

    return Results.Ok(new
    {
        report.Ok,
        report.Status,
        report.Service,
        report.Version,
        report.Store,
        ActiveSessions = sessionCount,
        SessionGcEnabled = gcEnabled
    });
}).RequireAuthorization("AdminOnly");

static bool IsAnonymousDemoSessionPath(HttpRequest request)
{
    var segments = request.Path.Value?
        .Trim('/')
        .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    if (segments is null || segments.Length < 3 ||
        !segments[0].Equals("api", StringComparison.OrdinalIgnoreCase) ||
        !segments[1].Equals("sessions", StringComparison.OrdinalIgnoreCase))
        return false;

    const string demoPrefix = "demo-";
    var sessionId = segments[2];
    if (!sessionId.StartsWith(demoPrefix, StringComparison.OrdinalIgnoreCase) ||
        !Guid.TryParseExact(sessionId[demoPrefix.Length..], "N", out _))
        return false;

    return (segments.Length == 3 && request.Method.Equals(HttpMethods.Get, StringComparison.OrdinalIgnoreCase))
        || (segments.Length == 4 &&
            segments[3].Equals("dispatch-action", StringComparison.OrdinalIgnoreCase) &&
            request.Method.Equals(HttpMethods.Post, StringComparison.OrdinalIgnoreCase));
}

static bool IsPathOrChild(string path, string pathPrefix)
{
    return path.Equals(pathPrefix, StringComparison.OrdinalIgnoreCase) ||
           path.StartsWith(pathPrefix + "/", StringComparison.OrdinalIgnoreCase);
}

static bool IsValidProductionCorsOrigin(string origin)
{
    if (origin.Contains('*') ||
        !Uri.TryCreate(origin, UriKind.Absolute, out var uri))
        return false;

    return uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
           string.IsNullOrEmpty(uri.UserInfo) &&
           uri.AbsolutePath == "/" &&
           string.IsNullOrEmpty(uri.Query) &&
           string.IsNullOrEmpty(uri.Fragment);
}

// Endpoint groups — each group in its own file under Endpoints/
app.MapAuthEndpoints();
app.MapAccountEndpoints();
app.MapSessionEndpoints();
app.MapContentEndpoints();
app.MapCampaignEndpoints();
app.MapMissionEndpoints();
app.MapQuickPlayEndpoints();
app.MapFullShiftEndpoints();
app.MapCoopLobbyEndpoints();
app.MapHudEndpoints();
app.MapShowcaseEndpoints();
app.MapLocalizedContentEndpoints();
app.MapFeatureFlagEndpoints();
app.MapAdminContentEndpoints();
app.MapAdminOperationsEndpoints();
app.MapLegalEndpoints();
app.MapAdsAdminEndpoints();
app.MapMonetizationAdminEndpoints();
app.MapMonetizationEndpoints();
app.MapRewardedAdEndpoints();
app.MapTelemetryEndpoints();

app.MapHub<SessionHub>("/hubs/session");

// DevTools endpoints — tylko gdy DevTools:Enabled=true (dev/review builds)
if (app.Configuration.GetValue<bool>("DevTools:Enabled"))
    app.MapReleaseEndpoints();

if (usingPostgres)
{
    var pgConnStr = builder.Configuration.GetConnectionString("Main");
    var schemaPath = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "../../db/schema"));
    if (!Directory.Exists(schemaPath))
    {
        schemaPath = "/app/db/schema";
    }

    if (Directory.Exists(schemaPath))
    {
        DbUp.EnsureDatabase.For.PostgresqlDatabase(pgConnStr);
        var upgrader = DbUp.DeployChanges.To
            .PostgresqlDatabase(pgConnStr)
            .WithScriptsFromFileSystem(schemaPath)
            .JournalToPostgresqlTable("public", "schema_migrations")
            .LogToConsole()
            .Build();

        var result = upgrader.PerformUpgrade();
        if (!result.Successful)
        {
            startupLogger.LogError(result.Error, "Database schema migration failed");
            throw new Exception("Database schema migration failed", result.Error);
        }
        startupLogger.LogInformation("Database schema migration successful.");
    }
    else
    {
        startupLogger.LogWarning("Migration schema directory not found at {SchemaPath}", schemaPath);
    }

    var seedsPath = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "../../db/seeds"));
    if (!Directory.Exists(seedsPath))
    {
        seedsPath = "/app/db/seeds";
    }

    if (Directory.Exists(seedsPath))
    {
        var upgraderSeeds = DbUp.DeployChanges.To
            .PostgresqlDatabase(pgConnStr)
            .WithScriptsFromFileSystem(seedsPath)
            .JournalToPostgresqlTable("public", "seed_migrations")
            .LogToConsole()
            .Build();

        var resultSeeds = upgraderSeeds.PerformUpgrade();
        if (!resultSeeds.Successful)
        {
            startupLogger.LogError(resultSeeds.Error, "Database seed migration failed");
            throw new Exception("Database seed migration failed", resultSeeds.Error);
        }
        startupLogger.LogInformation("Database seed migration successful.");
    }
    else
    {
        startupLogger.LogWarning("Migration seeds directory not found at {SeedsPath}", seedsPath);
    }
}

app.Run();

static IPAddress[] ResolveTrustedProxyAddresses(string? hostOrAddress)
{
    if (string.IsNullOrWhiteSpace(hostOrAddress))
        return [];
    if (IPAddress.TryParse(hostOrAddress, out var address))
        return [address];
    try
    {
        var resolved = Dns.GetHostAddresses(hostOrAddress).Distinct().ToArray();
        if (resolved.Length == 0)
            throw new InvalidOperationException($"Trusted forwarded-header proxy '{hostOrAddress}' resolved to no addresses.");
        return resolved;
    }
    catch (System.Net.Sockets.SocketException exception)
    {
        throw new InvalidOperationException(
            $"Trusted forwarded-header proxy '{hostOrAddress}' could not be resolved.", exception);
    }
}

static bool IsEnabled(string? value) => bool.TryParse(value, out var enabled) && enabled;
