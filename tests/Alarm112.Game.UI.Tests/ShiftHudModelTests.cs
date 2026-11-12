// Tests for the engine-free active-shift HUD state (docs/ui/22, docs/ui/44).
namespace Alarm112.Game.Scripts.UI;

public class ShiftHudModelTests
{
    [Fact]
    public void NewModel_DefaultsToCallOperator()
    {
        var hud = new ShiftHudModel();

        Assert.Equal(RoleType.CallOperator, hud.Role);
        Assert.False(hud.IsToastVisible);
        Assert.False(hud.IsConnected);
    }

    [Fact]
    public void SetRole_PanelLookupIsOrdinalIgnoreCase()
    {
        var hud = new ShiftHudModel();

        hud.SetRole("Dispatcher");

        Assert.True(hud.IsPanelVisible("dispatcher"));
        Assert.False(hud.IsPanelVisible("ghost"));
    }

    [Fact]
    public void SetRole_NullOrEmpty_FallsBackToCallOperator()
    {
        var hud = new ShiftHudModel();

        hud.SetRole(null!);
        Assert.Equal(RoleType.CallOperator, hud.Role);

        hud.SetRole("Dispatcher");
        hud.SetRole(string.Empty);
        Assert.Equal(RoleType.CallOperator, hud.Role);
    }

    [Fact]
    public void SetIncidents_PositiveValue_ShowsInCounterText()
    {
        var hud = new ShiftHudModel();

        hud.SetIncidents(2);

        Assert.Equal(2, hud.ActiveIncidents);
        Assert.Equal("Zdarzenia: 2", hud.IncidentCounterText);
    }

    [Fact]
    public void SetIncidents_NegativeValue_ClampsToZero()
    {
        var hud = new ShiftHudModel();

        hud.SetIncidents(-5);

        Assert.Equal(0, hud.ActiveIncidents);
        Assert.Equal("Zdarzenia: 0", hud.IncidentCounterText);
    }

    [Fact]
    public void ShowToast_ValidMessage_StartsFullDuration()
    {
        var hud = new ShiftHudModel();

        hud.ShowToast("Jednostka w drodze");

        Assert.True(hud.IsToastVisible);
        Assert.Equal(ShiftHudModel.ToastDurationMs, hud.ToastRemainingMs);
    }

    [Fact]
    public void ShowToast_EmptyMessage_DoesNothing()
    {
        var hud = new ShiftHudModel();

        hud.ShowToast(string.Empty);

        Assert.False(hud.IsToastVisible);
        Assert.Equal(0, hud.ToastRemainingMs);
    }

    [Fact]
    public void Tick_PartialElapsed_KeepsToastVisible()
    {
        var hud = new ShiftHudModel();
        hud.ShowToast("Eskalacja");

        hud.Tick(1000);

        Assert.True(hud.IsToastVisible);
        Assert.Equal(2000, hud.ToastRemainingMs);
    }

    [Fact]
    public void Tick_FullDuration_ClearsToast()
    {
        var hud = new ShiftHudModel();
        hud.ShowToast("Eskalacja");

        hud.Tick(ShiftHudModel.ToastDurationMs);

        Assert.False(hud.IsToastVisible);
        Assert.Null(hud.ToastText);
        Assert.Equal(0, hud.ToastRemainingMs);
    }

    [Fact]
    public void Tick_WithoutToast_IsNoOp()
    {
        var hud = new ShiftHudModel();

        hud.Tick(1000);

        Assert.Equal(0, hud.ToastRemainingMs);
        Assert.False(hud.IsToastVisible);
    }

    [Fact]
    public void SetConnected_TogglesConnectionFlag()
    {
        var hud = new ShiftHudModel();

        hud.SetConnected(true);
        Assert.True(hud.IsConnected);

        hud.SetConnected(false);
        Assert.False(hud.IsConnected);
    }

    [Fact]
    public void NewModel_CityPressureBadgeDefaultsToStableZero()
    {
        Assert.Equal("MIASTO: STABILNE 0%", new ShiftHudModel().CityPressureText);
    }

    [Fact]
    public void SetCityPressure_KnownBands_MapToPolishBadges()
    {
        var hud = new ShiftHudModel();

        hud.SetCityPressure(12, "pressure.stable");
        Assert.Equal("MIASTO: STABILNE 12%", hud.CityPressureText);

        hud.SetCityPressure(33, "pressure.elevated");
        Assert.Equal("MIASTO: PODWYZSZONE 33%", hud.CityPressureText);

        hud.SetCityPressure(58, "pressure.critical");
        Assert.Equal("MIASTO: KRYTYCZNE 58%", hud.CityPressureText);

        hud.SetCityPressure(88, "pressure.collapse_risk");
        Assert.Equal("MIASTO: KRYSYS 88%", hud.CityPressureText);
    }

    [Fact]
    public void SetCityPressure_UnknownBand_FallsBackToStableLabel()
    {
        var hud = new ShiftHudModel();

        hud.SetCityPressure(27, "pressure.ghost");

        Assert.Equal("pressure.ghost", hud.CityPressureBand);
        Assert.Equal("STABILNE", hud.CityPressureLabel);
    }

    [Fact]
    public void SetCityPressure_MissingBand_FallsBackToStableBand()
    {
        var hud = new ShiftHudModel();

        hud.SetCityPressure(10, null);

        Assert.Equal("pressure.stable", hud.CityPressureBand);
        Assert.Equal("MIASTO: STABILNE 10%", hud.CityPressureText);
    }

    [Fact]
    public void SetCityPressure_Value_ClampedToZeroHundred()
    {
        var hud = new ShiftHudModel();

        hud.SetCityPressure(-5, "pressure.critical");
        Assert.Equal(0, hud.CityPressure);

        hud.SetCityPressure(140, "pressure.critical");
        Assert.Equal(100, hud.CityPressure);
        Assert.Equal("MIASTO: KRYTYCZNE 100%", hud.CityPressureText);
    }

    [Fact]
    public void NewModel_IncidentSlaBadgeShowsBrak()
    {
        var hud = new ShiftHudModel();

        Assert.Null(hud.SlaSecondsRemaining);
        Assert.False(hud.SlaOverdue);
        Assert.Equal("SLA: BRAK", hud.SlaText);
    }

    [Fact]
    public void SetIncidentSla_CountdownFormatsAsClock()
    {
        var hud = new ShiftHudModel();

        hud.SetIncidentSla(45, false, "critical");
        Assert.Equal("SLA 0:45", hud.SlaText);
        Assert.Equal("critical", hud.SlaSeverity);
        Assert.False(hud.SlaOverdue);

        hud.SetIncidentSla(65, false, "high");
        Assert.Equal("SLA 1:05", hud.SlaText);
        Assert.Equal("high", hud.SlaSeverity);
    }

    [Fact]
    public void SetIncidentSla_Overdue_ShowsOutOfTermBadge()
    {
        var hud = new ShiftHudModel();
        hud.SetIncidentSla(0, true, null);

        Assert.True(hud.SlaOverdue);
        Assert.Null(hud.SlaSeverity);
        Assert.Equal("SLA: PO TERMINIE", hud.SlaText);
    }

    [Fact]
    public void SetIncidentSla_NegativeRemaining_ClampsToZero()
    {
        var hud = new ShiftHudModel();
        hud.SetIncidentSla(-20, true, "high");

        Assert.Equal(0, hud.SlaSecondsRemaining.GetValueOrDefault());
        Assert.True(hud.SlaOverdue);
    }

    [Fact]
    public void SetIncidentSla_OverdueWithoutCountdown_Ignored()
    {
        var hud = new ShiftHudModel();
        hud.SetIncidentSla(null, true, "high");

        Assert.False(hud.SlaOverdue);
        Assert.Null(hud.SlaSecondsRemaining);
        Assert.Equal("SLA: BRAK", hud.SlaText);
    }

    [Fact]
    public void SetIncidentSla_BreachCount_AppendsBadgeToSlaText()
    {
        var hud = new ShiftHudModel();
        hud.SetIncidentSla(47, false, "critical", 2);

        Assert.Equal(2, hud.SlaBreaches);
        Assert.Equal("SLA 0:47 x2", hud.SlaText);

        hud.SetIncidentSla(-8, true, "critical", 3);
        Assert.Equal("SLA: PO TERMINIE x3", hud.SlaText);

        hud.SetIncidentSla(null, false, null, 0);
        Assert.Equal(0, hud.SlaBreaches);
        Assert.Equal("SLA: BRAK", hud.SlaText);
    }

    [Fact]
    public void SetIncidentSla_NegativeBreachCount_ClampsToZero()
    {
        var hud = new ShiftHudModel();
        hud.SetIncidentSla(30, false, "high", -5);

        Assert.Equal(0, hud.SlaBreaches);
        Assert.Equal("SLA 0:30", hud.SlaText);
    }

}
