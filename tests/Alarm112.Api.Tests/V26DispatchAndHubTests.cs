using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Alarm112.Application.Services;
using Alarm112.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

namespace Alarm112.Api.Tests;

/// <summary>
/// V26 tests covering:
/// 1. /api/sessions/{id}/dispatch-action (assign / reroute / reinforce / hold / cooldown / idempotency)
/// 2. /api/v26/operator-intake/demo (operator intake state)
/// 3. /api/v26/dispatcher-units-cooldown/demo (dispatcher unit badges)
/// 4. SessionHub.PlayerAction via WebSocket
/// </summary>
public sealed class V26DispatchAndHubTests(Alarm112ApiFactory factory)
    : IClassFixture<Alarm112ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    // ── Helper ────────────────────────────────────────────────────────────────

    private async Task<string> CreateSessionAsync()
    {
        var resp = await _client.PostAsync("/api/sessions/demo", null);
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("sessionId").GetString()!;
    }

    // Each test gets its own unique unitId to avoid cross-test cooldown pollution
    // (DispatchActionService is a singleton with in-process cooldown state).
    private static string UniqueUnitId() => $"unit-test-{Guid.NewGuid():N}";

    private static DispatchActionDto MakeDispatchAction(string sessionId, string actionType,
        string? unitId = null, string? incidentId = "inc.medical.001",
        string? correlationId = null) => new()
    {
        SessionId   = sessionId,
        ActorId     = "player_test_01",
        ActorRole   = "Dispatcher",
        ActionType  = actionType,
        UnitId      = unitId ?? UniqueUnitId(),
        IncidentId  = incidentId,
        CorrelationId = correlationId ?? Guid.NewGuid().ToString("N"),
    };

    // ── dispatch-action: happy paths ─────────────────────────────────────────

    [Fact]
    public async Task DispatchAction_Assign_Returns200_WithAccepted()
    {
        var sessionId = await CreateSessionAsync();
        var action = MakeDispatchAction(sessionId, "assign");

        var resp = await _client.PostAsJsonAsync($"/api/sessions/{sessionId}/dispatch-action", action);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var result = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("accepted").GetBoolean());
        Assert.Equal("ok", result.GetProperty("resultCode").GetString());
    }

    [Fact]
    public async Task DispatchAction_Reroute_Returns200()
    {
        var sessionId = await CreateSessionAsync();
        var action = MakeDispatchAction(sessionId, "reroute", incidentId: "inc.fire.002");

        var resp = await _client.PostAsJsonAsync($"/api/sessions/{sessionId}/dispatch-action", action);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var result = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("accepted").GetBoolean());
        Assert.True(result.GetProperty("cooldownSeconds").GetInt32() >= 10);
    }

    [Fact]
    public async Task DispatchAction_Reinforce_Returns200()
    {
        var sessionId = await CreateSessionAsync();
        var action = MakeDispatchAction(sessionId, "reinforce");

        var resp = await _client.PostAsJsonAsync($"/api/sessions/{sessionId}/dispatch-action", action);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    [Fact]
    public async Task DispatchAction_Hold_Returns200_WithNegativeScoreDelta()
    {
        var sessionId = await CreateSessionAsync();
        var action = MakeDispatchAction(sessionId, "hold", incidentId: null);

        var resp = await _client.PostAsJsonAsync($"/api/sessions/{sessionId}/dispatch-action", action);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var result = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("accepted").GetBoolean());
        Assert.True(result.GetProperty("scoreDelta").GetInt32() <= 0);
    }

    // ── dispatch-action: cooldown active ─────────────────────────────────────

    [Fact]
    public async Task DispatchAction_SecondReroute_ReturnsCooldown()
    {
        var sessionId = await CreateSessionAsync();
        var unit = "unit.ambulance.cooldown-test";

        // First reroute — sets cooldown
        await _client.PostAsJsonAsync($"/api/sessions/{sessionId}/dispatch-action",
            MakeDispatchAction(sessionId, "reroute", unitId: unit, incidentId: "inc.fire.002"));

        // Second reroute immediately — should be blocked
        var resp = await _client.PostAsJsonAsync($"/api/sessions/{sessionId}/dispatch-action",
            MakeDispatchAction(sessionId, "reroute", unitId: unit, incidentId: "inc.fire.003"));

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        var result = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("cooldown_active", result.GetProperty("resultCode").GetString());
        Assert.False(result.GetProperty("accepted").GetBoolean());
    }

    // ── dispatch-action: idempotency ─────────────────────────────────────────

    [Fact]
    public async Task DispatchAction_DuplicateCorrelationId_ReturnsSameResult_AndIsDuplicate()
    {
        var sessionId = await CreateSessionAsync();
        var correlationId = Guid.NewGuid().ToString("N");
        var action = MakeDispatchAction(sessionId, "assign", correlationId: correlationId);

        var first  = await _client.PostAsJsonAsync($"/api/sessions/{sessionId}/dispatch-action", action);
        var second = await _client.PostAsJsonAsync($"/api/sessions/{sessionId}/dispatch-action", action);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var r2 = await second.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(r2.GetProperty("duplicate").GetBoolean(),
            "Second request with same correlationId must be flagged as duplicate.");
    }

    // ── dispatch-action: validation ───────────────────────────────────────────

    [Fact]
    public async Task DispatchAction_InvalidActionType_Returns422()
    {
        var sessionId = await CreateSessionAsync();
        var action = MakeDispatchAction(sessionId, "fly");   // not in allowed values

        var resp = await _client.PostAsJsonAsync($"/api/sessions/{sessionId}/dispatch-action", action);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resp.StatusCode);
    }

    [Fact]
    public async Task DispatchAction_SessionIdMismatch_Returns422()
    {
        var sessionId = await CreateSessionAsync();
        var action = MakeDispatchAction("different-session", "assign");

        var resp = await _client.PostAsJsonAsync($"/api/sessions/{sessionId}/dispatch-action", action);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resp.StatusCode);
    }

    [Fact]
    public async Task DispatchAction_MissingBody_Returns400()
    {
        var sessionId = await CreateSessionAsync();
        var resp = await _client.PostAsync($"/api/sessions/{sessionId}/dispatch-action", null);

        Assert.True((int)resp.StatusCode is 400 or 415,
            $"Expected 400/415 for missing body, got {(int)resp.StatusCode}");
    }

    // ── V26 operator intake endpoint ─────────────────────────────────────────

    [Fact]
    public async Task OperatorIntake_Demo_Returns200()
    {
        var resp = await _client.GetAsync("/api/v26/operator-intake/demo");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    [Fact]
    public async Task OperatorIntake_Demo_HasExpectedShape()
    {
        var resp = await _client.GetAsync("/api/v26/operator-intake/demo");
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(json.TryGetProperty("overallState", out var state));
        Assert.Contains(state.GetString(), new[] { "empty", "active", "escalated", "fail" });

        Assert.True(json.TryGetProperty("maxVisibleCards", out var max));
        Assert.True(max.GetInt32() > 0);

        Assert.True(json.TryGetProperty("cards", out var cards));
        Assert.True(cards.GetArrayLength() > 0);
    }

    [Fact]
    public async Task OperatorIntake_Demo_WithMissionId_Returns200()
    {
        var resp = await _client.GetAsync("/api/v26/operator-intake/demo?missionId=mission.01.04");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("mission.01.04", json.GetProperty("missionId").GetString());
    }

    [Fact]
    public async Task OperatorIntake_Cards_HaveValidCardStates()
    {
        var resp = await _client.GetAsync("/api/v26/operator-intake/demo");
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var validStates = new HashSet<string?> { "empty", "active", "escalated", "fail" };

        foreach (var card in json.GetProperty("cards").EnumerateArray())
        {
            var cardState = card.GetProperty("cardState").GetString();
            Assert.Contains(cardState, validStates);
        }
    }

    // ── V26 dispatcher unit cooldowns endpoint ────────────────────────────────

    [Fact]
    public async Task DispatcherUnitCooldowns_Demo_Returns200()
    {
        var resp = await _client.GetAsync("/api/v26/dispatcher-units-cooldown/demo");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    [Fact]
    public async Task DispatcherUnitCooldowns_Demo_HasUnitsWithStatuses()
    {
        var resp = await _client.GetAsync("/api/v26/dispatcher-units-cooldown/demo");
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(json.TryGetProperty("units", out var units));
        Assert.True(units.GetArrayLength() > 0);

        foreach (var unit in units.EnumerateArray())
        {
            Assert.True(unit.TryGetProperty("unitId", out _));
            Assert.True(unit.TryGetProperty("status", out _));
            Assert.True(unit.TryGetProperty("cooldownRemainingSeconds", out var cd));
            Assert.True(cd.GetInt32() >= 0);
        }
    }

    [Fact]
    public async Task DispatcherUnitCooldowns_Demo_CooldownUnits_HavePositiveCooldown()
    {
        var resp = await _client.GetAsync("/api/v26/dispatcher-units-cooldown/demo");
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();

        foreach (var unit in json.GetProperty("units").EnumerateArray())
        {
            if (unit.GetProperty("status").GetString() == "cooldown")
            {
                Assert.True(unit.GetProperty("cooldownRemainingSeconds").GetInt32() > 0,
                    $"Unit with status=cooldown must have cooldownRemainingSeconds > 0");
            }
        }
    }

    // ── SessionHub: PlayerAction via WebSocket ────────────────────────────────

    [Fact]
    public async Task SessionHub_PlayerAction_ReceivesAck()
    {
        var resp = await _client.PostAsync("/api/v26/showcase/start", null);
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var sessionId = json.GetProperty("sessionId").GetString()!;

        var server = factory.Server;
        var tcs = new TaskCompletionSource<(string type, string correlationId)>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/session", opts =>
                opts.HttpMessageHandlerFactory = _ => server.CreateHandler())
            .Build();

        string? rejectedMessage = null;
        connection.On<JsonElement>("session.action.ack", payload =>
            tcs.TrySetResult(("ack", payload.GetProperty("correlationId").GetString() ?? "")));

        connection.On<JsonElement>("session.action.rejected", payload =>
        {
            rejectedMessage = payload.TryGetProperty("message", out var msg) ? msg.GetString() : payload.ToString();
            tcs.TrySetResult(("rejected", payload.GetProperty("correlationId").GetString() ?? ""));
        });

        await connection.StartAsync();
        await connection.InvokeAsync("JoinSession", sessionId);
        Assert.True(await connection.InvokeAsync<bool>("ClaimRole", sessionId, "Dispatcher"));

        // Fetch current snapshot to dynamically select an incident/unit pair that is currently pending/available
        var snapshotResp = await _client.GetAsync($"/api/sessions/{sessionId}");
        var snapshotJson = await snapshotResp.Content.ReadFromJsonAsync<JsonElement>();

        string incidentId = "INC-S01";
        string unitId = "AMB-S01";

        foreach (var inc in snapshotJson.GetProperty("incidents").EnumerateArray())
        {
            if (inc.GetProperty("status").GetString() == "pending")
            {
                incidentId = inc.GetProperty("incidentId").GetString()!;
                break;
            }
        }

        foreach (var unit in snapshotJson.GetProperty("units").EnumerateArray())
        {
            if (unit.GetProperty("status").GetString() == "available")
            {
                unitId = unit.GetProperty("unitId").GetString()!;
                break;
            }
        }

        var action = new SessionActionDto
        {
            SessionId     = sessionId,
            ActorId       = "player_hub_test",
            Role          = "Dispatcher",
            ActionType    = "dispatch",
            PayloadJson   = $"{{\"incidentId\":\"{incidentId}\",\"unitId\":\"{unitId}\"}}",
            CorrelationId = Guid.NewGuid().ToString("N"),
        };

        await connection.InvokeAsync("PlayerAction", action);

        var (type, receivedCorrelationId) = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(type == "ack", $"Expected 'ack' but got 'rejected'. Message: {rejectedMessage}");
        Assert.Equal(action.CorrelationId, receivedCorrelationId);

        await connection.StopAsync();
    }

    [Fact]
    public async Task SessionHub_PlayerAction_InvalidSessionId_ReceivesError()
    {
        var server = factory.Server;
        var errors = new List<string>();

        var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/session", opts =>
                opts.HttpMessageHandlerFactory = _ => server.CreateHandler())
            .Build();

        connection.On<JsonElement>("session.error", e =>
            errors.Add(e.GetProperty("code").GetString() ?? ""));

        await connection.StartAsync();

        var action = new SessionActionDto
        {
            SessionId     = "!!invalid!!",
            ActorId       = "player_hub_test",
            Role          = "Dispatcher",
            ActionType    = "dispatch",
            CorrelationId = Guid.NewGuid().ToString("N"),
        };

        await connection.InvokeAsync("PlayerAction", action);
        await Task.Delay(150);

        Assert.Contains("invalid_session_id", errors);

        await connection.StopAsync();
    }

    [Fact]
    public async Task SessionHub_JoinSession_InvalidId_ReceivesError()
    {
        var server = factory.Server;
        var errors = new List<string>();

        var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/session", opts =>
                opts.HttpMessageHandlerFactory = _ => server.CreateHandler())
            .Build();

        connection.On<JsonElement>("session.error", e =>
            errors.Add(e.GetProperty("code").GetString() ?? ""));

        await connection.StartAsync();
        await connection.InvokeAsync("JoinSession", "!!! bad id !!!");
        await Task.Delay(100);

        Assert.Contains("invalid_session_id", errors);

        await connection.StopAsync();
    }

    // ── V26: session-based HUD endpoints ────────────────────────────────────────

    [Fact]
    public async Task OperatorIntake_BySessionId_Returns200()
    {
        var sessionId = await CreateSessionAsync();
        var resp = await _client.GetAsync($"/api/v26/operator-intake/{sessionId}");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    [Fact]
    public async Task OperatorIntake_BySessionId_ReturnsSessionId()
    {
        var sessionId = await CreateSessionAsync();
        var resp = await _client.GetAsync($"/api/v26/operator-intake/{sessionId}");
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(sessionId, json.GetProperty("sessionId").GetString());
    }

    [Fact]
    public async Task OperatorIntake_BySessionId_HasValidOverallState()
    {
        var sessionId = await CreateSessionAsync();
        var resp = await _client.GetAsync($"/api/v26/operator-intake/{sessionId}");
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var validStates = new HashSet<string?> { "empty", "active", "escalated", "fail" };
        Assert.Contains(json.GetProperty("overallState").GetString(), validStates);
    }

    [Fact]
    public async Task OperatorIntake_BySessionId_CardsHaveValidStates()
    {
        var sessionId = await CreateSessionAsync();
        var resp = await _client.GetAsync($"/api/v26/operator-intake/{sessionId}");
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var validStates = new HashSet<string?> { "empty", "active", "escalated", "fail" };
        foreach (var card in json.GetProperty("cards").EnumerateArray())
            Assert.Contains(card.GetProperty("cardState").GetString(), validStates);
    }

    [Fact]
    public async Task OperatorIntake_UnknownSession_ReturnsEmptyState()
    {
        var resp = await _client.GetAsync("/api/v26/operator-intake/nonexistent-session-xyz");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("empty", json.GetProperty("overallState").GetString());
        Assert.Equal(0, json.GetProperty("cards").GetArrayLength());
    }

    [Fact]
    public async Task DispatcherStatus_BySessionId_Returns200()
    {
        var sessionId = await CreateSessionAsync();
        var resp = await _client.GetAsync($"/api/v26/dispatcher-status/{sessionId}");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    [Fact]
    public async Task DispatcherStatus_BySessionId_ReturnsSessionId()
    {
        var sessionId = await CreateSessionAsync();
        var resp = await _client.GetAsync($"/api/v26/dispatcher-status/{sessionId}");
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(sessionId, json.GetProperty("sessionId").GetString());
    }

    [Fact]
    public async Task DispatcherStatus_BySessionId_UnitsHaveNonNegativeCooldown()
    {
        var sessionId = await CreateSessionAsync();
        var resp = await _client.GetAsync($"/api/v26/dispatcher-status/{sessionId}");
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        foreach (var unit in json.GetProperty("units").EnumerateArray())
        {
            var cd = unit.GetProperty("cooldownRemainingSeconds").GetInt32();
            Assert.True(cd >= 0, $"Unit {unit.GetProperty("unitId").GetString()} has negative cooldown");
        }
    }

    [Fact]
    public async Task DispatcherStatus_UnknownSession_ReturnsEmptyUnits()
    {
        var resp = await _client.GetAsync("/api/v26/dispatcher-status/nonexistent-session-abc");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, json.GetProperty("units").GetArrayLength());
    }

    // ── V26: Operator intake kategorie zgloszen (R2.15) ───────────────────────

    [Fact]
    public async Task OperatorIntake_Demo_CategoryChips_AreSafeForHud()
    {
        var resp = await _client.GetAsync("/api/v26/operator-intake/demo");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var rules = IncidentCategoryPolicy.Default();
        var dictionaryKeys = new HashSet<string?>(rules.Entries.Select(entry => entry.Key));
        var cardKeys = new HashSet<string?>(
            json.GetProperty("cards").EnumerateArray().Select(card => card.GetProperty("category").GetString()));

        var chips = json.GetProperty("categoryOptions");
        var chipCount = chips.GetArrayLength();
        Assert.True(chipCount > 0);
        Assert.True(chipCount <= IncidentCategoryRules.MaxFilterChips);

        foreach (var chip in chips.EnumerateArray())
        {
            var key = chip.GetProperty("key").GetString();
            Assert.Contains(key, dictionaryKeys);
            Assert.Contains(key, cardKeys);

            var label = chip.GetProperty("label").GetString();
            Assert.False(string.IsNullOrWhiteSpace(label));
            Assert.True((label ?? string.Empty).Length <= IncidentCategoryRules.MaxLabelLength);
            Assert.True(chip.GetProperty("count").GetInt32() > 0);
        }
    }

    [Fact]
    public async Task OperatorIntake_Demo_Cards_CarryDictionaryCategoryAndLabel()
    {
        var resp = await _client.GetAsync("/api/v26/operator-intake/demo");
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var rules = IncidentCategoryPolicy.Default();
        var dictionaryKeys = new HashSet<string?>(rules.Entries.Select(entry => entry.Key));

        foreach (var card in json.GetProperty("cards").EnumerateArray())
        {
            var category = card.GetProperty("category").GetString();
            Assert.Contains(category, dictionaryKeys);

            var label = card.GetProperty("categoryLabel").GetString();
            Assert.False(string.IsNullOrWhiteSpace(label));
            Assert.True((label ?? string.Empty).Length <= IncidentCategoryRules.MaxLabelLength);
            Assert.Equal(rules.Resolve(category!).Label, label);
        }
    }

    [Fact]
    public async Task OperatorIntake_BySessionId_CategoryOptions_ComeFromDictionary()
    {
        var sessionId = await CreateSessionAsync();
        var resp = await _client.GetAsync($"/api/v26/operator-intake/{sessionId}");
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var dictionaryKeys = new HashSet<string?>(IncidentCategoryPolicy.Default().Entries.Select(entry => entry.Key));

        Assert.True(json.TryGetProperty("categoryOptions", out var chips));
        Assert.True(chips.GetArrayLength() <= IncidentCategoryRules.MaxFilterChips);
        foreach (var chip in chips.EnumerateArray())
        {
            Assert.Contains(chip.GetProperty("key").GetString(), dictionaryKeys);
            Assert.True(chip.GetProperty("count").GetInt32() > 0);
        }
    }

    [Fact]
    public async Task OperatorIntake_UnknownSession_HasNoCategoryChips()
    {
        var resp = await _client.GetAsync("/api/v26/operator-intake/nonexistent-session-xyz");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.TryGetProperty("categoryOptions", out var chips));
        Assert.Equal(0, chips.GetArrayLength());
    }

}
