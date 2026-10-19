using System.Net.Http.Json;
using Alarm112.Contracts;

namespace Alarm112.Game.Scripts.Telemetry;

/// <summary>
/// Small cross-platform client for consent-gated gameplay telemetry.
/// Network errors are deliberately swallowed: telemetry must never block a session.
/// </summary>
public sealed class ClientTelemetryClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly string _buildId;
    private bool _disposed;

    public ClientTelemetryClient(string endpoint, string buildId = "client-dev")
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri))
            throw new ArgumentException("Telemetry endpoint must be an absolute URI.", nameof(endpoint));
        _http = new HttpClient { BaseAddress = uri, Timeout = TimeSpan.FromSeconds(5) };
        _buildId = string.IsNullOrWhiteSpace(buildId) ? "client-dev" : buildId.Trim();
    }

    public async Task TrackAsync(
        string eventName,
        bool consentGranted,
        string? playerId = null,
        string? sessionId = null,
        string? role = null,
        string? screen = null,
        string? actionContext = null,
        bool? success = null,
        int? durationMs = null,
        CancellationToken cancellationToken = default)
    {
        if (_disposed || !consentGranted || string.IsNullOrWhiteSpace(eventName)) return;
        try
        {
            using var response = await _http.PostAsJsonAsync("", new TelemetryEventRequestDto(
                eventName.Trim(), playerId, sessionId, role, screen, actionContext, success,
                durationMs, _buildId, null, true), cancellationToken);
            // The API intentionally returns 202 for both stored and consent-rejected events.
            // The client does not retry: gameplay remains independent of telemetry health.
        }
        catch
        {
            // Best effort only. Do not surface network/telemetry failures in the game loop.
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _http.Dispose();
    }
}
