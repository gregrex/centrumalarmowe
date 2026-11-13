// Quick play is the role-selection screen of the slice (docs/ui/30): solo puts the local
// player in CallOperator and lets AI bots fill the rest, so the chips preview the roster and
// bot-fill rather than faking a different server-authoritative role.
//
// Engine-free on purpose (no Stride.Engine reference) so the same projection feeds the Stride
// renderer (StrideHudRenderSystem.DrawQuickPlayRoleSelection) and the plain unit tests. The
// renderer only presents slot text/colour; the server stays the authority for the role a real
// player holds (VerticalSliceFactory.NormalizeRole), so nothing here can claim another role.
//
// MVP note (AGENTS.md 5/7): docs/ui/30 also lists difficulty, a recommended tag, bonus/risk and
// bot weak-spot / comm-frequency preview. There is no config source for those fields yet
// (data/config/ai_bots.json + bot_profiles.json carry id/style/cooldown/risk only), so a card
// shows only what the live slot + RoleHudLayout already know. Integration point: a future role
// catalog config would feed the extra preview lines (docs/implementation/68).
using System.Collections.Generic;
using System.Linq;

namespace Alarm112.Game.Scripts.UI;

/// <summary>One role card as drawn on the QuickPlay role-selection screen (docs/ui/30).</summary>
public sealed record RoleCardPreview(
    string Role,
    string Title,
    string StateLabel,
    string Occupant,
    string BotPreview,
    bool Selected);

/// <summary>
/// Projects the live role slots onto the QuickPlay cards. Kept apart from MenuFlowController so
/// the renderer and the tests share one readable source for the slot-state label, the bot-fill
/// preview and the roster line.
/// </summary>
public static class RoleSelectionPreview
{
    /// <summary>Polish label for a slot state shown on a card (docs/ui/30 "slot state").</summary>
    public static string StateLabel(SlotState state) => state switch
    {
        SlotState.Open => "WOLNA",
        SlotState.Reserved => "REZERWACJA",
        SlotState.LockedByMode => "ZABLOKOWANA",
        SlotState.BotAssigned => "BOT AI",
        SlotState.PlayerAssigned => "GRACZ",
        SlotState.ReconnectPending => "RECONNECT",
        _ => "NEDOSTEPNA",
    };

    /// <summary>Builds card previews from the live slots; caps at the four canonical roles.</summary>
    public static IReadOnlyList<RoleCardPreview> Build(IReadOnlyList<RoleSlot>? slots, string? selectedRole)
    {
        var cards = new List<RoleCardPreview>();
        if (slots is null)
            return cards;

        for (var i = 0; i < slots.Count && i < RoleType.All.Count; i++)
        {
            var slot = slots[i];
            cards.Add(new RoleCardPreview(
                slot.RoleType,
                RoleHudLayout.For(slot.RoleType).Title,
                StateLabel(slot.State),
                slot.Occupant,
                slot.State == SlotState.BotAssigned ? slot.BotProfile : string.Empty,
                slot.RoleType == selectedRole));
        }

        return cards;
    }

    /// <summary>Roster line "GRACZE n / BOTY m" counting real players vs AI fill (docs/ui/30).</summary>
    public static string RosterSummary(IReadOnlyList<RoleSlot>? slots)
    {
        var players = slots?.Count(static slot => slot.State == SlotState.PlayerAssigned) ?? 0;
        var bots = slots?.Count(static slot => slot.State == SlotState.BotAssigned) ?? 0;
        return "GRACZE " + players + " / BOTY " + bots;
    }

    /// <summary>Roster line for a set of already-built cards (used by the renderer fallback).</summary>
    public static string RosterSummary(IReadOnlyList<RoleCardPreview>? cards)
    {
        var playerLabel = StateLabel(SlotState.PlayerAssigned);
        var botLabel = StateLabel(SlotState.BotAssigned);
        var players = cards?.Count(card => card.StateLabel == playerLabel) ?? 0;
        var bots = cards?.Count(card => card.StateLabel == botLabel) ?? 0;
        return "GRACZE " + players + " / BOTY " + bots;
    }

    /// <summary>
    /// Solo preview used if the slots were never initialised: the local player is CallOperator
    /// and the other three are AI bots, matching GameSessionManager (RoleType stays CallOperator
    /// plus three bot fills). selectedRole defaults to CallOperator so one card is always marked.
    /// </summary>
    public static IReadOnlyList<RoleCardPreview> PreviewSolo(string? selectedRole)
    {
        var chosen = string.IsNullOrEmpty(selectedRole) ? RoleType.CallOperator : selectedRole;
        var cards = new List<RoleCardPreview>();
        foreach (var role in RoleType.All)
        {
            var isPlayer = role == RoleType.CallOperator;
            cards.Add(new RoleCardPreview(
                role,
                RoleHudLayout.For(role).Title,
                StateLabel(isPlayer ? SlotState.PlayerAssigned : SlotState.BotAssigned),
                isPlayer ? "GRACZ LOKALNY" : "BOT",
                isPlayer ? string.Empty : RoleType.BotProfileFor(role),
                role == chosen));
        }

        return cards;
    }
}
