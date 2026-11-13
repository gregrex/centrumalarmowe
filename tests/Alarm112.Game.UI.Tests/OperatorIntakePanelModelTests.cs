// Panel zgloszen operatora: projekcja migawki GET operator-intake, selekcje, lokalny sekundnik i
// skladanie requestu escalate (docs/ui/00, docs/implementation/66_OPERATOR_INTAKE_PANEL.md).
// Autorytetem jest SessionService.ApplyEscalation: testy pinia lustrzana walidacja SessionActionDto
// i etykiety HUD, nie druga prawde. Lokalny sekundnik NIE odpala zadnej akcji, bo serwer nie ma
// reguly deadline - wygasniecie to tylko tempo dla gracza, a karte z zewnątrz odda autorytet.
using System;
using System.Linq;
using Alarm112.Contracts;

namespace Alarm112.Game.Scripts.UI;

public class OperatorIntakePanelModelTests
{
    private static readonly DateTimeOffset BaseUtc = new(2026, 11, 12, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Apply_NullKeepsTheLastFrame_SoTheRailDoesNotGoDark()
    {
        var panel = RailWith(Card("u1"));

        panel.Apply(null);

        Assert.Single(panel.CardsInRail);
        Assert.Equal("u1", panel.CardsInRail[0].IncidentId);
        Assert.Equal(1, panel.RailCards);
    }

    [Fact]
    public void Apply_TrimsIdsAndLowerCasesStateAndPriority_DroppingBlankIncidents()
    {
        var panel = new OperatorIntakePanelModel();
        panel.Apply(RailFrame(Card("  u1  "), Card("   "), Card("u2", state: " ACTIVE ", priority: " CRITICAL ")));

        Assert.Equal(new[] { "u2", "u1" }, panel.CardsInRail.Select(card => card.IncidentId).ToArray());
        Assert.Equal("active", panel.CardsInRail[0].CardState);
        Assert.Equal("critical", panel.CardsInRail[0].Priority);
    }

    [Fact]
    public void Apply_CapsTheRailToTheMobileLimit_EvenWhenTheServerSendsMore()
    {
        var wide = new OperatorIntakePanelModel();
        wide.Apply(Frame(9, Card("u1"), Card("u2"), Card("u3"), Card("u4"), Card("u5")));
        Assert.Equal(3, wide.CardsInRail.Count);

        var zeroCap = new OperatorIntakePanelModel();
        zeroCap.Apply(Frame(0, Card("u1"), Card("u2")));
        Assert.Equal(2, zeroCap.CardsInRail.Count);

        var tight = new OperatorIntakePanelModel();
        tight.Apply(Frame(1, Card("u1"), Card("u2")));
        Assert.Single(tight.CardsInRail);
        Assert.Equal(1, tight.RailCards);
    }

    [Fact]
    public void Apply_OrdersEscalatedThenFailThenActive_AndPriorityInsideTheState()
    {
        var states = new OperatorIntakePanelModel();
        states.Apply(RailFrame(
            Card("a-high", "active", "high"),
            Card("e-low", "escalated", "low"),
            Card("f-low", "fail", "low")));

        Assert.Equal(new[] { "e-low", "f-low", "a-high" },
            states.CardsInRail.Select(card => card.IncidentId).ToArray());

        var priorities = new OperatorIntakePanelModel();
        priorities.Apply(RailFrame(
            Card("a-high", "active", "high"),
            Card("a-crit", "active", "critical"),
            Card("z-unknown", "new", "critical")));

        Assert.Equal(new[] { "a-crit", "a-high", "z-unknown" },
            priorities.CardsInRail.Select(card => card.IncidentId).ToArray());
    }

    [Fact]
    public void Apply_CountersDescribeTheRail_NotTheWholeServerFrame()
    {
        var panel = new OperatorIntakePanelModel();
        panel.Apply(Frame(1, Card("u-act", "active"), Card("u-esc", "escalated"), Card("u-fail", "fail")));

        Assert.Equal(new[] { "u-esc" }, panel.CardsInRail.Select(card => card.IncidentId).ToArray());
        Assert.Equal(0, panel.ActiveCards);
        Assert.Equal(1, panel.EscalatedCards);
        Assert.Equal(0, panel.FailedCards);
    }

    [Fact]
    public void SummaryText_WaitsForTheFirstFrame_ThenCountsTheRail()
    {
        var panel = new OperatorIntakePanelModel();
        Assert.False(panel.HasCards);
        Assert.Equal(OperatorIntakePanelModel.NoCardsText, panel.SummaryText);

        panel.Apply(RailFrame(Card("u1"), Card("u2", "escalated"), Card("u3", "fail")));
        Assert.Equal("KARTY 3  ESKALOWANE 1  FAIL 1", panel.SummaryText);
    }

    [Fact]
    public void Apply_DropsTheSelection_WhenThePickedCardLeftTheRail()
    {
        var panel = RailWith(Card("u1"), Card("u2"));
        Assert.True(panel.SelectCard("u1"));

        panel.Apply(RailFrame(Card("u2"), Card("u3")));

        Assert.Null(panel.SelectedCard);
    }

    [Fact]
    public void Countdown_SeedsOnceWithTheWireValue_PullsDoNotResetTheLocalClock()
    {
        var panel = RailWith(Card("u1", countdown: 120));
        panel.Tick(BaseUtc);
        panel.Tick(BaseUtc);
        Assert.Equal(118, panel.LocalCountdownSeconds("u1"));

        panel.Apply(RailFrame(Card("u1", countdown: 120)));

        Assert.Equal(118, panel.LocalCountdownSeconds("u1"));
        Assert.Equal(118, panel.CountdownSeconds("u1"));
    }

    [Fact]
    public void Countdown_CardLeavingActiveLosesTheLocalClock_TheAuthorityStoppedCounting()
    {
        var panel = RailWith(Card("u1", countdown: 120));
        panel.Tick(BaseUtc);
        Assert.Equal(119, panel.LocalCountdownSeconds("u1"));

        panel.Apply(RailFrame(Card("u1", "escalated", countdown: null)));

        Assert.Equal(0, panel.LocalCountdownSeconds("u1"));
        Assert.Equal(0, panel.CountdownSeconds("u1"));
    }

    [Fact]
    public void Countdown_ExpiresLocally_ButTheWireSeedKeepsShowing_BecauseTheServerHasNoDeadlineRule()
    {
        var panel = RailWith(Card("u1", countdown: 5));
        for (var tick = 0; tick < 5; tick++)
        {
            panel.Tick(BaseUtc);
        }

        Assert.Equal(0, panel.LocalCountdownSeconds("u1"));
        Assert.Equal(5, panel.CountdownSeconds("u1"));
    }

    [Fact]
    public void Countdown_ZeroFromTheWireSeedsTheDefaultWindow_NullMeansNoTimer()
    {
        var zero = RailWith(Card("u-zero", countdown: 0));
        Assert.Equal(OperatorIntakePanelModel.DefaultCountdownSeconds, zero.LocalCountdownSeconds("u-zero"));

        var none = RailWith(Card("u-null", countdown: null));
        Assert.Equal(0, none.LocalCountdownSeconds("u-null"));
        Assert.Equal(0, none.CountdownSeconds("u-null"));
    }

    [Fact]
    public void Countdown_BlankOrUnknownIncidentIdIsZero()
    {
        var panel = RailWith(Card("u1"));

        Assert.Equal(0, panel.LocalCountdownSeconds(null));
        Assert.Equal(0, panel.LocalCountdownSeconds("   "));
        Assert.Equal(0, panel.LocalCountdownSeconds("u9"));
        Assert.Equal(0, panel.CountdownSeconds("u9"));
    }

    [Fact]
    public void SetActorRole_BlankFallsBackToTheOperator_AndOnlyOperatorsMayEscalate()
    {
        var panel = new OperatorIntakePanelModel();
        Assert.Equal("CallOperator", panel.ActorRole);
        Assert.True(panel.ActorRoleAllowed);

        panel.SetActorRole("   ");
        Assert.Equal("CallOperator", panel.ActorRole);

        panel.SetActorRole(" Dispatcher ");
        Assert.Equal("Dispatcher", panel.ActorRole);
        Assert.False(panel.ActorRoleAllowed);

        panel.SetActorRole("calloperator");
        Assert.True(panel.ActorRoleAllowed);
    }

    [Fact]
    public void SelectCard_IsCaseInsensitive_OnTheWholeIdOnly()
    {
        var panel = RailWith(Card("u1"), Card("u2"));

        Assert.True(panel.SelectCard("U1"));
        Assert.Equal("u1", panel.SelectedCard!.IncidentId);
        Assert.False(panel.SelectCard(" u1 "));
        Assert.False(panel.SelectCard(null));
        Assert.False(panel.SelectCard("u9"));
    }

    [Fact]
    public void SelectAction_AcceptsOnlyTheEscalateWireCode()
    {
        var panel = new OperatorIntakePanelModel();

        Assert.False(panel.SelectAction((string?)null));
        Assert.False(panel.SelectAction("dispatch"));
        Assert.True(panel.SelectAction("  ESCALATE "));
        Assert.Equal(IntakeActionKind.Escalate, panel.SelectedAction);
        Assert.False(panel.SelectAction((IntakeActionKind?)null));
        Assert.Equal("ESKALUJ", panel.SelectedActionLabel);
    }

    [Fact]
    public void CycleCard_EmptyRailIsFalse_ThenWalksTheRailAndWrapsBothWays()
    {
        Assert.False(new OperatorIntakePanelModel().CycleCard());

        var panel = RailWith(Card("u1"), Card("u2"), Card("u3"));
        Assert.True(panel.CycleCard());
        Assert.Equal("u1", panel.SelectedCard!.IncidentId);
        panel.CycleCard();
        Assert.Equal("u2", panel.SelectedCard!.IncidentId);
        panel.CycleCard();
        Assert.Equal("u3", panel.SelectedCard!.IncidentId);
        panel.CycleCard();
        Assert.Equal("u1", panel.SelectedCard!.IncidentId);
        panel.CycleCard(-1);
        Assert.Equal("u3", panel.SelectedCard!.IncidentId);
    }

    [Fact]
    public void ValidationMessage_GoesCardThenEscalatedThenRoleThenAction()
    {
        var panel = RailWith(Card("u1"));
        Assert.Equal("WYBIERZ ZGLOSZENIE", panel.ValidationMessage());
        Assert.False(panel.CanSubmit());

        Assert.True(panel.SelectCard("u1"));
        Assert.True(panel.SelectAction("escalate"));
        Assert.Equal(string.Empty, panel.ValidationMessage());
        Assert.True(panel.CanSubmit());

        var escalated = RailWith(Card("u-esc", "escalated"));
        escalated.SelectCard("u-esc");
        Assert.Equal("ZGLOSZENIE JUZ ESKALOWANE", escalated.ValidationMessage());

        var wrongRole = RailWith(Card("u1"));
        wrongRole.SelectCard("u1");
        wrongRole.SetActorRole("Dispatcher");
        Assert.Equal("ROLA NIE JEST OPERATOREM", wrongRole.ValidationMessage());

        var noAction = RailWith(Card("u1"));
        noAction.SelectCard("u1");
        Assert.Equal("WYBIERZ AKCJE", noAction.ValidationMessage());
    }

    [Fact]
    public void BuildRequest_RefusesSessionIdsTheDtoRegexWouldReject()
    {
        var panel = Ready();

        Assert.Null(panel.BuildRequest(null, "client-local", "CallOperator"));
        Assert.Null(panel.BuildRequest("   ", "client-local", "CallOperator"));
        Assert.Null(panel.BuildRequest("bad session!", "client-local", "CallOperator"));
        Assert.Null(panel.BuildRequest("bad.session", "client-local", "CallOperator"));
        Assert.Null(panel.BuildRequest("bad/session", "client-local", "CallOperator"));
        Assert.Null(panel.BuildRequest(" s-1_x ", "client-local", "CallOperator"));
        Assert.NotNull(panel.BuildRequest("s-1_x", "client-local", "CallOperator"));
    }

    [Fact]
    public void BuildRequest_RefusesBlankOrOversizedActorIds()
    {
        var panel = Ready();

        Assert.Null(panel.BuildRequest("s-1", null, "CallOperator"));
        Assert.Null(panel.BuildRequest("s-1", "   ", "CallOperator"));
        Assert.Null(panel.BuildRequest("s-1", new string('a', 65), "CallOperator"));
        Assert.NotNull(panel.BuildRequest("s-1", new string('a', 64), "CallOperator"));
    }

    [Fact]
    public void BuildRequest_RefusesNonOperatorRoles_AndIncompleteSelections()
    {
        Assert.Null(Ready().BuildRequest("s-1", "client-local", "Dispatcher"));

        var noCard = new OperatorIntakePanelModel();
        noCard.Apply(RailFrame(Card("u1")));
        Assert.Null(noCard.BuildRequest("s-1", "client-local", "CallOperator"));

        var noAction = RailWith(Card("u1"));
        noAction.SelectCard("u1");
        Assert.Null(noAction.BuildRequest("s-1", "client-local", "CallOperator"));
    }

    [Fact]
    public void BuildRequest_KindOverrideSelectsTheAction_AndMirrorsTheServerDtoContract()
    {
        var panel = RailWith(Card("u1", category: "Med"));
        Assert.True(panel.SelectCard("u1"));

        var request = panel.BuildRequest("s-1", "client-local", null, IntakeActionKind.Escalate);

        Assert.NotNull(request);
        Assert.Equal("s-1", request.SessionId);
        Assert.Equal("client-local", request.ActorId);
        Assert.Equal("CallOperator", request.Role);
        Assert.Equal("escalate", request.ActionType);
        Assert.Contains("u1", request.PayloadJson);
        Assert.True(request.PayloadJson!.Length <= 1024);
        Assert.Equal(32, request.CorrelationId.Length);
        Assert.Equal(IntakeActionKind.Escalate, panel.SelectedAction);
    }

    [Fact]
    public void ApplyResult_NullChangesNothing_TheOutcomeStaysOnScreen()
    {
        var panel = Ready();
        panel.ApplyResult(new SessionActionResultDto(true, "s-1", "escalate", "Incident escalated."));

        panel.ApplyResult(null);

        Assert.Equal("ok", panel.LastResultCode);
        Assert.Equal("ZGLOSZENIE ESKALOWANE", panel.LastOutcomeMessage);
    }

    [Theory]
    [InlineData(true, "Incident escalated.", false, "ok", "ZGLOSZENIE ESKALOWANE")]
    [InlineData(true, "Already processed.", true, "duplicate", "AKCJA JUZ PRZETWORZONA")]
    [InlineData(false, "Incident inc-1 is already escalated.", false, "already_escalated", "ZGLOSZENIE JUZ ESKALOWANE")]
    [InlineData(false, "Incident inc-1 is already resolved.", false, "already_resolved", "ZGLOSZENIE ZAMKNIETE")]
    [InlineData(false, "Incident inc-9 was not found in this session.", false, "incident_not_found", "ZGLOSZENIE SPOZA SESJI")]
    [InlineData(false, "Action not accepted while session is in state closed.", false, "session_state", "SESJA NIE PRZYJMUJE AKCJI")]
    [InlineData(false, "PayloadJson is required.", false, "invalid_payload", "AKCJA ODRZUCONA")]
    [InlineData(false, "Nope.", false, "rejected", "AKCJA ODRZUCONA")]
    public void ApplyResult_TranslatesServerMessages_IntoHudCodesAndFallbacks(
        bool success, string message, bool duplicate, string expectedCode, string expectedMessage)
    {
        var panel = new OperatorIntakePanelModel();

        panel.ApplyResult(new SessionActionResultDto(success, "s-1", "escalate", message, duplicate));

        Assert.Equal(expectedCode, panel.LastResultCode);
        Assert.Equal(expectedMessage, panel.LastOutcomeMessage);
    }

    [Fact]
    public void ApplyResult_NeverLeaksRawServerText_IntoTheHudLabel()
    {
        var panel = new OperatorIntakePanelModel();
        var longMessage = string.Concat(Enumerable.Repeat("x", 90));

        panel.ApplyResult(new SessionActionResultDto(false, "s-1", "escalate", longMessage));
        Assert.Equal("AKCJA ODRZUCONA", panel.LastOutcomeMessage);
        Assert.True(panel.LastOutcomeMessage.Length <= 60);

        panel.ApplyResult(new SessionActionResultDto(true, "s-1", "escalate", longMessage));
        Assert.Equal("ZGLOSZENIE ESKALOWANE", panel.LastOutcomeMessage);
    }

    [Fact]
    public void ApplyResult_SuccessClearsTheLocalClock_DuplicateAndRejectionKeepIt()
    {
        var panel = RailWith(Card("u1", countdown: 120));
        panel.SelectCard("u1");
        panel.SelectAction("escalate");
        Assert.Equal(120, panel.LocalCountdownSeconds("u1"));

        panel.ApplyResult(new SessionActionResultDto(false, "s-1", "escalate", "Nope."));
        Assert.Equal(120, panel.LocalCountdownSeconds("u1"));

        panel.ApplyResult(new SessionActionResultDto(true, "s-1", "escalate", "Already processed.", true));
        Assert.Equal(120, panel.LocalCountdownSeconds("u1"));

        panel.ApplyResult(new SessionActionResultDto(true, "s-1", "escalate", "Incident escalated."));
        Assert.Equal(0, panel.LocalCountdownSeconds("u1"));
    }

    [Fact]
    public void Reset_NewJoinInheritsNeitherSelection_NorClocks_NorOutcomes()
    {
        var panel = RailWith(Card("u1", countdown: 120));
        panel.SelectCard("u1");
        panel.SelectAction("escalate");
        panel.ApplyResult(new SessionActionResultDto(true, "s-1", "escalate", "Incident escalated."));

        panel.Reset();

        Assert.Empty(panel.CardsInRail);
        Assert.False(panel.HasCards);
        Assert.Null(panel.SelectedCard);
        Assert.Null(panel.SelectedAction);
        Assert.Equal(0, panel.ActiveCards);
        Assert.Equal(0, panel.EscalatedCards);
        Assert.Equal(string.Empty, panel.LastOutcomeMessage);
        Assert.Equal(string.Empty, panel.LastResultCode);
        Assert.Equal(0, panel.CountdownSeconds("u1"));
        Assert.Equal(OperatorIntakePanelModel.NoCardsText, panel.SummaryText);
        Assert.Equal("AKCJA", panel.SelectedActionLabel);
    }

    [Fact]
    public void DetailText_OutcomeWins_ThenValidation_ThenTheReadyHint()
    {
        var panel = RailWith(Card("u1"));
        Assert.Equal("WYBIERZ ZGLOSZENIE", panel.DetailText);

        panel.SelectCard("u1");
        panel.SelectAction("escalate");
        Assert.Equal("SELEKCJA KOMPLETNA - WYSYLAJ", panel.DetailText);

        panel.ApplyResult(new SessionActionResultDto(false, "s-1", "escalate", "Incident inc-9 was not found in this session."));
        Assert.Equal("ZGLOSZENIE SPOZA SESJI", panel.DetailText);
    }

    [Fact]
    public void IntakeActions_AreTheOperatorOnlyEscalateSurface()
    {
        Assert.Equal(new[] { "CallOperator" }, IntakeActions.AllowedActorRoles);
        Assert.Single(IntakeActions.Kinds);
        Assert.Equal("escalate", IntakeActionKind.Escalate.WireCode());
        Assert.Equal("ESKALUJ", IntakeActionKind.Escalate.Label());
        Assert.Equal("PRZEKAZ DO DYSPOZYTORA", IntakeActionKind.Escalate.Detail());
        Assert.Equal("AKCJA", new OperatorIntakePanelModel().SelectedActionLabel);
    }

    [Fact]
    public void Apply_WiredCategoryOptionsBecomeTheFilterChips()
    {
        var frame = RailFrame(Card("u1", category: "Fire"), Card("u2", category: "Fire"), Card("u3", category: "Med"));
        var panel = new OperatorIntakePanelModel();

        panel.Apply(frame with { CategoryOptions = new[] { new OperatorIntakeCategoryOptionDto("Med", "MEDYCZNE", 1), new OperatorIntakeCategoryOptionDto("Fire", "POZAR", 2) } });

        Assert.Equal(new[] { "Med", "Fire" }, panel.CategoryOptions.Select(option => option.Key));
        Assert.Equal(new[] { 1, 2 }, panel.CategoryOptions.Select(option => option.Count));
        Assert.Equal("ALL", panel.CategoryFilterKey);
        Assert.False(panel.CategoryFilterActive);
    }

    [Fact]
    public void Apply_DerivesTheFilterChipsWhenTheServerSendsNone()
    {
        var panel = RailWith(Card("u1", category: "Med"), Card("u2", category: "Med"), Card("u3", category: "Fire"));

        Assert.Equal(new[] { "Med", "Fire" }, panel.CategoryOptions.Select(option => option.Key));
        Assert.Equal(new[] { 2, 1 }, panel.CategoryOptions.Select(option => option.Count));
        Assert.Equal(new[] { "Med", "Fire" }, panel.CategoryOptions.Select(option => option.Label));
    }

    [Fact]
    public void Apply_DerivedChipsMergeCategoriesThatDifferOnlyInCase()
    {
        var panel = RailWith(Card("u1", category: "Med"), Card("u2", category: "med"));

        Assert.Single(panel.CategoryOptions);
        Assert.Equal("Med", panel.CategoryOptions[0].Key);
        Assert.Equal(2, panel.CategoryOptions[0].Count);
    }

    [Fact]
    public void Apply_DerivedChipUsesTheCardLabelAndClampsItToTheHudWidth()
    {
        var panel = RailWith(Card("u1", category: "Med", categoryLabel: "MEDYCZNE BARDZO DUGA ETYKIETA"));

        Assert.Equal("Med", panel.CategoryOptions[0].Key);
        Assert.Equal("MEDYCZNE BARDZ", panel.CategoryOptions[0].Label);
    }

    [Fact]
    public void Apply_WiredChipsAreCappedToFour()
    {
        var frame = RailFrame();
        var panel = new OperatorIntakePanelModel();
        var five = new[]
        {
            new OperatorIntakeCategoryOptionDto("Fire", "POZAR", 1),
            new OperatorIntakeCategoryOptionDto("Med", "MEDYCZNE", 1),
            new OperatorIntakeCategoryOptionDto("Police", "POLICJA", 1),
            new OperatorIntakeCategoryOptionDto("Hazmat", "CHEMIA", 1),
            new OperatorIntakeCategoryOptionDto("Transit", "KOMUNIKACJA", 1),
        };

        panel.Apply(frame with { CategoryOptions = five });

        Assert.Equal(OperatorIntakePanelModel.MaxFilterChips, panel.CategoryOptions.Count);
        Assert.Equal(new[] { "Fire", "Med", "Police", "Hazmat" }, panel.CategoryOptions.Select(option => option.Key));
    }

    [Fact]
    public void Apply_WiredChipsWithoutCardsAreIgnored()
    {
        var frame = RailFrame(Card("u1", category: "Med"), Card("u2", category: "Fire"));
        var panel = new OperatorIntakePanelModel();

        panel.Apply(frame with { CategoryOptions = new[] { new OperatorIntakeCategoryOptionDto("Fire", "POZAR", 0), new OperatorIntakeCategoryOptionDto("Med", "MEDYCZNE", 1) } });

        Assert.Equal(new[] { "Med" }, panel.CategoryOptions.Select(option => option.Key));
    }

    [Fact]
    public void Apply_WiredChipsWithBlankKeysAreIgnored()
    {
        var frame = RailFrame(Card("u1", category: "Med"));
        var panel = new OperatorIntakePanelModel();

        panel.Apply(frame with { CategoryOptions = new[] { new OperatorIntakeCategoryOptionDto("   ", "X", 3), new OperatorIntakeCategoryOptionDto("Med", "MEDYCZNE", 1) } });

        Assert.Equal(new[] { "Med" }, panel.CategoryOptions.Select(option => option.Key));
    }

    [Fact]
    public void Apply_WiredChipsCannotStealTheAllChip()
    {
        var frame = RailFrame(Card("u1", category: "Med"));
        var panel = new OperatorIntakePanelModel();

        panel.Apply(frame with { CategoryOptions = new[] { new OperatorIntakeCategoryOptionDto("all", "WSZYSTKIE", 9), new OperatorIntakeCategoryOptionDto("Med", "MEDYCZNE", 1) } });

        Assert.Equal(new[] { "Med" }, panel.CategoryOptions.Select(option => option.Key));
    }

    [Fact]
    public void Apply_WiredChipKeysAreDeduplicatedAndOnlyTheFirstCountSurvives()
    {
        var frame = RailFrame(Card("u1", category: "Med"));
        var panel = new OperatorIntakePanelModel();

        panel.Apply(frame with { CategoryOptions = new[] { new OperatorIntakeCategoryOptionDto("Med", "MEDYCZNE", 1), new OperatorIntakeCategoryOptionDto("med", "INNA", 4) } });

        Assert.Single(panel.CategoryOptions);
        Assert.Equal(1, panel.CategoryOptions[0].Count);
    }

    [Fact]
    public void Apply_WiredChipWithoutALabelFallsBackToItsKey()
    {
        var frame = RailFrame(Card("u1", category: "Fire"));
        var panel = new OperatorIntakePanelModel();

        panel.Apply(frame with { CategoryOptions = new[] { new OperatorIntakeCategoryOptionDto("Fire", "   ", 1) } });

        Assert.Equal("Fire", panel.CategoryOptions[0].Label);
    }

    [Fact]
    public void Apply_WiredChipLabelsAreClampedToTheHudWidth()
    {
        var frame = RailFrame(Card("u1", category: "Fire"));
        var panel = new OperatorIntakePanelModel();

        panel.Apply(frame with { CategoryOptions = new[] { new OperatorIntakeCategoryOptionDto("Fire", "POZAR KRAPLEWICE WIELKIE", 1) } });

        Assert.Equal(OperatorIntakePanelModel.MaxCategoryLabelLength, panel.CategoryOptions[0].Label.Length);
        Assert.StartsWith("POZAR", panel.CategoryOptions[0].Label);
    }

    [Fact]
    public void CycleCategoryFilterWalksTheChipsAndComesBackToAll()
    {
        var frame = RailFrame(Card("u1", category: "Med"), Card("u2", category: "Fire"), Card("u3", category: "Police"));
        var panel = new OperatorIntakePanelModel();

        panel.Apply(frame with { CategoryOptions = new[] { new OperatorIntakeCategoryOptionDto("Med", "MEDYCZNE", 1), new OperatorIntakeCategoryOptionDto("Fire", "POZAR", 1), new OperatorIntakeCategoryOptionDto("Police", "POLICJA", 1) } });

        panel.CycleCategoryFilter();
        Assert.Equal("Med", panel.CategoryFilterKey);
        panel.CycleCategoryFilter();
        Assert.Equal("Fire", panel.CategoryFilterKey);
        panel.CycleCategoryFilter();
        Assert.Equal("Police", panel.CategoryFilterKey);
        panel.CycleCategoryFilter();
        Assert.Equal("ALL", panel.CategoryFilterKey);
        Assert.False(panel.CategoryFilterActive);
    }

    [Fact]
    public void CycleCategoryFilterKeepsAllWhenThereAreNoChips()
    {
        var panel = RailWith(Card("u1", category: "  "));

        Assert.Empty(panel.CategoryOptions);
        panel.CycleCategoryFilter();
        Assert.False(panel.CategoryFilterActive);
        Assert.Equal("ALL", panel.CategoryFilterKey);
    }

    [Fact]
    public void SetCategoryFilterAcceptsTheChipKeyCaseInsensitively()
    {
        var panel = FilteredPanel();

        panel.SetCategoryFilter("mED");

        Assert.Equal("Med", panel.CategoryFilterKey);
        Assert.True(panel.CategoryFilterActive);
    }

    [Fact]
    public void SetCategoryFilterAcceptsTheChipLabelCaseInsensitively()
    {
        var panel = FilteredPanel();

        panel.SetCategoryFilter("medyczne");

        Assert.Equal("Med", panel.CategoryFilterKey);
        Assert.Equal("MEDYCZNE", panel.CategoryFilterLabel);
    }

    [Fact]
    public void SetCategoryFilterOutsideTheDictionaryFallsBackToAll()
    {
        var panel = FilteredPanel();
        panel.SetCategoryFilter("Med");

        panel.SetCategoryFilter("ufo");

        Assert.False(panel.CategoryFilterActive);
        Assert.Equal("ALL", panel.CategoryFilterKey);
    }

    [Fact]
    public void SetCategoryFilterWithoutAValueClearsTheFilter()
    {
        var panel = FilteredPanel();

        panel.SetCategoryFilter(null);
        Assert.False(panel.CategoryFilterActive);
        panel.SetCategoryFilter("Med");
        panel.SetCategoryFilter("   ");
        Assert.False(panel.CategoryFilterActive);
        panel.SetCategoryFilter("Med");
        panel.SetCategoryFilter("all");
        Assert.False(panel.CategoryFilterActive);
    }

    [Fact]
    public void CategoryFilterLabelFollowsTheActiveChip()
    {
        var panel = FilteredPanel();

        Assert.Equal("WSZYSTKIE", panel.CategoryFilterLabel);
        panel.SetCategoryFilter("Med");
        Assert.Equal("MEDYCZNE", panel.CategoryFilterLabel);
    }

    [Fact]
    public void SummaryTextShowsTheActiveFilterAndTheWholeRailCounters()
    {
        var frame = RailFrame(Card("u1", category: "Med"), Card("u2", "escalated", category: "Med"), Card("u3", "fail", category: "Fire"));
        var panel = new OperatorIntakePanelModel();

        panel.Apply(frame with { CategoryOptions = new[] { new OperatorIntakeCategoryOptionDto("Med", "MEDYCZNE", 2), new OperatorIntakeCategoryOptionDto("Fire", "POZAR", 1) } });
        panel.SetCategoryFilter("Med");

        Assert.Equal("FILTR MEDYCZNE  KARTY 2  ESKALOWANE 1  FAIL 1", panel.SummaryText);
    }

    [Fact]
    public void SummaryTextWithoutAFilterCountsTheWholeRail()
    {
        var panel = RailWith(Card("u1", "active"), Card("u2", "escalated"), Card("u3", "fail"));

        Assert.Equal("KARTY 3  ESKALOWANE 1  FAIL 1", panel.SummaryText);
    }

    [Fact]
    public void SummaryTextSaysTheCategoryIsEmptyWhenNothingMatches()
    {
        var frame = RailFrame(Card("u1", category: "Fire"));
        var panel = new OperatorIntakePanelModel();

        panel.Apply(frame with { CategoryOptions = new[] { new OperatorIntakeCategoryOptionDto("Med", "MEDYCZNE", 1) } });
        panel.SetCategoryFilter("Med");

        Assert.Equal("BRAK ZGLOSZEN W KATEGORII", panel.SummaryText);
        Assert.False(panel.HasCards);
    }

    [Fact]
    public void CategorySummaryTextCountsEveryChip()
    {
        var frame = RailFrame(Card("u1", category: "Med"), Card("u2", category: "Med"), Card("u3", category: "Fire"));
        var panel = new OperatorIntakePanelModel();

        panel.Apply(frame with { CategoryOptions = new[] { new OperatorIntakeCategoryOptionDto("Med", "MEDYCZNE", 2), new OperatorIntakeCategoryOptionDto("Fire", "POZAR", 1) } });

        Assert.Equal("KATEGORIE  MEDYCZNE 2  POZAR 1", panel.CategorySummaryText);
    }

    [Fact]
    public void CategorySummaryTextSaysThereAreNoReportsWhenTheRailIsEmpty()
    {
        Assert.Equal("KATEGORIE: BRAK ZGLOSZEN", new OperatorIntakePanelModel().CategorySummaryText);
    }

    [Fact]
    public void CardsHiddenByTheFilterKeepTheirCountdownAndTheirCounters()
    {
        var frame = RailFrame(Card("u1", countdown: 90, category: "Med"), Card("u2", countdown: 60, category: "Fire"));
        var panel = new OperatorIntakePanelModel();

        panel.Apply(frame with { CategoryOptions = new[] { new OperatorIntakeCategoryOptionDto("Fire", "POZAR", 1), new OperatorIntakeCategoryOptionDto("Med", "MEDYCZNE", 1) } });
        panel.SetCategoryFilter("Fire");

        Assert.Equal(2, panel.ActiveCards);
        Assert.Equal(90, panel.LocalCountdownSeconds("u1"));
        Assert.DoesNotContain("u1", panel.CardsInRail.Select(card => card.IncidentId));
    }

    [Fact]
    public void RailCountersFollowTheFilteredCards()
    {
        var frame = RailFrame(Card("u1", category: "Med"), Card("u2", category: "Fire"));
        var panel = new OperatorIntakePanelModel();

        panel.Apply(frame with { CategoryOptions = new[] { new OperatorIntakeCategoryOptionDto("Med", "MEDYCZNE", 1), new OperatorIntakeCategoryOptionDto("Fire", "POZAR", 1) } });
        panel.SetCategoryFilter("Fire");

        Assert.True(panel.HasCards);
        Assert.Equal(1, panel.RailCards);
        Assert.Equal(new[] { "u2" }, panel.CardsInRail.Select(card => card.IncidentId));
    }

    [Fact]
    public void FilterClearsTheSelectionWhenTheSelectedCardLeavesTheRail()
    {
        var frame = RailFrame(Card("u1", category: "Med"), Card("u2", category: "Fire"));
        var panel = new OperatorIntakePanelModel();

        panel.Apply(frame with { CategoryOptions = new[] { new OperatorIntakeCategoryOptionDto("Med", "MEDYCZNE", 1), new OperatorIntakeCategoryOptionDto("Fire", "POZAR", 1) } });
        Assert.True(panel.SelectCard("u1"));

        panel.SetCategoryFilter("Fire");

        Assert.Null(panel.SelectedCard);
        Assert.False(panel.CanSubmit());
    }

    [Fact]
    public void ResetClearsTheFilterAndTheChips()
    {
        var panel = FilteredPanel();
        panel.SetCategoryFilter("Med");

        panel.Reset();

        Assert.Equal("ALL", panel.CategoryFilterKey);
        Assert.Empty(panel.CategoryOptions);
        Assert.Equal(OperatorIntakePanelModel.NoCardsText, panel.SummaryText);
    }

    [Fact]
    public void FilterIsDroppedWhenTheCategoryLeavesTheChips()
    {
        var panel = FilteredPanel();
        panel.SetCategoryFilter("Med");

        panel.Apply(RailFrame(Card("u3", category: "Fire")));

        Assert.False(panel.CategoryFilterActive);
        Assert.Equal("ALL", panel.CategoryFilterKey);
        Assert.Equal(new[] { "Fire" }, panel.CategoryOptions.Select(option => option.Key));
    }

    [Fact]
    public void CardCategoryLabelAlsoMatchesTheFilter()
    {
        var frame = RailFrame(Card("u1", category: "med-raw", categoryLabel: "MEDYCZNE"), Card("u2", category: "Fire"));
        var panel = new OperatorIntakePanelModel();

        panel.Apply(frame with { CategoryOptions = new[] { new OperatorIntakeCategoryOptionDto("MEDYCZNE", "MEDYCZNE", 1), new OperatorIntakeCategoryOptionDto("Fire", "POZAR", 1) } });
        panel.SetCategoryFilter("MEDYCZNE");

        Assert.Equal(new[] { "u1" }, panel.CardsInRail.Select(card => card.IncidentId));
    }

    private static OperatorIntakePanelModel FilteredPanel()
    {
        var frame = RailFrame(Card("u1", category: "Med"), Card("u2", category: "Fire"));
        var panel = new OperatorIntakePanelModel();
        panel.Apply(frame with { CategoryOptions = new[] { new OperatorIntakeCategoryOptionDto("Med", "MEDYCZNE", 1), new OperatorIntakeCategoryOptionDto("Fire", "POZAR", 1) } });
        return panel;
    }

    private static OperatorIntakeCardDto Card(
        string id,
        string state = "active",
        string priority = "high",
        int? countdown = 120,
        string category = "Med",
        string categoryLabel = "") =>
        new(id, "Zgloszenie " + id, category, state, priority, countdown, false, null, categoryLabel);

    private static OperatorIntakeStateDto Frame(int maxVisibleCards, params OperatorIntakeCardDto[] cards) =>
        new("s-1", "m-1", "active", 0, 0, 0, 0, maxVisibleCards, cards);

    private static OperatorIntakeStateDto RailFrame(params OperatorIntakeCardDto[] cards) =>
        Frame(OperatorIntakePanelModel.MaxVisibleCards, cards);

    private static OperatorIntakePanelModel RailWith(params OperatorIntakeCardDto[] cards)
    {
        var panel = new OperatorIntakePanelModel();
        panel.Apply(RailFrame(cards));
        return panel;
    }

    private static OperatorIntakePanelModel Ready()
    {
        var panel = RailWith(Card("u1"));
        panel.SelectCard("u1");
        panel.SelectAction("escalate");
        return panel;
    }
}
