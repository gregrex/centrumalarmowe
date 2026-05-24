using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Alarm112.Client.Runtime.Networking;

public sealed class Alarm112ApiClient
{
    public const string ProductionBaseUrl = "https://centrumalarmowe.51-254-140-87.sslip.io";

    private readonly HttpClient _httpClient;

    public Alarm112ApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<string> CreateDemoSessionAsync(CancellationToken ct = default)
    {
        var response = await _httpClient.PostAsync("/api/sessions/demo", null, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct);
    }

    public async Task<string> GetCityMapAsync(CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync("/api/city-map", ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct);
    }

    public async Task<string> GetTimelineAsync(string sessionId, CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync($"/api/sessions/{sessionId}/timeline", ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct);
    }

    public async Task<string> DispatchRawAsync(string sessionId, string json, CancellationToken ct = default)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync($"/api/sessions/{sessionId}/dispatch", content, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct);
    }

    /// <summary>
    /// Wywołuje POST /api/sessions/{sessionId}/dispatch-action (V26).
    /// Zwraca surowy JSON odpowiedzi.
    /// </summary>
    public async Task<string> DispatchActionAsync(
        string sessionId,
        string actorId,
        string actorRole,
        string actionType,
        string unitId,
        string? incidentId,
        string correlationId,
        bool isBot = false,
        CancellationToken ct = default)
    {
        var incidentPart = incidentId != null ? $",\"incidentId\":\"{incidentId}\"" : string.Empty;
        var body = $"{{" +
                   $"\"sessionId\":\"{sessionId}\"," +
                   $"\"actorId\":\"{actorId}\"," +
                   $"\"actorRole\":\"{actorRole}\"," +
                   $"\"actionType\":\"{actionType}\"," +
                   $"\"unitId\":\"{unitId}\"" +
                   incidentPart +
                   $",\"correlationId\":\"{correlationId}\"" +
                   $",\"isBot\":{(isBot ? "true" : "false")}" +
                   $"}}";

        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync(
            $"/api/sessions/{sessionId}/dispatch-action", content, ct);
        // 200 = accepted, 400 = rejected (cooldown/invalid) — both are valid responses
        var json = await response.Content.ReadAsStringAsync(ct);
        return json;
    }
}
