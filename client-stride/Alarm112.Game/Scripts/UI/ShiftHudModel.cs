// Engine-free HUD state for the active shift (docs/ui/22_ROLE_HUD_..., docs/ui/44_ALERT_TOAST).
//
// RoleHudController owns the Stride lookups and feeds this model from the session
// events; the toast expiry is driven by Tick so it works headless too.
using System;
using System.Globalization;

namespace Alarm112.Game.Scripts.UI;

public sealed class ShiftHudModel
{
    public const int ToastDurationMs = 3000;

    public string Role { get; private set; } = RoleType.CallOperator;

    public int ActiveIncidents { get; private set; }

    public bool IsConnected { get; private set; }

    public string? ToastText { get; private set; }

    public int ToastRemainingMs { get; private set; }

    public bool IsToastVisible => ToastText != null;

    public string IncidentCounterText => "Zdarzenia: " + ActiveIncidents;

    // Cisnienie miasta: autorytet serwera (CityPressurePolicy), tu tylko prezentacja (docs/ui/22, docs/gameplay/37).
    public int CityPressure { get; private set; }

    public string CityPressureBand { get; private set; } = "pressure.stable";

    public string CityPressureLabel => CityPressureBand switch
    {
        "pressure.elevated" => "PODWYZSZONE",
        "pressure.critical" => "KRYTYCZNE",
        "pressure.collapse_risk" => "KRYSYS",
        _ => "STABILNE",
    };

    public string CityPressureText => "MIASTO: " + CityPressureLabel + " " + CityPressure + "%";

    // SLA najpilniejszego otwartego zgloszenia: liczy serwer (IncidentSlaPolicy, docs/implementation/52),
    // tu tylko prezentacja. null = serwer nie policzył jeszcze SLA (brak otwartych albo tryb offline).
    public int? SlaSecondsRemaining { get; private set; }

    public string? SlaSeverity { get; private set; }

    public bool SlaOverdue { get; private set; }

    // Liczba trwalych naruszen SLA w dyzurze (serwer, docs/implementation/53); HUD pokazuje licznik.
    public int SlaBreaches { get; private set; }

    public string SlaText => (SlaSecondsRemaining is null
        ? "SLA: BRAK"
        : SlaOverdue
            ? "SLA: PO TERMINIE"
            : "SLA " + FormatClock(SlaSecondsRemaining.Value))
        + (SlaBreaches > 0 ? " x" + SlaBreaches : string.Empty);

    public string ConnectionText => IsConnected ? "🟢 Online" : "🔴 Offline";

    public void SetRole(string roleType) =>
        Role = string.IsNullOrEmpty(roleType) ? RoleType.CallOperator : roleType;

    public bool IsPanelVisible(string panelRole) =>
        string.Equals(panelRole, Role, StringComparison.OrdinalIgnoreCase);

    public void SetIncidents(int count) => ActiveIncidents = count < 0 ? 0 : count;

    public void SetConnected(bool connected) => IsConnected = connected;

    public void SetCityPressure(int pressure, string? band)
    {
        CityPressure = pressure < 0 ? 0 : pressure > 100 ? 100 : pressure;
        CityPressureBand = string.IsNullOrEmpty(band) ? "pressure.stable" : band;
    }

    public void SetIncidentSla(int? secondsRemaining, bool overdue, string? severity, int breaches = 0)
    {
        SlaSecondsRemaining = secondsRemaining is < 0 ? 0 : secondsRemaining;
        SlaOverdue = overdue && secondsRemaining.HasValue;
        SlaSeverity = string.IsNullOrEmpty(severity) ? null : severity;
        SlaBreaches = breaches < 0 ? 0 : breaches;
    }

    public void ShowToast(string message)
    {
        if (string.IsNullOrEmpty(message))
        {
            return;
        }

        ToastText = message;
        ToastRemainingMs = ToastDurationMs;
    }

    public void Tick(int elapsedMs)
    {
        if (!IsToastVisible)
        {
            return;
        }

        ToastRemainingMs -= elapsedMs;
        if (ToastRemainingMs <= 0)
        {
            ToastText = null;
            ToastRemainingMs = 0;
        }
    }

    private static string FormatClock(int totalSeconds)
    {
        var safe = totalSeconds < 0 ? 0 : totalSeconds;
        return (safe / 60).ToString("0", CultureInfo.InvariantCulture) + ":" +
               (safe % 60).ToString("00", CultureInfo.InvariantCulture);
    }
}
