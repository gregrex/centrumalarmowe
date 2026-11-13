// Tests for the role-based HUD emphasis (docs/ui/01_UI_ROLE_HUDS.md "Zasady wspolne":
// max 1-2 dominanty na ekranie). The layout is the single client truth for which region a
// role cares about; it is derived from the canonical role and never invents extra dominants.
namespace Alarm112.Game.Scripts.UI;

public class RoleHudLayoutTests
{
    [Fact]
    public void Operator_EmphasisesIntakeRailOnly()
    {
        var layout = RoleHudLayout.For(RoleType.CallOperator);

        Assert.Equal(RoleType.CallOperator, layout.Role);
        Assert.Equal("OPERATOR", layout.Title);
        Assert.True(layout.IntakeDominant);
        Assert.False(layout.DispatchDominant);
        Assert.False(layout.EventsDominant);
        Assert.False(layout.CityPressureDominant);
        Assert.Equal(1, layout.DominantCount);
    }

    [Fact]
    public void Dispatcher_EmphasisesDispatchOnly()
    {
        var layout = RoleHudLayout.For(RoleType.Dispatcher);

        Assert.Equal("DYSPOZYTOR", layout.Title);
        Assert.True(layout.DispatchDominant);
        Assert.False(layout.IntakeDominant);
        Assert.Equal(1, layout.DominantCount);
    }

    [Fact]
    public void Coordinator_EmphasisesEventsAndDispatch()
    {
        var layout = RoleHudLayout.For(RoleType.OperationsCoordinator);

        Assert.Equal("KOORDYNATOR", layout.Title);
        Assert.True(layout.EventsDominant);
        Assert.True(layout.DispatchDominant);
        Assert.False(layout.CityPressureDominant);
        Assert.Equal(2, layout.DominantCount);
    }

    [Fact]
    public void CrisisOfficer_EmphasisesCityPressureOnly()
    {
        var layout = RoleHudLayout.For(RoleType.CrisisOfficer);

        Assert.Equal("OFICER KRYZYSOWY", layout.Title);
        Assert.True(layout.CityPressureDominant);
        Assert.Equal(1, layout.DominantCount);
    }

    [Fact]
    public void For_LegacyAlias_NormalisesBeforeEmphasis()
    {
        var layout = RoleHudLayout.For("role.coordinator");

        Assert.Equal(RoleType.OperationsCoordinator, layout.Role);
        Assert.True(layout.EventsDominant);
        Assert.True(layout.DispatchDominant);
    }

    [Fact]
    public void For_UnknownOrEmpty_FallsBackToOperatorLayout()
    {
        var unknown = RoleHudLayout.For("ghost");
        var empty = RoleHudLayout.For(null);

        Assert.Equal(RoleType.CallOperator, unknown.Role);
        Assert.True(unknown.IntakeDominant);
        Assert.Equal(RoleType.CallOperator, empty.Role);
        Assert.Equal("OPERATOR", empty.Title);
    }

    [Fact]
    public void For_EveryCanonicalRole_RespectsOneOrTwoDominantRule()
    {
        foreach (var role in RoleType.All)
        {
            var layout = RoleHudLayout.For(role);
            Assert.InRange(layout.DominantCount, 1, 2);
            Assert.False(string.IsNullOrWhiteSpace(layout.Title));
        }
    }

    [Fact]
    public void ShiftHudModel_ExposesLayoutForItsActiveRole()
    {
        var hud = new ShiftHudModel();
        hud.SetRole(RoleType.CrisisOfficer);

        Assert.Equal(RoleType.CrisisOfficer, hud.RoleHudLayoutFor.Role);
        Assert.True(hud.RoleHudLayoutFor.CityPressureDominant);
        Assert.Equal("OFICER KRYZYSOWY", hud.RoleHudTitle);
    }
}
