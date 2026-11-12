using Alarm112.Api.Services;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Services;
using Alarm112.Contracts;
using Alarm112.Infrastructure.Cache;
using Alarm112.Infrastructure.Networking;
using Alarm112.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace Alarm112.Api.Tests;

public sealed class ExpiredActionSweepHostedServiceTests
{
    [Fact]
    public async Task ActiveSession_AnnouncesExpiredOnce_AndDeduplicates()
    {
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var store = ActiveStore("s-active");
        var coordinator = new SharedActionCoordinator(
            clock, new InMemoryConnectionRegistry(), store, new InMemorySharedActionStateStore());
        await coordinator.SubmitAsync("s-active",
            Action("sa-x", "inc.fire.001", "shared.escalate.major-incident", "CallOperator",
                new[] { "CallOperator", "Dispatcher" }, timeoutSeconds: 5), CancellationToken.None);

        var service = CreateService(coordinator, store);
        var sent = new List<SharedActionQueueItemDto>();
        Task Send(string _, SharedActionQueueItemDto item, CancellationToken __)
        {
            sent.Add(item);
            return Task.CompletedTask;
        }

        // przed uplywem timeoutu akcja jest pending - nic nie jest ogłaszane
        Assert.Equal(0, await service.AnnounceExpiredAsync(Send, CancellationToken.None));

        clock.now = clock.now.AddSeconds(6);
        Assert.Equal(1, await service.AnnounceExpiredAsync(Send, CancellationToken.None));
        Assert.Single(sent);
        Assert.Equal("sa-x", sent[0].SharedActionId);

        // dedup: kolejne ticki nie powtarzaja tego samego expired
        Assert.Equal(0, await service.AnnounceExpiredAsync(Send, CancellationToken.None));
        Assert.Equal(0, await service.AnnounceExpiredAsync(Send, CancellationToken.None));
        Assert.Single(sent);
    }

    [Fact]
    public async Task InactiveSessionIsSkipped()
    {
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var store = new InMemorySessionStore();
        store.Save(Snapshot("s-lobby", "Lobby"));
        var coordinator = new SharedActionCoordinator(
            clock, new InMemoryConnectionRegistry(), store, new InMemorySharedActionStateStore());

        var service = CreateService(coordinator, store);
        var sent = new List<SharedActionQueueItemDto>();
        var count = await service.AnnounceExpiredAsync(
            (sid, item, _) => { sent.Add(item); return Task.CompletedTask; }, CancellationToken.None);

        Assert.Equal(0, count);
        Assert.Empty(sent);
    }

    [Fact]
    public async Task NotLeaderSkipsAnnouncement()
    {
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var store = ActiveStore("s-active");
        var coordinator = new SharedActionCoordinator(
            clock, new InMemoryConnectionRegistry(), store, new InMemorySharedActionStateStore());
        await coordinator.SubmitAsync("s-active",
            Action("sa-l", "inc.medical.001", "shared.escalate.major-incident", "CallOperator",
                new[] { "CallOperator", "Dispatcher" }, timeoutSeconds: 5), CancellationToken.None);
        clock.now = clock.now.AddSeconds(6);

        var service = CreateService(coordinator, store, new FakeLockService { GrantsLock = false });
        var sent = new List<SharedActionQueueItemDto>();
        var count = await service.AnnounceExpiredAsync(
            (sid, item, _) => { sent.Add(item); return Task.CompletedTask; }, CancellationToken.None);

        Assert.Equal(0, count);
        Assert.Empty(sent);
    }

    [Fact]
    public async Task LeaderAnnouncesExpired()
    {
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var store = ActiveStore("s-active");
        var coordinator = new SharedActionCoordinator(
            clock, new InMemoryConnectionRegistry(), store, new InMemorySharedActionStateStore());
        await coordinator.SubmitAsync("s-active",
            Action("sa-l2", "inc.fire.002", "shared.escalate.major-incident", "CallOperator",
                new[] { "CallOperator", "Dispatcher" }, timeoutSeconds: 5), CancellationToken.None);
        clock.now = clock.now.AddSeconds(6);

        var service = CreateService(coordinator, store, new FakeLockService { GrantsLock = true });
        var sent = new List<SharedActionQueueItemDto>();
        var count = await service.AnnounceExpiredAsync(
            (sid, item, _) => { sent.Add(item); return Task.CompletedTask; }, CancellationToken.None);

        Assert.Equal(1, count);
        Assert.Single(sent);
    }

    private static ExpiredActionSweepHostedService CreateService(
        ISharedActionCoordinator coordinator, ISessionStore store, IDistributedLockService? lockService = null) =>
        new(coordinator, store, null!, NullLogger<ExpiredActionSweepHostedService>.Instance, lockService);

    private static InMemorySessionStore ActiveStore(string sessionId)
    {
        var store = new InMemorySessionStore();
        store.Save(Snapshot(sessionId, "Active"));
        return store;
    }

    private static SessionSnapshotDto Snapshot(string sessionId, string state) =>
        new(sessionId, "CODE-" + sessionId, state,
            Array.Empty<RoleSlotDto>(), Array.Empty<IncidentDto>(),
            Array.Empty<DispatchUnitDto>(), Array.Empty<HudAlertDto>());

    private static SharedActionDto Action(
        string id, string incidentId, string actionType, string requestedByRole,
        IReadOnlyCollection<string> requiredRoles, int timeoutSeconds = 20) =>
        new(id, incidentId, actionType, requestedByRole, requiredRoles, timeoutSeconds, false);

    private sealed class MutableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeLockService : IDistributedLockService
    {
        public bool GrantsLock { get; init; }

        public Task<IAsyncDisposable?> TryAcquireAsync(string key, TimeSpan ttl, CancellationToken cancellationToken)
        {
            if (!GrantsLock)
                return Task.FromResult<IAsyncDisposable?>(null);
            return Task.FromResult<IAsyncDisposable?>((IAsyncDisposable)new NoOpReleaser());
        }

        public Task<IAsyncDisposable> AcquireAsync(string key, TimeSpan ttl, TimeSpan timeout, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class NoOpReleaser : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
