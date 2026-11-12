// Guards the C# mirror of assets/ui/design-tokens.css (G1 integration point).
// Verifies role coverage, token format and the canonical alarm/role accents.
using System.Text.RegularExpressions;

namespace Alarm112.Game.Scripts.UI;

public class DesignTokensTests
{
    private static bool IsHex(string value) => Regex.IsMatch(value, "^#[0-9a-fA-F]{6}$");

    [Fact]
    public void Version_IsV26()
    {
        Assert.Equal("v26", DesignTokens.Version);
    }

    [Fact]
    public void RolePalette_CoversEveryRoleType()
    {
        foreach (var role in RoleType.All)
        {
            Assert.True(DesignTokens.Roles.ContainsKey(role), $"missing role token: {role}");
            var palette = DesignTokens.Roles[role];
            Assert.True(IsHex(palette.Accent), $"accent not hex for {role}");
            Assert.StartsWith("rgba(", palette.Glow);
        }
    }

    [Fact]
    public void RoleAccents_MatchDesignTokensCss()
    {
        Assert.Equal("#38bdf8", DesignTokens.Roles[RoleType.CallOperator].Accent);
        Assert.Equal("#fb923c", DesignTokens.Roles[RoleType.Dispatcher].Accent);
        Assert.Equal("#4ade80", DesignTokens.Roles[RoleType.OperationsCoordinator].Accent);
        Assert.Equal("#f87171", DesignTokens.Roles[RoleType.CrisisOfficer].Accent);
    }

    [Fact]
    public void CoreTokens_UseCanonicalAlarmPalette()
    {
        Assert.Equal("#080c12", DesignTokens.BgBase);
        Assert.Equal("#ff4b1f", DesignTokens.Accent);
        Assert.Equal("#e8edf5", DesignTokens.TextPrimary);
    }

    [Fact]
    public void HexTokens_AreSixDigitHex()
    {
        foreach (var value in new[]
        {
            DesignTokens.BgBase, DesignTokens.BgSurface, DesignTokens.BgElevated,
            DesignTokens.Accent, DesignTokens.AccentDim,
            DesignTokens.StateCritical, DesignTokens.StateWarning, DesignTokens.StateStable,
            DesignTokens.TextPrimary, DesignTokens.TextSecondary
        })
        {
            Assert.True(IsHex(value), $"expected #rrggbb but got {value}");
        }
    }

    [Fact]
    public void GlowAndBorderTokens_AreRgba()
    {
        foreach (var value in new[]
        {
            DesignTokens.AccentGlow, DesignTokens.StateCriticalGlow,
            DesignTokens.StateWarningGlow, DesignTokens.StateStableGlow,
            DesignTokens.BorderDefault, DesignTokens.BorderAccent
        })
        {
            Assert.StartsWith("rgba(", value);
        }
    }
}
