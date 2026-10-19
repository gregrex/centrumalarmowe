using System.Net;
using System.Text;
using System.Text.Json;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Alarm112.Infrastructure.Relay;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Alarm112.Api.Tests;

public sealed class RelayClientTests
{
    [Fact]
    public async Task SubmitJob_UsesMultipartAndKeepsIdempotencyKeyAcrossTransientRetry()
    {
        var attempts = 0;
        var keys = new List<string?>();
        var handler = new StubHandler(async request =>
        {
            keys.Add(request.Headers.GetValues("Idempotency-Key").Single());
            _ = await request.Content!.ReadAsStringAsync();
            attempts++;
            return attempts == 1
                ? JsonResponse(HttpStatusCode.ServiceUnavailable, "{\"errorCode\":\"busy\"}")
                : JsonResponse(HttpStatusCode.Accepted, "{\"jobId\":\"job-1\",\"status\":\"queued\"}");
        });
        var client = CreateClient(handler, maxRetries: 1);
        var key = Guid.NewGuid().ToString();

        var result = await client.SubmitJobAsync(
            new RelayJobRequest("Nie zapisuj tego promptu", NoDataRetention: true), key);

        Assert.Equal("job-1", result.JobId);
        Assert.Equal(key, result.IdempotencyKey);
        Assert.Equal(new[] { key, key }, keys);
        Assert.Equal(2, attempts);
        Assert.Contains("noDataRetention", handler.RequestBodies[0]);
        Assert.Contains("true", handler.RequestBodies[0]);
        Assert.Contains("modelProfile", handler.RequestBodies[0]);
    }

    [Fact]
    public async Task WaitForJob_Maps202ToProcessingAndStopsAt200()
    {
        var calls = 0;
        var handler = new StubHandler(_ =>
        {
            calls++;
            return Task.FromResult(calls == 1
                ? JsonResponse(HttpStatusCode.Accepted, "{\"jobId\":\"job-2\",\"status\":\"processing\"}")
                : JsonResponse(HttpStatusCode.OK, "{\"jobId\":\"job-2\",\"status\":\"completed\",\"result\":\"ok\"}"));
        });
        var client = CreateClient(handler, pollIntervalSeconds: 1);

        var result = await client.WaitForJobAsync("job-2", TimeSpan.FromSeconds(4));

        Assert.Equal("completed", result.Status);
        Assert.Equal(2, calls);
        Assert.Equal("ok", result.Response.GetProperty("result").GetString());
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "forbidden")]
    [InlineData(HttpStatusCode.NotFound, "missing")]
    [InlineData(HttpStatusCode.Gone, "expired")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "unavailable")]
    public async Task ProviderErrorsExposeOnlyStatusAndErrorCode(HttpStatusCode status, string code)
    {
        var handler = new StubHandler(_ => Task.FromResult(
            JsonResponse(status, $"{{\"errorCode\":\"{code}\",\"prompt\":\"must not be exposed\"}}")));
        var client = CreateClient(handler, maxRetries: 0);

        var exception = await Assert.ThrowsAsync<RelayApiException>(() => client.GetJobResultAsync("job-3"));

        Assert.Equal((int)status, exception.StatusCode);
        Assert.Equal(code, exception.ErrorCode);
        Assert.DoesNotContain("must not be exposed", exception.Message);
        Assert.DoesNotContain("X-Api-Key", exception.Message);
    }

    [Fact]
    public async Task ArtifactIsReturnedAsStreamAndJsonImageRequestUsesSameKey()
    {
        var paths = new List<string>();
        var handler = new StubHandler(async request =>
        {
            paths.Add(request.RequestUri!.AbsolutePath);
            if (request.RequestUri.AbsolutePath.Contains("artifacts", StringComparison.Ordinal))
                return JsonResponse(HttpStatusCode.OK, "streamed artifact");
            return JsonResponse(HttpStatusCode.Accepted, "{\"jobId\":\"image-1\"}");
        });
        var client = CreateClient(handler);

        var image = await client.SubmitImageAsync(new RelayImageJobRequest("ratunkowa ilustracja", "fast", "square"));
        await using var artifact = await client.OpenArtifactAsync(image.JobId, "artifact-1");
        using var reader = new StreamReader(artifact.Content, Encoding.UTF8);

        Assert.Equal("streamed artifact", await reader.ReadToEndAsync());
        Assert.Contains("/api/v1/images", paths);
        Assert.Contains("/api/v1/jobs/image-1/artifacts/artifact-1", paths);

        await using var audio = await client.OpenResultAudioAsync(image.JobId);
        Assert.Contains("/api/v1/jobs/image-1/result/audio", paths);
    }

    [Fact]
    public async Task MissingApiKeyFailsClosedBeforeAnyNetworkCall()
    {
        var handler = new StubHandler(_ => throw new InvalidOperationException("network should not be called"));
        var client = CreateClient(handler, apiKey: null);

        await Assert.ThrowsAsync<RelayNotConfiguredException>(() => client.GetCapabilitiesAsync("video"));
        Assert.Empty(handler.RequestBodies);
    }

    private static RelayClient CreateClient(
        StubHandler handler,
        string? apiKey = "relay-test-secret",
        int maxRetries = 0,
        int pollIntervalSeconds = 2)
    {
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://relay.test") };
        var options = Options.Create(new RelayOptions
        {
            BaseUrl = "https://relay.test",
            ApiKey = apiKey,
            MaxRetries = maxRetries,
            PollIntervalSeconds = pollIntervalSeconds,
            PollTimeoutSeconds = 4
        });
        return new RelayClient(httpClient, options, NullLogger<RelayClient>.Instance);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, string body)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
    }

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        public List<string> RequestBodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Content is not null)
                RequestBodies.Add(await request.Content.ReadAsStringAsync(cancellationToken));
            return await responder(request);
        }
    }
}
