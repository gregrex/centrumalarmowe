// Tests for the shared role identifiers + alias normalisation (docs/ui/01, docs/ui/30,
// docs/network/06). The client mirror of VerticalSliceFactory.NormalizeRole is intentionally
// LAZY (Trim + ToLowerInvariant) so it is a superset of the server's case-sensitive switch;
// a canonical or legacy role.* id always maps to the same RoleType here and on the server.
namespace Alarm112.Game.Scripts.UI;

public class RoleConstantsTests
{
    [Fact]
    public void All_HoldsTheFourCanonicalRolesInOrder()
    {
        Assert.Equal(
            new[] { "CallOperator", "Dispatcher", "OperationsCoordinator", "CrisisOfficer" },
            RoleType.All);
    }

    [Fact]
    public void TryNormalizeRole_CanonicalIds_MapToThemselves()
    {
        foreach (var role in RoleType.All)
        {
            Assert.True(RoleType.TryNormalizeRole(role, out var canonical));
            Assert.Equal(role, canonical);
        }
    }

    [Fact]
    public void TryNormalizeRole_LegacyAliases_MapToCanonical()
    {
        AssertPair("role.operator", RoleType.CallOperator);
        AssertPair("role.dispatcher", RoleType.Dispatcher);
        AssertPair("role.coordinator", RoleType.OperationsCoordinator);
        AssertPair("role.crisis_officer", RoleType.CrisisOfficer);
    }

    [Fact]
    public void TryNormalizeRole_IsTrimmedAndCaseInsensitive()
    {
        // Client is the lazy superset of the server switch: extra whitespace and any casing
        // still resolve to the canonical RoleType.
        AssertPair("  role.Crisis_Officer  ", RoleType.CrisisOfficer);
        AssertPair("DISPATCHER", RoleType.Dispatcher);
        AssertPair("operationscoordinator", RoleType.OperationsCoordinator);
    }

    [Fact]
    public void TryNormalizeRole_UnknownYieldsFalseAndEmpty()
    {
        Assert.False(RoleType.TryNormalizeRole("ghost", out var canonical));
        Assert.Equal(string.Empty, canonical);

        Assert.False(RoleType.TryNormalizeRole(null, out var empty));
        Assert.Equal(string.Empty, empty);
    }

    [Fact]
    public void BotProfileFor_MapsEachRoleAndDefaultsToOperator()
    {
        Assert.Equal("BOT-OPER", RoleType.BotProfileFor(RoleType.CallOperator));
        Assert.Equal("BOT-DYSPO", RoleType.BotProfileFor(RoleType.Dispatcher));
        Assert.Equal("BOT-OPS", RoleType.BotProfileFor(RoleType.OperationsCoordinator));
        Assert.Equal("BOT-KRYZ", RoleType.BotProfileFor(RoleType.CrisisOfficer));
        Assert.Equal("BOT-OPER", RoleType.BotProfileFor("ghost"));
    }

    private static void AssertPair(string raw, string expectedCanonical)
    {
        Assert.True(RoleType.TryNormalizeRole(raw, out var canonical));
        Assert.Equal(expectedCanonical, canonical);
    }
}
