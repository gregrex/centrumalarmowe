using Alarm112.Application.Interfaces;

namespace Alarm112.Api.Middleware;

/// <summary>
/// Redis-backed sliding window rate limiter — działa w środowisku multi-node.
/// Używa <see cref="IDistributedCacheService"/> do zliczania żądań per IP.
/// Gdy Redis jest niedostępny (brak konfiguracji), middleware przechodzi dalej
/// i obsługę przejmuje wbudowany ASP.NET Core fixed-window limiter.
/// </summary>
/// <remarks>
/// Limit: 200 żądań / 10 sekund per IP (ten sam co in-process fixed-window limiter).
/// Żądania do /health są pomijane.
/// </remarks>
public sealed class RedisRateLimiterMiddleware(RequestDelegate next)
{
    private const int MaxRequests = 200;
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(10);

    public async Task InvokeAsync(HttpContext context, IDistributedCacheService cache)
    {
        // Keep public liveness/readiness probes available to orchestrators.
        var path = context.Request.Path.Value ?? string.Empty;
        if (path.Equals("/health", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/health/live", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/health/ready", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        // The scenario catalog has its own endpoint limiter. Keeping it out of
        // the shared session fan-out budget prevents a dashboard refresh from
        // turning an otherwise independent read-only probe into a false 429.
        if (path.Equals("/api/admin/content/scenarios", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/api/admin/content/operations", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/api/admin/telemetry/runtime", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/api/admin/sessions", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/api/admin/content/scenarios/workflow", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/api/admin/content/scenarios/drafts", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/api/telemetry/events", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/api/admin/telemetry/dashboard", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/api/admin/liveops/feedback", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/admin/sessions/", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/admin/content/scenarios/workflow/", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var key = $"ratelimit:ip:{ip}";

        // Increment counter — returns null when Redis is not configured (InMemory cache doesn't support INCR)
        var count = await cache.IncrementAsync(key, Window, context.RequestAborted);

        if (count is not null && count > MaxRequests)
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.Headers.RetryAfter = "10";
            await context.Response.WriteAsJsonAsync(new
            {
                error = "Too many requests. Retry after 10 seconds.",
                retryAfterSeconds = 10
            });
            return;
        }

        await next(context);
    }
}
