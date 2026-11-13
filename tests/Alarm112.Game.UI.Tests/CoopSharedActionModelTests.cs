// Projekcja kolejki wspólnych akcji coop po stronie klienta.
//
// Autorytetem jest SharedActionCoordinator (quorum = wszystkie RequiredRoles, drugi pending
// na tym samym incydencie = "conflict", retry idempotentny). Testy pilnują, że klient nie
// wymyśla stanu ani nie pozwala na dotknięcia, które serwer i tak by odrzucił
// (docs/implementation/62_COOP_SHARED_ACTIONS.md, docs/gameplay/16).
using System;
using System.Linq;
using Alarm112.Contracts;
using Alarm112.Game.Scripts.UI;

namespace Alarm112.Game.UI.Tests;

public sealed class CoopSharedActionModelTests
{
    private static readonly DateTimeOffset BaseUtc = new(2026, 11, 12, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Apply_NullQueue_Leaves_Last_Known_Projection()
    {
        var model = new CoopSharedActionModel();
        model.Apply(Queue("ses-1", new[] { Item("act-1", "INC-1", ActionType, StatePending, RoleType.CallOperator, new[] { RoleType.CallOperator, RoleType.Dispatcher }) }, awaitingAck: 1), RoleType.Dispatcher);
        var before = model.Items.Count;

        model.Apply(null, RoleType.Dispatcher);

        Assert.Equal(before, model.Items.Count);
        Assert.Equal("ses-1", model.SessionId);
        Assert.Equal(1, model.PendingCount);
    }

    [Fact]
    public void Apply_Mirrors_Server_Counters_AndClampsNegativeValues()
    {
        var model = new CoopSharedActionModel();
        model.Apply(Queue("ses-2", Array.Empty<SharedActionQueueItemDto>(), awaitingAck: 2, resolved: 3, conflict: 1, expired: 4), RoleType.Dispatcher);
        Assert.Equal(2, model.PendingCount);
        Assert.Equal(3, model.ResolvedCount);
        Assert.Equal(1, model.ConflictCount);
        Assert.Equal(4, model.ExpiredCount);

        model.Apply(Queue("ses-2", Array.Empty<SharedActionQueueItemDto>(), awaitingAck: -5, resolved: -1, conflict: -2, expired: -3), RoleType.Dispatcher);
        Assert.Equal(0, model.PendingCount);
        Assert.Equal(0, model.ResolvedCount);
        Assert.Equal(0, model.ConflictCount);
        Assert.Equal(0, model.ExpiredCount);
    }

    [Fact]
    public void AwaitingSelfAck_IsOnlyForOpenQuorumMembers()
    {
        var model = new CoopSharedActionModel();
        model.Apply(Queue("ses-3", new[]
        {
            Item("act-1", "INC-1", ActionType, StatePending, RoleType.CallOperator, new[] { RoleType.CallOperator, RoleType.Dispatcher }),
            Item("act-2", "INC-2", ActionType, StateConflict, RoleType.CallOperator, new[] { RoleType.Dispatcher }, resultCode: "shared-action.conflict"),
            Item("act-3", "INC-3", ActionType, StatePending, RoleType.CallOperator, new[] { RoleType.CallOperator, RoleType.OperationsCoordinator }, ackedRoles: new[] { RoleType.OperationsCoordinator }),
        }), RoleType.Dispatcher);

        Assert.Equal(1, model.AwaitingSelfAck);
        Assert.Equal(2, model.OpenCount);
        Assert.True(model.CanAck("act-1", RoleType.Dispatcher));
        Assert.False(model.CanAck("act-2", RoleType.Dispatcher), "conflict closed the action");
        Assert.False(model.CanAck("act-3", RoleType.Dispatcher), "role outside the quorum gets role-not-required");
    }

    [Fact]
    public void CanInitiate_BlocksDuplicates_UnknownTypes_AndEmptyIncidents()
    {
        var model = new CoopSharedActionModel();
        model.Apply(Queue("ses-4", new[] { Item("act-1", "INC-7", ActionType, StatePending, RoleType.CallOperator, new[] { RoleType.CallOperator, RoleType.Dispatcher }) }, awaitingAck: 1), RoleType.Dispatcher);

        Assert.False(model.CanInitiate(ActionType, "INC-7"), "second pending lock on the same incident ends as conflict");
        Assert.True(model.CanInitiate(ActionType, "INC-8"));
        Assert.False(model.CanInitiate("shared.disconnect.everyone", "INC-9"), "only the three MVP action types are allowed");
        Assert.False(model.CanInitiate(ActionType, "   "));
        Assert.False(model.IsOpenForIncident("INC-8"));
    }

    [Fact]
    public void BuildRequest_Takes_Server_Timeout_AndPartner_Roles()
    {
        var model = new CoopSharedActionModel();
        var request = model.BuildRequest(ActionType, "INC-2201", RoleType.Dispatcher);

        Assert.NotNull(request);
        Assert.Equal(CoopSharedActionModel.TimeoutSeconds, request!.TimeoutSeconds);
        Assert.Equal(RoleType.Dispatcher, request!.RequestedByRole);
        Assert.Contains(RoleType.CallOperator, request!.RequiredRoles);
        Assert.DoesNotContain(RoleType.Dispatcher, request!.RequiredRoles);
        Assert.True(request!.AllowBotAssist);
    }

    [Fact]
    public void BuildRequest_Is_Deterministic_And_Slug_Safe()
    {
        var model = new CoopSharedActionModel();
        var first = model.BuildRequest(ActionType, "INC 22/01", RoleType.CallOperator);
        var second = model.BuildRequest(ActionType, "INC 22/01", RoleType.CallOperator);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(first!.SharedActionId, second!.SharedActionId);
        Assert.Matches(@"^[a-zA-Z0-9\-_]{1,128}$", first!.SharedActionId);
        Assert.True(first!.SharedActionId.Length <= 128);
        Assert.DoesNotContain(".", first!.SharedActionId);
    }

    [Fact]
    public void BuildRequest_Rejects_Quorum_Without_A_Partner()
    {
        var model = new CoopSharedActionModel();
        Assert.Null(model.BuildRequest(ActionType, "INC-5", RoleType.Dispatcher, new[] { RoleType.Dispatcher }));
        Assert.Null(model.BuildRequest(ActionType, "INC-5", "NieIstniejeRola"));
    }

    [Fact]
    public void BuildRequest_Normalizes_Role_Aliases_And_Merges_Duplicate_Roles()
    {
        var model = new CoopSharedActionModel();
        var request = model.BuildRequest("SHARED.LOCK.HIGH-PRIORITY-LANE", "  INC-6  ", "role.operator", new[] { "Dispatcher", "dispatcher", "Dispatcher" });

        Assert.NotNull(request);
        Assert.Equal(ActionType, request!.ActionType);
        Assert.Equal("INC-6", request!.IncidentId);
        Assert.Equal(new[] { RoleType.Dispatcher }, request!.RequiredRoles.ToArray());
        Assert.Equal(RoleType.CallOperator, request!.RequestedByRole);
    }

    [Fact]
    public void BuildAck_Reuses_The_Same_Action_Id_But_Blocks_Foreign_Roles()
    {
        var model = new CoopSharedActionModel();
        model.Apply(Queue("ses-5", new[] { Item("act-9", "INC-11", ActionType, StatePending, RoleType.CallOperator, new[] { RoleType.CallOperator, RoleType.Dispatcher }) }, awaitingAck: 1), RoleType.Dispatcher);

        var ack = model.BuildAck(model.Items.Single(), RoleType.Dispatcher);
        Assert.NotNull(ack);
        Assert.Equal("act-9", ack!.SharedActionId);
        Assert.Equal("INC-11", ack!.IncidentId);
        Assert.Equal(ActionType, ack!.ActionType);
        Assert.Equal(RoleType.Dispatcher, ack!.RequestedByRole);
        Assert.False(ack!.AllowBotAssist, "an ACK must not smuggle a bot assist");

        Assert.Null(model.BuildAck(model.Items.Single(), RoleType.CrisisOfficer));
        model.Apply(Queue("ses-5", new[] { Item("act-9", "INC-11", ActionType, StateResolved, RoleType.CallOperator, new[] { RoleType.CallOperator, RoleType.Dispatcher }, ackedRoles: new[] { RoleType.CallOperator, RoleType.Dispatcher }, resultCode: "shared-action.resolved") }, resolved: 1), RoleType.Dispatcher);
        Assert.Null(model.BuildAck(model.Items.Single(), RoleType.Dispatcher));
    }

    [Fact]
    public void Resolved_Splits_Teamwork_From_Solo_Closures()
    {
        var model = new CoopSharedActionModel();
        model.Apply(Queue("ses-6", new[]
        {
            Item("team", "INC-21", ActionType, StateResolved, RoleType.CallOperator, new[] { RoleType.CallOperator, RoleType.Dispatcher }, ackedRoles: new[] { RoleType.CallOperator, RoleType.Dispatcher }, resultCode: "shared-action.resolved"),
            Item("solo", "INC-22", ActionType, StateResolved, RoleType.CallOperator, new[] { RoleType.CallOperator }, ackedRoles: new[] { RoleType.CallOperator }, resultCode: "shared-action.resolved"),
        }, resolved: 2), RoleType.CallOperator);

        Assert.Equal(1, model.TeamworkResolved);
        Assert.Equal(1, model.SoloResolved);
        Assert.Equal("WSPOLPRACA 1/2", model.CooperationText);
    }

    [Fact]
    public void BotAssist_Counts_As_Cooperation_Not_Solo()
    {
        var model = new CoopSharedActionModel();
        model.Apply(Queue("ses-7", new[]
        {
            Item("bot", "INC-23", ActionType, StateResolved, RoleType.Dispatcher, new[] { RoleType.Dispatcher, RoleType.CrisisOfficer }, ackedRoles: new[] { RoleType.Dispatcher }, botAssistedRoles: new[] { RoleType.CrisisOfficer }, resultCode: "shared-action.resolved"),
        }, resolved: 1), RoleType.Dispatcher);

        Assert.Equal(1, model.BotAssistedCount);
        Assert.Equal(1, model.TeamworkResolved);
        Assert.Equal(0, model.SoloResolved);
        Assert.True(model.Items.Single().IsBotAssisted);
    }

    [Fact]
    public void StatusText_Prioritises_What_The_Player_Must_Tap()
    {
        var idle = new CoopSharedActionModel();
        Assert.Equal("BRAK WSPOLNYCH AKCJI", idle.StatusText);
        Assert.False(idle.HasQueue);

        var waitingForTeam = new CoopSharedActionModel();
        waitingForTeam.Apply(Queue("ses-8", new[] { Item("act-8", "INC-31", ActionType, StatePending, RoleType.Dispatcher, new[] { RoleType.Dispatcher, RoleType.CrisisOfficer }) }, awaitingAck: 1), RoleType.CallOperator);
        Assert.Equal("WSPOLNA AKCJA: CZEKA NA ZESPOL 1", waitingForTeam.StatusText);

        var waitingForSelf = new CoopSharedActionModel();
        waitingForSelf.Apply(Queue("ses-8", new[] { Item("act-8", "INC-31", ActionType, StatePending, RoleType.Dispatcher, new[] { RoleType.Dispatcher, RoleType.CrisisOfficer }) }, awaitingAck: 1), RoleType.CrisisOfficer);
        Assert.Equal("WSPOLNA AKCJA: DO POTWIERDZENIA 1", waitingForSelf.StatusText);
        Assert.Equal("WSPOLPRACA: JESZCZE BRAK", waitingForSelf.CooperationText);
    }

    [Fact]
    public void Countdown_Is_Invariant_And_Never_Negative()
    {
        var model = new CoopSharedActionModel();
        model.Apply(Queue("ses-9", new[]
        {
            Item("act-10", "INC-41", ActionType, StatePending, RoleType.CallOperator, new[] { RoleType.CallOperator, RoleType.Dispatcher }, secondsRemaining: 12),
            Item("act-11", "INC-42", ActionType, StatePending, RoleType.CallOperator, new[] { RoleType.CallOperator, RoleType.Dispatcher }, secondsRemaining: -7),
        }, awaitingAck: 2), RoleType.Dispatcher);

        Assert.Equal("12 s", model.Items.First(view => view.SharedActionId == "act-10").CountdownText);
        Assert.Equal("0 s", model.Items.First(view => view.SharedActionId == "act-11").CountdownText);
        Assert.Equal(2, model.AwaitingSelfAck);
    }

    [Fact]
    public void PartnerRoles_Always_Exclude_The_Initiator()
    {
        foreach (var role in RoleType.All)
        {
            var partners = CoopSharedActionModel.PartnerRoles(role);
            Assert.DoesNotContain(role, partners);
            Assert.Equal(RoleType.All.Count - 1, partners.Count);
        }

        Assert.Equal(RoleType.All.Count - 1, CoopSharedActionModel.PartnerRoles("role.dispatcher").Count);
    }

    [Fact]
    public void Allow_List_Matches_Mvp_Scope_And_Is_Case_Insensitive()
    {
        Assert.Equal(3, CoopSharedActionModel.AllowedActionTypes.Count);
        var model = new CoopSharedActionModel();
        Assert.True(model.IsAllowedAction("Shared.Escalate.Major-Incident"));
        Assert.False(model.IsAllowedAction("shared.escalate.everything"));
        Assert.Equal(20, CoopSharedActionModel.TimeoutSeconds);
    }

    private static SharedActionQueueDto Queue(
        string sessionId,
        SharedActionQueueItemDto[] items,
        int awaitingAck = 0,
        int resolved = 0,
        int conflict = 0,
        int expired = 0)
        => new(sessionId, awaitingAck, resolved, conflict, expired, items, Array.Empty<SessionTimelineItemDto>());

    private static SharedActionQueueItemDto Item(
        string sharedActionId,
        string incidentId,
        string actionType,
        string state,
        string requestedByRole,
        string[] requiredRoles,
        string[]? ackedRoles = null,
        string[]? botAssistedRoles = null,
        string resultCode = "",
        int secondsRemaining = 15)
        => new(
            sharedActionId,
            incidentId,
            actionType,
            state,
            requestedByRole,
            requiredRoles,
            ackedRoles ?? Array.Empty<string>(),
            botAssistedRoles ?? Array.Empty<string>(),
            Array.Empty<string>(),
            resultCode,
            secondsRemaining,
            BaseUtc,
            BaseUtc.AddSeconds(CoopSharedActionModel.TimeoutSeconds));

    private const string ActionType = "shared.lock.high-priority-lane";
    private const string StatePending = CoopSharedActionModel.StatePending;
    private const string StateResolved = CoopSharedActionModel.StateResolved;
    private const string StateConflict = CoopSharedActionModel.StateConflict;
}
