using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;

namespace Alarm112.Api.Tests;

public sealed class ContentEndpointTests(Alarm112ApiFactory factory)
    : IClassFixture<Alarm112ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task ReferenceData_Returns200()
    {
        var response = await _client.GetAsync("/api/reference-data");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ContentValidate_Returns200()
    {
        var response = await _client.GetAsync("/api/content/validate");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AdminScenarioCatalog_ReturnsValidatedCatalog()
    {
        var response = await _client.GetAsync("/api/admin/content/scenarios");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(payload.GetProperty("isValid").GetBoolean());
        Assert.Equal(5, payload.GetProperty("chapters").GetArrayLength());
    }

    [Fact]
    public async Task AdminOperationsCatalog_ReturnsValidatedCatalog()
    {
        var response = await _client.GetAsync("/api/admin/content/operations");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(payload.GetProperty("isValid").GetBoolean());
        Assert.Equal(3, payload.GetProperty("incidentTypes").GetArrayLength());
        Assert.Equal(4, payload.GetProperty("roles").GetArrayLength());
        Assert.Equal(3, payload.GetProperty("botProfiles").GetArrayLength());
    }

    [Fact]
    public async Task AdminRuntimeTelemetry_ReturnsRuntimeAggregate()
    {
        var response = await _client.GetAsync("/api/admin/telemetry/runtime");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(payload.GetProperty("activeSessions").GetInt32() >= 0);
        Assert.True(payload.GetProperty("sessionsSampled").GetInt32() >= 0);
        Assert.True(payload.TryGetProperty("stateCounts", out _));
    }

    [Fact]
    public async Task AdminScenarioWorkflow_ReturnsReleasedBaseline()
    {
        var response = await _client.GetAsync("/api/admin/content/scenarios/workflow");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("config/scenarios.catalog.json", payload.GetProperty("bundle").GetString());
        Assert.Equal("Released", payload.GetProperty("activeVersion").GetProperty("lifecycleState").GetString());
        Assert.True(payload.GetProperty("history").GetArrayLength() >= 1);
    }

    [Fact]
    public async Task HomeHub_Returns200()
    {
        var response = await _client.GetAsync("/api/home-hub");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CampaignChapters_Returns200()
    {
        var response = await _client.GetAsync("/api/campaign-chapters/demo");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task MissionBriefing_Returns200()
    {
        var response = await _client.GetAsync("/api/mission-briefing/demo");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CityMap_Returns200()
    {
        var response = await _client.GetAsync("/api/city-map");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task QuickPlayBootstrap_Returns200()
    {
        var response = await _client.GetAsync("/api/quickplay/bootstrap");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task QuickPlayBootstrap_UsesCanonicalRoles()
    {
        var payload = await _client.GetFromJsonAsync<JsonElement>("/api/quickplay/bootstrap");

        Assert.Equal("CallOperator", payload.GetProperty("preferredRole").GetString());
        var recommendedRoles = payload.GetProperty("recommendedRoles").EnumerateArray().Select(x => x.GetString()).ToArray();
        Assert.Contains("OperationsCoordinator", recommendedRoles);
        Assert.DoesNotContain("role.operator", recommendedRoles);
    }

    [Fact]
    public async Task QuickPlayStart_AssignsPreferredRoleToHumanPlayer()
    {
        var response = await _client.PostAsJsonAsync("/api/quickplay/start", new
        {
            scenarioId = "scenario.verticalslice.quickplay",
            difficulty = "normal",
            preferredRole = "OperationsCoordinator",
            autoFillBots = true
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        var roles = payload.GetProperty("roles").EnumerateArray().ToList();
        var coordinator = roles.First(role => role.GetProperty("role").GetString() == "OperationsCoordinator");
        Assert.True(coordinator.GetProperty("hasHuman").GetBoolean());
        Assert.Equal("player.local", coordinator.GetProperty("occupantId").GetString());
    }

    [Fact]
    public async Task QuickPlayStart_PersistsSessionForFollowupRequests()
    {
        using var created = await _client.PostAsJsonAsync("/api/quickplay/start", new
        {
            scenarioId = "scenario.verticalslice.quickplay",
            difficulty = "normal",
            preferredRole = "OperationsCoordinator",
            autoFillBots = true
        });
        created.EnsureSuccessStatusCode();
        var createdSnapshot = await created.Content.ReadFromJsonAsync<JsonElement>();
        var sessionId = createdSnapshot.GetProperty("sessionId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(sessionId));

        await using var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/session", options =>
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler())
            .Build();
        await connection.StartAsync();
        await connection.InvokeAsync("JoinSession", sessionId);
        Assert.True(await connection.InvokeAsync<bool>("ClaimRole", sessionId, "OperationsCoordinator"));

        using var read = await _client.GetAsync($"/api/sessions/{sessionId}");

        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        var storedSnapshot = await read.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(sessionId, storedSnapshot.GetProperty("sessionId").GetString());
        Assert.Equal("Active", storedSnapshot.GetProperty("state").GetString());
        var coordinator = storedSnapshot.GetProperty("roles").EnumerateArray()
            .Single(role => role.GetProperty("role").GetString() == "OperationsCoordinator");
        Assert.Equal(connection.ConnectionId, coordinator.GetProperty("occupantId").GetString());
        await connection.StopAsync();
    }

    [Fact]
    public async Task ThemePack_Returns200()
    {
        var response = await _client.GetAsync("/api/theme-pack");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task MenuFlow_Returns200()
    {
        var response = await _client.GetAsync("/api/menu-flow");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task RoleSelection_Returns200()
    {
        var response = await _client.GetAsync("/api/role-selection/demo");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task MissionRuntime_Returns200()
    {
        var response = await _client.GetAsync("/api/mission-runtime/demo");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task PostRoundReport_Returns200()
    {
        var response = await _client.GetAsync("/api/postround-report/demo");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
