using Alarm112.Api.Models;
using Alarm112.Api.Services;
using Alarm112.Application.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Alarm112.Api.Endpoints;

public static class AuthEndpoints
{
    public static WebApplication MapAuthEndpoints(this WebApplication app)
    {
        app.MapPost("/auth/dev-token",
            (DevTokenRequest request, IConfiguration configuration, AuthTokenIssuer tokens) =>
            {
                var enabled = configuration.GetValue<bool>("Security:EnableDevTokenEndpoint");
                if (!enabled)
                    return Results.NotFound();

                var role = request.Role ?? "CallOperator";
                if (!PlayerAccountRoles.IsValid(role))
                    return Results.BadRequest(new
                    {
                        error = $"Invalid role '{role}'. Must be one of: {string.Join(", ", PlayerAccountRoles.All)}"
                    });

                if (!tokens.TryIssue(request.Subject ?? "dev-user", request.Subject,
                        new[] { role }, TimeSpan.FromMinutes(60), out var jwt, out _))
                    return Results.Problem("JWT signing key is not configured.",
                        statusCode: StatusCodes.Status500InternalServerError);

                return Results.Ok(new { accessToken = jwt, tokenType = "Bearer", expiresIn = 3600, role });
            }).AllowAnonymous();

        return app;
    }
}
