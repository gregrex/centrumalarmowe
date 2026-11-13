// Tests for the QuickPlay role-selection / bot-fill preview cards (docs/ui/30). The preview
// projects the live slots onto readable card text; it never changes the server-authoritative
// role, and the solo fallback keeps the local player on CallOperator plus three bot fills.
namespace Alarm112.Game.Scripts.UI;

public class RoleSelectionPreviewTests
{
    [Fact]
    public void StateLabel_MapsEverySlotStateToPolish()
    {
        Assert.Equal("WOLNA", RoleSelectionPreview.StateLabel(SlotState.Open));
        Assert.Equal("REZERWACJA", RoleSelectionPreview.StateLabel(SlotState.Reserved));
        Assert.Equal("ZABLOKOWANA", RoleSelectionPreview.StateLabel(SlotState.LockedByMode));
        Assert.Equal("BOT AI", RoleSelectionPreview.StateLabel(SlotState.BotAssigned));
        Assert.Equal("GRACZ", RoleSelectionPreview.StateLabel(SlotState.PlayerAssigned));
        Assert.Equal("RECONNECT", RoleSelectionPreview.StateLabel(SlotState.ReconnectPending));
        Assert.Equal("NEDOSTEPNA", RoleSelectionPreview.StateLabel(SlotState.Unavailable));
    }

    [Fact]
    public void Build_NullSlots_YieldNoCards()
    {
        Assert.Empty(RoleSelectionPreview.Build(null, RoleType.CallOperator));
    }

    [Fact]
    public void Build_CapsAtTheFourCanonicalRoles()
    {
        var slots = new List<RoleSlot>();
        for (var i = 0; i < 5; i++)
            slots.Add(new RoleSlot(RoleType.All[i % RoleType.All.Count], SlotState.Open, string.Empty, string.Empty));
        Assert.Equal(RoleType.All.Count, RoleSelectionPreview.Build(slots, null).Count);
    }

    [Fact]
    public void Build_TitleComesFromRoleHudLayout()
    {
        var slots = new[] { new RoleSlot(RoleType.Dispatcher, SlotState.Open, string.Empty, string.Empty) };
        var card = Assert.Single(RoleSelectionPreview.Build(slots, null));
        Assert.Equal("DYSPOZYTOR", card.Title);
    }

    [Fact]
    public void Build_MarksOnlyTheSelectedRole()
    {
        var slots = SoloSlots();
        var cards = RoleSelectionPreview.Build(slots, RoleType.OperationsCoordinator);
        Assert.Single(cards, card => card.Selected);
        Assert.Equal(RoleType.OperationsCoordinator, cards.Single(card => card.Selected).Role);
    }

    [Fact]
    public void Build_CarriesBotPreviewOnlyForBotSlots()
    {
        var slots = SoloSlots();
        var cards = RoleSelectionPreview.Build(slots, RoleType.CallOperator);
        Assert.Equal(string.Empty, cards.Single(c => c.Role == RoleType.CallOperator).BotPreview);
        Assert.Equal("BOT-DYSPO", cards.Single(c => c.Role == RoleType.Dispatcher).BotPreview);
    }

    [Fact]
    public void Build_StateLabelMatchesTheSlotState()
    {
        var slots = new[] { new RoleSlot(RoleType.CrisisOfficer, SlotState.ReconnectPending, "BOT", "BOT-KRYZ") };
        var card = Assert.Single(RoleSelectionPreview.Build(slots, null));
        Assert.Equal("RECONNECT", card.StateLabel);
    }

    [Fact]
    public void RosterSummary_CountsPlayersAgainstBots()
    {
        Assert.Equal("GRACZE 1 / BOTY 3", RoleSelectionPreview.RosterSummary(SoloSlots()));
    }

    [Fact]
    public void RosterSummary_NullSlots_ReportNobody()
    {
        Assert.Equal("GRACZE 0 / BOTY 0", RoleSelectionPreview.RosterSummary((IReadOnlyList<RoleSlot>?)null));
    }

    [Fact]
    public void RosterSummary_OnCardsAgreesWithTheSlotCount()
    {
        var cards = RoleSelectionPreview.Build(SoloSlots(), RoleType.CallOperator);
        Assert.Equal(RoleSelectionPreview.RosterSummary(SoloSlots()), RoleSelectionPreview.RosterSummary(cards));
    }

    [Fact]
    public void PreviewSolo_YieldsFourCards()
    {
        Assert.Equal(4, RoleSelectionPreview.PreviewSolo(null).Count);
    }

    [Fact]
    public void PreviewSolo_LocalPlayerStaysOperator_AndIsDefaultSelected()
    {
        var cards = RoleSelectionPreview.PreviewSolo(null);
        var player = cards.Single(c => c.Role == RoleType.CallOperator);
        Assert.Equal("GRACZ", player.StateLabel);
        Assert.Equal("GRACZ LOKALNY", player.Occupant);
        Assert.True(player.Selected);
    }

    [Fact]
    public void PreviewSolo_OtherRolesAreBotsWithProfiles()
    {
        var cards = RoleSelectionPreview.PreviewSolo(null);
        var bots = cards.Where(c => c.Role != RoleType.CallOperator).ToList();
        Assert.All(bots, card =>
        {
            Assert.Equal("BOT AI", card.StateLabel);
            Assert.Equal("BOT", card.Occupant);
            Assert.Equal(RoleType.BotProfileFor(card.Role), card.BotPreview);
        });
    }

    [Fact]
    public void PreviewSolo_HonoursAnExplicitSelectedRole()
    {
        var cards = RoleSelectionPreview.PreviewSolo(RoleType.Dispatcher);
        Assert.Single(cards, c => c.Selected);
        Assert.Equal(RoleType.Dispatcher, cards.Single(c => c.Selected).Role);
    }

    private static List<RoleSlot> SoloSlots() =>
        Enumerable.Range(0, RoleType.All.Count)
            .Select(i => i == 0
                ? new RoleSlot(RoleType.All[0], SlotState.PlayerAssigned, "GRACZ LOKALNY", string.Empty)
                : new RoleSlot(RoleType.All[i], SlotState.BotAssigned, "BOT", RoleType.BotProfileFor(RoleType.All[i])))
            .ToList();
}
