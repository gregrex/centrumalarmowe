using Alarm112.Contracts;
using System.Net.Http.Json;

namespace Alarm112.Web;

public sealed class AlarmApiClient(HttpClient http)
{
    public bool TelemetryConsentGranted { get; set; }

    public async Task<SessionSnapshotDto?> CreateDemoSessionAsync(string? role = null)
    {
        using var response = await http.PostAsJsonAsync("/api/v1/sessions/demo", new { role });
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<SessionSnapshotDto>();
    }

    public Task<SessionSnapshotDto?> GetSessionAsync(string id)
        => http.GetFromJsonAsync<SessionSnapshotDto>($"/api/v1/sessions/{Uri.EscapeDataString(id)}");

    public async Task<DispatchActionResultDto?> DispatchAsync(DispatchActionDto action)
    {
        using var response = await http.PostAsJsonAsync($"/api/v1/sessions/{Uri.EscapeDataString(action.SessionId)}/dispatch-action", action);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<DispatchActionResultDto>();
    }

    public async Task TrackAsync(string eventName, string? sessionId = null, string? actionContext = null, bool? success = null)
    {
        if (!TelemetryConsentGranted) return;
        try
        {
            using var response = await http.PostAsJsonAsync("/api/v1/telemetry/events", new TelemetryEventRequestDto(
                eventName, "web-player", sessionId, "Dispatcher", "web", actionContext,
                success, null, "web-dev", null, true));
        }
        catch
        {
            // Best effort only; telemetry must not interrupt the session.
        }
    }
}
