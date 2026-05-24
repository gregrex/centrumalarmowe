using System;
using System.Linq;

namespace Alarm112.Client.Runtime.UI.Huds;

/// <summary>
/// Priorytety alertów w HUD operatora.
/// </summary>
public enum AlertPriority { Low = 0, Medium = 1, High = 2, Critical = 3 }

/// <summary>
/// Stany wyświetlania panelu operatora.
/// </summary>
public enum OperatorHudState { Empty, Active, Escalation, Fail }

public sealed class OperatorHudController
{
    /// <summary>Maksymalna liczba alertów widocznych jednocześnie na małym ekranie.</summary>
    public const int MaxVisibleAlerts = 3;

    public string SessionId { get; private set; } = string.Empty;
    public OperatorHudState State { get; private set; } = OperatorHudState.Empty;
    public int PendingIncidentCount { get; private set; }
    public int CriticalAlertCount { get; private set; }
    public string LatestAlertMessage { get; private set; } = string.Empty;
    public string FailReason { get; private set; } = string.Empty;

    /// <summary>Incydent najwyższego priorytetu gotowy do eskalacji do dyspozytora.</summary>
    public string EscalatedIncidentId { get; private set; } = string.Empty;

    public void BindSnapshot(string json)
    {
        var snapshot = SessionSnapshotParser.Parse(json);
        SessionId = snapshot.sessionId ?? string.Empty;
        PendingIncidentCount = SessionSnapshotParser.CountIncidentsByStatus(snapshot, "pending");
        CriticalAlertCount = SessionSnapshotParser.CountAlertsBySeverity(snapshot, "critical");

        var visibleAlerts = snapshot.alerts
            .OrderByDescending(a => ParsePriority(a.severity))
            .Take(MaxVisibleAlerts)
            .ToArray();
        LatestAlertMessage = visibleAlerts.FirstOrDefault()?.message ?? string.Empty;

        State = DetermineState(snapshot);
    }

    /// <summary>
    /// Eskaluje najpoważniejszy oczekujący incydent do dyspozytora.
    /// Zwraca identyfikator incydentu lub pusty string jeśli brak.
    /// </summary>
    public string EscalateTopIncident(string json)
    {
        var snapshot = SessionSnapshotParser.Parse(json);
        var top = snapshot.incidents
            .Where(i => string.Equals(i.status, "pending", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(i => ParsePriority(i.severity))
            .FirstOrDefault();

        EscalatedIncidentId = top?.incidentId ?? string.Empty;
        if (!string.IsNullOrEmpty(EscalatedIncidentId) && State != OperatorHudState.Fail)
            State = OperatorHudState.Escalation;

        return EscalatedIncidentId;
    }

    /// <summary>Przełącza HUD w stan awarii z podanym powodem.</summary>
    public void MarkFail(string reason)
    {
        FailReason = reason ?? string.Empty;
        State = OperatorHudState.Fail;
    }

    private static OperatorHudState DetermineState(SessionSnapshotParser.SessionSnapshotData snapshot)
    {
        if (snapshot.incidents.Length == 0 && snapshot.alerts.Length == 0)
            return OperatorHudState.Empty;

        var hasCritical = snapshot.alerts.Any(a =>
            string.Equals(a.severity, "critical", StringComparison.OrdinalIgnoreCase));

        return hasCritical ? OperatorHudState.Escalation : OperatorHudState.Active;
    }

    private static AlertPriority ParsePriority(string severity) => severity?.ToLowerInvariant() switch
    {
        "critical" => AlertPriority.Critical,
        "high"     => AlertPriority.High,
        "medium"   => AlertPriority.Medium,
        _          => AlertPriority.Low
    };
}
