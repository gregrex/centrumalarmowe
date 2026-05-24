using System;
using System.Collections.Generic;
using System.Linq;

namespace Alarm112.Client.Runtime.UI.Huds;

public enum DispatchActionType { Assign, Reroute, Reinforce, Hold }

public sealed class DispatcherHudController
{
    private readonly Dictionary<string, DateTimeOffset> _unitCooldowns = new(StringComparer.Ordinal);

    public string SessionId { get; private set; } = string.Empty;
    public int AvailableUnitCount { get; private set; }
    public int DispatchedUnitCount { get; private set; }
    public int PendingIncidentCount { get; private set; }
    public string PrimaryAvailableUnitId { get; private set; } = string.Empty;

    /// <summary>Ostatni komunikat skutku akcji — wyświetlany w HUD przez ~3s.</summary>
    public string LastOutcomeMessage { get; private set; } = string.Empty;

    /// <summary>Czy ostatnia akcja się powiodła (wpływa na kolor komunikatu).</summary>
    public bool LastActionAccepted { get; private set; }

    public void BindSnapshot(string json)
    {
        var snapshot = SessionSnapshotParser.Parse(json);
        SessionId = snapshot.sessionId ?? string.Empty;
        AvailableUnitCount = SessionSnapshotParser.CountUnitsByStatus(snapshot, "available");
        DispatchedUnitCount = SessionSnapshotParser.CountUnitsByStatus(snapshot, "dispatched");
        PendingIncidentCount = SessionSnapshotParser.CountIncidentsByStatus(snapshot, "pending");
        PrimaryAvailableUnitId = snapshot.units
            .FirstOrDefault(u => string.Equals(u.status, "available", StringComparison.OrdinalIgnoreCase))
            ?.unitId ?? string.Empty;
    }

    /// <summary>Sprawdza czy jednostka jest na cooldownie.</summary>
    public bool IsUnitOnCooldown(string unitId) =>
        _unitCooldowns.TryGetValue(unitId, out var until) && until > DateTimeOffset.UtcNow;

    /// <summary>Zwraca pozostały czas cooldownu w sekundach (0 jeśli brak).</summary>
    public int GetCooldownRemaining(string unitId)
    {
        if (_unitCooldowns.TryGetValue(unitId, out var until) && until > DateTimeOffset.UtcNow)
            return (int)(until - DateTimeOffset.UtcNow).TotalSeconds;
        return 0;
    }

    /// <summary>Przypisuje jednostkę do incydentu.</summary>
    public void AssignUnit(string unitId, string incidentId)
    {
        if (string.IsNullOrWhiteSpace(unitId) || string.IsNullOrWhiteSpace(incidentId))
            throw new ArgumentException("UnitId i IncidentId są wymagane.");
        RegisterOutcome($"✓ {unitId} → {incidentId}", accepted: true, cooldownSec: 0, unitId);
    }

    /// <summary>Zmienia trasę jednostki na nowy incydent.</summary>
    public void RerouteUnit(string unitId, string newIncidentId)
    {
        if (string.IsNullOrWhiteSpace(unitId) || string.IsNullOrWhiteSpace(newIncidentId))
            throw new ArgumentException("UnitId i newIncidentId są wymagane.");
        RegisterOutcome($"↺ Trasa {unitId} → {newIncidentId}", accepted: true, cooldownSec: 10, unitId);
    }

    /// <summary>Wysyła dodatkowe wsparcie do incydentu.</summary>
    public void ReinforceUnit(string unitId, string incidentId)
    {
        if (string.IsNullOrWhiteSpace(unitId) || string.IsNullOrWhiteSpace(incidentId))
            throw new ArgumentException("UnitId i incidentId są wymagane.");
        RegisterOutcome($"+ Wsparcie {unitId} → {incidentId}", accepted: true, cooldownSec: 15, unitId);
    }

    /// <summary>Wstrzymuje jednostkę — czeka na rozkaz.</summary>
    public void HoldUnit(string unitId)
    {
        if (string.IsNullOrWhiteSpace(unitId))
            throw new ArgumentException("UnitId jest wymagany.");
        RegisterOutcome($"⏸ {unitId} wstrzymana", accepted: true, cooldownSec: 20, unitId);
    }

    /// <summary>Aktualizuje HUD na podstawie odpowiedzi serwera (po POST /dispatch-action).</summary>
    public void ApplyServerOutcome(string unitId, bool accepted, string outcomeMessage, int cooldownSeconds)
    {
        LastOutcomeMessage = outcomeMessage ?? string.Empty;
        LastActionAccepted = accepted;
        if (accepted && cooldownSeconds > 0)
            _unitCooldowns[unitId] = DateTimeOffset.UtcNow.AddSeconds(cooldownSeconds);
    }

    private void RegisterOutcome(string message, bool accepted, int cooldownSec, string unitId)
    {
        LastOutcomeMessage = message;
        LastActionAccepted = accepted;
        if (cooldownSec > 0)
            _unitCooldowns[unitId] = DateTimeOffset.UtcNow.AddSeconds(cooldownSec);
    }
}
