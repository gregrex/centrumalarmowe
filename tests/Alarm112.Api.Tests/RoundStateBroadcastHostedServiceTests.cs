using Alarm112.Api.Services;
using Alarm112.Application.Interfaces;
using Alarm112.Contracts;
using Microsoft.Extensions.Logging.Abstractions;

namespace Alarm112.Api.Tests;

public sealed class RoundStateBroadcastHostedServiceTests
{
    [Fact]
    public async Task OnlyActiveSessionsReceiveBroadcast()
    {
        var store = new StubSessionStore(
            new[] { "s-active", "s-lobby", "s-missing" },
            id => id switch
            {
                "s-active" => Snapshot("s-active", "Active"),
                "s-lobby" => Snapshot("s-lobby", "Lobby"),
                _ => null
            });
        var service = CreateService(new StubRoundRuntime(""), store);

        var sent = new List<string>();
        var count = await service.BroadcastAsync(
            (sessionId, _, _) => { sent.Add(sessionId); return Task.CompletedTask; },
            CancellationToken.None);

        Assert.Equal(1, count);
        Assert.Equal(new[] { "s-active" }, sent);
    }

    [Fact]
    public async Task SessionFailureIsIsolatedAndLoopContinues()
    {
        var store = new StubSessionStore(
            new[] { "s-ok", "s-boom" },
            id => Snapshot(id, "Active"));
        var service = CreateService(new StubRoundRuntime("s-boom"), store);

        var sent = new List<string>();
        var count = await service.BroadcastAsync(
            (sessionId, _, _) => { sent.Add(sessionId); return Task.CompletedTask; },
            CancellationToken.None);

        Assert.Equal(1, count);
        Assert.Equal(new[] { "s-ok" }, sent);
    }

    [Fact]
    public async Task StoreUnavailableSkipsTickWithoutThrowing()
    {
        var store = new StubSessionStore(Array.Empty<string>(), _ => null) { FailOnList = true };
        var service = CreateService(new StubRoundRuntime(""), store);

        var sent = new List<string>();
        var count = await service.BroadcastAsync(
            (sessionId, _, _) => { sent.Add(sessionId); return Task.CompletedTask; },
            CancellationToken.None);

        Assert.Equal(0, count);
        Assert.Empty(sent);
    }

    [Fact]
    public async Task AnotherNodeHoldingLeaderLockSkipsBroadcast()
    {
        var store = new StubSessionStore(new[] { "s-active" }, id => Snapshot(id, "Active"));
        var locks = new FakeLockService();
        var service = CreateService(new StubRoundRuntime(""), store, locks);

        var sent = new List<string>();
        var count = await service.WithLeaderLockAsync(
            token => service.BroadcastAsync(
                (sessionId, _, _) => { sent.Add(sessionId); return Task.CompletedTask; },
                token),
            CancellationToken.None);

        Assert.Equal(0, count);
        Assert.Empty(sent);
        Assert.Equal(1, locks.Attempts);
        Assert.Equal(0, locks.Releases);
    }

    [Fact]
    public async Task LeaderBroadcastsAndReleasesLeaderLock()
    {
        var store = new StubSessionStore(new[] { "s-active" }, id => Snapshot(id, "Active"));
        var locks = new FakeLockService { GrantsLock = true };
        var service = CreateService(new StubRoundRuntime(""), store, locks);

        var sent = new List<string>();
        var count = await service.WithLeaderLockAsync(
            token => service.BroadcastAsync(
                (sessionId, _, _) => { sent.Add(sessionId); return Task.CompletedTask; },
                token),
            CancellationToken.None);

        Assert.Equal(1, count);
        Assert.Equal(new[] { "s-active" }, sent);
        Assert.Equal(1, locks.Releases);
    }

    [Fact]
    public async Task LeaderLockFailureSkipsTickWithoutThrowing()
    {
        var store = new StubSessionStore(new[] { "s-active" }, id => Snapshot(id, "Active"));
        var locks = new FakeLockService { ThrowOnAcquire = true };
        var service = CreateService(new StubRoundRuntime(""), store, locks);

        var sent = new List<string>();
        var count = await service.WithLeaderLockAsync(
            token => service.BroadcastAsync(
                (sessionId, _, _) => { sent.Add(sessionId); return Task.CompletedTask; },
                token),
            CancellationToken.None);

        Assert.Equal(0, count);
        Assert.Empty(sent);
        Assert.Equal(0, locks.Releases);
    }

    private static RoundStateBroadcastHostedService CreateService(
        IRoundRuntimeService runtime, ISessionStore store, IDistributedLockService? lockService = null) =>
        new(runtime, store, null!, NullLogger<RoundStateBroadcastHostedService>.Instance, lockService);

    private static SessionSnapshotDto Snapshot(string sessionId, string state) =>
        new(sessionId, "CODE-" + sessionId, state,
            Array.Empty<RoleSlotDto>(), Array.Empty<IncidentDto>(),
            Array.Empty<DispatchUnitDto>(), Array.Empty<HudAlertDto>());

    private sealed class StubSessionStore : ISessionStore
    {
        private readonly IReadOnlyList<string> _ids;
        private readonly Func<string, SessionSnapshotDto?> _tryGet;

        public StubSessionStore(IReadOnlyList<string> ids, Func<string, SessionSnapshotDto?> tryGet)
        {
            _ids = ids;
            _tryGet = tryGet;
        }

        public bool FailOnList { get; init; }

        public SessionSnapshotDto? TryGet(string sessionId) => _tryGet(sessionId);
        public SessionSnapshotDto GetOrAdd(string sessionId, Func<string, SessionSnapshotDto> factory) => factory(sessionId);
        public void Save(SessionSnapshotDto snapshot) { }
        public IReadOnlyList<string> GetActiveSessionIds() =>
            FailOnList ? throw new InvalidOperationException("session store unavailable") : _ids;
        public bool Remove(string sessionId) => false;
    }

    private sealed class StubRoundRuntime : IRoundRuntimeService
    {
        private readonly string _throwFor;

        public StubRoundRuntime(string throwFor)
        {
            _throwFor = throwFor;
        }

        public Task<RoundStateDto> GetRoundStateAsync(string sessionId, CancellationToken cancellationToken)
        {
            if (sessionId == _throwFor)
                throw new InvalidOperationException("round runtime failed");
            RoundStateDto dto = new(sessionId, "round.test", 0, 0, "dispatch-window", 0, 0, 0, 0, Array.Empty<RolePanelStateDto>());
            return Task.FromResult(dto);
        }

        public Task<RouteOverlayDto> GetRouteOverlayAsync(string sessionId, string incidentId, string unitId, CancellationToken cancellationToken)
            => throw new NotSupportedException();
        public Task<IReadOnlyCollection<IncidentDeltaDto>> GetLiveDeltasAsync(string sessionId, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyCollection<IncidentDeltaDto>>(Array.Empty<IncidentDeltaDto>());
        public Task<IReadOnlyCollection<UnitRuntimeDto>> GetUnitsRuntimeAsync(string sessionId, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyCollection<UnitRuntimeDto>>(Array.Empty<UnitRuntimeDto>());
    }

    private sealed class FakeLockService : IDistributedLockService
    {
        public bool GrantsLock { get; init; }
        public bool ThrowOnAcquire { get; init; }
        public int Attempts { get; private set; }
        public int Releases { get; private set; }

        public Task<IAsyncDisposable?> TryAcquireAsync(string key, TimeSpan ttl, CancellationToken cancellationToken)
        {
            Attempts++;
            if (ThrowOnAcquire)
                throw new InvalidOperationException("lock backend unavailable");
            if (!GrantsLock)
                return Task.FromResult<IAsyncDisposable?>(null);
            return Task.FromResult<IAsyncDisposable?>(new FakeReleaser(() => Releases++));
        }

        public Task<IAsyncDisposable> AcquireAsync(string key, TimeSpan ttl, TimeSpan timeout, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakeReleaser(Action onDispose) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            onDispose();
            return ValueTask.CompletedTask;
        }
    }
}
