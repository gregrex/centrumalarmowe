using Alarm112.Application.Factories;
using Alarm112.Application.Services;
using Alarm112.Contracts;
using Alarm112.Infrastructure.Cache;
using Alarm112.Infrastructure.Networking;
using Alarm112.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace Alarm112.Api.Tests;

public sealed class DispatchActionServiceTests
{
    private static DispatchActionService CreateService(out InMemorySessionStore store)
    {
        store = new InMemorySessionStore();
        return new DispatchActionService(
            store,
            new InMemoryDistributedCacheService(NullLogger<InMemoryDistributedCacheService>.Instance),
            NullLogger<DispatchActionService>.Instance);
    }

    private static DispatchActionDto MakeAction(
        string sessionId,
        string actionType,
        string unitId = "AMB-01",
        string? incidentId = "INC-001",
        string? correlationId = null) => new()
    {
        SessionId = sessionId,
        ActorId = "dispatcher-1",
        ActorRole = "Dispatcher",
        ActionType = actionType,
        UnitId = unitId,
        IncidentId = incidentId,
        CorrelationId = correlationId ?? Guid.NewGuid().ToString("N"),
        IsBot = false
    };

    [Fact]
    public async Task ShouldAcceptAssign_WhenSessionAndIncidentAreValid()
    {
        var service = CreateService(out var store);
        var sessionId = "sess-assign-ok";
        store.Save(DemoFactory.Create(sessionId));

        var result = await service.ExecuteAsync(sessionId, MakeAction(sessionId, "assign"), default);

        Assert.True(result.Accepted);
        Assert.Equal("ok", result.ResultCode);
    }

    [Fact]
    public async Task ShouldRejectReroute_WhenIncidentIdIsMissing()
    {
        var service = CreateService(out var store);
        var sessionId = "sess-reroute-missing-incident";
        store.Save(DemoFactory.Create(sessionId));

        var result = await service.ExecuteAsync(sessionId, MakeAction(sessionId, "reroute", incidentId: null), default);

        Assert.False(result.Accepted);
        Assert.Equal("invalid_state", result.ResultCode);
    }

    [Fact]
    public async Task ShouldReturnDuplicate_WhenSameCorrelationIdIsReplayedInSameSession()
    {
        var service = CreateService(out var store);
        var sessionId = "sess-duplicate";
        store.Save(DemoFactory.Create(sessionId));
        var correlationId = Guid.NewGuid().ToString("N");
        var action = MakeAction(sessionId, "assign", correlationId: correlationId);

        var first = await service.ExecuteAsync(sessionId, action, default);
        var second = await service.ExecuteAsync(sessionId, action, default);

        Assert.True(first.Accepted);
        Assert.True(second.Accepted);
        Assert.True(second.Duplicate);
    }

    [Fact]
    public async Task ShouldNotTreatActionAsDuplicate_WhenCorrelationIdRepeatsAcrossDifferentSessions()
    {
        var service = CreateService(out var store);
        var sessionA = "sess-iso-a";
        var sessionB = "sess-iso-b";
        store.Save(DemoFactory.Create(sessionA));
        store.Save(DemoFactory.Create(sessionB));
        var sharedCorrelationId = Guid.NewGuid().ToString("N");

        var resultA = await service.ExecuteAsync(sessionA, MakeAction(sessionA, "assign", correlationId: sharedCorrelationId), default);
        var resultB = await service.ExecuteAsync(sessionB, MakeAction(sessionB, "assign", correlationId: sharedCorrelationId), default);

        Assert.True(resultA.Accepted);
        Assert.True(resultB.Accepted);
        Assert.False(resultB.Duplicate);
    }

    [Fact]
    public async Task ShouldNotShareCooldown_WhenSameUnitIsUsedInDifferentSessions()
    {
        var service = CreateService(out var store);
        var sessionA = "sess-cooldown-a";
        var sessionB = "sess-cooldown-b";
        store.Save(DemoFactory.Create(sessionA));
        store.Save(DemoFactory.Create(sessionB));
        const string unitId = "AMB-01";

        var resultA = await service.ExecuteAsync(sessionA, MakeAction(sessionA, "reroute", unitId: unitId, incidentId: "INC-001"), default);
        var resultB = await service.ExecuteAsync(sessionB, MakeAction(sessionB, "reroute", unitId: unitId, incidentId: "INC-001"), default);

        Assert.True(resultA.Accepted);
        Assert.True(resultB.Accepted);
        Assert.NotEqual("cooldown_active", resultB.ResultCode);
    }

    private static DispatchActionService CreatePairedService(out InMemorySessionStore store, out InMemoryDistributedCacheService cache)
    {
        store = new InMemorySessionStore();
        cache = new InMemoryDistributedCacheService(NullLogger<InMemoryDistributedCacheService>.Instance);
        return new DispatchActionService(store, cache, NullLogger<DispatchActionService>.Instance);
    }

    // Autoritet napisu klucza jest po stronie DispatchActionService; OperationsBoardService musi go odczytac bez zmian (v89).
    private static OperationsBoardService CreateBoardService(InMemorySessionStore store, InMemoryDistributedCacheService cache)
        => new(store, cache, new SharedActionCoordinator(
            TimeProvider.System,
            new InMemoryConnectionRegistry(),
            store,
            new InMemorySharedActionStateStore()));

    [Fact]
    public async Task ShouldSurfaceWrittenCooldown_InDispatcherStatus_WhenBothServicesShareTheCache()
    {
        var service = CreatePairedService(out var store, out var cache);
        var sessionId = "sess-cooldown-parity";
        store.Save(DemoFactory.Create(sessionId));

        var acted = await service.ExecuteAsync(sessionId, MakeAction(sessionId, "reroute", unitId: "AMB-01"), default);
        Assert.True(acted.Accepted);
        Assert.True(acted.CooldownSeconds > 0);

        var status = await CreateBoardService(store, cache).GetDispatcherStatusFromSessionAsync(sessionId, default);
        var unit = status.Units.Single(entry => entry.UnitId == "AMB-01");

        Assert.Equal(sessionId, status.SessionId);
        Assert.Equal("cooldown", unit.Status);
        Assert.True(unit.CooldownRemainingSeconds > 0);
        Assert.True(unit.CooldownRemainingSeconds <= acted.CooldownSeconds);
    }

    [Fact]
    public async Task ShouldKeepDispatcherStatusCooldownPerSession_SoOtherSessionsStayAvailable()
    {
        var service = CreatePairedService(out var store, out var cache);
        var sessionA = "sess-cooldown-read-a";
        var sessionB = "sess-cooldown-read-b";
        store.Save(DemoFactory.Create(sessionA));
        store.Save(DemoFactory.Create(sessionB));

        var acted = await service.ExecuteAsync(sessionA, MakeAction(sessionA, "reroute", unitId: "AMB-01"), default);
        Assert.True(acted.Accepted);

        var board = CreateBoardService(store, cache);
        var unitA = (await board.GetDispatcherStatusFromSessionAsync(sessionA, default)).Units.Single(entry => entry.UnitId == "AMB-01");
        var unitB = (await board.GetDispatcherStatusFromSessionAsync(sessionB, default)).Units.Single(entry => entry.UnitId == "AMB-01");

        Assert.Equal("cooldown", unitA.Status);
        Assert.True(unitA.CooldownRemainingSeconds > 0);
        Assert.NotEqual("cooldown", unitB.Status);
        Assert.Equal(0, unitB.CooldownRemainingSeconds);
    }
}
