using Alarm112.Application.Services;
using Alarm112.Contracts;
using Alarm112.Infrastructure.Cache;
using Alarm112.Infrastructure.Networking;
using Alarm112.Infrastructure.Persistence;

namespace Alarm112.Api.Tests;

public sealed class SharedActionCoordinatorTests
{
    private const string Session = "session.shared.001";

    [Fact]
    public async Task Submit_TwoRequiredRoles_FirstLockPending_SecondResolves()
    {
        var (coordinator, _) = Create(out _);
        var first = await coordinator.SubmitAsync(Session, Action("sa-001", "inc.fire.001", "shared.escalate.major-incident", "CallOperator", new[] { "CallOperator", "Dispatcher" }), CancellationToken.None);
        Assert.Equal(SharedActionCoordinator.CodePending, first.ResultCode);
        Assert.False(first.Accepted);
        Assert.Equal(1, await coordinator.CountAwaitingAckAsync(Session, CancellationToken.None));

        var second = await coordinator.SubmitAsync(Session, Action("sa-001", "inc.fire.001", "shared.escalate.major-incident", "Dispatcher", new[] { "CallOperator", "Dispatcher" }), CancellationToken.None);
        Assert.Equal(SharedActionCoordinator.CodeResolved, second.ResultCode);
        Assert.True(second.Accepted);
        Assert.Equal(0, await coordinator.CountAwaitingAckAsync(Session, CancellationToken.None));

        var queue = await coordinator.GetQueueAsync(Session, CancellationToken.None);
        Assert.Equal(1, queue.Resolved);
        Assert.Equal(0, queue.AwaitingAck);
        Assert.Contains("Dispatcher", queue.Items.Single().AckedRoles);
    }

    [Fact]
    public async Task Submit_RetrySameRole_IsIdempotent()
    {
        var (coordinator, _) = Create(out _);
        var action = Action("sa-002", "inc.medical.001", "shared.reallocate.cross-district", "CallOperator", new[] { "CallOperator", "Dispatcher" });
        await coordinator.SubmitAsync(Session, action, CancellationToken.None);
        var retry = await coordinator.SubmitAsync(Session, action, CancellationToken.None);

        Assert.True(retry.Duplicate);
        Assert.Equal(SharedActionCoordinator.CodePending, retry.ResultCode);
        var queue = await coordinator.GetQueueAsync(Session, CancellationToken.None);
        Assert.Single(queue.Items.Single().AckedRoles);
    }

    [Fact]
    public async Task Submit_ConflictingActionSameIncident_IsRejected()
    {
        var (coordinator, _) = Create(out _);
        await coordinator.SubmitAsync(Session, Action("sa-003", "inc.fire.002", "shared.escalate.major-incident", "CallOperator", new[] { "CallOperator", "Dispatcher" }), CancellationToken.None);
        var conflict = await coordinator.SubmitAsync(Session, Action("sa-004", "inc.fire.002", "shared.lock.high-priority-lane", "OperationsCoordinator", new[] { "OperationsCoordinator" }), CancellationToken.None);

        Assert.Equal(SharedActionCoordinator.CodeConflict, conflict.ResultCode);
        Assert.False(conflict.Accepted);
        Assert.Equal(1, (await coordinator.GetQueueAsync(Session, CancellationToken.None)).Conflict);
    }

    [Fact]
    public async Task Submit_RoleOutsideRequired_IsRejected()
    {
        var (coordinator, _) = Create(out _);
        await coordinator.SubmitAsync(Session, Action("sa-005", "inc.medical.002", "shared.reallocate.cross-district", "CallOperator", new[] { "CallOperator", "Dispatcher" }), CancellationToken.None);
        var intruder = await coordinator.SubmitAsync(Session, Action("sa-005", "inc.medical.002", "shared.reallocate.cross-district", "CrisisOfficer", new[] { "CallOperator", "Dispatcher" }), CancellationToken.None);

        Assert.Equal(SharedActionCoordinator.CodeRoleNotRequired, intruder.ResultCode);
        var queue = await coordinator.GetQueueAsync(Session, CancellationToken.None);
        Assert.DoesNotContain("CrisisOfficer", queue.Items.Single().AckedRoles);
    }

    [Fact]
    public async Task Submit_BotAssistEmptyRole_ResolvesWithAssist()
    {
        var (coordinator, _) = Create(out _);
        var result = await coordinator.SubmitAsync(Session, Action("sa-006", "inc.fire.003", "shared.escalate.major-incident", "CallOperator", new[] { "CallOperator", "Dispatcher" }, allowBotAssist: true), CancellationToken.None);

        Assert.Equal(SharedActionCoordinator.CodeResolved, result.ResultCode);
        var queue = await coordinator.GetQueueAsync(Session, CancellationToken.None);
        var item = queue.Items.Single();
        Assert.Contains("Dispatcher", item.BotAssistedRoles);
        Assert.Contains("bot-assist.role-empty", item.ReasonCodes);
    }

    [Fact]
    public async Task Submit_BotAssistBlocked_WhenRoleOnline()
    {
        var (coordinator, registry) = Create(out _);
        registry.Register("conn-1", Session, "Dispatcher");
        await coordinator.SubmitAsync(Session, Action("sa-007", "inc.medical.003", "shared.lock.high-priority-lane", "CallOperator", new[] { "CallOperator", "Dispatcher" }, allowBotAssist: true), CancellationToken.None);

        var queue = await coordinator.GetQueueAsync(Session, CancellationToken.None);
        Assert.Equal(1, queue.AwaitingAck);
        Assert.Contains("bot-assist.blocked.role-online", queue.Items.Single().ReasonCodes);
    }

    [Fact]
    public async Task Submit_BotAssistBlocked_WhenActionOutsideRiskWhitelist()
    {
        var (coordinator, _) = Create(out _);
        await coordinator.SubmitAsync(Session, Action("sa-008", "inc.medical.004", "shared.custom.risky-move", "CallOperator", new[] { "CallOperator", "Dispatcher" }, allowBotAssist: true), CancellationToken.None);

        var queue = await coordinator.GetQueueAsync(Session, CancellationToken.None);
        Assert.Equal(1, queue.AwaitingAck);
        Assert.Contains("bot-assist.blocked.risk-profile", queue.Items.Single().ReasonCodes);
    }

    [Fact]
    public async Task Submit_BotAssistAllowed_WhenLowRiskWithinConservativeProfile()
    {
        var coordinator = CreateWithTolerances(out _, new[] { 0.25 });
        await coordinator.SubmitAsync(Session, Action("sa-012", "inc.fire.006", "shared.lock.high-priority-lane", "CallOperator", new[] { "CallOperator", "Dispatcher" }, allowBotAssist: true), CancellationToken.None);

        var queue = await coordinator.GetQueueAsync(Session, CancellationToken.None);
        Assert.Equal(0, queue.AwaitingAck);
        Assert.Contains("Dispatcher", queue.Items.Single().BotAssistedRoles);
    }

    [Fact]
    public async Task Submit_BotAssistBlocked_WhenRiskAboveConservativeProfile()
    {
        var coordinator = CreateWithTolerances(out _, new[] { 0.25 });
        await coordinator.SubmitAsync(Session, Action("sa-013", "inc.fire.007", "shared.escalate.major-incident", "CallOperator", new[] { "CallOperator", "Dispatcher" }, allowBotAssist: true), CancellationToken.None);

        var queue = await coordinator.GetQueueAsync(Session, CancellationToken.None);
        Assert.Equal(1, queue.AwaitingAck);
        Assert.Contains("bot-assist.blocked.risk-profile", queue.Items.Single().ReasonCodes);
    }

    [Fact]
    public async Task Submit_BotAssistBlocked_WhenCrossDistrictExceedsAggressiveProfile()
    {
        var coordinator = CreateWithTolerances(out _, new[] { 0.8 });
        await coordinator.SubmitAsync(Session, Action("sa-014", "inc.medical.006", "shared.reallocate.cross-district", "CallOperator", new[] { "CallOperator", "Dispatcher" }, allowBotAssist: true), CancellationToken.None);

        var queue = await coordinator.GetQueueAsync(Session, CancellationToken.None);
        Assert.Equal(1, queue.AwaitingAck);
        Assert.Contains("bot-assist.blocked.risk-profile", queue.Items.Single().ReasonCodes);
    }

    [Fact]
    public async Task Submit_BotAssistAllowed_WhenConfigRiskToleranceAboveActionRisk()
    {
        var root = CreateTempConfigRoot(0.95);
        try
        {
            var coordinator = CreateWithConfigLoader(out _, new JsonContentBundleLoader(root));
            await coordinator.SubmitAsync(Session, Action("sa-020", "inc.fire.020", "shared.reallocate.cross-district", "CallOperator", new[] { "CallOperator", "Dispatcher" }, allowBotAssist: true), CancellationToken.None);

            var queue = await coordinator.GetQueueAsync(Session, CancellationToken.None);
            Assert.DoesNotContain("bot-assist.blocked.risk-profile", queue.Items.Single().ReasonCodes);
            Assert.Contains("Dispatcher", queue.Items.Single().BotAssistedRoles);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Submit_BotAssistBlocked_WhenConfigRiskToleranceBelowActionRisk()
    {
        var root = CreateTempConfigRoot(0.1);
        try
        {
            var coordinator = CreateWithConfigLoader(out _, new JsonContentBundleLoader(root));
            await coordinator.SubmitAsync(Session, Action("sa-021", "inc.fire.021", "shared.reallocate.cross-district", "CallOperator", new[] { "CallOperator", "Dispatcher" }, allowBotAssist: true), CancellationToken.None);

            var queue = await coordinator.GetQueueAsync(Session, CancellationToken.None);
            Assert.Contains("bot-assist.blocked.risk-profile", queue.Items.Single().ReasonCodes);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Submit_FallsBackToDefaultRisk_WhenConfigFileMissing()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var coordinator = CreateWithConfigLoader(out _, new JsonContentBundleLoader(root));
            await coordinator.SubmitAsync(Session, Action("sa-022", "inc.fire.022", "shared.reallocate.cross-district", "CallOperator", new[] { "CallOperator", "Dispatcher" }, allowBotAssist: true), CancellationToken.None);

            var queue = await coordinator.GetQueueAsync(Session, CancellationToken.None);
            Assert.Contains("bot-assist.blocked.risk-profile", queue.Items.Single().ReasonCodes);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
    [Fact]
    public async Task Submit_Timeout_ExpiresPendingEntry()
    {
        var clock = new MutableTimeProvider(DateTimeOffset.UtcNow);
        var coordinator = new SharedActionCoordinator(clock, new InMemoryConnectionRegistry(), new InMemorySessionStore(), new InMemorySharedActionStateStore());
        await coordinator.SubmitAsync(Session, Action("sa-009", "inc.fire.004", "shared.escalate.major-incident", "CallOperator", new[] { "CallOperator", "Dispatcher" }, timeoutSeconds: 5), CancellationToken.None);

        clock.now = clock.now.AddSeconds(6);
        var queue = await coordinator.GetQueueAsync(Session, CancellationToken.None);

        Assert.Equal(1, queue.Expired);
        Assert.Equal(0, queue.AwaitingAck);
        Assert.Contains(SharedActionCoordinator.CodeExpired, queue.Items.Single().ReasonCodes);
        Assert.Contains(queue.Timeline, item => item.Severity == "critical" && item.Message.Contains(SharedActionCoordinator.CodeExpired, StringComparison.Ordinal));
    }

    [Fact]
    public async Task GetQueue_TerminalEntry_PurgedAfterRetention()
    {
        var clock = new MutableTimeProvider(DateTimeOffset.UtcNow);
        var coordinator = new SharedActionCoordinator(clock, new InMemoryConnectionRegistry(), new InMemorySessionStore(), new InMemorySharedActionStateStore());
        await coordinator.SubmitAsync(Session, Action("sa-010", "inc.medical.005", "shared.lock.high-priority-lane", "CallOperator", new[] { "CallOperator" }), CancellationToken.None);
        Assert.Single((await coordinator.GetQueueAsync(Session, CancellationToken.None)).Items);

        clock.now = clock.now.AddSeconds(121);
        Assert.Empty((await coordinator.GetQueueAsync(Session, CancellationToken.None)).Items);
    }

    [Fact]
    public async Task GetQueue_TimelineCarriesReasonCodes()
    {
        var (coordinator, _) = Create(out _);
        await coordinator.SubmitAsync(Session, Action("sa-011", "inc.fire.005", "shared.escalate.major-incident", "CallOperator", new[] { "CallOperator", "Dispatcher" }), CancellationToken.None);
        await coordinator.SubmitAsync(Session, Action("sa-011", "inc.fire.005", "shared.escalate.major-incident", "Dispatcher", new[] { "CallOperator", "Dispatcher" }), CancellationToken.None);

        var timeline = (await coordinator.GetQueueAsync(Session, CancellationToken.None)).Timeline;
        Assert.Contains(timeline, item => item.Message.Contains("shared-action.requested", StringComparison.Ordinal));
        Assert.Contains(timeline, item => item.Message.Contains(SharedActionCoordinator.CodeResolved, StringComparison.Ordinal));
    }

    private static (SharedActionCoordinator Coordinator, InMemoryConnectionRegistry Registry) Create(out InMemorySessionStore store)
    {
        var registry = new InMemoryConnectionRegistry();
        store = new InMemorySessionStore();
        return (new SharedActionCoordinator(TimeProvider.System, registry, store, new InMemorySharedActionStateStore()), registry);
    }

    private static SharedActionCoordinator CreateWithTolerances(out InMemorySessionStore store, double[] tolerances)
    {
        store = new InMemorySessionStore();
        return new SharedActionCoordinator(
            TimeProvider.System,
            new InMemoryConnectionRegistry(),
            store,
            new InMemorySharedActionStateStore(),
            null,
            tolerances);
    }

    private static SharedActionCoordinator CreateWithConfigLoader(out InMemorySessionStore store, JsonContentBundleLoader loader)
    {
        store = new InMemorySessionStore();
        return new SharedActionCoordinator(
            TimeProvider.System,
            new InMemoryConnectionRegistry(),
            store,
            new InMemorySharedActionStateStore(),
            null,
            null,
            loader);
    }

    private static string CreateTempConfigRoot(double riskTolerance)
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var configDir = Path.Combine(root, "config");
        Directory.CreateDirectory(configDir);
        var tolerance = riskTolerance.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        File.WriteAllText(Path.Combine(configDir, "bot_profiles.json"), "{ \"profiles\": [ { \"id\": \"test\", \"riskTolerance\": " + tolerance + " } ] }");
        return root;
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

    private sealed class MutableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => now;
    }
}
