using Alarm112.Application.Interfaces;
using Alarm112.Application.Services;
using Alarm112.Contracts;
using Alarm112.Infrastructure.Cache;
using Alarm112.Infrastructure.Networking;
using Alarm112.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;
using StackExchange.Redis;

namespace Alarm112.Api.IntegrationTests;

/// <summary>
/// Dwa wezly API (dwa osobne SharedActionCoordinator) dziela ten sam RedisSharedActionStateStore
/// i RedisDistributedLockService. Dowodzi, ze bezstanowy koordynator widzi wspoldzielona kolejke
/// shared actions pomiedzy replikami na prawdziwym Redisie (docs/network/08, v51).
/// Test uruchamia sie tylko gdy ALARM112_TEST_REDIS wskazuje odizolowany Redis (CI).
/// </summary>
public sealed class RedisSharedActionMultiNodeIntegrationTests
{
    [Fact]
    public async Task SubmitOnNodeA_IsVisibleOnNodeB()
    {
        var (session, nodeA, nodeB) = CreatePair();
        try
        {
            var submitted = await nodeA.SubmitAsync(session, Action("sa-it-001", "inc.fire.201", "shared.escalate.major-incident", "CallOperator", new[] { "CallOperator", "Dispatcher" }), CancellationToken.None);
            Assert.Equal(SharedActionCoordinator.CodePending, submitted.ResultCode);

            Assert.Equal(1, await nodeB.CountAwaitingAckAsync(session, CancellationToken.None));
            var queueB = await nodeB.GetQueueAsync(session, CancellationToken.None);
            Assert.Equal(1, queueB.AwaitingAck);
            var item = queueB.Items.Single();
            Assert.Equal("sa-it-001", item.SharedActionId);
            Assert.Contains("CallOperator", item.AckedRoles);
        }
        finally
        {
            await FlushAsync(session);
        }
    }

    [Fact]
    public async Task SecondAckOnNodeB_ResolvesSharedEntry_SeenByNodeA()
    {
        var (session, nodeA, nodeB) = CreatePair();
        try
        {
            await nodeA.SubmitAsync(session, Action("sa-it-002", "inc.medical.201", "shared.reallocate.cross-district", "CallOperator", new[] { "CallOperator", "Dispatcher" }), CancellationToken.None);
            Assert.Equal(1, await nodeA.CountAwaitingAckAsync(session, CancellationToken.None));

            var secondAck = await nodeB.SubmitAsync(session, Action("sa-it-002", "inc.medical.201", "shared.reallocate.cross-district", "Dispatcher", new[] { "CallOperator", "Dispatcher" }), CancellationToken.None);
            Assert.Equal(SharedActionCoordinator.CodeResolved, secondAck.ResultCode);
            Assert.True(secondAck.Accepted);

            var queueA = await nodeA.GetQueueAsync(session, CancellationToken.None);
            Assert.Equal(1, queueA.Resolved);
            Assert.Equal(0, queueA.AwaitingAck);
            Assert.Contains("Dispatcher", queueA.Items.Single().AckedRoles);
        }
        finally
        {
            await FlushAsync(session);
        }
    }

    [Fact]
    public async Task RetryFromNodeB_SameActionSameRole_IsIdempotentAcrossNodes()
    {
        var (session, nodeA, nodeB) = CreatePair();
        try
        {
            var action = Action("sa-it-003", "inc.fire.202", "shared.escalate.major-incident", "CallOperator", new[] { "CallOperator", "Dispatcher" });
            await nodeA.SubmitAsync(session, action, CancellationToken.None);
            var retryFromB = await nodeB.SubmitAsync(session, action, CancellationToken.None);

            Assert.True(retryFromB.Duplicate);
            Assert.Equal(SharedActionCoordinator.CodePending, retryFromB.ResultCode);

            var queueA = await nodeA.GetQueueAsync(session, CancellationToken.None);
            Assert.Equal(1, queueA.AwaitingAck);
            Assert.Single(queueA.Items.Single().AckedRoles);
        }
        finally
        {
            await FlushAsync(session);
        }
    }

    [Fact]
    public async Task ConflictingActionFromNodeB_IsSeenAsConflictByNodeA()
    {
        var (session, nodeA, nodeB) = CreatePair();
        try
        {
            await nodeA.SubmitAsync(session, Action("sa-it-004", "inc.fire.203", "shared.escalate.major-incident", "CallOperator", new[] { "CallOperator", "Dispatcher" }), CancellationToken.None);
            var conflict = await nodeB.SubmitAsync(session, Action("sa-it-005", "inc.fire.203", "shared.lock.high-priority-lane", "OperationsCoordinator", new[] { "OperationsCoordinator" }), CancellationToken.None);

            Assert.Equal(SharedActionCoordinator.CodeConflict, conflict.ResultCode);
            Assert.False(conflict.Accepted);

            var queueA = await nodeA.GetQueueAsync(session, CancellationToken.None);
            Assert.Equal(1, queueA.Conflict);
            Assert.Equal(1, queueA.AwaitingAck);
        }
        finally
        {
            await FlushAsync(session);
        }
    }

    private static ConnectionMultiplexer? _multiplexer;

    private static ConnectionMultiplexer Multiplexer()
    {
        if (_multiplexer is not null)
            return _multiplexer;

        var connection = Environment.GetEnvironmentVariable("ALARM112_TEST_REDIS");
        Assert.False(string.IsNullOrWhiteSpace(connection),
            "ALARM112_TEST_REDIS must point at an isolated Redis integration instance.");
        _multiplexer = ConnectionMultiplexer.Connect(connection + ",abortConnect=false,connectTimeout=3000,syncTimeout=3000");
        Assert.True(_multiplexer.IsConnected, "Redis integration instance must be reachable.");
        return _multiplexer;
    }

    private static (string Session, SharedActionCoordinator NodeA, SharedActionCoordinator NodeB) CreatePair()
    {
        var redis = Multiplexer();
        var session = $"it-mn-{Guid.NewGuid():N}";

        ISharedActionStateStore store = new RedisSharedActionStateStore(redis, NullLogger<RedisSharedActionStateStore>.Instance);
        IDistributedLockService lockService = new RedisDistributedLockService(redis);
        var registry = new InMemoryConnectionRegistry();
        var sessionStore = new InMemorySessionStore();

        var nodeA = new SharedActionCoordinator(TimeProvider.System, registry, sessionStore, store, lockService);
        var nodeB = new SharedActionCoordinator(TimeProvider.System, registry, sessionStore, store, lockService);
        return (session, nodeA, nodeB);
    }

    private static async Task FlushAsync(string session)
    {
        var redis = Multiplexer();
        var db = redis.GetDatabase();
        await db.KeyDeleteAsync("sharedactions:state:" + session);
        await db.KeyDeleteAsync("lock:sharedactions:" + session);
    }

    private static SharedActionDto Action(
        string id,
        string incidentId,
        string actionType,
        string requestedByRole,
        IReadOnlyCollection<string> requiredRoles,
        int timeoutSeconds = 20,
        bool allowBotAssist = false) =>
        new(id, incidentId, actionType, requestedByRole, requiredRoles, timeoutSeconds, allowBotAssist);
}