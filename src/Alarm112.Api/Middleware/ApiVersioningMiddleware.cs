using System.Globalization;
using System.Text.Json;
using Alarm112.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Alarm112.Api.Middleware;

/// <summary>
/// Versioning sciezki HTTP /api bez usuwania starych tras.
///
/// Kanal kanoniczny: /api/v1/&lt;zasob&gt; przepisujemy na trase wewnetrzna /api/&lt;zasob&gt;.
/// Aliasy historyczne: /api/v26/&lt;zasob&gt; (linia wydawnicza v26) oraz /api/&lt;zasob&gt; bez wersji.
/// Aliasy wciaz obsluguja zapytania, ale dostaja naglowki Deprecation, Sunset i Link
/// (RFC 9745, RFC 8594) oraz trafiaja do ApiVersionUsageTracker, zeby decyzja o wycofaniu
/// starych sciezek byla oparta na pomiarach, a nie na zgadywaniu.
///
/// Naglowki wersji trafiaja do odpowiedzi w OnStarting, bo output cache odtwarza ten sam
/// wpis dla kanonu i aliasow. Bez tego deprecacja z aliasu wyciekalaby do klienta
/// kanonicznego i odwrotnie.
///
/// Nieznana wersja zwraca 400 ProblemDetails z naglowkiem api-supported-versions.
/// Samo usuniecie aliasow wymaga decyzji wlasciciela produktu.
/// </summary>
public sealed class ApiVersioningMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ApiVersioningOptions _options;
    private readonly ApiVersionUsageTracker _usage;
    private readonly ILogger<ApiVersioningMiddleware> _logger;

    public ApiVersioningMiddleware(
        RequestDelegate next,
        IConfiguration configuration,
        ApiVersionUsageTracker usage,
        ILogger<ApiVersioningMiddleware> logger)
    {
        _next = next;
        _options = ApiVersioningOptions.From(configuration);
        _usage = usage;
        _logger = logger;
    }

    public Task InvokeAsync(HttpContext context)
    {
        // Preflight CORS nie ma znaczenia dla wersji i nie moze byc przepisywany.
        if (HttpMethods.IsOptions(context.Request.Method))
            return _next(context);

        if (!ApiVersioningRoutes.TrySplit(context.Request.Path.Value, out var requestedVersion, out var resource))
            return _next(context);

        if (requestedVersion is not null && !_options.IsAccepted(requestedVersion))
        {
            _usage.Record("unsupported", context.Request.Method, "/" + requestedVersion + resource);
            return RejectUnsupportedVersion(context, requestedVersion);
        }

        var requestedPath = context.Request.Path.Value ?? string.Empty;

        if (requestedVersion is null)
        {
            // Sciezka bez wersji pozostaje trasa wewnetrzna; kanon publiczny to /api/v1/<zasob>.
            ScheduleDeprecation(context, requestedPath, ApiVersioningRoutes.CanonicalPrefix + resource);
            AnnotateResponse(context);
            _usage.Record("unversioned", context.Request.Method, resource);
            return _next(context);
        }

        context.Request.Path = new PathString(ApiVersioningRoutes.InternalPrefix + resource);
        context.Items[ApiVersioningRoutes.VersionItemKey] = requestedVersion;

        if (string.Equals(requestedVersion, _options.CanonicalVersion, StringComparison.OrdinalIgnoreCase))
        {
            _usage.Record("canonical", context.Request.Method, resource);
        }
        else
        {
            ScheduleDeprecation(context, requestedPath, ApiVersioningRoutes.CanonicalPrefix + resource);
            _usage.Record("alias", context.Request.Method, resource);
        }

        AnnotateResponse(context);
        return _next(context);
    }

    private void ScheduleDeprecation(HttpContext context, string requestedPath, string successor)
    {
        context.Items[ApiVersioningRoutes.DeprecationItemKey] = successor;
        _logger.LogDebug(
            "Wycofana sciezka API {Method} {Path} zastapiona przez {Successor}",
            context.Request.Method,
            requestedPath,
            successor);
    }

    /// <summary>
    /// Doklada (lub usuwa) naglowki wersji tuz przed wystartowaniem odpowiedzi,
    /// wiec odtworzony wpis output cache nigdy nie decyduje o formie wejscia klienta.
    /// </summary>
    private void AnnotateResponse(HttpContext context)
    {
        var version = context.Items.TryGetValue(ApiVersioningRoutes.VersionItemKey, out var rawVersion)
            ? rawVersion as string
            : null;
        var successor = context.Items.TryGetValue(ApiVersioningRoutes.DeprecationItemKey, out var rawSuccessor)
            ? rawSuccessor as string
            : null;

        context.Response.OnStarting(static state =>
        {
            var annotation = ((HttpResponse Response, string? Version, string? Successor, ApiVersioningOptions Options))state!;
            var headers = annotation.Response.Headers;

            if (annotation.Version is null)
                headers.Remove(ApiVersioningRoutes.VersionHeader);
            else
                headers[ApiVersioningRoutes.VersionHeader] = annotation.Version;

            if (annotation.Successor is null)
            {
                headers.Remove(ApiVersioningRoutes.DeprecationHeader);
                headers.Remove(ApiVersioningRoutes.SunsetHeader);
                headers.Remove(ApiVersioningRoutes.LinkHeader);
                return Task.CompletedTask;
            }

            var sunset = annotation.Options.SunsetUtc;
            headers[ApiVersioningRoutes.DeprecationHeader] =
                "@" + sunset.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
            headers[ApiVersioningRoutes.SunsetHeader] = sunset.ToString("r", CultureInfo.InvariantCulture);

            var link = $"<{annotation.Successor}>; rel=\"successor-version\"";
            if (!string.IsNullOrWhiteSpace(annotation.Options.DeprecationDocUrl))
                link += $", <{annotation.Options.DeprecationDocUrl}>; rel=\"deprecation\"";
            headers[ApiVersioningRoutes.LinkHeader] = link;

            return Task.CompletedTask;
        }, (context.Response, version, successor, _options));
    }

    private Task RejectUnsupportedVersion(HttpContext context, string requestedVersion)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        context.Response.Headers[ApiVersioningRoutes.SupportedVersionsHeader] = _options.SupportedVersionsDisplay;
        context.Response.Headers[ApiVersioningRoutes.LatestVersionHeader] = _options.CanonicalVersion;

        var problem = new ProblemDetails
        {
            Title = "Unsupported API version",
            Status = StatusCodes.Status400BadRequest,
            Detail = $"Wersja API '{requestedVersion}' nie jest obslugiwana. " +
                     $"Obslugiwane wersje: {_options.SupportedVersionsDisplay}. Kanoniczna wersja: {_options.CanonicalVersion}."
        };
        problem.Extensions["requestedVersion"] = requestedVersion;
        problem.Extensions["supportedVersions"] = _options.AcceptedVersions;

        // WriteAsJsonAsync narzuca application/json, a RFC 7807 wymaga application/problem+json,
        // dlatego serializujemy ProblemDetails z opcjami JSON danej aplikacji i wysylamy recznie.
        var jsonOptions = context.RequestServices
            .GetService<IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>()?.Value.SerializerOptions
            ?? new JsonSerializerOptions(JsonSerializerDefaults.Web);

        context.Response.ContentType = "application/problem+json";
        return context.Response.WriteAsync(
            JsonSerializer.Serialize(problem, problem.GetType(), jsonOptions),
            context.RequestAborted);
    }
}

/// <summary>
/// Podzial sciezki /api na wersje i zasob. Nazwa wersji to segment v&lt;cyfry&gt;.
/// </summary>
public static class ApiVersioningRoutes
{
    public const string VersionHeader = "api-version";
    public const string SupportedVersionsHeader = "api-supported-versions";
    public const string LatestVersionHeader = "api-version-latest";
    public const string DeprecationHeader = "Deprecation";
    public const string SunsetHeader = "Sunset";
    public const string LinkHeader = "Link";
    public const string VersionItemKey = "alarm112:api-version";
    public const string DeprecationItemKey = "alarm112:api-deprecation-successor";
    public const string InternalPrefix = "/api";
    public const string CanonicalPrefix = "/api/v1";

    /// <summary>
    /// Zwraca false dla sciezek poza /api (health, hubs, swagger, pliki statyczne).
    /// version null oznacza sciezke bez prefiksu wersji. resource zawsze zaczyna sie od /
    /// albo jest pusty, gdy zapytanie trafia dokladnie w /api.
    /// </summary>
    public static bool TrySplit(string? rawPath, out string? version, out string resource)
    {
        version = null;
        resource = string.Empty;
        if (rawPath is null || !rawPath.StartsWith(InternalPrefix, StringComparison.OrdinalIgnoreCase))
            return false;
        if (rawPath.Length == InternalPrefix.Length)
            return true;
        if (rawPath[InternalPrefix.Length] != '/')
            return false;

        var rest = rawPath.AsSpan(InternalPrefix.Length + 1);
        var slash = rest.IndexOf('/');
        var firstSegment = slash < 0 ? rest : rest[..slash];
        if (IsVersionSegment(firstSegment))
        {
            version = rest[..firstSegment.Length].ToString().ToLowerInvariant();
            resource = slash < 0 ? string.Empty : rest[slash..].ToString();
            return true;
        }

        resource = rawPath[InternalPrefix.Length..];
        return true;
    }

    public static bool IsVersionSegment(ReadOnlySpan<char> segment)
    {
        if (segment.Length < 2 || (segment[0] != 'v' && segment[0] != 'V'))
            return false;
        for (var index = 1; index < segment.Length; index++)
        {
            if (!char.IsAsciiDigit(segment[index]))
                return false;
        }

        return true;
    }
}

/// <summary>
/// Konfiguracja versioningu. Bledne wartosci sa odrzucane przy starcie,
/// zeby nie dac sie wystawic polowicznie poprawnej polityki wersji.
/// </summary>
public sealed record ApiVersioningOptions(
    string CanonicalVersion,
    IReadOnlySet<string> AcceptedVersions,
    DateTimeOffset SunsetUtc,
    string? DeprecationDocUrl)
{
    private const string DefaultCanonicalVersion = "v1";
    private const string DefaultAcceptedVersions = "v1,v26";
    private const string DefaultSunsetUtc = "2027-06-30T00:00:00Z";

    public string SupportedVersionsDisplay => string.Join(", ", AcceptedVersions.OrderBy(version => version, StringComparer.Ordinal));

    public bool IsAccepted(string version) => AcceptedVersions.Contains(version.ToLowerInvariant());

    public static ApiVersioningOptions From(IConfiguration configuration)
    {
        var canonical = (configuration["ApiVersioning:CanonicalVersion"] ?? DefaultCanonicalVersion).Trim().ToLowerInvariant();
        if (!ApiVersioningRoutes.IsVersionSegment(canonical))
            throw new InvalidOperationException(
                "ApiVersioning:CanonicalVersion must look like v1 (the letter v followed by digits).");

        var rawAccepted = configuration["ApiVersioning:AcceptedVersions"];
        if (string.IsNullOrWhiteSpace(rawAccepted))
            rawAccepted = DefaultAcceptedVersions;
        var accepted = rawAccepted
            .Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(value => value.ToLowerInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var candidate in accepted)
        {
            if (!ApiVersioningRoutes.IsVersionSegment(candidate))
                throw new InvalidOperationException(
                    $"ApiVersioning:AcceptedVersions contains an invalid version '{candidate}'. Use forms like v1,v26.");
        }

        accepted.Add(canonical);

        var rawSunset = configuration["ApiVersioning:SunsetUtc"];
        if (string.IsNullOrWhiteSpace(rawSunset))
            rawSunset = DefaultSunsetUtc;
        if (!DateTimeOffset.TryParse(rawSunset, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var sunset))
            throw new InvalidOperationException(
                $"ApiVersioning:SunsetUtc must be an ISO-8601 date-time, got '{rawSunset}'.");

        var docUrl = configuration["ApiVersioning:DeprecationDocUrl"];

        return new ApiVersioningOptions(canonical, accepted, sunset.ToUniversalTime(),
            string.IsNullOrWhiteSpace(docUrl) ? null : docUrl.Trim());
    }
}

public static class ApiVersioningMiddlewareExtensions
{
    public static IApplicationBuilder UseApiVersioning(this IApplicationBuilder app)
        => app.UseMiddleware<ApiVersioningMiddleware>();
}