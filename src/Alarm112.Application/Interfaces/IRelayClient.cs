using System.Text.Json;
using Alarm112.Application.Models;

namespace Alarm112.Application.Interfaces;

/// <summary>
/// Bezpieczny backendowy adapter AI Relay. Klucz API nigdy nie jest przekazywany do UI.
/// </summary>
public interface IRelayClient
{
    Task<JsonElement> GetCapabilitiesAsync(string capability, CancellationToken cancellationToken = default);

    Task<RelayJobSubmission> SubmitJobAsync(
        RelayJobRequest request,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default);

    Task<RelayJobSubmission> SubmitImageAsync(
        RelayImageJobRequest request,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default);

    Task<RelayJobSubmission> SubmitTtsAsync(
        string prompt,
        string modelProfile,
        JsonElement ttsOptions,
        Guid? conversationId = null,
        bool noDataRetention = false,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default);

    Task<RelayJobSubmission> SubmitVideoAsync(
        RelayVideoJobRequest request,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default);

    Task SubmitVideoJobAsync(
        string jobId,
        string idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<RelayJobSubmission> SubmitModel3dAsync(
        RelayModel3dRequest request,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default);

    Task<RelayJobResult> GetJobResultAsync(
        string jobId,
        CancellationToken cancellationToken = default);

    Task<RelayJobResult> WaitForJobAsync(
        string jobId,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default);

    Task<RelayArtifactDownload> OpenArtifactAsync(
        string jobId,
        string artifactId,
        CancellationToken cancellationToken = default);

    Task<RelayArtifactDownload> OpenResultAudioAsync(
        string jobId,
        CancellationToken cancellationToken = default);
}

public sealed class RelayApiException(int statusCode, string? errorCode)
    : Exception($"AI Relay request failed with HTTP {statusCode}{(string.IsNullOrWhiteSpace(errorCode) ? string.Empty : $" ({errorCode})")}.")
{
    public int StatusCode { get; } = statusCode;
    public string? ErrorCode { get; } = errorCode;
}

public sealed class RelayNotConfiguredException()
    : InvalidOperationException("AI Relay is not configured. Set RELAY_API_KEY outside the repository.");
