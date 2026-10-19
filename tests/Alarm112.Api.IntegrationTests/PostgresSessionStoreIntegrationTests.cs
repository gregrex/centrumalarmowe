using Alarm112.Contracts;
using Alarm112.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace Alarm112.Api.IntegrationTests;

public sealed class PostgresSessionStoreIntegrationTests
{
    [Fact]
    public async Task ConcurrentGetOrAddAndCrossInstanceReads_UsePostgresAsAuthority()
    {
        var connectionString = Environment.GetEnvironmentVariable("ALARM112_TEST_POSTGRES");
        Assert.False(string.IsNullOrWhiteSpace(connectionString),
            "ALARM112_TEST_POSTGRES must point at an isolated PostgreSQL integration database.");

        var sessionId = $"it-{Guid.NewGuid():N}";
        var factoryCalls = 0;
        var readyCount = 0;
        var allReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stores = Enumerable.Range(0, 8)
            .Select(_ => new PostgresSessionStore(connectionString!, NullLogger<PostgresSessionStore>.Instance))
            .ToArray();

        try
        {
            Assert.All(stores, store => Assert.True(store.CanConnect(out _)));

            var tasks = stores.Select(async store =>
            {
                if (Interlocked.Increment(ref readyCount) == stores.Length)
                    allReady.TrySetResult();
                await startGate.Task;
                return await Task.Run(() => store.GetOrAdd(sessionId, id =>
                {
                    Interlocked.Increment(ref factoryCalls);
                    Thread.Sleep(100);
                    return CreateSnapshot(id, "creator-won");
                }));
            }).ToArray();
            await allReady.Task.WaitAsync(TimeSpan.FromSeconds(10));
            startGate.TrySetResult();
            var results = await Task.WhenAll(tasks);

            Assert.Equal(1, factoryCalls);
            Assert.All(results, result => Assert.Equal("creator-won", result.SessionCode));

            stores[0].Save(results[0] with { State = "Recovery", SessionCode = "latest-from-node-0" });
            var readFromAnotherNode = stores[1].TryGet(sessionId);
            Assert.NotNull(readFromAnotherNode);
            Assert.Equal("Recovery", readFromAnotherNode.State);
            Assert.Equal("latest-from-node-0", readFromAnotherNode.SessionCode);
        }
        finally
        {
            stores[0].Remove(sessionId);
            foreach (var store in stores)
                store.Dispose();
        }
    }

    private static SessionSnapshotDto CreateSnapshot(string sessionId, string code) =>
        new(sessionId, code, "Active", [], [], [], []);
}
