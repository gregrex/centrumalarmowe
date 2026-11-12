using System.Text;
using Alarm112.AdminWeb.Advertising;
using Alarm112.AdminWeb.Endpoints;
using Alarm112.AdminWeb.Mail;
using Alarm112.AdminWeb.Models;
using Alarm112.AdminWeb.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.FileProviders;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "artifacts", "data-protection", "Alarm112.AdminWeb");
Directory.CreateDirectory(dataProtectionKeysPath);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath))
    .SetApplicationName("Alarm112");
var apiBase = builder.Configuration["ApiBaseUrl"] ?? "http://localhost:5080";
if (!Uri.TryCreate(apiBase, UriKind.Absolute, out var apiBaseUri))
    throw new InvalidOperationException("ApiBaseUrl must be an absolute URI.");

var adminApiAuth = new AdminApiAuthOptions(
    builder.Configuration["ApiAuth:Jwt:SigningKey"],
    builder.Configuration["ApiAuth:Jwt:Issuer"] ?? "Alarm112.Api",
    builder.Configuration["ApiAuth:Jwt:Audience"] ?? "Alarm112.Client",
    builder.Configuration["ApiAuth:Subject"] ?? "admin-dashboard",
    builder.Configuration["ApiAuth:Role"] ?? "Admin");
if (!string.Equals(adminApiAuth.Role, "Admin", StringComparison.Ordinal))
    throw new InvalidOperationException("ApiAuth:Role must be Admin because AdminWeb calls AdminOnly API endpoints.");

var demoUserApiAuth = adminApiAuth with
{
    Subject = builder.Configuration["ApiAuth:DemoSubject"] ?? "demo-user-dashboard",
    Role = builder.Configuration["ApiAuth:DemoRole"] ?? "Dispatcher"
};

var adminUser = builder.Configuration["AdminAuth:Username"]
    ?? throw new InvalidOperationException("AdminAuth:Username is required. Set the AdminAuth__Username environment variable.");
var adminPass = builder.Configuration["AdminAuth:Password"]
    ?? throw new InvalidOperationException("AdminAuth:Password is required. Set the AdminAuth__Password environment variable.");

if (adminPass.Length < 12)
    throw new InvalidOperationException("AdminAuth:Password must be at least 12 characters.");

// Signing key for the login-form session cookie. Explicit key wins so tickets
// stay valid across restarts and replicas; otherwise it is derived from creds.
var adminSessionSigningKey = AdminSessionTicket.DeriveSigningKey(
    builder.Configuration["AdminAuth:SessionSigningKey"], adminUser, adminPass);

builder.Services.AddHttpClient();
builder.Services.AddOptions<MailOptions>()
    .Bind(builder.Configuration.GetSection("Mail"));
builder.Services.AddSingleton<IContactMailSender, SmtpContactMailSender>();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto |
        ForwardedHeaders.XForwardedHost;
    ResetForwardedHeaderTrust(options);
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("public", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            GetRateLimitPartitionKey(context, "public"),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 120,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    options.AddPolicy("contact", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            GetRateLimitPartitionKey(context, "contact"),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    options.AddPolicy("admin", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            GetRateLimitPartitionKey(context, "admin"),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 240,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    // Content/CMS operations have their own budget so a dashboard refresh cannot
    // consume the same partition used by the authenticated HTML route.
    options.AddPolicy("admin-content", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            GetRateLimitPartitionKey(context, "admin-content"),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 240,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    // Login budget is deliberately small: enough for an operator and the e2e suite,
    // still low enough to slow down credential stuffing.
    options.AddPolicy("admin-login", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            GetRateLimitPartitionKey(context, "admin-login"),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

var app = builder.Build();
var landingHtml = LoadTemplateHtml(app.Environment.ContentRootPath, "Landing.html", apiBase);
var adsenseMarkup = AdSenseMarkup.LoadAndRender(app.Environment.ContentRootPath);
landingHtml = landingHtml.Replace("{{adsense}}", adsenseMarkup, StringComparison.Ordinal);
var dashboardHtml = LoadTemplateHtml(app.Environment.ContentRootPath, "Dashboard.html", apiBase);
var userDashboardHtml = LoadTemplateHtml(app.Environment.ContentRootPath, "UserDashboard.html", apiBase);
var operationsHtml = LoadTemplateHtml(app.Environment.ContentRootPath, "OperationsDashboard.html", apiBase);
var loginHtml = LoadTemplateHtml(app.Environment.ContentRootPath, "Login.html", apiBase);

// Logout must invalidate the ticket for its remaining lifetime, so the deny list
// sits next to the middleware that reads the session cookie. It is Redis-backed
// when Redis:Url is set, so logging out on one replica logs out every replica.
var adminSessionRevocations = AdminSessionRevocationStores.Create(
    builder.Configuration,
    app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("admin-session-revocation"));

app.UseForwardedHeaders();

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Frame-Options"] = "DENY";
    headers["X-Content-Type-Options"] = "nosniff";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    var adScriptSources = adsenseMarkup.Length == 0
        ? string.Empty
        : " https://pagead2.googlesyndication.com https://googleads.g.doubleclick.net";
    var isGameRequest = context.Request.Path.StartsWithSegments("/game");
    var gameScriptSources = isGameRequest ? " 'unsafe-eval' 'wasm-unsafe-eval'" : string.Empty;
    var gameStyleSources = isGameRequest ? " https://fonts.googleapis.com" : string.Empty;
    var gameFontSources = isGameRequest ? " font-src 'self' https://fonts.gstatic.com data:;" : " font-src 'self' data:;";
    var gameConnectSources = isGameRequest ? " ws://localhost:5080" : string.Empty;
    headers["Content-Security-Policy"] =
        $"default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'{gameStyleSources};{gameFontSources} script-src 'self'{adScriptSources}{gameScriptSources}; connect-src 'self' http://localhost:5080{gameConnectSources} https: wss:; form-action 'self'; base-uri 'self'; frame-ancestors 'none'";
    headers.Remove("Server");
    headers.Remove("X-Powered-By");

    if (context.Request.Path.StartsWithSegments("/instrukcja"))
        headers["X-Robots-Tag"] = "noindex, nofollow, noarchive, nosnippet, noimageindex";

    await next();
});

app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? string.Empty;

    if (IsPublicPath(path))
    {
        await next();
        return;
    }

    if (RequiresAdminAuth(path))
    {
        var sessionTicket = context.Request.Cookies[AdminSessionTicket.CookieName];
        if (AdminSessionTicket.IsValid(adminSessionSigningKey, sessionTicket) &&
            !adminSessionRevocations.IsRevoked(sessionTicket))
        {
            await next();
            return;
        }

        if (!context.Request.Headers.TryGetValue("Authorization", out var authHeader) ||
            !authHeader.ToString().StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
        {
            if (IsBrowserHtmlRequest(context.Request))
            {
                var target = path + (context.Request.QueryString.Value ?? string.Empty);
                context.Response.Redirect("/login?next=" + Uri.EscapeDataString(target));
                return;
            }

            context.Response.Headers["WWW-Authenticate"] = "Basic realm=\"112 Admin Panel\", charset=\"UTF-8\"";
            context.Response.StatusCode = 401;
            await context.Response.WriteAsync("Authentication required.");
            return;
        }

        try
        {
            var encoded = authHeader.ToString().Substring("Basic ".Length).Trim();
            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
            var parts = decoded.Split(':', 2);
            if (parts.Length != 2 || parts[0] != adminUser || parts[1] != adminPass)
            {
                context.Response.Headers["WWW-Authenticate"] = "Basic realm=\"112 Admin Panel\", charset=\"UTF-8\"";
                context.Response.StatusCode = 401;
                await context.Response.WriteAsync("Invalid credentials.");
                return;
            }
        }
        catch (FormatException)
        {
            var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("AdminAuth");
            logger.LogWarning("Malformed Base64 in Authorization header from {RemoteIp}", context.Connection.RemoteIpAddress);
            context.Response.StatusCode = 400;
            return;
        }
    }

    await next();
});

app.UseStaticFiles();
var playableWebRoot = new[]
{
    Path.Combine(AppContext.BaseDirectory, "wwwroot", "game"),
    Path.Combine(app.Environment.ContentRootPath, "wwwroot", "game"),
    Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", "..", "artifacts", "bin", "Alarm112.AdminWeb", "Debug", "net10.0", "wwwroot", "game")),
    Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", "..", "artifacts", "bin", "Alarm112.AdminWeb", "Release", "net10.0", "wwwroot", "game"))
}.FirstOrDefault(Directory.Exists);
if (playableWebRoot is not null)
{
    var playableProvider = new PhysicalFileProvider(playableWebRoot);
    app.UseDefaultFiles(new DefaultFilesOptions
    {
        FileProvider = playableProvider,
        RequestPath = "/game"
    });
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = playableProvider,
        RequestPath = "/game",
        ServeUnknownFileTypes = true,
        DefaultContentType = "application/octet-stream"
    });
}
app.UseRateLimiter();

app.MapGet("/health", () => Results.Ok(new { ok = true, service = "Alarm112.AdminWeb", version = "v26" }));

// Map user and admin dashboard endpoints
app.MapDashboardEndpoints(apiBaseUri, adminApiAuth, demoUserApiAuth);

// Login/logout for operators: the form issues the cookie read by the middleware above.
app.MapLoginEndpoints(adminUser, adminPass, adminSessionSigningKey, loginHtml, adminSessionRevocations);

// Map static HTML routes
app.MapGet("/", () => Results.Content(landingHtml, "text/html")).RequireRateLimiting("public");
app.MapGet("/app", () => Results.Content(userDashboardHtml, "text/html")).RequireRateLimiting("public");
app.MapGet("/ops", () => Results.Content(operationsHtml, "text/html")).RequireRateLimiting("public");
app.MapGet("/admin", () => Results.Content(dashboardHtml, "text/html")).RequireRateLimiting("admin");
app.MapGet("/regulamin", () => Results.File(ResolveWebRootFile(app.Environment.ContentRootPath, "legal", "regulamin.html"), "text/html; charset=utf-8")).RequireRateLimiting("public");
app.MapGet("/polityka-prywatnosci", () => Results.File(ResolveWebRootFile(app.Environment.ContentRootPath, "legal", "polityka-prywatnosci.html"), "text/html; charset=utf-8")).RequireRateLimiting("public");
app.MapGet("/polityka-cookies", () => Results.File(ResolveWebRootFile(app.Environment.ContentRootPath, "legal", "polityka-cookies.html"), "text/html; charset=utf-8")).RequireRateLimiting("public");
app.MapGet("/informacja-o-dostepnosci", () => Results.File(ResolveWebRootFile(app.Environment.ContentRootPath, "legal", "informacja-o-dostepnosci.html"), "text/html; charset=utf-8")).RequireRateLimiting("public");
app.MapGet("/opis/{**path}", (string? path) =>
    string.IsNullOrEmpty(path)
        ? Results.File(
            ResolveWebRootFile(app.Environment.ContentRootPath, "opis", "index.html"),
            contentType: "text/html; charset=utf-8")
        : Results.NotFound()).RequireRateLimiting("admin");
app.MapGet("/instrukcja/{**path}", (string? path) =>
    string.IsNullOrEmpty(path)
        ? Results.File(
            ResolveWebRootFile(app.Environment.ContentRootPath, "instrukcja", "index.html"),
            contentType: "text/html; charset=utf-8")
        : Results.NotFound()).RequireRateLimiting("admin");

// Map admin proxy endpoints
app.MapAdminProxyEndpoints(apiBaseUri, adminApiAuth);

app.Run();

static bool IsPublicPath(string path) =>
    path.Equals("/", StringComparison.OrdinalIgnoreCase) ||
    path.Equals("/app", StringComparison.OrdinalIgnoreCase) ||
    path.Equals("/ops", StringComparison.OrdinalIgnoreCase) ||
    path.Equals("/login", StringComparison.OrdinalIgnoreCase) ||
    path.Equals("/logout", StringComparison.OrdinalIgnoreCase) ||
    path.StartsWith("/legal/", StringComparison.OrdinalIgnoreCase) ||
    path.Equals("/regulamin", StringComparison.OrdinalIgnoreCase) ||
    path.Equals("/polityka-prywatnosci", StringComparison.OrdinalIgnoreCase) ||
    path.Equals("/polityka-cookies", StringComparison.OrdinalIgnoreCase) ||
    path.Equals("/informacja-o-dostepnosci", StringComparison.OrdinalIgnoreCase) ||
    path.Equals("/robots.txt", StringComparison.OrdinalIgnoreCase) ||
    path.Equals("/sitemap.xml", StringComparison.OrdinalIgnoreCase) ||
    path.Equals("/health", StringComparison.OrdinalIgnoreCase) ||
    path.StartsWith("/health/", StringComparison.OrdinalIgnoreCase) ||
    path.StartsWith("/css/", StringComparison.OrdinalIgnoreCase) ||
    path.StartsWith("/js/", StringComparison.OrdinalIgnoreCase) ||
    path.StartsWith("/api/public/", StringComparison.OrdinalIgnoreCase) ||
    path.Equals("/api/user/dashboard", StringComparison.OrdinalIgnoreCase) ||
    path.Equals("/api/ops/dashboard", StringComparison.OrdinalIgnoreCase);

static bool IsBrowserHtmlRequest(HttpRequest request) =>
    HttpMethods.IsGet(request.Method) &&
    !request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase) &&
    request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase);

static bool RequiresAdminAuth(string path) =>
    path.Equals("/admin", StringComparison.OrdinalIgnoreCase) ||
    path.Equals("/opis", StringComparison.OrdinalIgnoreCase) ||
    path.StartsWith("/opis/", StringComparison.OrdinalIgnoreCase) ||
    path.Equals("/instrukcja", StringComparison.OrdinalIgnoreCase) ||
    path.StartsWith("/instrukcja/", StringComparison.OrdinalIgnoreCase) ||
    path.StartsWith("/api/admin/", StringComparison.OrdinalIgnoreCase);

static string GetRateLimitPartitionKey(HttpContext context, string policyName) =>
    $"{policyName}:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";

static string LoadTemplateHtml(string contentRootPath, string templateName, string apiBase)
{
    var candidatePaths = new[]
    {
        Path.Combine(contentRootPath, "Templates", templateName),
        Path.Combine(AppContext.BaseDirectory, "Templates", templateName)
    };

    var templatePath = candidatePaths.FirstOrDefault(File.Exists)
        ?? throw new FileNotFoundException($"AdminWeb template not found: {templateName}", candidatePaths[0]);

    return File.ReadAllText(templatePath)
        .Replace("{{apiBase}}", apiBase, StringComparison.Ordinal)
        .Replace("{{year}}", DateTime.UtcNow.Year.ToString(), StringComparison.Ordinal);
}

static string ResolveWebRootFile(string contentRootPath, params string[] relativePath)
{
    var candidates = new[]
    {
        Path.Combine(contentRootPath, "wwwroot", Path.Combine(relativePath)),
        Path.Combine(AppContext.BaseDirectory, "wwwroot", Path.Combine(relativePath))
    };

    return candidates.FirstOrDefault(File.Exists)
        ?? throw new FileNotFoundException($"Static web file not found: {Path.Combine(relativePath)}", candidates[0]);
}

static void ResetForwardedHeaderTrust(ForwardedHeadersOptions options)
{
    ClearForwardedHeadersCollection(options, "KnownIPNetworks");
    ClearForwardedHeadersCollection(options, "KnownNetworks");
    ClearForwardedHeadersCollection(options, "KnownProxies");
}

static void ClearForwardedHeadersCollection(ForwardedHeadersOptions options, string propertyName)
{
    var property = typeof(ForwardedHeadersOptions).GetProperty(propertyName);
    var collection = property?.GetValue(options);
    var clearMethod = collection?.GetType().GetMethod("Clear", Type.EmptyTypes);
    clearMethod?.Invoke(collection, null);
}

public partial class Program { }
