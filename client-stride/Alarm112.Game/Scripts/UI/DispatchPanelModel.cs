// Panel dyspozycji (rail "JEDNOSTKI"): selekcja jednostki, incydentu i akcji dyspozytora
// (docs/ui/00 "Panel dyspozycji", docs/implementation/65_DISPATCH_PANEL.md).
//
// Autorytetem jest serwer: POST /api/v1/sessions/{id}/dispatch-action (DispatchActionService)
// weryfikuje ciala requesta, ciezki stan sesji, cooldowny i idempotentnosc (CorrelationId).
// Klient NIE dubluje regul serwera - to byla by "druga prawda". Klient tylko: sklada request
// (walidacja lustrzana z DispatchActionDto), liczy lokalne odliczanie cooldownu (UX) i blokuje
// jednostki ze statusem "blocked". Autorytet i tak odrzuci zly ruch kodem (cooldown_active itd.).
// Engine-free tak jak ActiveEventsModel, zeby te same reguly pinsily testy i render HUD.
using System;
using System.Collections.Generic;
using System.Linq;
using Alarm112.Contracts;

namespace Alarm112.Game.Scripts.UI;

/// <summary>AKcje dyspozytora dostepne z panelu; kody przewodowe sa lustrzane z DTO.</summary>
public enum DispatchActionKind
{
    Assign,
    Reroute,
    Reinforce,
    Hold,
}

/// <summary>Slownik akcji: kod DTO, etykieta HUD, cooldown i punkty (lustrzane z DispatchActionService).</summary>
public static class DispatchActions
{
    public static readonly DispatchActionKind[] Kinds =
    [
        DispatchActionKind.Assign,
        DispatchActionKind.Reroute,
        DispatchActionKind.Reinforce,
        DispatchActionKind.Hold,
    ];

    /// <summary>Dozwolone role autora akcji - AllowedValues w DispatchActionDto.ActorRole.</summary>
    public static readonly string[] AllowedActorRoles = ["Dispatcher", "OperationsCoordinator", "CrisisOfficer"];

    public const int AssignCooldownSeconds = 0;
    public const int RerouteCooldownSeconds = 10;
    public const int ReinforceCooldownSeconds = 15;
    public const int HoldCooldownSeconds = 20;

    /// <summary>Kod przewodowy akcji (assign | reroute | reinforce | hold).</summary>
    public static string WireCode(this DispatchActionKind kind) => kind switch
    {
        DispatchActionKind.Assign => "assign",
        DispatchActionKind.Reroute => "reroute",
        DispatchActionKind.Reinforce => "reinforce",
        DispatchActionKind.Hold => "hold",
        _ => "assign",
    };

    /// <summary>Krotka etykieta karty HUD (bez polskich znakow - rail bywa ASCII).</summary>
    public static string Label(this DispatchActionKind kind) => kind switch
    {
        DispatchActionKind.Assign => "PRZYZNAJ",
        DispatchActionKind.Reroute => "ZMIEN CEL",
        DispatchActionKind.Reinforce => "WZMOCNIJ",
        DispatchActionKind.Hold => "WSTRZYMAJ",
        _ => "AKCJA",
    };

    /// <summary>Drugopis cooldownu i puntu w jednym wierszu karty.</summary>
    public static string Detail(this DispatchActionKind kind)
        => $"+{ScoreDeltaFor(kind)} PKT / CD {CooldownSecondsFor(kind)}s";

    public static int CooldownSecondsFor(DispatchActionKind kind) => kind switch
    {
        DispatchActionKind.Assign => AssignCooldownSeconds,
        DispatchActionKind.Reroute => RerouteCooldownSeconds,
        DispatchActionKind.Reinforce => ReinforceCooldownSeconds,
        DispatchActionKind.Hold => HoldCooldownSeconds,
        _ => 0,
    };

    public static int ScoreDeltaFor(DispatchActionKind kind) => kind switch
    {
        DispatchActionKind.Assign => 10,
        DispatchActionKind.Reroute => 5,
        DispatchActionKind.Reinforce => 8,
        DispatchActionKind.Hold => -2,
        _ => 0,
    };

    public static bool RequiresIncident(DispatchActionKind kind) => kind != DispatchActionKind.Hold;
}

/// <summary>Jednostka w zasiegu panelu - projekcja DispatcherUnitStatusDto (GET dispatcher-status).</summary>
public sealed record DispatchUnitCandidate(
    string UnitId,
    string DisplayName,
    string UnitType,
    string Status,
    string Zone,
    int CooldownRemainingSeconds,
    int? EtaSeconds,
    string? BadgeWarningCode);

/// <summary>Cel akcji - projekcja IncidentDto z migawki sesji.</summary>
public sealed record DispatchIncidentCandidate(
    string IncidentId,
    string Title,
    string Severity,
    string Zone,
    string Status);

/// <summary>Stan panelu dyspozycji: kandydaci, selekcja, lokalne cooldowny i skutek ostatniej akcji.</summary>
public sealed class DispatchPanelModel
{
    public const int MaxVisibleUnits = 4;
    public const int MaxVisibleIncidents = 3;

    public const string NoUnitsText = "BRAK JEDNOSTEK Z SESJI";
    public const string NoIncidentsText = "BRAK OTWARTYCH ZGLOSZEN";

    /// <summary>Zgloszenia zamkniete nie sa celem - zgodne z kodem incident_closed na serwerze.</summary>
    private static readonly string[] ClosedIncidentStatuses = ["closed", "resolved", "cancelled"];

    private readonly Dictionary<string, int> _localCooldownSeconds = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _localCooldownOwnUnits = new(StringComparer.OrdinalIgnoreCase);

    private IReadOnlyList<DispatchUnitCandidate> _units = Array.Empty<DispatchUnitCandidate>();
    private IReadOnlyList<DispatchIncidentCandidate> _incidents = Array.Empty<DispatchIncidentCandidate>();

    public DispatchPanelModel(ActiveEventThresholds? thresholds = null)
    {
        Thresholds = thresholds ?? new ActiveEventThresholds();
    }

    public ActiveEventThresholds Thresholds { get; }

    public IReadOnlyList<DispatchUnitCandidate> UnitsInRail => _units;
    public IReadOnlyList<DispatchIncidentCandidate> IncidentsInRail => _incidents;

    public DispatchUnitCandidate? SelectedUnit { get; private set; }
    public DispatchIncidentCandidate? SelectedIncident { get; private set; }
    public DispatchActionKind? SelectedAction { get; private set; }

    public string LastOutcomeMessage { get; private set; } = string.Empty;
    public string LastResultCode { get; private set; } = string.Empty;

    public bool HasUnits => _units.Count > 0;
    public bool HasIncidents => _incidents.Count > 0;

    public int AvailableUnits { get; private set; }
    public int CooldownActiveUnits { get; private set; }

    public string SelectedActionLabel => SelectedAction is null ? "AKCJA" : SelectedAction.Value.Label();

    public string SummaryText
    {
        get
        {
            if (!HasUnits)
            {
                return NoUnitsText;
            }

            return $"DOSTEPNE {AvailableUnits}/{_units.Count} / COOLDOWN {CooldownActiveUnits}";
        }
    }

    public string DetailText
    {
        get
        {
            if (!string.IsNullOrEmpty(LastOutcomeMessage))
            {
                return LastOutcomeMessage;
            }

            var message = ValidationMessage();
            return message.Length == 0 ? "SELEKCJA KOMPLETNA - WYSYLAJ" : message;
        }
    }
    /// <summary>
    /// Nakladka z serwera. null = pull nie dotarl: zachowujemy ostatnia kadre (HUD nie gasnie),
    /// ale nie udajemy danych z sesji, ktorej nigdy nie bylo.
    /// </summary>
    public void Apply(DispatcherUnitCooldownsDto? status, IReadOnlyCollection<IncidentDto>? incidents)
    {
        if (status?.Units is { Count: > 0 } wireUnits)
        {
            var zones = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var incident in incidents ?? Array.Empty<IncidentDto>())
            {
                if (!string.IsNullOrWhiteSpace(incident.IncidentId) && !string.IsNullOrWhiteSpace(incident.Zone))
                {
                    zones[incident.IncidentId] = incident.Zone;
                }
            }

            _units = wireUnits
                .Where(unit => !string.IsNullOrWhiteSpace(unit.UnitId))
                .Select(unit => new DispatchUnitCandidate(
                    unit.UnitId.Trim(),
                    string.IsNullOrWhiteSpace(unit.DisplayName) ? unit.UnitId.Trim() : unit.DisplayName.Trim(),
                    unit.UnitType ?? string.Empty,
                    (unit.Status ?? string.Empty).Trim().ToLowerInvariant(),
                    zones.TryGetValue(unit.AssignedIncidentId ?? string.Empty, out var zone) ? zone.Trim() : string.Empty,
                    Math.Max(0, unit.CooldownRemainingSeconds),
                    unit.EtaSeconds,
                    unit.BadgeWarningCode))
                .OrderBy(unit => RankStatus(unit.Status))
                .ThenBy(unit => unit.UnitId, StringComparer.OrdinalIgnoreCase)
                .Take(MaxVisibleUnits)
                .ToList();
        }

        if (incidents is not null)
        {
            _incidents = incidents
                .Where(incident => !string.IsNullOrWhiteSpace(incident.IncidentId))
                .Where(incident => !IsClosed(incident.Status))
                .OrderBy(incident => RankSeverity(incident.Severity))
                .ThenByDescending(incident => incident.OpenedAtUtc ?? DateTimeOffset.MinValue)
                .Take(MaxVisibleIncidents)
                .Select(incident => new DispatchIncidentCandidate(
                    incident.IncidentId.Trim(),
                    string.IsNullOrWhiteSpace(incident.Title) ? incident.IncidentId.Trim() : incident.Title.Trim(),
                    incident.Severity ?? string.Empty,
                    incident.Zone ?? string.Empty,
                    (incident.Status ?? string.Empty).Trim().ToLowerInvariant()))
                .ToList();
        }

        if (SelectedUnit is not null && IndexOfUnit(SelectedUnit.UnitId) < 0)
        {
            SelectedUnit = null;
        }

        if (SelectedIncident is not null && IndexOfIncident(SelectedIncident.IncidentId) < 0)
        {
            SelectedIncident = null;
        }

        // Cooldown odpalony lokalnie trzymamy do wyczerpania lub do kadry serwera bez blokady;
        // cooldown przejety z kadry serwera zyje zyciem serwera (nie odliczamy go podwojnie).
        foreach (var unitId in _localCooldownOwnUnits.ToList())
        {
            var frame = _units.FirstOrDefault(unit => string.Equals(unit.UnitId, unitId, StringComparison.OrdinalIgnoreCase));
            if (frame is not null && frame.CooldownRemainingSeconds <= 0 && frame.Status != "cooldown")
            {
                _localCooldownSeconds.Remove(unitId);
                _localCooldownOwnUnits.Remove(unitId);
            }
        }

        RecomputeCounters();
    }

    /// <summary>Sekundnik klienta: zdejmuje sekundy z lokalnych cooldownow odpalonych przez te sesje.</summary>
    public void Tick(DateTimeOffset nowUtc)
    {
        if (_localCooldownSeconds.Count == 0)
        {
            return;
        }

        foreach (var unitId in _localCooldownSeconds.Keys.ToList())
        {
            if (--_localCooldownSeconds[unitId] <= 0)
            {
                _localCooldownSeconds.Remove(unitId);
                _localCooldownOwnUnits.Remove(unitId);
            }
        }

        RecomputeCounters();
    }

    public bool SelectUnit(string? unitId)
    {
        var index = IndexOfUnit(unitId);
        if (index < 0)
        {
            return false;
        }

        SelectedUnit = _units[index];
        return true;
    }

    public bool SelectIncident(string? incidentId)
    {
        var index = IndexOfIncident(incidentId);
        if (index < 0)
        {
            return false;
        }

        SelectedIncident = _incidents[index];
        return true;
    }

    public bool SelectAction(string? wireCode) => SelectAction(KindFromCode(wireCode));

    public bool SelectAction(DispatchActionKind? kind)
    {
        if (kind is null)
        {
            return false;
        }

        SelectedAction = kind;
        return true;
    }

    /// <summary>Przeskok do nastepnej jednostki w railu (klawisz / tap cykliczny).</summary>
    public bool CycleUnit(int step = 1)
    {
        if (_units.Count == 0)
        {
            return false;
        }

        var current = SelectedUnit is null ? -1 : IndexOfUnit(SelectedUnit.UnitId);
        var next = ((current + step) % _units.Count + _units.Count) % _units.Count;
        SelectedUnit = _units[next];
        return true;
    }

    /// <summary>Przeskok do nastepnego celu w railu.</summary>
    public bool CycleIncident(int step = 1)
    {
        if (_incidents.Count == 0)
        {
            return false;
        }

        var current = SelectedIncident is null ? -1 : IndexOfIncident(SelectedIncident.IncidentId);
        var next = ((current + step) % _incidents.Count + _incidents.Count) % _incidents.Count;
        SelectedIncident = _incidents[next];
        return true;
    }
    /// <summary>Lokalna rezerwa cooldownu (sekundy) dla jednostki; 0 gdy brak lub autorytet zwolnil.</summary>
    public int LocalCooldownSeconds(string? unitId)
        => string.IsNullOrWhiteSpace(unitId) || !_localCooldownSeconds.TryGetValue(unitId, out var seconds) || seconds <= 0
            ? 0
            : seconds;

    public bool CanSubmit() => ValidationMessage().Length == 0;

    /// <summary>Pusty = request mozna wyslac; inaczej komunikat dla gracza (bez wysylki do serwera).</summary>
    public string ValidationMessage()
    {
        var unit = SelectedUnit;
        if (unit is null)
        {
            return "WYBIERZ JEDNOSTKE";
        }

        if (unit.Status == "blocked")
        {
            return "JEDNOSTKA ZABLOKOWANA";
        }

        var wireCooldown = Math.Max(unit.CooldownRemainingSeconds, 0);
        var localCooldown = LocalCooldownSeconds(unit.UnitId);
        if (wireCooldown > 0 || localCooldown > 0)
        {
            return $"COOLDOWN {Math.Max(wireCooldown, localCooldown)}s";
        }

        var action = SelectedAction;
        if (action is null)
        {
            return "WYBIERZ AKCJE";
        }

        if (DispatchActions.RequiresIncident(action.Value) && SelectedIncident is null)
        {
            return "WYBIERZ ZGLOSZENIE";
        }

        return string.Empty;
    }

    /// <summary>Gotowy request do serwera albo null, gdy selekcja jest niekompletna.</summary>
    public DispatchActionDto? BuildRequest(string? sessionId, string? actorId, string? actorRole, DispatchActionKind? kind = null)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || !IsSafeSessionId(sessionId))
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(actorId) || actorId.Trim().Length > 64)
        {
            return null;
        }

        var role = string.IsNullOrWhiteSpace(actorRole) ? "Dispatcher" : actorRole.Trim();
        if (!DispatchActions.AllowedActorRoles.Contains(role, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }

        if (kind is not null && !SelectAction(kind.Value))
        {
            return null;
        }

        if (!CanSubmit())
        {
            return null;
        }

        return new DispatchActionDto
        {
            SessionId = sessionId.Trim(),
            ActorId = actorId.Trim(),
            ActorRole = role,
            ActionType = SelectedAction!.Value.WireCode(),
            UnitId = SelectedUnit!.UnitId,
            IncidentId = SelectedIncident?.IncidentId,
            CorrelationId = Guid.NewGuid().ToString("N"),
            IsBot = false,
        };
    }

    /// <summary>Skutek z serwera (envelope lub odpowiedz POST) - only truth o punktach i cooldownie.</summary>
    public void ApplyResult(DispatchActionResultDto? result)
    {
        if (result is null)
        {
            return;
        }

        LastResultCode = result.ResultCode ?? string.Empty;
        LastOutcomeMessage = string.IsNullOrWhiteSpace(result.OutcomeMessage)
            ? OutcomeFallback(result)
            : Clamp(result.OutcomeMessage.Trim(), 60);

        if (result.Duplicate)
        {
            return;
        }

        if (!result.Accepted)
        {
            if (LastResultCode is "unit_not_found" or "incident_closed")
            {
                _ = SelectUnit(SelectedUnit?.UnitId);
                _ = SelectIncident(SelectedIncident?.IncidentId);
                SelectedUnit = null;
                SelectedIncident = null;
            }

            RecomputeCounters();
            return;
        }

        var cooldown = Math.Max(0, result.CooldownSeconds);
        var unitId = SelectedUnit?.UnitId;
        if (cooldown > 0 && !string.IsNullOrWhiteSpace(unitId))
        {
            _localCooldownSeconds[unitId] = cooldown;
            _localCooldownOwnUnits.Add(unitId);
        }

        if (LastResultCode == "ok" && SelectedAction == DispatchActionKind.Hold)
        {
            SelectedIncident = null;
        }

        RecomputeCounters();
    }

    /// <summary>Zero stanu: nowe dolaczenie do sesji nie dziedziczy selekcji ani cooldownow gracza.</summary>
    public void Reset()
    {
        _units = Array.Empty<DispatchUnitCandidate>();
        _incidents = Array.Empty<DispatchIncidentCandidate>();
        _localCooldownSeconds.Clear();
        _localCooldownOwnUnits.Clear();
        SelectedUnit = null;
        SelectedIncident = null;
        SelectedAction = null;
        LastOutcomeMessage = string.Empty;
        LastResultCode = string.Empty;
        RecomputeCounters();
    }

    private void RecomputeCounters()
    {
        var blocked = 0;
        var cooling = 0;
        foreach (var unit in _units)
        {
            if (unit.Status == "blocked")
            {
                blocked++;
                continue;
            }

            if (unit.Status == "cooldown" || unit.CooldownRemainingSeconds > 0 || LocalCooldownSeconds(unit.UnitId) > 0)
            {
                cooling++;
            }
        }

        AvailableUnits = _units.Count - cooling - blocked;
        CooldownActiveUnits = cooling;
    }

    private static string OutcomeFallback(DispatchActionResultDto result) => (result.ResultCode ?? string.Empty) switch
    {
        "ok" => "AKCJA PRZYJETA",
        "unit_busy" => "JEDNOSTKA ZAJETA",
        "incident_closed" => "ZGLOSZENIE ZAMKNIETE",
        "unit_not_found" => "JEDNOSTKA SPOZA SESJI",
        "cooldown_active" => "JEDNOSTKA W COOLDOWNIE",
        "invalid_state" => "STAN SESJI TO ODRZUCA",
        "invalid_action" => "AKCJA ODRZUCONA",
        "session_not_found" => "SESJA NIE ISTNIEJE",
        _ => result.Duplicate ? "AKCJA JUZ PRZETWORZONA" : "AKCJA ODRZUCONA",
    };

    private int IndexOfUnit(string? unitId)
    {
        for (var index = 0; index < _units.Count; index++)
        {
            if (string.Equals(_units[index].UnitId, unitId, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    private int IndexOfIncident(string? incidentId)
    {
        for (var index = 0; index < _incidents.Count; index++)
        {
            if (string.Equals(_incidents[index].IncidentId, incidentId, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    private static bool IsClosed(string? status)
        => status is not null && ClosedIncidentStatuses.Contains(status.Trim().ToLowerInvariant());

    private static int RankStatus(string status) => status switch
    {
        "available" => 0,
        "returning" => 1,
        "at_scene" => 2,
        "on_route" => 3,
        "cooldown" => 4,
        _ => 5,
    };

    private static int RankSeverity(string? severity) => (severity ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "critical" => 0,
        "high" => 1,
        "medium" => 2,
        _ => 3,
    };

    private static DispatchActionKind? KindFromCode(string? wireCode)
        => (wireCode ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "assign" => DispatchActionKind.Assign,
            "reroute" => DispatchActionKind.Reroute,
            "reinforce" => DispatchActionKind.Reinforce,
            "hold" => DispatchActionKind.Hold,
            _ => null,
        };

    // DispatchActionDto.SessionId: ^[a-zA-Z0-9\-_]+$ - odrzucamy lokalnie, nim serwer zwroci 400.
    private static bool IsSafeSessionId(string value)
        => value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    private static string Clamp(string value, int max) => value.Length <= max ? value : value[..max];
}
