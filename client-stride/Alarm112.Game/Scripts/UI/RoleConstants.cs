// Shared role identifiers used by the menu/mission flow and the role HUD.
// Source of truth: docs/ui/30_ROLE_SELECTION_BOT_FILL_PREVIEW.md,
// docs/ui/01_UI_ROLE_HUDS.md.
//
// Engine-free on purpose (no Stride.Engine reference) so the same constants can be
// consumed by MenuFlowController, RoleHudController and the plain unit tests.
// Mirrors Alarm112.Domain.RoleType enum.
using System.Collections.Generic;

namespace Alarm112.Game.Scripts.UI;

/// <summary>Role type string constants (mirrors Alarm112.Domain.RoleType enum).</summary>
public static class RoleType
{
    public const string CallOperator          = "CallOperator";
    public const string Dispatcher            = "Dispatcher";
    public const string OperationsCoordinator = "OperationsCoordinator";
    public const string CrisisOfficer         = "CrisisOfficer";

    public static readonly IReadOnlyList<string> All = new[]
    {
        CallOperator, Dispatcher, OperationsCoordinator, CrisisOfficer
    };

    /// <summary>
    /// Server role ids arrive canonically or as legacy role.* aliases (docs/network/06,
    /// VerticalSliceFactory.NormalizeRole). The client mirrors that table so one roster
    /// shape feeds the role slots of docs/ui/30.
    /// </summary>
    public static bool TryNormalizeRole(string? rawRole, out string canonicalRole)
    {
        var value = (rawRole ?? string.Empty).Trim();
        switch (value.ToLowerInvariant())
        {
            case "role.operator":
            case "calloperator":
                canonicalRole = CallOperator;
                return true;
            case "role.dispatcher":
            case "dispatcher":
                canonicalRole = Dispatcher;
                return true;
            case "role.coordinator":
            case "operationscoordinator":
                canonicalRole = OperationsCoordinator;
                return true;
            case "role.crisis_officer":
            case "crisisofficer":
                canonicalRole = CrisisOfficer;
                return true;
            default:
                canonicalRole = string.Empty;
                return false;
        }
    }

    /// <summary>Short HUD tag for an AI bot occupant (docs/ui/30, docs/ai/06).</summary>
    public static string BotProfileFor(string roleType) => roleType switch
    {
        Dispatcher => "BOT-DYSPO",
        OperationsCoordinator => "BOT-OPS",
        CrisisOfficer => "BOT-KRYZ",
        _ => "BOT-OPER",
    };
}