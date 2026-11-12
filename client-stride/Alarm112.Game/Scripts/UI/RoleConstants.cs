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
}