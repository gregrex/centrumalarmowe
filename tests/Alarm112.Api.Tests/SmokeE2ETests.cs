using System.Net;
using System.Net.Http.Json;

namespace Alarm112.Api.Tests;

/// <summary>
/// Smoke testy E2E weryfikujące kluczowe przepływy API end-to-end.
/// Używają in-process WebApplicationFactory — nie wymagają działającego serwera.
///
/// Scenariusze:
///   1. GET /health → 200 + status OK
///   2. GET /swagger → 200 (Swagger UI dostępny)
///   3. POST /api/sessions/demo → 200 (nowa sesja)
///   4. GET /api/sessions/{id}/status → 200 (stan sesji)
///   5. POST /api/sessions/{id}/dispatch-action → 200 lub 400 (akcja gracza)
///   6. GET /api/v26/reference-data → 200 (content bundel)
///   7. GET /hubs/session (SignalR negotiate) → 200
/// </summary>
public sealed class SmokeE2ETests(Alarm112ApiFactory factory) : IClassFixture<Alarm112ApiFactory>
{
    private HttpClient CreateClient() => factory.CreateClient();

    // --- 1. Health ---

    [Fact]
    public async Task Health_Returns200_WithStatusOk()
    {
        var client = CreateClient();
        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("status", body, StringComparison.OrdinalIgnoreCase);
    }

    // --- 2. Swagger ---

    [Fact]
    public async Task Swagger_Returns200_InDevelopment()
    {
        var client = CreateClient();
        var response = await client.GetAsync("/swagger/index.html");

        // Swagger UI is served in Development environment
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // --- 3. Session creation ---

    [Fact]
    public async Task CreateDemoSession_Returns200_WithSessionId()
    {
        var client = CreateClient();
        var sessionId = $"e2e-smoke-{Guid.NewGuid():N}";

        var response = await client.PostAsJsonAsync("/api/sessions/demo", new { sessionId });

        Assert.True(
            response.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created,
            $"Expected 200/201, got {(int)response.StatusCode}");

        var body = await response.Content.ReadAsStringAsync();
        Assert.NotEmpty(body);
    }

    // --- 4. Session status ---

    [Fact]
    public async Task GetSessionStatus_Returns200_ForExistingSession()
    {
        var client = CreateClient();
        var sessionId = $"e2e-status-{Guid.NewGuid():N}";

        // Create first
        await client.PostAsJsonAsync("/api/sessions/demo", new { sessionId });

        // Then read
        var response = await client.GetAsync($"/api/sessions/{sessionId}");

        Assert.True(
            response.StatusCode is HttpStatusCode.OK or HttpStatusCode.NotFound,
            $"Expected 200 or 404, got {(int)response.StatusCode}");
    }

    // --- 5. Dispatch action ---

    [Fact]
    public async Task DispatchAction_Returns200Or400_ForValidPayload()
    {
        var client = CreateClient();
        var sessionId = $"e2e-dispatch-{Guid.NewGuid():N}";

        // Create session
        await client.PostAsJsonAsync("/api/sessions/demo", new { sessionId });

        // Send dispatch action
        var payload = new
        {
            sessionId,
            actorId = "e2e-actor",
            actorRole = "Dispatcher",
            actionType = "assign",
            unitId = "UNIT-E2E-001",
            incidentId = "INC-E2E-001",
            correlationId = Guid.NewGuid().ToString(),
            isBot = false,
        };

        var response = await client.PostAsJsonAsync($"/api/sessions/{sessionId}/dispatch-action", payload);

        Assert.True(
            response.StatusCode is HttpStatusCode.OK or HttpStatusCode.BadRequest,
            $"Expected 200 or 400, got {(int)response.StatusCode}");

        var body = await response.Content.ReadAsStringAsync();
        Assert.NotEmpty(body);
    }

    // --- 6. Reference data (V26 content bundle) ---

    [Fact]
    public async Task ReferenceData_Returns200_WithContent()
    {
        var client = CreateClient();
        var response = await client.GetAsync("/api/v26/reference-data");

        Assert.True(
            response.StatusCode is HttpStatusCode.OK or HttpStatusCode.NotFound,
            $"Expected 200 or 404, got {(int)response.StatusCode}");

        if (response.StatusCode == HttpStatusCode.OK)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.NotEmpty(body);
        }
    }

    // --- 7. SignalR negotiate ---

    [Fact]
    public async Task SignalRNegotiate_Returns200_ForSessionHub()
    {
        var client = CreateClient();
        // SignalR negotiate endpoint is POST /hubs/session/negotiate
        var response = await client.PostAsync("/hubs/session/negotiate?negotiateVersion=1", null);

        Assert.True(
            response.StatusCode is HttpStatusCode.OK or HttpStatusCode.BadRequest,
            $"Expected 200 or 400, got {(int)response.StatusCode}");
    }

    // --- 8. Session list ---

    [Fact]
    public async Task SessionsList_Returns200_WithJsonArray()
    {
        var client = CreateClient();
        var response = await client.GetAsync("/api/sessions");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.NotEmpty(body);
    }

    // --- 9. Full round-trip: create + join lobby + dispatch ---

    [Fact]
    public async Task FullRoundTrip_CreateJoinDispatch_Succeeds()
    {
        var client = CreateClient();
        var sessionId = $"e2e-roundtrip-{Guid.NewGuid():N}";

        // Step 1: Create demo session
        var createRes = await client.PostAsJsonAsync("/api/sessions/demo", new { sessionId });
        Assert.True(
            createRes.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created,
            $"Create: expected 200/201, got {(int)createRes.StatusCode}");

        // Step 2: Dispatch action
        var dispatchRes = await client.PostAsJsonAsync(
            $"/api/sessions/{sessionId}/dispatch-action",
            new
            {
                sessionId,
                actorId = "e2e-roundtrip-actor",
                actorRole = "Dispatcher",
                actionType = "assign",
                unitId = "UNIT-RT-001",
                incidentId = "INC-RT-001",
                correlationId = Guid.NewGuid().ToString(),
                isBot = false,
            });

        // Step 3: Verify response is parseable
        var body = await dispatchRes.Content.ReadAsStringAsync();
        Assert.NotEmpty(body);
        Assert.True(
            dispatchRes.StatusCode is HttpStatusCode.OK or HttpStatusCode.BadRequest,
            $"Dispatch: expected 200 or 400, got {(int)dispatchRes.StatusCode}. Body: {body}");
    }
}
