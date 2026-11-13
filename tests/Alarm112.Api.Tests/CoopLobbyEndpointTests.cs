using Alarm112.Application.Interfaces;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace Alarm112.Api.Tests;

/// <summary>
/// Behavioralne testy lobby coop przez HTTP: obsada ról jest komplementarna, braki domykaja boty,
/// a start tworzy realna sesje osadzona w ISessionStore (docs/network/06, AGENTS.md pkt 3 i 8).
/// </summary>
public sealed class CoopLobbyEndpointTests(Alarm112ApiFactory factory)
    : IClassFixture<Alarm112ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task CreateCoopLobby_Returns200WithLobbyIdAndSixCharCode()
    {
        var lobby = await CreateLobbyAsync();
        Assert.False(string.IsNullOrEmpty(lobby.LobbyId));
        Assert.Equal(6, lobby.Code.Length);
    }

    [Fact]
    public async Task CreateCoopLobby_HostIsTheOnlyHuman()
    {
        var lobby = await CreateLobbyAsync();
        var body = await GetLobbyAsync(lobby.LobbyId);
        Assert.Equal(1, CountHumans(body));
        Assert.Equal("player.host", body.GetProperty("hostPlayerId").GetString());
    }

    [Fact]
    public async Task GetLobby_ByCode_ReturnsSameRoster()
    {
        var lobby = await CreateLobbyAsync();
        var byCode = await GetLobbyAsync(lobby.Code);
        Assert.Equal(lobby.LobbyId, byCode.GetProperty("lobbyId").GetString());
    }

    [Fact]
    public async Task JoinCoopLobby_FreeRole_AddsSecondHuman()
    {
        var lobby = await CreateLobbyAsync();
        var join = await JoinAsync(lobby.Code, "player.guest", "Dispatcher");
        Assert.Equal(HttpStatusCode.OK, join.StatusCode);

        var body = await GetLobbyAsync(lobby.LobbyId);
        Assert.Equal(2, CountHumans(body));
    }

    [Fact]
    public async Task JoinCoopLobby_TakenRole_Returns409RoleTaken()
    {
        var lobby = await CreateLobbyAsync();
        var join = await JoinAsync(lobby.Code, "player.guest", "CallOperator");
        Assert.Equal(HttpStatusCode.Conflict, join.StatusCode);

        var error = (await join.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString();
        Assert.Equal("role_taken", error);
    }

    [Fact]
    public async Task JoinCoopLobby_UnknownRole_Returns400()
    {
        var lobby = await CreateLobbyAsync();
        var join = await JoinAsync(lobby.Code, "player.guest", "Sidekick");
        Assert.Equal(HttpStatusCode.BadRequest, join.StatusCode);
    }

    [Fact]
    public async Task JoinCoopLobby_UnknownCode_Returns404()
    {
        var join = await JoinAsync("ZZZZZZ", "player.guest", "Dispatcher");
        Assert.Equal(HttpStatusCode.NotFound, join.StatusCode);
    }

    [Fact]
    public async Task JoinCoopLobby_DuplicatePlayer_Returns409()
    {
        var lobby = await CreateLobbyAsync();
        var second = await JoinAsync(lobby.Code, "player.guest", "Dispatcher");
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var duplicate = await JoinAsync(lobby.Code, "player.guest", "CrisisOfficer");
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    public async Task LeaveCoopLobby_FreesRoleForNextPlayer()
    {
        var lobby = await CreateLobbyAsync();
        await JoinAsync(lobby.Code, "player.guest", "Dispatcher");

        var leave = await _client.DeleteAsync($"/api/lobbies/{lobby.LobbyId}/players/player.guest");
        Assert.Equal(HttpStatusCode.OK, leave.StatusCode);

        var replacement = await JoinAsync(lobby.Code, "player.replacement", "Dispatcher");
        Assert.Equal(HttpStatusCode.OK, replacement.StatusCode);
    }

    [Fact]
    public async Task StartCoopLobby_TwoHumans_FillsMissingRolesWithBots()
    {
        var lobby = await CreateLobbyAsync();
        await JoinAsync(lobby.Code, "player.guest", "Dispatcher");

        var started = await StartAsync(lobby.Code);
        var roles = started.GetProperty("session").GetProperty("roles").EnumerateArray().ToList();
        Assert.Equal(2, roles.Count(slot => slot.GetProperty("hasHuman").GetBoolean()));
        Assert.Equal(2, roles.Count(slot => slot.GetProperty("hasBot").GetBoolean()));
    }

    [Fact]
    public async Task StartCoopLobby_ReturnsSession_ResolvableThroughSessionsApi()
    {
        var lobby = await CreateLobbyAsync();
        var started = await StartAsync(lobby.Code);
        var sessionId = started.GetProperty("lobby").GetProperty("sessionId").GetString()!;

        var session = await _client.GetAsync($"/api/sessions/{sessionId}");
        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
        Assert.Equal("Active", started.GetProperty("session").GetProperty("state").GetString());
    }

    [Fact]
    public async Task StartCoopLobby_Twice_ReturnsSameSession()
    {
        var lobby = await CreateLobbyAsync();
        var first = await StartAsync(lobby.Code);
        var second = await StartAsync(lobby.Code);

        Assert.Equal(
            first.GetProperty("lobby").GetProperty("sessionId").GetString(),
            second.GetProperty("lobby").GetProperty("sessionId").GetString());
    }

    [Fact]
    public async Task StartCoopLobby_FourHumans_FillsEveryRole()
    {
        var lobby = await CreateLobbyAsync();
        await JoinAsync(lobby.Code, "player.two", "Dispatcher");
        await JoinAsync(lobby.Code, "player.three", "OperationsCoordinator");
        await JoinAsync(lobby.Code, "player.four", "CrisisOfficer");

        var started = await StartAsync(lobby.Code);
        var roles = started.GetProperty("session").GetProperty("roles").EnumerateArray().ToList();
        Assert.Equal(4, roles.Count(slot => slot.GetProperty("hasHuman").GetBoolean()));
        Assert.DoesNotContain(roles, slot => slot.GetProperty("hasBot").GetBoolean());
        Assert.Equal(0, CountHumans(started.GetProperty("lobby")) - 4);
    }

    [Fact]
    public async Task StartCoopLobby_BeforeAnyPlayerJoins_KeepsOneHumanAndThreeBots()
    {
        var lobby = await CreateLobbyAsync();
        var started = await StartAsync(lobby.Code);
        var roster = started.GetProperty("lobby").GetProperty("players").EnumerateArray().ToList();

        Assert.Equal(1, roster.Count(player => !player.GetProperty("isBot").GetBoolean()));
        Assert.Equal(3, roster.Count(player => player.GetProperty("isBot").GetBoolean()));
    }

    [Fact]
    public async Task DemoLobby_StillReturnsFourPlayerRoster()
    {
        var create = await _client.PostAsync("/api/lobbies/demo", null);
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);

        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var lobbyId = created.GetProperty("lobbyId").GetString()!;
        var body = await GetLobbyAsync(lobbyId);
        Assert.Equal(4, body.GetProperty("players").EnumerateArray().Count());
    }

    [Fact]
    public async Task SetReady_AllHumansReady_LobbyEntersReadyCheck()
    {
        var lobby = await CreateLobbyAsync();
        await JoinAsync(lobby.Code, "player.guest", "Dispatcher");

        var first = await ReadyAsync(lobby.Code, "player.host", true);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var partial = await first.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("WaitingForPlayers", partial.GetProperty("state").GetString());

        var second = await ReadyAsync(lobby.Code, "player.guest", true);
        var ready = await second.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ReadyCheck", ready.GetProperty("state").GetString());
    }

    [Fact]
    public async Task SetReady_PlayerUnreadies_LobbyLeavesReadyCheck()
    {
        var lobby = await CreateLobbyAsync();
        await ReadyAsync(lobby.Code, "player.host", true);

        var response = await ReadyAsync(lobby.Code, "player.host", false);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("WaitingForPlayers", body.GetProperty("state").GetString());
        Assert.False(FindPlayer(body, "player.host").GetProperty("isReady").GetBoolean());
    }

    [Fact]
    public async Task SetReady_BotsDoNotBlockReadyCheck()
    {
        var lobby = await CreateLobbyAsync();
        await JoinAsync(lobby.Code, "player.guest", "Dispatcher");
        await ReadyAsync(lobby.Code, "player.guest", true);

        var response = await ReadyAsync(lobby.Code, "player.host", true);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ReadyCheck", body.GetProperty("state").GetString());
    }

    [Fact]
    public async Task ReadyCheck_HostCanStillStartMatch()
    {
        var lobby = await CreateLobbyAsync();
        await ReadyAsync(lobby.Code, "player.host", true);

        var started = await StartAsync(lobby.Code);
        Assert.Equal("InMatch", started.GetProperty("lobby").GetProperty("state").GetString());
    }

    [Fact]
    public async Task SetReady_AfterStart_Returns409LobbyStarted()
    {
        var lobby = await CreateLobbyAsync();
        await StartAsync(lobby.Code);

        var response = await ReadyAsync(lobby.Code, "player.host", true);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString();
        Assert.Equal("lobby_started", error);
    }

    [Fact]
    public async Task SetReady_UnknownPlayer_Returns404PlayerNotInLobby()
    {
        var lobby = await CreateLobbyAsync();
        var response = await ReadyAsync(lobby.Code, "player.obcy", true);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Heartbeat_UnknownPlayer_Returns404PlayerNotInLobby()
    {
        var lobby = await CreateLobbyAsync();
        var response = await HeartbeatAsync(lobby.Code, "player.obcy");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Heartbeat_KnownPlayer_RefreshesLastSeenUtc()
    {
        var lobby = await CreateLobbyAsync();
        var before = FindPlayer(await GetLobbyAsync(lobby.LobbyId), "player.host").GetProperty("lastSeenUtc").GetDateTimeOffset();

        var response = await HeartbeatAsync(lobby.Code, "player.host");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var after = FindPlayer(await GetLobbyAsync(lobby.LobbyId), "player.host");
        Assert.True(after.GetProperty("lastSeenUtc").GetDateTimeOffset() >= before);
        Assert.True(after.GetProperty("isConnected").GetBoolean());
    }

    [Fact]
    public async Task Heartbeat_BotPlayer_ReturnsLobbyWithoutError()
    {
        var lobby = await CreateLobbyAsync();
        await StartAsync(lobby.Code);

        var response = await HeartbeatAsync(lobby.Code, "bot.dispatcher");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetLobby_StaleLastSeen_MarksPlayerDisconnected()
    {
        var lobby = await CreateLobbyAsync();
        var store = factory.Services.GetRequiredService<ILobbyStore>();
        var current = store.FindById(lobby.LobbyId) ?? throw new InvalidOperationException("lobby missing from store");

        var stale = current with
        {
            Players = current.Players
                .Select(player => player with { LastSeenUtc = DateTimeOffset.UtcNow.AddMinutes(-30) })
                .ToList()
        };
        store.Save(stale);

        var body = FindPlayer(await GetLobbyAsync(lobby.LobbyId), "player.host");
        Assert.False(body.GetProperty("isConnected").GetBoolean());
    }

    private async Task<HttpResponseMessage> ReadyAsync(string lobbyCode, string playerId, bool isReady) =>
        await _client.PostAsJsonAsync($"/api/lobbies/{lobbyCode}/ready", new { playerId, isReady });

    private async Task<HttpResponseMessage> HeartbeatAsync(string lobbyCode, string playerId) =>
        await _client.PostAsJsonAsync($"/api/lobbies/{lobbyCode}/heartbeat", new { playerId });

    private static JsonElement FindPlayer(JsonElement lobby, string playerId) =>
        lobby.GetProperty("players").EnumerateArray()
            .First(player => string.Equals(player.GetProperty("playerId").GetString(), playerId, StringComparison.Ordinal));

    private readonly record struct LobbyRef(string LobbyId, string Code);

    private async Task<LobbyRef> CreateLobbyAsync(string hostRole = "CallOperator", string hostPlayerId = "player.host")
    {
        var response = await _client.PostAsJsonAsync("/api/lobbies", new
        {
            hostRole,
            hostDisplayName = "Host",
            hostPlayerId
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return new LobbyRef(json.GetProperty("lobbyId").GetString()!, json.GetProperty("lobbyCode").GetString()!);
    }

    private async Task<HttpResponseMessage> JoinAsync(string lobbyCode, string playerId, string role) =>
        await _client.PostAsJsonAsync($"/api/lobbies/{lobbyCode}/join", new
        {
            playerId,
            displayName = playerId,
            role
        });

    private async Task<JsonElement> StartAsync(string lobbyCode)
    {
        var response = await _client.PostAsync($"/api/lobbies/{lobbyCode}/start", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<JsonElement> GetLobbyAsync(string lobbyIdOrCode)
    {
        var response = await _client.GetAsync($"/api/lobbies/{lobbyIdOrCode}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static int CountHumans(JsonElement lobby) =>
        lobby.GetProperty("players").EnumerateArray().Count(player => !player.GetProperty("isBot").GetBoolean());
}