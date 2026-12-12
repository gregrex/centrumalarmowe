using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Alarm112.Api.Tests;

/// <summary>
/// Trasy pełnego dyżuru (docs/implementation/75_FULL_SHIFT_RUNTIME.md):
/// start/tick/state zwracają chronologie 24 zdarzeń albo 404 przy nieznanym dyżurze/sesji.
/// </summary>
public sealed class FullShiftEndpointTests(Alarm112ApiFactory factory)
    : IClassFixture<Alarm112ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Start_WithoutBody_CreatesDefaultShiftSession()
    {
        var response = await _client.PostAsync("/api/v1/full-shift/start", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(string.IsNullOrWhiteSpace(payload.GetProperty("sessionId").GetString()));
        Assert.Equal(24, payload.GetProperty("timeline").GetProperty("events").GetArrayLength());
        Assert.Equal(3, payload.GetProperty("state").GetProperty("spawnedEvents").GetInt32());
    }

    [Fact]
    public async Task Start_WithJsonBody_CreatesDefaultShiftSession()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/full-shift/start", new { shiftId = (string?)null });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("shift-full-01", payload.GetProperty("timeline").GetProperty("shiftId").GetString());
    }

    [Fact]
    public async Task Start_UnknownShift_Returns404()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/full-shift/start", new { shiftId = "shift-nope" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("shift_not_found", payload.GetProperty("error").GetString());
    }

    [Fact]
    public async Task State_UnknownSession_Returns404()
    {
        var response = await _client.GetAsync("/api/v1/full-shift/shift-unknown/state");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Tick_UnknownSession_Returns404()
    {
        var response = await _client.PostAsync("/api/v1/full-shift/shift-unknown/tick", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Report_AfterStart_ReturnsGrade()
    {
        var start = await _client.PostAsync("/api/v1/full-shift/start", null);
        start.EnsureSuccessStatusCode();
        var startPayload = await start.Content.ReadFromJsonAsync<JsonElement>();
        var sessionId = startPayload.GetProperty("sessionId").GetString()!;

        var report = await _client.GetAsync($"/api/v1/full-shift/{sessionId}/report");

        Assert.Equal(HttpStatusCode.OK, report.StatusCode);
        var payload = await report.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(string.IsNullOrWhiteSpace(payload.GetProperty("grade").GetString()));
        Assert.True(payload.GetProperty("metrics").GetArrayLength() >= 5);
    }

    [Fact]
    public async Task Report_UnknownSession_Returns404()
    {
        var report = await _client.GetAsync("/api/v1/full-shift/shift-unknown/report");

        Assert.Equal(HttpStatusCode.NotFound, report.StatusCode);
    }
    [Fact]
    public async Task StartThenTick_ReturnsStateWithSpawnedIncidents()
    {
        var start = await _client.PostAsync("/api/v1/full-shift/start", null);
        start.EnsureSuccessStatusCode();
        var startPayload = await start.Content.ReadFromJsonAsync<JsonElement>();
        var sessionId = startPayload.GetProperty("sessionId").GetString()!;

        var tick = await _client.PostAsync($"/api/v1/full-shift/{sessionId}/tick", null);

        Assert.Equal(HttpStatusCode.OK, tick.StatusCode);
        var tickPayload = await tick.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Active", tickPayload.GetProperty("state").GetProperty("phase").GetString());
        Assert.Equal(3, tickPayload.GetProperty("state").GetProperty("spawnedEvents").GetInt32());

        var state = await _client.GetAsync($"/api/v1/full-shift/{sessionId}/state");
        Assert.Equal(HttpStatusCode.OK, state.StatusCode);
    }
}
