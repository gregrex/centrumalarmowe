using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Alarm112.AdminWeb.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;

namespace Alarm112.AdminWeb.Endpoints;

/// <summary>
/// Login form for the operator panel. The form issues the signed session cookie
/// accepted by the AdminWeb auth middleware, so operators no longer need the
/// browser Basic-Auth dialog. Basic-Auth stays supported for tooling and e2e.
/// </summary>
internal static class LoginEndpoints
{
    private const int SessionLifetimeMinutes = 480;
    private const string InvalidCredentialsMessage = "Nieprawid\u0142owa nazwa u\u017Cytkownika lub has\u0142o.";

    public static IEndpointRouteBuilder MapLoginEndpoints(
        this IEndpointRouteBuilder app,
        string adminUser,
        string adminPass,
        string sessionSigningKey,
        string loginTemplateHtml,
        IAdminSessionRevocationStore revocations)
    {
        app.MapGet("/login", (HttpContext context) =>
            Results.Content(
                Render(loginTemplateHtml, SafeTarget(context.Request.Query["next"].ToString()), string.Empty),
                "text/html; charset=utf-8"))
            .RequireRateLimiting("public");

        app.MapPost("/login", (HttpContext context) =>
        {
            var hasForm = context.Request.HasFormContentType;
            var next = SafeTarget(hasForm ? context.Request.Form["next"].ToString() : null);

            if (!hasForm ||
                !SecretMatches(context.Request.Form["username"].ToString(), adminUser) ||
                !SecretMatches(context.Request.Form["password"].ToString(), adminPass))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Results.Content(
                    Render(loginTemplateHtml, next, ErrorBlock(InvalidCredentialsMessage)),
                    "text/html; charset=utf-8");
            }

            var expiresUtc = DateTimeOffset.UtcNow.AddMinutes(SessionLifetimeMinutes);
            context.Response.Cookies.Append(
                AdminSessionTicket.CookieName,
                AdminSessionTicket.Create(sessionSigningKey, expiresUtc),
                new CookieOptions
                {
                    HttpOnly = true,
                    Secure = context.Request.IsHttps,
                    SameSite = SameSiteMode.Lax,
                    Path = "/",
                    Expires = expiresUtc
                });

            return Results.Redirect(next);
        }).RequireRateLimiting("admin-login");

        app.MapPost("/logout", (HttpContext context) =>
        {
            revocations.Revoke(context.Request.Cookies[AdminSessionTicket.CookieName]);
            context.Response.Cookies.Delete(
                AdminSessionTicket.CookieName,
                new CookieOptions
                {
                    Path = "/",
                    Secure = context.Request.IsHttps,
                    SameSite = SameSiteMode.Lax
                });

            return Results.Redirect("/login");
        }).RequireRateLimiting("public");

        return app;
    }

    private static string Render(string template, string next, string errorBlock)
    {
        return template
            .Replace("{{next}}", WebUtility.HtmlEncode(next), StringComparison.Ordinal)
            .Replace("{{errorBlock}}", errorBlock, StringComparison.Ordinal);
    }

    private static string ErrorBlock(string message)
    {
        return "<p class=\"login-error\" role=\"alert\">" + WebUtility.HtmlEncode(message) + "</p>";
    }

    /// <summary>
    /// Only same-site absolute paths are accepted as post-login targets, so the
    /// "next" parameter cannot be used for an open redirect.
    /// </summary>
    private static string SafeTarget(string? candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return "/admin";
        }

        if (!candidate.StartsWith("/", StringComparison.Ordinal) ||
            candidate.StartsWith("//", StringComparison.Ordinal) ||
            candidate.Contains('\\') ||
            candidate.StartsWith("/login", StringComparison.OrdinalIgnoreCase))
        {
            return "/admin";
        }

        return candidate;
    }

    private static bool SecretMatches(string provided, string expected)
    {
        var providedHash = SHA256.HashData(Encoding.UTF8.GetBytes(provided ?? string.Empty));
        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        return CryptographicOperations.FixedTimeEquals(providedHash, expectedHash);
    }
}