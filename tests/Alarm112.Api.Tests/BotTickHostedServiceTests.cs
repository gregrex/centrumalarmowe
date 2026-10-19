using Alarm112.Application.Interfaces;
using Alarm112.Application.Services;
using Alarm112.Contracts;
using Microsoft.Extensions.Logging.Abstractions;

namespace Alarm112.Api.Tests;

public sealed class BotTickHostedServiceTests
{
    [Fact]
    public async Task StoreFailure_SkipsTickAndKeepsHostedServiceAlive()
    {
        var store = new FailingSessionStore();
        var service = new BotTickHostedService(store, new NoopBotDirector(), new NoopLockService(),
            NullLogger<BotTickHostedService>.Instance);

        await service.StartAsync(CancellationToken.None);
        await Task.Delay(TimeSpan.FromSeconds(5.5));

        Assert.True(store.ReadAttempts >= 1);
        Assert.False(service.ExecuteTask!.IsFaulted);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await service.StopAsync(timeout.Token);
    }

    private sealed class FailingSessionStore : ISessionStore
    {
        private int _readAttempts;
        public int ReadAttempts => Volatile.Read(ref _readAttempts);
        public SessionSnapshotDto? TryGet(string sessionId) => throw new NotSupportedException();
        public SessionSnapshotDto GetOrAdd(string sessionId, Func<string, SessionSnapshotDto> factory) => throw new NotSupportedException();
        public void Save(SessionSnapshotDto snapshot) => throw new NotSupportedException();
        public IReadOnlyList<string> GetActiveSessionIds()
        {
            Interlocked.Increment(ref _readAttempts);
            throw new InvalidOperationException("database unavailable");
        }
        public bool Remove(string sessionId) => throw new NotSupportedException();
    }

    private sealed class NoopBotDirector : IBotDirector
    {
        public Task ExecuteBotTickAsync(string sessionId, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class NoopLockService : IDistributedLockService
    {
        public Task<IAsyncDisposable?> TryAcquireAsync(string key, TimeSpan ttl, CancellationToken cancellationToken) =>
            Task.FromResult<IAsyncDisposable?>(NoopAsyncDisposable.Instance);

        public Task<IAsyncDisposable> AcquireAsync(string key, TimeSpan ttl, TimeSpan timeout, CancellationToken cancellationToken) =>
            Task.FromResult<IAsyncDisposable>(NoopAsyncDisposable.Instance);
    }

    private sealed class NoopAsyncDisposable : IAsyncDisposable
    {
        public static NoopAsyncDisposable Instance { get; } = new();
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
