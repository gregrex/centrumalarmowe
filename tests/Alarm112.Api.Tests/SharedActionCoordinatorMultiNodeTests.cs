using Alarm112.Application.Interfaces;
using Alarm112.Application.Services;
using Alarm112.Contracts;
using Alarm112.Infrastructure.Cache;
using Alarm112.Infrastructure.Networking;
using Alarm112.Infrastructure.Persistence;

namespace Alarm112.Api.Tests;

/// <summary>
/// Dwa wezly API (dwa osobne SharedActionCoordinator) dziela te sama ISharedActionStateStore,
/// IDistributedLockService, registry i session store. Dowodzi, ze koordynator jest bezstanowy
/// i kolejka shared actions jest wspoldzielona miedzy replikami (docs/network/08, v51).
/// </summary>
public sealed class SharedActionCoordinatorMultiNodeTests
{
    private const string Session = "session.multinode.001";

    [Fact]
    public async Task SubmitOnNodeA_IsVisibleOnNodeB()
    {
        var (nodeA, nodeB) = CreatePair();

        var submitted = await nodeA.SubmitAsync(Session, Action("sa-mn-001", "inc.fire.101", "shared.escalate.major-incident", "CallOperator", new[] { "CallOperator", "Dispatcher" }), CancellationToken.None);
        Assert.Equal(SharedActionCoordinator.CodePending, submitted.ResultCode);

        Assert.Equal(1, await nodeB.CountAwaitingAckAsync(Session, CancellationToken.None));

        var queueB = await nodeB.GetQueueAsync(Session, CancellationToken.None);
        Assert.Equal(1, queueB.AwaitingAck);
        var item = queueB.Items.Single();
        Assert.Equal("sa-mn-001", item.SharedActionId);
        Assert.Contains("CallOperator", item.AckedRoles);
    }

    [Fact]
    public async Task SecondAckOnNodeB_ResolvesSharedEntry_SeenByNodeA()
    {
        var (nodeA, nodeB) = CreatePair();

        await nodeA.SubmitAsync(Session, Action("sa-mn-002", "inc.medical.101", "shared.reallocate.cross-district", "CallOperator", new[] { "CallOperator", "Dispatcher" }), CancellationToken.None);
        Assert.Equal(1, await nodeA.CountAwaitingAckAsync(Session, CancellationToken.None));

        var secondAck = await nodeB.SubmitAsync(Session, Action("sa-mn-002", "inc.medical.101", "shared.reallocate.cross-district", "Dispatcher", new[] { "CallOperator", "Dispatcher" }), CancellationToken.None);
        Assert.Equal(SharedActionCoordinator.CodeResolved, secondAck.ResultCode);
        Assert.True(secondAck.Accepted);

        // Wezel A nie trzymal stanu - resolve widzi dopiero z wspoldzielonego magazynu.
        var queueA = await nodeA.GetQueueAsync(Session, CancellationToken.None);
        Assert.Equal(1, queueA.Resolved);
        Assert.Equal(0, queueA.AwaitingAck);
        Assert.Contains("Dispatcher", queueA.Items.Single().AckedRoles);
    }

    [Fact]
    public async Task RetryFromNodeB_SameActionSameRole_IsIdempotentAcrossNodes()
    {
        var (nodeA, nodeB) = CreatePair();
        var action = Action("sa-mn-003", "inc.fire.102", "shared.escalate.major-incident", "CallOperator", new[] { "CallOperator", "Dispatcher" });

        await nodeA.SubmitAsync(Session, action, CancellationToken.None);
        var retryFromB = await nodeB.SubmitAsync(Session, action, CancellationToken.None);

        Assert.True(retryFromB.Duplicate);
        Assert.Equal(SharedActionCoordinator.CodePending, retryFromB.ResultCode);

        var queueA = await nodeA.GetQueueAsync(Session, CancellationToken.None);
        Assert.Equal(1, queueA.AwaitingAck);
        Assert.Single(queueA.Items.Single().AckedRoles);
    }

    [Fact]
    public async Task ConflictingActionFromNodeB_IsSeenAsConflictByNodeA()
    {
        var (nodeA, nodeB) = CreatePair();

        await nodeA.SubmitAsync(Session, Action("sa-mn-004", "inc.fire.103", "shared.escalate.major-incident", "CallOperator", new[] { "CallOperator", "Dispatcher" }), CancellationToken.None);
        var conflict = await nodeB.SubmitAsync(Session, Action("sa-mn-005", "inc.fire.103", "shared.lock.high-priority-lane", "OperationsCoordinator", new[] { "OperationsCoordinator" }), CancellationToken.None);

        Assert.Equal(SharedActionCoordinator.CodeConflict, conflict.ResultCode);
        Assert.False(conflict.Accepted);

        var queueA = await nodeA.GetQueueAsync(Session, CancellationToken.None);
        Assert.Equal(1, queueA.Conflict);
        Assert.Equal(1, queueA.AwaitingAck);
    }

    private static (SharedActionCoordinator NodeA, SharedActionCoordinator NodeB) CreatePair()
    {
        ISharedActionStateStore store = new InMemorySharedActionStateStore();
        IDistributedLockService lockService = new InMemoryDistributedLockService();
        var registry = new InMemoryConnectionRegistry();
        var sessionStore = new InMemorySessionStore();

        var nodeA = new SharedActionCoordinator(TimeProvider.System, registry, sessionStore, store, lockService);
        var nodeB = new SharedActionCoordinator(TimeProvider.System, registry, sessionStore, store, lockService);
        return (nodeA, nodeB);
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
