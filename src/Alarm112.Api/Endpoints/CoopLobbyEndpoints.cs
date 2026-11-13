using System.ComponentModel.DataAnnotations;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Alarm112.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Alarm112.Api.Endpoints;

/// <summary>
/// Trasy lobby coop (docs/network/06): tworzenie, dolaczanie po kodzie, opuszczanie i start.
/// Kanon publiczny to /api/v1/lobbies/... (ApiVersioningMiddleware przepisuje na te trasy).
/// Bledy domenowe ILobbyService mapujemy na kody HTTP: 404 brak, 409 kolizja stanu, 400 zle dane.
/// </summary>
public static class CoopLobbyEndpoints
{
    public static WebApplication MapCoopLobbyEndpoints(this WebApplication app)
    {
        app.MapPost("/api/lobbies",
            async (CreateCoopLobbyRequestDto request, [FromServices] ILobbyService svc, CancellationToken ct) =>
            {
                var invalid = Validate(request);
                if (invalid is not null)
                    return invalid;

                return await Run(() => svc.CreateLobbyAsync(request, ct));
            }).RequireRateLimiting("fixed");

        app.MapPost("/api/lobbies/{lobbyCode}/join",
            async (string lobbyCode, JoinCoopLobbyRequestDto request, [FromServices] ILobbyService svc, CancellationToken ct) =>
            {
                var invalid = Validate(request);
                if (invalid is not null)
                    return invalid;

                return await Run(() => svc.JoinLobbyAsync(lobbyCode, request, ct));
            }).RequireRateLimiting("fixed");

        app.MapPost("/api/lobbies/{lobbyCode}/start",
            async (string lobbyCode, [FromServices] ILobbyService svc, CancellationToken ct) =>
                await Run(() => svc.StartLobbyAsync(lobbyCode, ct))).RequireRateLimiting("fixed");

        app.MapPost("/api/lobbies/{lobbyCode}/ready",
            async (string lobbyCode, LobbyReadyRequestDto request, [FromServices] ILobbyService svc, CancellationToken ct) =>
            {
                var invalid = Validate(request);
                if (invalid is not null)
                    return invalid;

                return await Run(() => svc.SetReadyAsync(lobbyCode, request, ct));
            }).RequireRateLimiting("fixed");

        app.MapPost("/api/lobbies/{lobbyCode}/heartbeat",
            async (string lobbyCode, LobbyHeartbeatRequestDto request, [FromServices] ILobbyService svc, CancellationToken ct) =>
            {
                var invalid = Validate(request);
                if (invalid is not null)
                    return invalid;

                return await Run(() => svc.HeartbeatAsync(lobbyCode, request, ct));
            }).RequireRateLimiting("fixed");

        app.MapDelete("/api/lobbies/{lobbyId}/players/{playerId}",
            async (string lobbyId, string playerId, [FromServices] ILobbyService svc, CancellationToken ct) =>
                await Run(() => svc.LeaveLobbyAsync(lobbyId, playerId, ct))).RequireRateLimiting("fixed");

        return app;
    }

    private static IResult? Validate(object request)
    {
        var results = new List<ValidationResult>();
        var context = new ValidationContext(request);
        if (Validator.TryValidateObject(request, context, results, true))
            return null;

        var errors = results
            .GroupBy(v => v.MemberNames.FirstOrDefault() ?? "general")
            .ToDictionary(g => g.Key, g => g.Select(v => v.ErrorMessage ?? "Invalid value.").ToArray());

        return Results.ValidationProblem(errors);
    }

    private static async Task<IResult> Run<T>(Func<Task<T>> action)
    {
        try
        {
            return Results.Ok(await action());
        }
        catch (LobbyDomainException exception)
        {
            return MapError(exception);
        }
        catch (TimeoutException)
        {
            return Results.Conflict(new { error = "lobby_busy" });
        }
    }

    private static IResult MapError(LobbyDomainException exception) => exception.Code switch
    {
        "lobby_not_found" or "player_not_in_lobby" => Results.NotFound(new { error = exception.Code }),
        "role_taken" or "player_in_lobby" or "lobby_started" or "lobby_code_exhausted" => Results.Conflict(new { error = exception.Code }),
        "host_required" or "lobby_empty" => Results.BadRequest(new { error = exception.Code }),
        _ => Results.Conflict(new { error = exception.Code })
    };
}