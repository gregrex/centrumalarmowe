using System.Text.Json;

namespace Alarm112.Application.Models;

/// <summary>Plik przesyłany do AI Relay. Odczyt jest otwierany ponownie przy retry.</summary>
public sealed record RelayUploadFile(
    string FileName,
    string ContentType,
    Func<Stream> OpenRead);

/// <summary>Żądanie tekstowego/TTS zadania multipart.</summary>
public sealed record RelayJobRequest(
    string Prompt,
    string ModelProfile = "llama3.2",
    Guid? ConversationId = null,
    bool NoDataRetention = false,
    string? TaskType = null,
    JsonElement? TtsOptions = null,
    IReadOnlyCollection<RelayUploadFile>? Files = null);

public sealed record RelayImageJobRequest(
    string Prompt,
    string Mode,
    string AspectRatio,
    JsonElement? Enhancements = null,
    Guid? ConversationId = null);

public sealed record RelayVideoJobRequest(
    string Prompt,
    string ModelProfile,
    JsonElement? VideoOptions = null,
    Guid? ConversationId = null);

public sealed record RelayModel3dRequest(
    JsonElement Payload,
    RelayUploadFile Image);

public sealed record RelayJobSubmission(
    string JobId,
    string Status,
    string IdempotencyKey,
    JsonElement Response);

public sealed record RelayJobResult(
    string JobId,
    string Status,
    JsonElement Response,
    string? ErrorCode = null);

/// <summary>Strumieniowy artefakt. DisposeAsync zwalnia odpowiedź HTTP i połączenie.</summary>
public sealed class RelayArtifactDownload(
    HttpResponseMessage response,
    Stream content) : IAsyncDisposable
{
    public Stream Content { get; } = content;
    public string? ContentType => response.Content.Headers.ContentType?.MediaType;
    public long? ContentLength => response.Content.Headers.ContentLength;

    public async ValueTask DisposeAsync()
    {
        await Content.DisposeAsync();
        response.Dispose();
    }
}
