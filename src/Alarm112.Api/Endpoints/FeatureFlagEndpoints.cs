using Alarm112.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Alarm112.Api.Endpoints;

/// <summary>
/// Endpointy feature flags.
/// GET /api/feature-flags — publiczny odczyt dla klientów (tylko klucz + wartość).
/// GET /api/admin/feature-flags — pełny odczyt z opisami (wymaga roli Admin).
/// POST /api/admin/feature-flags/{key} — runtime override (wymaga roli Admin).
/// DELETE /api/admin/feature-flags/{key}/override — usuwa override (wymaga roli Admin).
/// </summary>
public static class FeatureFlagEndpoints
{
    public static WebApplication MapFeatureFlagEndpoints(this WebApplication app)
    {
        // ── Publiczny odczyt (klient mobilny) ─────────────────────────────────
        app.MapGet("/api/feature-flags",
            async ([FromServices] IFeatureFlagService svc, CancellationToken ct) =>
            {
                var flags = await svc.GetAllAsync(ct);
                var slim = flags.Select(f => new { key = f.Key, value = f.Value }).ToList();
                return Results.Ok(slim);
            }).RequireRateLimiting("fixed");

        // ── Admin: pełny widok z opisami ──────────────────────────────────────
        app.MapGet("/api/admin/feature-flags",
            async ([FromServices] IFeatureFlagService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetAllAsync(ct)))
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("fixed");

        // ── Admin: runtime override ───────────────────────────────────────────
        app.MapPost("/api/admin/feature-flags/{key}",
            (string key, FeatureFlagOverrideRequest body, [FromServices] IFeatureFlagService svc) =>
            {
                if (string.IsNullOrWhiteSpace(key))
                    return Results.BadRequest(new { error = "key is required" });

                svc.SetOverride(key, body.Value);
                return Results.Ok(new { key, value = body.Value, source = "runtime-override" });
            })
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("fixed");

        // ── Admin: usuń override ──────────────────────────────────────────────
        app.MapDelete("/api/admin/feature-flags/{key}/override",
            (string key, [FromServices] IFeatureFlagService svc) =>
            {
                svc.ClearOverride(key);
                return Results.Ok(new { key, overrideCleared = true });
            })
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("fixed");

        return app;
    }
}

internal sealed record FeatureFlagOverrideRequest(bool Value);
