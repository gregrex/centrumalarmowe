// Source of truth: docs/implementation/60_COOP_LOBBY_REAL.md, docs/network/03_COOP_SESSION_LIFECYCLE.md, docs/ui/30_ROLE_SELECTION_BOT_FILL_PREVIEW.md
using System;
using System.Collections.Generic;
using System.Linq;
using Alarm112.Contracts;

namespace Alarm112.Game.Scripts.UI;

public sealed class CoopLobbyModelTests
{
    private const string Code = "K7H2QX";

    private static LobbyDto Waiting(string code, IReadOnlyCollection<LobbyPlayerDto> players, string? host, bool botFill = true, string state = LobbyStates.WaitingForPlayers, string? sessionId = null)
        => new("LOBBY-TEST", code, state, "SC-TEST", players, botFill, host, sessionId);

    private static LobbyPlayerDto Human(string id, string role, string name = "Gracz", bool connected = true, bool isReady = true)
        => new(id, name, role, false, isReady, connected);

    private static LobbyPlayerDto Bot(string role, string name = "BOT")
        => new("bot.test", name, role, true, true, true);

    [Fact]
    public void ApplyNull_ClearsLobby_AndStatusInvitesCreateOrJoin()
    {
        var model = new CoopLobbyModel();
        model.Apply(Waiting(Code, new[] { Human("p1", RoleType.CallOperator) }, "p1"), "p1");
        Assert.True(model.HasLobby);
        model.Apply(null);
        Assert.False(model.HasLobby);
        Assert.Empty(model.Slots);
        Assert.Equal("COOP — utwórz lobby albo dołącz kodem.", model.StatusText);
    }

    [Fact]
    public void HostAlone_OneHumanThreeOpen_HostCanStart()
    {
        var model = new CoopLobbyModel();
        model.Apply(Waiting(Code, new[] { Human("p1", RoleType.CallOperator) }, "p1"), "p1");
        Assert.Equal(4, model.Slots.Count);
        Assert.Equal(SlotState.PlayerAssigned, model.Slots[0].State);
        Assert.All(model.Slots.Skip(1), slot => Assert.Equal(SlotState.Open, slot.State));
        Assert.Equal(1, model.HumanCount);
        Assert.True(model.IsHost);
        Assert.True(model.CanStart);
        Assert.False(model.AllRolesFilled);
        Assert.Contains("Udostępnij kod albo wystartuj z botami.", model.StatusText);
    }

    [Fact]
    public void GuestWithHost_TwoHumans_GuestCannotStart_WaitsForHost()
    {
        var model = new CoopLobbyModel();
        model.Apply(Waiting(Code, new[]
        {
            Human("p1", RoleType.CallOperator, "Host"),
            Human("p2", RoleType.Dispatcher, "Gosc"),
        }, "p1"), "p2");
        Assert.Equal(2, model.HumanCount);
        Assert.False(model.IsHost);
        Assert.False(model.CanStart);
        Assert.Contains("Czekamy na start hosta.", model.StatusText);
        Assert.Contains($"gracze {2}/{4}.", model.StatusText);
    }

    [Fact]
    public void BotOccupant_MapsToBotAssigned_WithRoleProfile()
    {
        var model = new CoopLobbyModel();
        model.Apply(Waiting(Code, new[] { Bot(RoleType.Dispatcher, "BOT DYSPOSYTOR") }, null), "p1");
        var dispatcher = model.Slots.Single(slot => slot.RoleType == RoleType.Dispatcher);
        Assert.Equal(SlotState.BotAssigned, dispatcher.State);
        Assert.Equal("BOT-DYSPO", dispatcher.BotProfile);
        Assert.Equal(0, model.HumanCount);
    }

    [Fact]
    public void DisconnectedHuman_MapsToReconnectPending_AndStatusMentionsReconnect()
    {
        var model = new CoopLobbyModel();
        model.Apply(Waiting(Code, new[] { Human("p1", RoleType.CrisisOfficer, "Tomek", connected: false) }, "p1"), "p1");
        Assert.Equal(SlotState.ReconnectPending, model.Slots[3].State);
        Assert.Equal(1, model.ReconnectCount);
        Assert.Equal(0, model.HumanCount);
        Assert.Contains("Czekamy na reconnect gracza.", model.StatusText);
    }

    [Fact]
    public void LegacyRoleAliases_LandInCanonicalSlots()
    {
        var model = new CoopLobbyModel();
        model.Apply(Waiting(Code, new[]
        {
            Human("p1", "role.operator"),
            Human("p2", "role.crisis_officer"),
            Bot("role.dispatcher"),
            Bot("role.coordinator"),
        }, "p1"), "p1");
        Assert.Equal(SlotState.PlayerAssigned, model.Slots[0].State);
        Assert.Equal(SlotState.PlayerAssigned, model.Slots[3].State);
        Assert.Equal(SlotState.BotAssigned, model.Slots[1].State);
        Assert.Equal(SlotState.BotAssigned, model.Slots[2].State);
        Assert.True(model.AllRolesFilled);
    }

    [Fact]
    public void UnknownRoleId_IsIgnored_LeavingSlotOpen()
    {
        var model = new CoopLobbyModel();
        model.Apply(Waiting(Code, new[] { Human("p1", "role.pilot") }, "p1"), "p1");
        Assert.All(model.Slots, slot => Assert.Equal(SlotState.Open, slot.State));
        Assert.False(model.AllRolesFilled);
    }

    [Fact]
    public void JoinCodeDisplay_SplitsSixCharacterCode_KeepsOthersRaw()
    {
        var model = new CoopLobbyModel();
        model.Apply(Waiting("112ABC", Array.Empty<LobbyPlayerDto>(), null), "p1");
        Assert.Equal("112 ABC", model.JoinCodeDisplay);
        model.Apply(Waiting("ABCDE", Array.Empty<LobbyPlayerDto>(), null), "p1");
        Assert.Equal("ABCDE", model.JoinCodeDisplay);
    }

    [Fact]
    public void StartedLobby_IsStarted_HostCannotStartAgain()
    {
        var model = new CoopLobbyModel();
        model.Apply(Waiting(Code, new[] { Human("p1", RoleType.CallOperator) }, "p1", state: LobbyStates.InMatch, sessionId: "coop-1"), "p1");
        Assert.True(model.IsStarted);
        Assert.False(model.IsWaiting);
        Assert.True(model.IsHost);
        Assert.False(model.CanStart);
        Assert.Equal("LOBBY K7H 2QX — START, sesja gotowa.", model.StatusText);
    }

    [Fact]
    public void HostTransfer_IsHostAndCanStartRecomputed()
    {
        var lobby = Waiting(Code, new[]
        {
            Human("p1", RoleType.CallOperator),
            Human("p2", RoleType.Dispatcher),
        }, "p1");
        var model = new CoopLobbyModel();
        model.Apply(lobby, "p2");
        Assert.False(model.CanStart);
        model.Apply(lobby with { HostPlayerId = "p2" }, "p2");
        Assert.True(model.IsHost);
        Assert.True(model.CanStart);
    }

    [Fact]
    public void ApplyWithoutSelf_KeepsPreviousSelfPlayerId()
    {
        var model = new CoopLobbyModel();
        model.Apply(Waiting(Code, new[] { Human("p2", RoleType.Dispatcher) }, "p1"), "p2");
        model.Apply(Waiting(Code, new[] { Human("p2", RoleType.Dispatcher) }, "p1"));
        Assert.Equal("p2", model.SelfPlayerId);
        var dispatcher = model.Slots.Single(slot => slot.RoleType == RoleType.Dispatcher);
        Assert.True(dispatcher.IsSelf);
    }

    [Fact]
    public void SelfNotInLobby_NoSlotIsSelf()
    {
        var model = new CoopLobbyModel();
        model.Apply(Waiting(Code, new[] { Human("p1", RoleType.CallOperator) }, "p1"), "p9");
        Assert.DoesNotContain(model.Slots, slot => slot.IsSelf);
    }

    [Fact]
    public void FlowApplyCoopLobby_CopiesRosterIntoSlots_AndSelectsFirstHuman()
    {
        var flow = new MenuFlowController();
        flow.ApplyCoopLobby(Waiting(Code, new[]
        {
            Human("p1", RoleType.Dispatcher, "Dysp"),
            Human("p2", RoleType.CrisisOfficer, "Oficer"),
        }, "p1"), "p2");
        Assert.Equal(4, flow.Slots.Count);
        Assert.Equal(SlotState.PlayerAssigned, flow.Slots.Single(slot => slot.RoleType == RoleType.Dispatcher).State);
        Assert.Equal(SlotState.Open, flow.Slots[0].State);
        Assert.Equal(RoleType.Dispatcher, flow.SelectedRole);
        Assert.Equal(flow.CoopLobby.StatusText, flow.StatusMessage);
    }

    [Fact]
    public void FlowApplyCoopLobby_WithBots_ActivatesBotFill()
    {
        var flow = new MenuFlowController();
        flow.ApplyCoopLobby(Waiting(Code, new[]
        {
            Human("p1", RoleType.CallOperator),
            Bot(RoleType.Dispatcher),
            Bot(RoleType.OperationsCoordinator),
            Bot(RoleType.CrisisOfficer),
        }, "p1"), "p1");
        Assert.True(flow.BotFillActive);
        Assert.Equal("BOT-DYSPO", flow.Slots.Single(slot => slot.RoleType == RoleType.Dispatcher).BotProfile);
    }

    [Fact]
    public void FlowApplyNull_FallsBackToStarterSlots_OneHumanThreeBots()
    {
        var flow = new MenuFlowController();
        flow.ApplyCoopLobby(Waiting(Code, new[] { Human("p1", RoleType.Dispatcher) }, "p1"), "p1");
        flow.ApplyCoopLobby(null);
        Assert.False(flow.CoopLobby.HasLobby);
        Assert.Single(flow.Slots, slot => slot.State == SlotState.PlayerAssigned);
        Assert.Equal(3, flow.Slots.Count(slot => slot.State == SlotState.BotAssigned));
        Assert.True(flow.BotFillActive);
        Assert.Equal("COOP — utwórz lobby albo dołącz kodem.", flow.StatusMessage);
    }

    [Fact]
    public void FlowFreshWithLobby_SelectedRoleDefaultsToFirstHumanInCanonicalRoleOrder()
    {
        var flow = new MenuFlowController();
        Assert.Null(flow.SelectedRole);
        flow.ApplyCoopLobby(Waiting(Code, new[]
        {
            Human("p9", RoleType.OperationsCoordinator, "Gość"),
            Human("p1", RoleType.CallOperator, "Host"),
        }, "p1"), "p9");
        Assert.Equal(RoleType.CallOperator, flow.SelectedRole);
    }

    [Fact]
    public void BotFillDisabledFlag_IsProjectedFromDto()
    {
        var model = new CoopLobbyModel();
        model.Apply(Waiting(Code, new[] { Human("p1", RoleType.CallOperator) }, "p1", botFill: false), "p1");
        Assert.False(model.BotFillEnabled);
    }

    [Fact]
    public void Clear_ResetsEverythingToFreshModelShape()
    {
        var model = new CoopLobbyModel();
        model.Apply(Waiting(Code, new[] { Human("p1", RoleType.CallOperator) }, "p1"), "p1");
        model.Clear();
        Assert.False(model.HasLobby);
        Assert.Null(model.SelfPlayerId);
        Assert.True(model.BotFillEnabled);
        Assert.Empty(model.Slots);
    }

    [Fact]
    public void ReadyCheck_CountsReadyHumans_HostStillCanStart()
    {
        var model = new CoopLobbyModel();
        model.Apply(Waiting(Code, new[]
        {
            Human("p1", RoleType.CallOperator, "Host"),
            Human("p2", RoleType.Dispatcher, "Gosc", isReady: false),
        }, "p1", state: LobbyStates.ReadyCheck), "p1");
        Assert.True(model.IsReadyCheck);
        Assert.False(model.IsWaiting);
        Assert.Equal(2, model.HumanCount);
        Assert.Equal(1, model.ReadyCount);
        Assert.Equal(1, model.NotReadyCount);
        Assert.False(model.AllHumansReady);
        Assert.True(model.SelfIsReady);
        Assert.True(model.CanStart);
        Assert.Contains("Gotowi 1/2.", model.StatusText);
    }

    [Fact]
    public void ReadyCheck_GuestSeesFullReadyCounter_ButStillWaitsForHost()
    {
        var model = new CoopLobbyModel();
        model.Apply(Waiting(Code, new[]
        {
            Human("p1", RoleType.CallOperator, "Host"),
            Human("p2", RoleType.Dispatcher, "Gosc"),
        }, "p1", state: LobbyStates.ReadyCheck), "p2");
        Assert.True(model.AllHumansReady);
        Assert.Equal(2, model.ReadyCount);
        Assert.Equal(0, model.NotReadyCount);
        Assert.True(model.SelfIsReady);
        Assert.False(model.CanStart);
        Assert.Contains("Gotowi 2/2.", model.StatusText);
        Assert.Contains("Czekamy na start hosta.", model.StatusText);
    }

    [Fact]
    public void BotFill_NeverCountsAsReadyHuman_ReadyCounterStaysOnHumans()
    {
        var model = new CoopLobbyModel();
        model.Apply(Waiting(Code, new[]
        {
            Human("p1", RoleType.CallOperator, "Host", isReady: false),
            Bot(RoleType.Dispatcher),
            Bot(RoleType.OperationsCoordinator),
            Bot(RoleType.CrisisOfficer),
        }, "p1"), "p1");
        Assert.Equal(1, model.HumanCount);
        Assert.Equal(0, model.ReadyCount);
        Assert.Equal(1, model.NotReadyCount);
        Assert.False(model.AllHumansReady);
        Assert.False(model.SelfIsReady);
        Assert.True(model.AllRolesFilled);
        Assert.True(model.CanStart);
    }
}