using Alarm112.Application.Models;
using Alarm112.Infrastructure.Persistence;
using Npgsql;

namespace Alarm112.Api.IntegrationTests;

public sealed class PostgresTelemetryStoreIntegrationTests
{
    [Fact]
    public async Task DeleteBeforeAsync_RemovesExpiredTelemetryAndKeepsRecentEvents()
    {
        var connectionString = Environment.GetEnvironmentVariable("ALARM112_TEST_POSTGRES");
        Assert.False(string.IsNullOrWhiteSpace(connectionString),
            "ALARM112_TEST_POSTGRES must point at an isolated PostgreSQL integration database.");

        var now = DateTimeOffset.UtcNow;
        var cutoff = now.AddMinutes(-10);
        var expiredId = Guid.NewGuid().ToString();
        var boundaryId = Guid.NewGuid().ToString();
        var recentId = Guid.NewGuid().ToString();
        await EnsureSchemaAsync(connectionString!);

        using var store = new PostgresTelemetryStore(connectionString!);
        try
        {
            await store.AppendAsync(CreateRecord(expiredId, cutoff.AddMilliseconds(-1)));
            await store.AppendAsync(CreateRecord(boundaryId, cutoff));
            await store.AppendAsync(CreateRecord(recentId, now));

            var removed = await store.DeleteBeforeAsync(cutoff);
            var remaining = await store.GetSinceAsync(cutoff.AddDays(-1), now.AddMinutes(1), 100);
            var remainingIds = remaining.Select(item => item.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

            Assert.True(removed >= 1);
            Assert.DoesNotContain(expiredId, remainingIds);
            Assert.Contains(boundaryId, remainingIds);
            Assert.Contains(recentId, remainingIds);
        }
        finally
        {
            await using var dataSource = NpgsqlDataSource.Create(connectionString!);
            await using var command = dataSource.CreateCommand(
                "delete from telemetry_event_log where id = any(@ids)");
            command.Parameters.AddWithValue("ids", new[]
            {
                Guid.Parse(expiredId), Guid.Parse(boundaryId), Guid.Parse(recentId)
            });
            await command.ExecuteNonQueryAsync();
        }
    }

    private static TelemetryEventRecord CreateRecord(string id, DateTimeOffset createdAtUtc) => new(
        id, "integration.retention.test", null, null, null, "integration", "retention", true,
        null, "integration-test", null, true, createdAtUtc);

    private static async Task EnsureSchemaAsync(string connectionString)
    {
        var root = FindSolutionRoot();
        var migration = await File.ReadAllTextAsync(Path.Combine(root, "db", "schema", "025_telemetry_liveops.sql"));
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand(migration);
        await command.ExecuteNonQueryAsync();
    }

    private static string FindSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Alarm112.sln")))
            directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("Could not locate Alarm112.sln.");
    }
}
