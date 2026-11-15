using Alarm112.Api.Services;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Microsoft.AspNetCore.Mvc;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Alarm112.Api.Endpoints;

/// <summary>
/// Konta graczy: rejestracja, logowanie i profil. Trasy register i login sa na
/// allowliscie bramy autoryzacji, ale w Production wciaz wymagaja HTTPS i klucza
/// JWT, a profil oraz wszystkie trasy sesji pozostaja pod brama.
/// </summary>
public static class AccountEndpoints
{
    private static readonly TimeSpan LoginTokenLifetime = TimeSpan.FromHours(12);

    public static WebApplication MapAccountEndpoints(this WebApplication app)
    {
        app.MapPost("/api/accounts/register",
            async (RegisterPlayerAccountRequest? request,
                   [FromServices] IPlayerAccountService accounts,
                   CancellationToken cancellationToken) =>
            {
                if (request is null)
                    return CredentialsProblem();

                var result = await accounts.RegisterAsync(request, cancellationToken);
                if (result.Succeeded && result.Account is not null)
                    return Results.Created("/api/accounts/me", ToPayload(result.Account));

                return result.ErrorCode switch
                {
                    PlayerAccountErrorCodes.UsernameTaken =>
                        Results.Conflict(new { error = PlayerAccountErrorCodes.UsernameTaken }),
                    PlayerAccountErrorCodes.UsernameInvalid =>
                        FieldProblem("username", "Nazwa usera ma miec 3-32 znaki: male litery, cyfry, kropka, mysnik lub podkreslnik."),
                    PlayerAccountErrorCodes.PasswordTooShort =>
                        FieldProblem("password", "Haslo musi miec co najmniej 10 znakow."),
                    PlayerAccountErrorCodes.PasswordTooLong =>
                        FieldProblem("password", "Haslo moze miec co najwyzej 1024 znaki."),
                    PlayerAccountErrorCodes.DisplayNameInvalid =>
                        FieldProblem("displayName", "Nazwa display ma miec 1-64 znaki."),
                    _ => CredentialsProblem()
                };
            }).RequireRateLimiting("fixed");

        app.MapPost("/api/accounts/login",
            async (LoginPlayerAccountRequest? request,
                   [FromServices] IPlayerAccountService accounts,
                   [FromServices] AuthTokenIssuer tokens,
                   CancellationToken cancellationToken) =>
            {
                if (request is null)
                    return CredentialsProblem();

                var result = await accounts.AuthenticateAsync(request, cancellationToken);
                if (!result.Succeeded || result.Account is null)
                    return Results.Json(new { error = PlayerAccountErrorCodes.InvalidCredentials },
                        statusCode: StatusCodes.Status401Unauthorized);

                if (!tokens.TryIssue(result.Account.AccountId, result.Account.DisplayName,
                        result.Account.Roles, LoginTokenLifetime, out var accessToken, out var expiresAtUtc))
                    return Results.Problem("JWT signing key is not configured.",
                        statusCode: StatusCodes.Status500InternalServerError);

                return Results.Ok(new
                {
                    accessToken,
                    tokenType = "Bearer",
                    expiresIn = (int)LoginTokenLifetime.TotalSeconds,
                    expiresAtUtc,
                    account = ToPayload(result.Account)
                });
            }).RequireRateLimiting("fixed");

        app.MapGet("/api/accounts/me",
            async (HttpContext context,
                   [FromServices] IPlayerAccountService accounts,
                   CancellationToken cancellationToken) =>
            {
                var subject = context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                    ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? context.User.FindFirst("sub")?.Value;

                if (string.IsNullOrWhiteSpace(subject))
                    return Results.Json(new { error = "subject_required" },
                        statusCode: StatusCodes.Status401Unauthorized);

                var profile = await accounts.GetProfileAsync(subject, cancellationToken);
                if (profile is null)
                    return Results.Json(new { error = "account_not_found" },
                        statusCode: StatusCodes.Status404NotFound);

                return Results.Ok(ToPayload(profile));
            });

        return app;
    }

    private static object ToPayload(PlayerAccountProfile account) =>
        new
        {
            accountId = account.AccountId,
            username = account.Username,
            displayName = account.DisplayName,
            roles = account.Roles
        };

    private static IResult FieldProblem(string field, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });

    private static IResult CredentialsProblem() =>
        FieldProblem("credentials", "Nazwa usera i haslo sa wymagane.");
}
