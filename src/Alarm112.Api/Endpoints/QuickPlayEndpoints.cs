using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Alarm112.Contracts;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Alarm112.Api.Endpoints;

public static class QuickPlayEndpoints
{
    public static WebApplication MapQuickPlayEndpoints(this WebApplication app)
    {
        app.MapGet("/api/quickplay/bootstrap",
            async ([FromServices] IQuickPlayService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetBootstrapAsync(ct)));

        app.MapPost("/api/quickplay/start",
            async (HttpContext context, QuickPlayStartRequestDto request, [FromServices] IQuickPlayService svc,
                   [FromServices] ISessionMembershipStore memberships, CancellationToken ct) =>
            {
                var validationResults = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
                var ctx = new System.ComponentModel.DataAnnotations.ValidationContext(request);
                if (!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(request, ctx, validationResults, true))
                {
                    var errors = validationResults
                        .GroupBy(v => v.MemberNames.FirstOrDefault() ?? "general")
                        .ToDictionary(g => g.Key, g => g.Select(v => v.ErrorMessage ?? "Invalid value.").ToArray());
                    return Results.ValidationProblem(errors);
                }
                var snapshot = await svc.StartAsync(request, ct);
                var subject = context.User.FindFirst("sub")?.Value ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (!string.IsNullOrWhiteSpace(subject)) memberships.RegisterOwner(snapshot.SessionId, subject, request.PreferredRole);
                return Results.Ok(snapshot);
            }).RequireRateLimiting("fixed");

        app.MapPost("/api/lobbies/demo",
            async ([FromServices] ILobbyService svc, CancellationToken ct) =>
                Results.Ok(await svc.CreateDemoLobbyAsync(ct))).RequireRateLimiting("fixed");

        app.MapGet("/api/lobbies/{lobbyId}",
            async (string lobbyId, [FromServices] ILobbyService svc, CancellationToken ct) =>
            {
                try
                {
                    return Results.Ok(await svc.GetLobbyAsync(lobbyId, ct));
                }
                catch (LobbyDomainException exception)
                {
                    return Results.NotFound(new { error = exception.Code });
                }
            });

        return app;
    }
}
