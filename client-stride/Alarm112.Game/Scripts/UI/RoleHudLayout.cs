// Role-based HUD layout: which panels are dominant per role (docs/ui/01_UI_ROLE_HUDS.md).
//
// Engine-free on purpose (no Stride.Engine reference) so the same layout feeds the
// Stride renderer (StrideHudRenderSystem) and the plain unit tests. The renderer only
// emphasises the dominant region for the active role; it never gates hit-tests or panels,
// so coop/keyboard interaction stays identical to the v91 baseline.
//
// Server stays the authority for which role a player holds (VerticalSliceFactory.NormalizeRole);
// this type only projects the presentation emphasis and reuses RoleType.TryNormalizeRole
// so client and server agree on the canonical role id.
namespace Alarm112.Game.Scripts.UI;

/// <summary>Which HUD regions a role emphasises (max 1-2 dominant per docs/ui/01 rules).</summary>
public sealed record RoleHudLayout(
    string Role,
    string Title,
    bool IntakeDominant,
    bool DispatchDominant,
    bool EventsDominant,
    bool CityPressureDominant)
{
    /// <summary>Number of emphasised regions; docs/ui/01 caps this at 1-2 per role.</summary>
    public int DominantCount =>
        (IntakeDominant ? 1 : 0) + (DispatchDominant ? 1 : 0) +
        (EventsDominant ? 1 : 0) + (CityPressureDominant ? 1 : 0);

    /// <summary>
    /// Resolve the layout for a raw role id. Normalises legacy role.* aliases through
    /// RoleType.TryNormalizeRole; unknown or empty falls back to CallOperator, which
    /// matches ShiftHudModel.SetRole so a bad roster never yields an empty HUD.
    /// </summary>
    public static RoleHudLayout For(string? rawRole)
    {
        var canonical = RoleType.TryNormalizeRole(rawRole, out var normalized)
            ? normalized
            : RoleType.CallOperator;

        return canonical switch
        {
            // Operator: list of calls, transcript, category fields, quick actions, escalation
            // (docs/ui/01 "Operator"). Single dominant region = the left intake rail.
            RoleType.Dispatcher => new RoleHudLayout(
                canonical, "DYSPOZYTOR",
                IntakeDominant: false, DispatchDominant: true,
                EventsDominant: false, CityPressureDominant: false),
            // Koordynator: events board, global priorities, cross-event dependencies, resource
            // conflicts (docs/ui/01 "Koordynator"). Two dominants = events board + dispatch.
            RoleType.OperationsCoordinator => new RoleHudLayout(
                canonical, "KOORDYNATOR",
                IntakeDominant: false, DispatchDominant: true,
                EventsDominant: true, CityPressureDominant: false),
            // Oficer kryzysowy: city load, city mutators, system failures, blackout/global alerts
            // (docs/ui/01 "Oficer kryzysowy"). Single dominant region = the city map.
            RoleType.CrisisOfficer => new RoleHudLayout(
                canonical, "OFICER KRYZYSOWY",
                IntakeDominant: false, DispatchDominant: false,
                EventsDominant: false, CityPressureDominant: true),
            // Operator (default fallback): left intake rail dominant.
            _ => new RoleHudLayout(
                canonical, "OPERATOR",
                IntakeDominant: true, DispatchDominant: false,
                EventsDominant: false, CityPressureDominant: false),
        };
    }
}
