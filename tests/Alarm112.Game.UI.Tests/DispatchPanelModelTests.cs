// Panel dyspozycji klienta: projekcja kadry serwera, selekcje, lokalne odliczanie cooldownu
// i skladanie requesta (docs/ui/00, docs/implementation/65_DISPATCH_PANEL.md).
// Autorytetem jest DispatchActionService - testy pinia lustrzana walidacja DTO i etykiety, nie druga prawda.
using System;
using System.Linq;
using Alarm112.Contracts;

namespace Alarm112.Game.Scripts.UI;

public class DispatchPanelModelTests
{
    private static readonly DateTimeOffset BaseUtc = new(2026, 11, 12, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Apply_OrdersUnitsByStatusRank_AndTrimsTheRailToMaxVisible()
    {
        var panel = new DispatchPanelModel();
        panel.Apply(Frame(Unit("u9","blocked"), Unit("u1","available"), Unit("u2","available", cooldown: 7), Unit("u3","cooldown", cooldown: 20), Unit("u4","on_route"), Unit("u5","returning")), null);

        Assert.Equal(4, panel.UnitsInRail.Count);
        Assert.Equal(new[] { "u1", "u2", "u5", "u4" }, panel.UnitsInRail.Select(u => u.UnitId).ToArray());
        Assert.Equal("available", panel.UnitsInRail[0].Status);
        Assert.Equal("on_route", panel.UnitsInRail[3].Status);
    }

    [Fact]
    public void Apply_DropsClosedIncidents_AndOrdersTargetsBySeverityThenOpenTime()
    {
        var panel = new DispatchPanelModel();
        panel.Apply(null, new[]
        {
            Incident("i-med", "medium", "open", BaseUtc.AddDays(2)),
            Incident("i-low", "low", "open", BaseUtc.AddDays(1)),
            Incident("i-crit", "critical", "closed", BaseUtc.AddDays(3)),
            Incident("i-crit2", "critical", "open", BaseUtc),
        });

        Assert.Equal(new[] { "i-crit2", "i-med", "i-low"}, panel.IncidentsInRail.Select(i => i.IncidentId).ToArray());
    }

    [Fact]
    public void Apply_MapsIncidentZonesOntoUnitCards()
    {
        var panel = new DispatchPanelModel();
        panel.Apply(Frame(Unit("u1", "available", 0, "i1")), new[] { Incident("i1", "high", "open", BaseUtc, "Stare Miasto") });

        Assert.Equal("Stare Miasto", panel.UnitsInRail[0].Zone);
    }

    [Fact]
    public void Apply_NullStatusFrame_KeepsTheLastUnitFrameSoTheRailNeverBlanks()
    {
        var panel = new DispatchPanelModel();
        panel.Apply(Frame(Unit("u1", "available")), new[] { Incident("i1", "high", "open") });
        panel.Apply(null, new[] { Incident("i2", "critical", "open") });

        Assert.Equal(new[] { "u1" }, panel.UnitsInRail.Select(u => u.UnitId).ToArray());
        Assert.Equal(new[] { "i2" }, panel.IncidentsInRail.Select(i => i.IncidentId).ToArray());
    }

    [Fact]
    public void SelectUnit_IsCaseInsensitive_AndRejectsIdsOutsideTheRail()
    {
        var panel = new DispatchPanelModel();
        panel.Apply(Frame(Unit("u1", "available")), null);

        Assert.True(panel.SelectUnit("U1"));
        Assert.Equal("u1", panel.SelectedUnit!.UnitId);
        Assert.False(panel.SelectUnit("ghost"));
        Assert.False(panel.SelectUnit(" u1 "));
    }

    [Fact]
    public void CycleUnit_WrapsForwardsAndBackwards_AndEmptyRailsRefuse()
    {
        var panel = new DispatchPanelModel();
        Assert.False(panel.CycleUnit());
        Assert.False(panel.CycleIncident());

        panel.Apply(Frame(Unit("a", "available"), Unit("b", "available")), null);
        Assert.True(panel.CycleUnit());
        Assert.Equal("a", panel.SelectedUnit!.UnitId);
        Assert.True(panel.CycleUnit());
        Assert.Equal("b", panel.SelectedUnit!.UnitId);
        Assert.True(panel.CycleUnit(-1));
        Assert.Equal("a", panel.SelectedUnit!.UnitId);
        Assert.True(panel.CycleUnit(-1));
        Assert.Equal("b", panel.SelectedUnit!.UnitId);
    }

    [Fact]
    public void SelectAction_WireCodesAreCaseInsensitive_AndUnknownCodeIsRejected()
    {
        Assert.True(new DispatchPanelModel().SelectAction("HOLD"));
        Assert.False(new DispatchPanelModel().SelectAction("teleport"));
    }

    [Fact]
    public void Validation_WalksSelectionOrderUntilTheFrameIsComplete()
    {
        var panel = new DispatchPanelModel();
        panel.Apply(Frame(Unit("u1", "available")), new[] { Incident("i1", "critical", "open") });

        Assert.Equal("WYBIERZ JEDNOSTKE", panel.ValidationMessage());
        Assert.True(panel.SelectUnit("u1"));
        Assert.Equal("WYBIERZ AKCJE", panel.ValidationMessage());
        Assert.True(panel.SelectAction("assign"));
        Assert.Equal("WYBIERZ ZGLOSZENIE", panel.ValidationMessage());
        Assert.True(panel.SelectIncident("i1"));
        Assert.Equal(string.Empty, panel.ValidationMessage());
        Assert.True(panel.CanSubmit());
        Assert.Equal("SELEKCJA KOMPLETNA - WYSYLAJ", panel.DetailText);
    }

    [Fact]
    public void Validation_BlockedUnitIsBlocked_LocalCooldownBeatsTheWireNumber()
    {
        var panel = new DispatchPanelModel();
        panel.Apply(Frame(Unit("u1", "available", cooldown: 7), Unit("u2", "blocked")), new[] { Incident("i1", "critical", "open") });

        Assert.True(panel.SelectUnit("u1"));
        panel.ApplyResult(new DispatchActionResultDto(true, "ok", string.Empty, 12, 0, false, false));
        Assert.Equal("COOLDOWN 12s", panel.ValidationMessage());
        Assert.False(panel.CanSubmit());

        Assert.True(panel.SelectUnit("u2"));
        Assert.Equal("JEDNOSTKA ZABLOKOWANA", panel.ValidationMessage());

        Assert.True(panel.SelectAction("hold"));
        _ = panel.SelectUnit("u1");
        Assert.Equal("COOLDOWN 12s", panel.ValidationMessage());
    }

    [Fact]
    public void Tick_CountsDownOnlyTheLocalReserve()
    {
        var panel = new DispatchPanelModel();
        panel.Apply(Frame(Unit("u1", "available")), null);
        Assert.True(panel.SelectUnit("u1"));
        panel.ApplyResult(new DispatchActionResultDto(true, "ok", string.Empty, 2, 0, false, false));
        Assert.Equal(2, panel.LocalCooldownSeconds("u1"));

        panel.Tick(BaseUtc);
        Assert.Equal(1, panel.LocalCooldownSeconds("u1"));
        panel.Tick(BaseUtc);
        Assert.Equal(0, panel.LocalCooldownSeconds("u1"));
        Assert.Equal(0, panel.LocalCooldownSeconds(null));
    }

    [Fact]
    public void Apply_AuthorityFrameWithoutCooldown_ReleasesTheLocalReserve()
    {
        var panel = new DispatchPanelModel();
        panel.Apply(Frame(Unit("u1", "available", cooldown: 9)), null);
        Assert.True(panel.SelectUnit("u1"));
        panel.ApplyResult(new DispatchActionResultDto(true, "ok", string.Empty, 12, 0, false, false));
        Assert.Equal(12, panel.LocalCooldownSeconds("u1"));

        panel.Apply(Frame(Unit("u1", "available")), null);

        Assert.Equal(0, panel.LocalCooldownSeconds("u1"));
        Assert.Equal("available", panel.UnitsInRail[0].Status);
        Assert.Equal("DOSTEPNE 1/1 / COOLDOWN 0", panel.SummaryText);
    }

    [Fact]
    public void Apply_ClearsSelectionsThatFellOffTheRail()
    {
        var panel = new DispatchPanelModel();
        panel.Apply(Frame(Unit("u1", "available"), Unit("u2", "available")), new[] { Incident("i1", "high", "open") });
        Assert.True(panel.SelectUnit("u2"));
        Assert.True(panel.SelectIncident("i1"));

        panel.Apply(Frame(Unit("u1", "available")), new[] { Incident("i9", "high", "open") });

        Assert.Null(panel.SelectedUnit);
        Assert.Null(panel.SelectedIncident);
    }

    [Fact]
    public void BuildRequest_CompleteSelectionMirrorsTheServerDtoContract()
    {
        var panel = CompletePanel();

        var request = panel.BuildRequest("session-1", "client-local", "OperationsCoordinator");

        Assert.NotNull(request);
        Assert.Equal("session-1", request.SessionId);
        Assert.Equal("OperationsCoordinator", request.ActorRole);
        Assert.Equal("assign", request.ActionType);
        Assert.Equal("u1", request.UnitId);
        Assert.Equal("i1", request.IncidentId);
        Assert.False(request.IsBot);
        Assert.Equal(32, request.CorrelationId!.Length);
    }

    [Fact]
    public void BuildRequest_HoldLeavesTargetEmpty_AndKindOverrideSelectsTheAction()
    {
        var panel = new DispatchPanelModel();
        panel.Apply(Frame(Unit("u1", "available")), null);
        Assert.True(panel.SelectUnit("u1"));

        var request = panel.BuildRequest("s1", "client-local", null, DispatchActionKind.Hold);

        Assert.NotNull(request);
        Assert.Equal("hold", request.ActionType);
        Assert.Null(request.IncidentId);
        Assert.Equal("Dispatcher", request.ActorRole);
    }

    [Fact]
    public void BuildRequest_RejectsSessionIdsTheServerWouldRejectWith400()
    {
        var panel = CompletePanel();

        Assert.Null(panel.BuildRequest(null, "client-local", "Dispatcher"));
        Assert.Null(panel.BuildRequest(string.Empty, "client-local", "Dispatcher"));
        Assert.Null(panel.BuildRequest("bad session!", "client-local", "Dispatcher"));
        Assert.Null(panel.BuildRequest("bad.session", "client-local", "Dispatcher"));
        Assert.Null(panel.BuildRequest("bad/session", "client-local", "Dispatcher"));
    }

    [Fact]
    public void BuildRequest_RejectsActorAndRoleShapesFromTheDtoRules()
    {
        var panel = CompletePanel();

        Assert.Null(panel.BuildRequest("s1", null, "Dispatcher"));
        Assert.Null(panel.BuildRequest("s1", new string('a', 65), "Dispatcher"));
        Assert.Null(panel.BuildRequest("s1", "client-local", "CallOperator"));

        var request = panel.BuildRequest("s1", new string('a', 64), "crisisofficer");
        Assert.NotNull(request);
        Assert.Equal("crisisofficer", request.ActorRole);
    }

    [Fact]
    public void ApplyResult_DuplicateOnlyReports_WithoutTouchingCooldowns()
    {
        var panel = CompletePanel();

        panel.ApplyResult(new DispatchActionResultDto(false, "duplicate", string.Empty, 20, 0, false, true));

        Assert.Equal("AKCJA JUZ PRZETWORZONA", panel.LastOutcomeMessage);
        Assert.Equal(0, panel.LocalCooldownSeconds("u1"));
        Assert.NotNull(panel.SelectedUnit);
    }

    [Fact]
    public void ApplyResult_CooldownFallbackMessage_ComesFromTheServerCodeNotTheClient()
    {
        var panel = CompletePanel();

        panel.ApplyResult(new DispatchActionResultDto(false, "cooldown_active", "   ", 0, 0, false, false));

        Assert.Equal("JEDNOSTKA W COOLDOWNIE", panel.LastOutcomeMessage);
        Assert.Equal("cooldown_active", panel.LastResultCode);
        Assert.NotNull(panel.SelectedUnit);
    }

    [Fact]
    public void ApplyResult_AcceptedHold_ClearsTheTargetAndArmsTheLocalCooldown()
    {
        var panel = new DispatchPanelModel();
        panel.Apply(Frame(Unit("u1", "available")), new[] { Incident("i1", "high", "open") });
        Assert.True(panel.SelectUnit("u1"));
        Assert.True(panel.SelectAction("hold"));

        panel.ApplyResult(new DispatchActionResultDto(true, "ok", string.Empty, 20, -2, false, false));

        Assert.Equal("AKCJA PRZYJETA", panel.LastOutcomeMessage);
        Assert.Null(panel.SelectedIncident);
        Assert.Equal(20, panel.LocalCooldownSeconds("u1"));
    }

    [Fact]
    public void ApplyResult_StaleTargetCodes_ClearBothSelections()
    {
        var panel = CompletePanel();

        panel.ApplyResult(new DispatchActionResultDto(false, "unit_not_found", string.Empty, 0, 0, false, false));

        Assert.Null(panel.SelectedUnit);
        Assert.Null(panel.SelectedIncident);
        Assert.Equal("JEDNOSTKA SPOZA SESJI", panel.LastOutcomeMessage);

        panel = CompletePanel();
        panel.ApplyResult(new DispatchActionResultDto(false, "incident_closed", string.Empty, 0, 0, false, false));

        Assert.Null(panel.SelectedUnit);
        Assert.Null(panel.SelectedIncident);
    }

    [Fact]
    public void Counters_ExcludeBlockedAndCoolingUnitsFromTheFreePool()
    {
        var panel = new DispatchPanelModel();
        panel.Apply(Frame(Unit("u1", "available"), Unit("u2", "blocked"), Unit("u3", "available")), null);
        Assert.True(panel.SelectUnit("u3"));
        panel.ApplyResult(new DispatchActionResultDto(true, "ok", string.Empty, 7, 0, false, false));

        Assert.Equal(1, panel.AvailableUnits);
        Assert.Equal("DOSTEPNE 1/3 / COOLDOWN 1", panel.SummaryText);
    }

    [Fact]
    public void Summary_WithoutUnitsSaysSo_InsteadOfInventingCounts()
    {
        var panel = new DispatchPanelModel();

        Assert.False(panel.HasUnits);
        Assert.Equal(DispatchPanelModel.NoUnitsText, panel.SummaryText);
    }

    [Fact]
    public void ActionTable_MirrorsTheServerCooldownsAndCodes()
    {
        Assert.Equal("assign", DispatchActionKind.Assign.WireCode());
        Assert.Equal("reroute", DispatchActionKind.Reroute.WireCode());
        Assert.Equal("reinforce", DispatchActionKind.Reinforce.WireCode());
        Assert.Equal("hold", DispatchActionKind.Hold.WireCode());
        Assert.Equal(0, DispatchActions.CooldownSecondsFor(DispatchActionKind.Assign));
        Assert.Equal(10, DispatchActions.CooldownSecondsFor(DispatchActionKind.Reroute));
        Assert.Equal(15, DispatchActions.CooldownSecondsFor(DispatchActionKind.Reinforce));
        Assert.Equal(20, DispatchActions.CooldownSecondsFor(DispatchActionKind.Hold));
    }

    [Fact]
    public void ActionTable_MirrorsTheServerScoreDeltas()
    {
        Assert.Equal(10, DispatchActions.ScoreDeltaFor(DispatchActionKind.Assign));
        Assert.Equal(5, DispatchActions.ScoreDeltaFor(DispatchActionKind.Reroute));
        Assert.Equal(8, DispatchActions.ScoreDeltaFor(DispatchActionKind.Reinforce));
        Assert.Equal(-2, DispatchActions.ScoreDeltaFor(DispatchActionKind.Hold));
    }

    [Fact]
    public void RequiresIncident_OnlyHoldMaySkipTheTarget()
    {
        Assert.True(DispatchActions.RequiresIncident(DispatchActionKind.Assign));
        Assert.True(DispatchActions.RequiresIncident(DispatchActionKind.Reroute));
        Assert.True(DispatchActions.RequiresIncident(DispatchActionKind.Reinforce));
        Assert.False(DispatchActions.RequiresIncident(DispatchActionKind.Hold));
    }

    [Fact]
    public void Reset_BlanksEverythingForAFreshJoin()
    {
        var panel = CompletePanel();
        panel.ApplyResult(new DispatchActionResultDto(true, "ok", string.Empty, 20, 10, false, false));

        panel.Reset();

        Assert.False(panel.HasUnits);
        Assert.Null(panel.SelectedUnit);
        Assert.Null(panel.SelectedAction);
        Assert.Equal(0, panel.LocalCooldownSeconds("u1"));
        Assert.Equal(string.Empty, panel.LastOutcomeMessage);
        Assert.Equal(0, panel.AvailableUnits);
    }

    private static DispatchPanelModel CompletePanel()
    {
        var panel = new DispatchPanelModel();
        panel.Apply(Frame(Unit("u1", "available")), new[] { Incident("i1", "critical", "open") });
        Assert.True(panel.SelectUnit("u1"));
        Assert.True(panel.SelectAction("assign"));
        Assert.True(panel.SelectIncident("i1"));
        return panel;
    }

    private static DispatcherUnitCooldownsDto Frame(params DispatcherUnitStatusDto[] units)
        => new("session-1", "mission-1", units);

    private static DispatcherUnitStatusDto Unit(string id, string status, int cooldown = 0, string? assigned = null)
        => new(id, "Jednostka " + id, "ambulance", status, cooldown, null, assigned, null);

    private static IncidentDto Incident(string id, string severity, string status, DateTimeOffset? openedAt = null, string zone = "Centrum")
        => new(id, "Zgloszenie " + id, "fire", severity, zone, status, openedAt ?? BaseUtc);
}
