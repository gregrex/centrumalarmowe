using System.Net.Http.Json;
using Alarm112.Contracts;
using Alarm112.Game.Scripts.Session;

namespace Alarm112.Game.Scripts.Network;

/// <summary>
/// Adapter HTTP tras pełnego dyżuru (kanał /api/v1/full-shift/...;
/// docs/implementation/75_FULL_SHIFT_RUNTIME.md). Bezstanowy: model kliencki
/// trzyma stan, ten adapter tylko tłumaczy wywołania na żądania REST.
/// </summary>
public sealed class HttpFullShiftApiClient : IFullShiftApiClient
{
    private readonly HttpClient _http;

    public HttpFullShiftApiClient(HttpClient http)
    {
        _http = http;
    }

    public async Task<FullShiftStartResultDto?> StartAsync(string? shiftId, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync("/api/v1/full-shift/start", new { shiftId }, cancellationToken);
        return response.IsSuccessStatusCode
            ? await response.Content.ReadFromJsonAsync<FullShiftStartResultDto>(cancellationToken)
            : null;
    }

    public async Task<FullShiftStateDto?> GetStateAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        var response = await _http.GetAsync($"/api/v1/full-shift/{Uri.EscapeDataString(sessionId)}/state", cancellationToken);
        return response.IsSuccessStatusCode
            ? await response.Content.ReadFromJsonAsync<FullShiftStateDto>(cancellationToken)
            : null;
    }

    public async Task<FullShiftTickResultDto?> TickAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsync($"/api/v1/full-shift/{Uri.EscapeDataString(sessionId)}/tick", null, cancellationToken);
        return response.IsSuccessStatusCode
            ? await response.Content.ReadFromJsonAsync<FullShiftTickResultDto>(cancellationToken)
            : null;
    }

    public async Task<SessionReportDto?> GetReportAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        var response = await _http.GetAsync($"/api/v1/full-shift/{Uri.EscapeDataString(sessionId)}/report", cancellationToken);
        return response.IsSuccessStatusCode
            ? await response.Content.ReadFromJsonAsync<SessionReportDto>(cancellationToken)
            : null;
    }
}
