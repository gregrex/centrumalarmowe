using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Alarm112.Infrastructure.Relay;

/// <summary>
/// HTTP adapter for AI Relay. It deliberately does not log request/response bodies or
/// authorization headers. The API key is attached only to outbound server requests.
/// </summary>
public sealed class RelayClient(
    HttpClient httpClient,
    IOptions<RelayOptions> options,
    ILogger<RelayClient> logger) : IRelayClient
{
    private const long MaxFileBytes = 10 * 1024 * 1024;
    private const long MaxFilesBytes = 20 * 1024 * 1024;
    private const long MaxRequestBytes = 21 * 1024 * 1024;
    private const int MaxErrorBodyBytes = 16 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly RelayOptions _options = options.Value;

    public Task<JsonElement> GetCapabilitiesAsync(string capability, CancellationToken cancellationToken = default)
    {
        var path = capability.Trim().ToLowerInvariant() switch
        {
            "images" or "images/options" => "/api/v1/images/options",
            "tts" or "tts/capabilities" => "/api/v1/tts/capabilities",
            "video" or "video/capabilities" => "/api/v1/video/capabilities",
            "model3d" or "model3d/capabilities" => "/api/v1/model3d/capabilities",
            _ => throw new ArgumentException("Unsupported AI Relay capability.", nameof(capability))
        };

        return GetJsonAsync(path, cancellationToken);
    }

    public Task<RelayJobSubmission> SubmitJobAsync(
        RelayJobRequest request,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Prompt))
            throw new ArgumentException("Prompt is required.", nameof(request));
        ValidateFiles(request.Files);
        var key = NormalizeIdempotencyKey(idempotencyKey);

        return SendForSubmissionAsync(
            key,
            () => CreateMultipartJobRequest(request, key),
            cancellationToken);
    }

    public Task<RelayJobSubmission> SubmitImageAsync(
        RelayImageJobRequest request,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Prompt))
            throw new ArgumentException("Prompt is required.", nameof(request));
        if (request.Mode is not ("fast" or "quality"))
            throw new ArgumentException("Image mode must be fast or quality.", nameof(request));
        if (request.AspectRatio is not ("portrait" or "square" or "landscape"))
            throw new ArgumentException("Unsupported image aspect ratio.", nameof(request));

        var key = NormalizeIdempotencyKey(idempotencyKey);
        var payload = JsonSerializer.Serialize(new
        {
            prompt = request.Prompt,
            mode = request.Mode,
            aspectRatio = request.AspectRatio,
            enhancements = request.Enhancements,
            conversationId = request.ConversationId
        }, JsonOptions);
        return SendJsonSubmissionAsync("/api/v1/images", payload, key, cancellationToken);
    }

    public Task<RelayJobSubmission> SubmitTtsAsync(
        string prompt,
        string modelProfile,
        JsonElement ttsOptions,
        Guid? conversationId = null,
        bool noDataRetention = false,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(prompt) || string.IsNullOrWhiteSpace(modelProfile))
            throw new ArgumentException("TTS prompt and model profile are required.");
        return SubmitJobAsync(
            new RelayJobRequest(prompt, modelProfile, conversationId, noDataRetention, "tts", ttsOptions),
            idempotencyKey,
            cancellationToken);
    }

    public Task<RelayJobSubmission> SubmitVideoAsync(
        RelayVideoJobRequest request,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Prompt) || string.IsNullOrWhiteSpace(request.ModelProfile))
            throw new ArgumentException("Video prompt and model profile are required.", nameof(request));

        var key = NormalizeIdempotencyKey(idempotencyKey);
        var payload = JsonSerializer.Serialize(new
        {
            taskType = "video",
            modelProfile = request.ModelProfile,
            prompt = request.Prompt,
            videoOptions = request.VideoOptions,
            conversationId = request.ConversationId
        }, JsonOptions);
        return SendJsonSubmissionAsync("/api/v1/video", payload, key, cancellationToken);
    }

    public async Task SubmitVideoJobAsync(
        string jobId,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        ValidatePathSegment(jobId, nameof(jobId));
        var key = NormalizeIdempotencyKey(idempotencyKey);
        await SendForStatusAsync(
            key,
            () => CreateJsonRequest(HttpMethod.Post, $"/api/v1/jobs/{Uri.EscapeDataString(jobId)}/submit", "{}", key),
            cancellationToken);
    }

    public Task<RelayJobSubmission> SubmitModel3dAsync(
        RelayModel3dRequest request,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Image);
        ValidateFiles([request.Image]);
        var key = NormalizeIdempotencyKey(idempotencyKey);
        return SendForSubmissionAsync(
            key,
            () => CreateModel3dRequest(request, key),
            cancellationToken);
    }

    public Task<RelayJobResult> GetJobResultAsync(string jobId, CancellationToken cancellationToken = default)
    {
        ValidatePathSegment(jobId, nameof(jobId));
        return SendForResultAsync(
            () => CreateAuthenticatedRequest(HttpMethod.Get, $"/api/v1/jobs/{Uri.EscapeDataString(jobId)}/result"),
            cancellationToken);
    }

    public async Task<RelayJobResult> WaitForJobAsync(
        string jobId,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var effectiveTimeout = timeout ?? TimeSpan.FromSeconds(Math.Max(1, _options.PollTimeoutSeconds));
        if (effectiveTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(timeout));

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(effectiveTimeout);
        while (true)
        {
            var result = await GetJobResultAsync(jobId, timeoutCts.Token);
            if (IsTerminal(result.Status))
                return result;

            var delay = TimeSpan.FromSeconds(Math.Clamp(_options.PollIntervalSeconds, 1, 3));
            await Task.Delay(delay, timeoutCts.Token);
        }
    }

    public async Task<RelayArtifactDownload> OpenArtifactAsync(
        string jobId,
        string artifactId,
        CancellationToken cancellationToken = default)
    {
        ValidatePathSegment(jobId, nameof(jobId));
        ValidatePathSegment(artifactId, nameof(artifactId));
        return await OpenDownloadAsync(
            $"/api/v1/jobs/{Uri.EscapeDataString(jobId)}/artifacts/{Uri.EscapeDataString(artifactId)}",
            cancellationToken);
    }

    public Task<RelayArtifactDownload> OpenResultAudioAsync(
        string jobId,
        CancellationToken cancellationToken = default)
    {
        ValidatePathSegment(jobId, nameof(jobId));
        return OpenDownloadAsync($"/api/v1/jobs/{Uri.EscapeDataString(jobId)}/result/audio", cancellationToken);
    }

    private async Task<RelayArtifactDownload> OpenDownloadAsync(string path, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var response = await SendWithRetryAsync(
            () => CreateAuthenticatedRequest(HttpMethod.Get, path), idempotencyKey: null, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var exception = await CreateApiExceptionAsync(response, cancellationToken);
            response.Dispose();
            throw exception;
        }

        var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return new RelayArtifactDownload(response, stream);
    }

    private async Task<JsonElement> GetJsonAsync(string path, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        using var response = await SendWithRetryAsync(
            () => CreateAuthenticatedRequest(HttpMethod.Get, path), null, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw await CreateApiExceptionAsync(response, cancellationToken);
        return await ReadJsonAsync(response, cancellationToken);
    }

    private async Task<RelayJobSubmission> SendForSubmissionAsync(
        string idempotencyKey,
        Func<HttpRequestMessage> requestFactory,
        CancellationToken cancellationToken)
    {
        EnsureConfigured();
        using var response = await SendWithRetryAsync(requestFactory, idempotencyKey, cancellationToken);
        if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.Accepted))
            throw await CreateApiExceptionAsync(response, cancellationToken);

        var json = await ReadJsonAsync(response, cancellationToken);
        var jobId = GetString(json, "jobId") ?? GetString(json, "id");
        if (string.IsNullOrWhiteSpace(jobId))
            throw new RelayApiException((int)response.StatusCode, "missing_job_id");
        var status = GetString(json, "status") ?? GetString(json, "state") ??
                     (response.StatusCode == HttpStatusCode.Accepted ? "queued" : "completed");
        return new RelayJobSubmission(jobId, status, idempotencyKey, json);
    }

    private Task<RelayJobSubmission> SendJsonSubmissionAsync(
        string path,
        string payload,
        string idempotencyKey,
        CancellationToken cancellationToken) =>
        SendForSubmissionAsync(
            idempotencyKey,
            () => CreateJsonRequest(HttpMethod.Post, path, payload, idempotencyKey),
            cancellationToken);

    private async Task SendForStatusAsync(
        string idempotencyKey,
        Func<HttpRequestMessage> requestFactory,
        CancellationToken cancellationToken)
    {
        EnsureConfigured();
        using var response = await SendWithRetryAsync(requestFactory, idempotencyKey, cancellationToken);
        if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.Accepted or HttpStatusCode.NoContent))
            throw await CreateApiExceptionAsync(response, cancellationToken);
    }

    private async Task<RelayJobResult> SendForResultAsync(
        Func<HttpRequestMessage> requestFactory,
        CancellationToken cancellationToken)
    {
        EnsureConfigured();
        using var response = await SendWithRetryAsync(requestFactory, null, cancellationToken);
        if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.Accepted))
            throw await CreateApiExceptionAsync(response, cancellationToken);

        var json = await ReadJsonAsync(response, cancellationToken);
        var jobId = GetString(json, "jobId") ?? GetString(json, "id") ?? string.Empty;
        var status = GetString(json, "status") ?? GetString(json, "state") ??
                     (response.StatusCode == HttpStatusCode.Accepted ? "processing" : "completed");
        return new RelayJobResult(jobId, status, json, GetString(json, "errorCode"));
    }

    private async Task<HttpResponseMessage> SendWithRetryAsync(
        Func<HttpRequestMessage> requestFactory,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var retries = Math.Clamp(_options.MaxRetries, 0, 3);
        for (var attempt = 0; ; attempt++)
        {
            using var request = requestFactory();
            try
            {
                var response = await httpClient.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken);
                if (!IsRetryable(response.StatusCode) || attempt >= retries)
                    return response;

                response.Dispose();
                await Task.Delay(TimeSpan.FromMilliseconds(100 * (attempt + 1)), cancellationToken);
            }
            catch (HttpRequestException) when (attempt < retries)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100 * (attempt + 1)), cancellationToken);
            }
        }
    }

    private HttpRequestMessage CreateAuthenticatedRequest(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.TryAddWithoutValidation("X-Api-Key", _options.ApiKey);
        return request;
    }

    private HttpRequestMessage CreateJsonRequest(HttpMethod method, string path, string payload, string idempotencyKey)
    {
        var request = CreateAuthenticatedRequest(method, path);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        request.Content = new StringContent(payload, Encoding.UTF8, "application/json");
        return request;
    }

    private HttpRequestMessage CreateMultipartJobRequest(RelayJobRequest input, string idempotencyKey)
    {
        var request = CreateAuthenticatedRequest(HttpMethod.Post, "/api/v1/jobs");
        request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        var form = new MultipartFormDataContent();
        form.Add(new StringContent(input.ModelProfile), "modelProfile");
        form.Add(new StringContent(input.Prompt), "prompt");
        form.Add(new StringContent(input.NoDataRetention ? "true" : "false"), "noDataRetention");
        if (input.ConversationId is { } conversationId)
            form.Add(new StringContent(conversationId.ToString()), "conversationId");
        if (!string.IsNullOrWhiteSpace(input.TaskType))
            form.Add(new StringContent(input.TaskType), "taskType");
        if (input.TtsOptions is { } ttsOptions)
            form.Add(new StringContent(JsonSerializer.Serialize(ttsOptions, JsonOptions)), "ttsOptions");

        var quota = new UploadQuota(MaxFilesBytes);
        foreach (var file in input.Files ?? [])
        {
            var stream = new QuotaReadStream(file.OpenRead(), quota, MaxFileBytes);
            var content = new StreamContent(stream);
            content.Headers.ContentType = new MediaTypeHeaderValue(file.ContentType);
            form.Add(content, "files", file.FileName);
        }

        request.Content = form;
        return request;
    }

    private HttpRequestMessage CreateModel3dRequest(RelayModel3dRequest input, string idempotencyKey)
    {
        var request = CreateAuthenticatedRequest(HttpMethod.Post, "/api/v1/model3d");
        request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        var form = new MultipartFormDataContent
        {
            { new StringContent(JsonSerializer.Serialize(input.Payload, JsonOptions)), "payload" }
        };
        var stream = new QuotaReadStream(input.Image.OpenRead(), new UploadQuota(MaxFilesBytes), MaxFileBytes);
        var content = new StreamContent(stream);
        content.Headers.ContentType = new MediaTypeHeaderValue(input.Image.ContentType);
        form.Add(content, "image", input.Image.FileName);
        request.Content = form;
        return request;
    }

    private void EnsureConfigured()
    {
        if (!_options.IsConfigured)
        {
            logger.LogDebug("AI Relay request skipped because the backend integration is not configured.");
            throw new RelayNotConfiguredException();
        }
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return document.RootElement.Clone();
    }

    private static async Task<RelayApiException> CreateApiExceptionAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        string? errorCode = null;
        try
        {
            using var limited = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(
                new LimitedReadStream(limited, MaxErrorBodyBytes),
                cancellationToken: cancellationToken);
            errorCode = GetString(document.RootElement, "errorCode") ?? GetString(document.RootElement, "code");
        }
        catch (JsonException)
        {
            // Do not expose or log arbitrary provider response bodies.
        }
        catch (IOException)
        {
            // The bounded read intentionally stops at the error-body limit.
        }
        return new RelayApiException((int)response.StatusCode, errorCode);
    }

    private static string? GetString(JsonElement element, string property)
    {
        return element.ValueKind == JsonValueKind.Object &&
               element.TryGetProperty(property, out var value) &&
               value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static bool IsRetryable(HttpStatusCode statusCode) =>
        statusCode == HttpStatusCode.TooManyRequests || (int)statusCode >= 500;

    private static bool IsTerminal(string status) => status.ToLowerInvariant() switch
    {
        "completed" or "complete" or "failed" or "failedpermanent" or "cancelled" or "canceled" => true,
        _ => false
    };

    private static string NormalizeIdempotencyKey(string? key) =>
        Guid.TryParse(key, out var parsed) ? parsed.ToString() : Guid.NewGuid().ToString();

    private static void ValidatePathSegment(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Contains('/') || value.Contains('\\') || value.Length > 256)
            throw new ArgumentException("Invalid identifier.", parameterName);
    }

    private static void ValidateFiles(IReadOnlyCollection<RelayUploadFile>? files)
    {
        if (files is null or { Count: 0 }) return;
        if (files.Count > 5) throw new ArgumentException("A maximum of five files is supported.", nameof(files));
        long knownTotal = 0;
        foreach (var file in files)
        {
            if (string.IsNullOrWhiteSpace(file.FileName) || file.FileName.Length > 255)
                throw new ArgumentException("File name is invalid.", nameof(files));
            if (string.IsNullOrWhiteSpace(file.ContentType))
                throw new ArgumentException("File content type is required.", nameof(files));
            using var stream = file.OpenRead();
            if (stream is null) throw new ArgumentException("File stream is unavailable.", nameof(files));
            if (stream.CanSeek && stream.Length - stream.Position > MaxFileBytes)
                throw new ArgumentException("A file exceeds the 10 MB limit.", nameof(files));
            if (stream.CanSeek) knownTotal += stream.Length - stream.Position;
        }
        if (knownTotal > MaxFilesBytes || knownTotal > MaxRequestBytes)
            throw new ArgumentException("The upload exceeds the total size limit.", nameof(files));
    }

    private sealed class UploadQuota(long maximum)
    {
        private long _remaining = maximum;
        public bool TryConsume(long count)
        {
            if (count <= 0) return true;
            lock (this)
            {
                if (count > _remaining) return false;
                _remaining -= count;
                return true;
            }
        }
    }

    private sealed class QuotaReadStream(Stream inner, UploadQuota quota, long fileMaximum) : Stream
    {
        private long _remaining = fileMaximum;
        private bool _checkedEnd;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => throw new NotSupportedException();
        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_remaining == 0)
                return VerifyEnd();
            var requested = (int)Math.Min(count, _remaining);
            var read = inner.Read(buffer, offset, requested);
            Consume(read);
            return read;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_remaining == 0)
                return VerifyEnd();
            var requested = buffer.Length > _remaining ? buffer[..(int)_remaining] : buffer;
            var read = await inner.ReadAsync(requested, cancellationToken);
            Consume(read);
            return read;
        }

        private int VerifyEnd()
        {
            if (_checkedEnd) return 0;
            _checkedEnd = true;
            if (inner.ReadByte() != -1)
                throw new IOException("AI Relay upload exceeds the configured size limit.");
            return 0;
        }

        private void Consume(int count)
        {
            if (count <= 0) return;
            _remaining -= count;
            if (!quota.TryConsume(count))
                throw new IOException("AI Relay upload exceeds the configured total size limit.");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) inner.Dispose();
            base.Dispose(disposing);
        }
    }

    private sealed class LimitedReadStream(Stream inner, long maximum) : Stream
    {
        private long _remaining = maximum;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => throw new NotSupportedException();
        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_remaining == 0) throw new IOException("response body limit exceeded");
            var read = inner.Read(buffer, offset, (int)Math.Min(count, _remaining));
            _remaining -= read;
            return read;
        }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_remaining == 0) throw new IOException("response body limit exceeded");
            var requested = buffer.Length > _remaining ? buffer[..(int)_remaining] : buffer;
            var read = await inner.ReadAsync(requested, cancellationToken);
            _remaining -= read;
            return read;
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) inner.Dispose();
            base.Dispose(disposing);
        }
    }
}
