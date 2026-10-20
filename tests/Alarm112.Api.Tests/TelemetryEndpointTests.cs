using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Alarm112.Api.Tests;

public sealed class TelemetryEndpointTests(Alarm112ApiFactory factory)
    : IClassFixture<Alarm112ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task TelemetryWithoutConsent_IsAcceptedAsNoop()
    {
        var response = await _client.PostAsJsonAsync("/api/telemetry/events", new
        {
            eventName = "test.no-consent",
            screen = "test",
            consentGranted = false
        });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("accepted").GetBoolean());
    }

    [Fact]
    public async Task DemoSessionCreation_DoesNotPersistGameplayTelemetryWithoutConsent()
    {
        var createdResponse = await _client.PostAsJsonAsync("/api/sessions/demo", new { });
        createdResponse.EnsureSuccessStatusCode();
        var session = await createdResponse.Content.ReadFromJsonAsync<Alarm112.Contracts.SessionSnapshotDto>();
        Assert.NotNull(session);

        var dashboardResponse = await _client.GetAsync("/api/admin/telemetry/dashboard?limit=5000");
        dashboardResponse.EnsureSuccessStatusCode();
        var dashboard = await dashboardResponse.Content.ReadFromJsonAsync<JsonElement>();
        var eventsForSession = dashboard.GetProperty("recentEvents").EnumerateArray()
            .Where(item => item.TryGetProperty("sessionId", out var id) && id.GetString() == session!.SessionId)
            .ToArray();

        Assert.Empty(eventsForSession);
    }

    [Fact]
    public async Task TelemetryWithConsent_IsPersistedAndVisibleInDashboard()
    {
        var response = await _client.PostAsJsonAsync("/api/telemetry/events", new
        {
            eventName = "test.telemetry.persisted",
            sessionId = "test-session",
            role = "Dispatcher",
            screen = "test",
            success = true,
            durationMs = 120,
            buildId = "test-build",
            consentGranted = true
        });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var accepted = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(accepted.GetProperty("accepted").GetBoolean());

        var dashboardResponse = await _client.GetAsync("/api/admin/telemetry/dashboard?limit=5000");
        Assert.Equal(HttpStatusCode.OK, dashboardResponse.StatusCode);
        var dashboard = await dashboardResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(dashboard.GetProperty("totalEvents").GetInt32() >= 1);
        Assert.Contains(dashboard.GetProperty("eventsByName").EnumerateArray(), item =>
            item.GetProperty("eventName").GetString() == "test.telemetry.persisted");
    }

    [Fact]
    public async Task TelemetryFreeFormPayload_IsRejectedAndNotPersisted()
    {
        const string eventName = "test.telemetry.free-form-payload-rejected";
        var response = await _client.PostAsJsonAsync("/api/telemetry/events", new
        {
            eventName,
            screen = "test",
            payloadJson = "{\"email\":\"player@example.invalid\",\"freeText\":\"unreviewed data\"}",
            consentGranted = true
        });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(result.GetProperty("accepted").GetBoolean());
        Assert.Contains("allowlisted telemetry schema", result.GetProperty("message").GetString(), StringComparison.Ordinal);

        var dashboardResponse = await _client.GetAsync("/api/admin/telemetry/dashboard?limit=5000");
        dashboardResponse.EnsureSuccessStatusCode();
        var dashboard = await dashboardResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.DoesNotContain(dashboard.GetProperty("eventsByName").EnumerateArray(), item =>
            item.GetProperty("eventName").GetString() == eventName);
    }

    [Fact]
    public async Task LiveOpsFeedback_CanBeCreatedListedAndUpdated()
    {
        var createResponse = await _client.PostAsJsonAsync("/api/admin/liveops/feedback", new
        {
            buildId = "test-build",
            title = "Test feedback",
            severity = "P2",
            description = "Automated feedback record.",
            recommendedAction = "Keep the regression covered.",
            owner = "qa",
            status = "Open"
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("feedback").GetProperty("id").GetInt64();

        var listResponse = await _client.GetAsync("/api/admin/liveops/feedback?buildId=test-build");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var list = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(list.EnumerateArray(), item => item.GetProperty("id").GetInt64() == id);

        var updateResponse = await _client.PutAsJsonAsync($"/api/admin/liveops/feedback/{id}", new
        {
            severity = "P1",
            status = "Triaged",
            recommendedAction = "Investigate before RC.",
            owner = "release",
            description = "Escalated by automated test."
        });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("P1", updated.GetProperty("feedback").GetProperty("severity").GetString());
        Assert.Equal("Triaged", updated.GetProperty("feedback").GetProperty("status").GetString());
    }
}
