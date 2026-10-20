using Alarm112.Application.Models;
using Alarm112.Application.Services;
using Alarm112.Contracts;
using Alarm112.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace Alarm112.Api.Tests;

public sealed class TelemetryRetentionServiceTests
{
    [Fact]
    public async Task PurgeExpiredAsync_RemovesOnlyEventsOlderThanConfiguredPeriod()
    {
        var now = new DateTimeOffset(2026, 10, 20, 12, 0, 0, TimeSpan.Zero);
        var clock = new FixedTimeProvider(now);
        var store = new InMemoryTelemetryStore();
        await store.AppendAsync(CreateRecord("old", now.AddDays(-31)));
        await store.AppendAsync(CreateRecord("cutoff", now.AddDays(-30)));
        await store.AppendAsync(CreateRecord("recent", now.AddDays(-1)));
        var retention = new TelemetryRetentionService(store, new TelemetryRetentionOptions(30), clock);

        var removed = await retention.PurgeExpiredAsync();
        var remaining = await store.GetSinceAsync(DateTimeOffset.MinValue, now, 10);

        Assert.Equal(1, removed);
        Assert.Equal(new[] { "cutoff", "recent" }, remaining.Select(item => item.Id).OrderBy(id => id));
    }

    [Fact]
    public async Task DisabledRetention_DoesNotPersistTelemetryOrDeleteExistingRows()
    {
        var now = new DateTimeOffset(2026, 10, 20, 12, 0, 0, TimeSpan.Zero);
        var clock = new FixedTimeProvider(now);
        var store = new InMemoryTelemetryStore();
        await store.AppendAsync(CreateRecord("existing", now.AddDays(-365)));
        var retention = new TelemetryRetentionService(store, new TelemetryRetentionOptions(0), clock);
        var feedback = new LiveOpsFeedbackService(new InMemoryLiveOpsFeedbackStore(), clock);
        var telemetry = new TelemetryService(store, feedback, retention, clock, NullLogger<TelemetryService>.Instance);

        var cleanupCount = await retention.PurgeExpiredAsync();
        var accepted = await telemetry.IngestAsync(new TelemetryEventRequestDto(
            "web.session.started", null, null, null, "web", "start", true, null, "test", null, true));
        var events = await store.GetSinceAsync(DateTimeOffset.MinValue, now, 10);

        Assert.False(retention.IsEnabled);
        Assert.Equal(0, cleanupCount);
        Assert.False(accepted.Accepted);
        Assert.Contains("retention period", accepted.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(events);
        Assert.Equal("existing", events[0].Id);
    }

    private static TelemetryEventRecord CreateRecord(string id, DateTimeOffset createdAt) => new(
        id, "web.session.started", null, null, null, "web", "start", true, null, "test", null, true, createdAt);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
