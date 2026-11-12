// Engine-free route overlay + round timer state for the live mission HUD
// (docs/ui/43_LIVE_ROUTE_RENDERER_AND_ROUND_TIMER.md, docs/ui/17_ROUTE_OVERLAY_ON_MAP.md,
//  docs/ui/46_VISUAL_RUNTIME_ROUTE_LAYER_AND_RECOVERY_CARDS.md, docs/ui/49_RUNTIME_MISSION_HUD_V2.md).
//
// The class owns only state and text formatting; the Stride side
// (client-stride/Alarm112.Windows/StrideHudRenderSystem.cs) reads VisibleRoutes /
// timer values and draws the map layer. Keeping it free of Stride types lets the
// whole round-timer branch logic run headless in tests.
//
// Integration points:
// - Route geometry comes from the session dispatch events (docs/backend, docs/network);
//   until real navigation data exists the caller supplies segment stubs.
// - ETA/distance labels are placeholders for the routing service (docs/ui/19).
// - Timer threshold should trigger the audio cue from docs/audio (AudioStub pending).
using System;
using System.Collections.Generic;
using System.Linq;
using Alarm112.Game.Scripts.Audio;

namespace Alarm112.Game.Scripts.UI;

/// <summary>Map-level visibility of one route polyline (docs/ui/17 state list).</summary>
public enum RouteDisplayState
{
    Hidden,
    Preview,
    LockedAfterDispatch,
    Stale,
    Invalid,
}

/// <summary>Traffic/health of the route (docs/ui/46 state list).</summary>
public enum RouteTrafficState
{
    Clear,
    Delayed,
    Blocked,
    Rerouted,
    Critical,
}

public enum RouteSeverity
{
    None,
    Info,
    Warning,
    Critical,
}

/// <summary>What the round timer resolved to once it reached zero.</summary>
public enum RoundTimerOutcome
{
    None,
    MissionCompleteGate,
    FailBranch,
}

public sealed record RouteSegment(string FromNodeId, string ToNodeId, int LengthMeters, RouteTrafficState Traffic);

public sealed record RouteLine(
    string RouteId,
    string IncidentId,
    string UnitCallSign,
    string OriginNodeId,
    string TargetNodeId,
    bool IsPrimary,
    RouteDisplayState Display,
    RouteTrafficState Traffic,
    RouteSeverity Severity,
    int EtaSeconds,
    int DistanceMeters,
    IReadOnlyList<RouteSegment> Segments)
{
    /// <summary>Secondary routes render as ghosts (docs/ui/17: one main + the rest ghost).</summary>
    public bool IsGhost => !IsPrimary;

    public bool IsBlocked => Traffic == RouteTrafficState.Blocked;

    public string EtaLabel => "ETA " + FormatDuration(EtaSeconds);

    public string DistanceLabel => DistanceMeters + " m";

    public string StateLabel => Traffic switch
    {
        RouteTrafficState.Clear => "PRZEJEZDNA",
        RouteTrafficState.Delayed => "OPONIONA",
        RouteTrafficState.Blocked => "ZABLOKOWANA",
        RouteTrafficState.Rerouted => "ZMIENIONA TRASA",
        RouteTrafficState.Critical => "KRYTYCZNA",
        _ => "TRASA",
    };

    private static string FormatDuration(int seconds)
    {
        if (seconds < 0)
        {
            seconds = 0;
        }

        var minutes = seconds / 60;
        var rest = seconds % 60;
        return minutes + ":" + rest.ToString("00");
    }
}

public sealed class LiveRouteRenderer
{
    /// <summary>Overlay must not cover incident cards, so the visible route count is bounded.</summary>
    public const int MaxVisibleRoutes = 4;

    /// <summary>City pressure at/above which the top-bar badge turns red (docs/ui/49).</summary>
    public const int CityPressureCritical = 80;

    /// <summary>Below this remaining time the timer escalates visually and audibly (docs/ui/49).</summary>
    public const int TimerThresholdSeconds = 60;

    private readonly List<RouteLine> _routes = new();
    private readonly List<string> _failConditions = new();

    private int _roundDurationSeconds;
    private int _remainingMs;

    public string MissionTitle { get; private set; } = "DYŻUR";

    public string CurrentPhase { get; private set; } = "Przydzial";

    public int CityPressure { get; private set; }

    public bool IsRoundRunning { get; private set; }

    public RoundTimerOutcome Outcome { get; private set; } = RoundTimerOutcome.None;

    public IReadOnlyList<RouteLine> VisibleRoutes => _routes
        .Where(route => route.Display != RouteDisplayState.Hidden)
        .OrderByDescending(route => route.IsPrimary)
        .Take(MaxVisibleRoutes)
        .ToList();

    public int RoundDurationSeconds => _roundDurationSeconds;

    public int RemainingSeconds => Math.Max(0, (int)Math.Ceiling(_remainingMs / 1000.0));

    public bool IsTimerExpired => IsRoundRunning && _remainingMs <= 0;

    public bool IsTimerThresholdReached => IsRoundRunning
        && !IsTimerExpired
        && RemainingSeconds <= TimerThresholdSeconds;

    public bool HasFailConditions => _failConditions.Count > 0;

    public string TimerText => FormatClock(RemainingSeconds);

    public string PhaseLabel => "FAZA: " + CurrentPhase;

    public string CityPressureBadge
    {
        get
        {
            var qualifier = CityPressure >= CityPressureCritical
                ? "KRYTYCZNE"
                : CityPressure >= 50 ? "PODVYZSZONE" : "STABILNE";
            return "MIASTO: " + qualifier + " " + CityPressure + "%";
        }
    }

    public string TopBarText => MissionTitle + "  " + TimerText + "  " + CityPressureBadge;

    public string ActiveRouteSummary
    {
        get
        {
            var primary = _routes.FirstOrDefault(route => route.IsPrimary && route.Display != RouteDisplayState.Hidden);
            if (primary == null)
            {
                return string.Empty;
            }

            return primary.UnitCallSign + " -> " + primary.TargetNodeId + "  " + primary.EtaLabel
                + "  " + primary.StateLabel;
        }
    }

    public void SetMission(string title, int roundDurationSeconds, string initialPhase = "Przydzial")
    {
        MissionTitle = string.IsNullOrWhiteSpace(title) ? "DYŻUR" : title.Trim();
        _roundDurationSeconds = Math.Max(0, roundDurationSeconds);
        CurrentPhase = string.IsNullOrWhiteSpace(initialPhase) ? "Przydzial" : initialPhase.Trim();
    }

    public void StartRound()
    {
        if (_roundDurationSeconds <= 0)
        {
            return;
        }

        IsRoundRunning = true;
        Outcome = RoundTimerOutcome.None;
        _failConditions.Clear();
        _remainingMs = _roundDurationSeconds * 1000;
    }

    public void SetPhase(string phase)
    {
        if (!string.IsNullOrWhiteSpace(phase))
        {
            CurrentPhase = phase.Trim();
        }
    }

    public void SetCityPressure(int pressure) => CityPressure = Math.Clamp(pressure, 0, 100);

    /// <summary>Records a hard failure (docs/ui/43: timer zero takes the fail branch).</summary>
    public void RegisterFailCondition(string reason)
    {
        if (!string.IsNullOrWhiteSpace(reason) && !_failConditions.Contains(reason))
        {
            _failConditions.Add(reason.Trim());
        }
    }

    /// <summary>Recovery card approved (docs/ui/46): lifts a single named failure.</summary>
    public bool ClearFailCondition(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return false;
        }

        return _failConditions.RemoveAll(existing =>
            string.Equals(existing, reason.Trim(), StringComparison.OrdinalIgnoreCase)) > 0;
    }

    public IReadOnlyList<string> FailConditions => _failConditions;

    public void AddRoute(RouteLine route)
    {
        if (route == null || string.IsNullOrWhiteSpace(route.RouteId))
        {
            return;
        }

        _routes.RemoveAll(existing => existing.RouteId == route.RouteId);
        _routes.Add(route);
        EnsureSinglePrimary(route.IncidentId);
    }

    public bool UpdateRoute(string routeId, Func<RouteLine, RouteLine> transform)
    {
        if (transform == null)
        {
            return false;
        }

        var index = _routes.FindIndex(route => route.RouteId == routeId);
        if (index < 0)
        {
            return false;
        }

        var updated = transform(_routes[index]);
        if (updated == null)
        {
            return false;
        }

        _routes[index] = updated;
        EnsureSinglePrimary(updated.IncidentId);
        return true;
    }

    public bool SetRouteDisplay(string routeId, RouteDisplayState display) =>
        UpdateRoute(routeId, route => route with { Display = display });

    public bool SetRouteTraffic(string routeId, RouteTrafficState traffic) =>
        UpdateRoute(routeId, route => route with
        {
            Traffic = traffic,
            Severity = traffic is RouteTrafficState.Blocked or RouteTrafficState.Critical
                ? RouteSeverity.Critical
                : traffic == RouteTrafficState.Delayed ? RouteSeverity.Warning : route.Severity,
            Segments = route.Segments
                .Select(segment => segment with { Traffic = traffic })
                .ToList(),
        });

    /// <summary>Promotes one route of an incident to primary, demoting the others to ghost.</summary>
    public bool SetPrimaryRoute(string routeId)
    {
        var route = _routes.FirstOrDefault(candidate => candidate.RouteId == routeId);
        if (route == null)
        {
            return false;
        }

        foreach (var sibling in _routes
                     .Where(candidate => candidate.IncidentId == route.IncidentId)
                     .ToList())
        {
            _routes[_routes.IndexOf(sibling)] = sibling with { IsPrimary = sibling.RouteId == routeId };
        }

        return true;
    }

    /// <summary>Interwencja zakonczona -> overlay znika (docs/ui/17 edge case).</summary>
    public int CloseIncident(string incidentId)
    {
        if (string.IsNullOrWhiteSpace(incidentId))
        {
            return 0;
        }

        var removed = _routes.RemoveAll(route => route.IncidentId == incidentId);
        return removed;
    }

    public void ClearRoutes() => _routes.Clear();

    public IReadOnlyList<RouteLine> RoutesFor(string incidentId) => _routes
        .Where(route => route.IncidentId == incidentId)
        .OrderByDescending(route => route.IsPrimary)
        .ToList();

    public bool HasRouteFor(string incidentId) => _routes.Any(route => route.IncidentId == incidentId);

    /// <summary>No route polyline: the map shows the fallback icon / blocked state (docs/ui/43).</summary>
    public bool ShowFallbackRouteIconFor(string incidentId) =>
        !string.IsNullOrWhiteSpace(incidentId) && !HasRouteFor(incidentId);

    public string FallbackRouteLabel(string incidentId) =>
        ShowFallbackRouteIconFor(incidentId) ? "TRASA: BRAK - WYZNACZ PRZYDZIAL" : string.Empty;

    /// <summary>Preview that stopped being refreshed becomes stale, not live (docs/ui/17).</summary>
    public bool MarkStalePreviews(int maxPreviewAgeSeconds, int previewAgeSeconds)
    {
        if (previewAgeSeconds < maxPreviewAgeSeconds)
        {
            return false;
        }

        var stale = _routes
            .Where(route => route.Display == RouteDisplayState.Preview)
            .ToList();
        foreach (var route in stale)
        {
            _routes[_routes.IndexOf(route)] = route with { Display = RouteDisplayState.Stale };
        }

        return stale.Count > 0;
    }

    public void Tick(int elapsedMs)
    {
        if (!IsRoundRunning || IsTimerExpired)
        {
            return;
        }

        _remainingMs -= elapsedMs;
        if (_remainingMs <= 0)
        {
            _remainingMs = 0;
            Outcome = _failConditions.Count > 0
                ? RoundTimerOutcome.FailBranch
                : RoundTimerOutcome.MissionCompleteGate;
        }
    }

    public void AbortRound(string reason)
    {
        RegisterFailCondition(reason);
        if (IsRoundRunning)
        {
            _remainingMs = 0;
            Outcome = RoundTimerOutcome.FailBranch;
        }
    }

    public string TimerThresholdCue() => IsTimerThresholdReached
        ? "CZAS: OSTATNIA MINUTA - SYGNAL AUDIO + WIZUALNY"
        : string.Empty;

    public string OutcomeText => Outcome switch
    {
        RoundTimerOutcome.MissionCompleteGate => "GATKA UKONCZENIA MISJI - RAPORT",
        RoundTimerOutcome.FailBranch => "GALAZ: PORAZKA - RETRY",
        _ => string.Empty,
    };

    private void EnsureSinglePrimary(string incidentId)
    {
        var sameIncident = _routes.Where(route => route.IncidentId == incidentId).ToList();
        if (sameIncident.Count <= 1)
        {
            return;
        }

        var primaries = sameIncident.Where(route => route.IsPrimary).ToList();
        if (primaries.Count == 0)
        {
            _routes[_routes.IndexOf(sameIncident[0])] = sameIncident[0] with { IsPrimary = true };
            return;
        }

        foreach (var extra in primaries.Skip(1))
        {
            _routes[_routes.IndexOf(extra)] = extra with { IsPrimary = false };
        }
    }

    private static string FormatClock(int seconds)
    {
        var minutes = seconds / 60;
        var rest = seconds % 60;
        return minutes + ":" + rest.ToString("00");
    }
    /// <summary>True when any route is critical - the proxy for "critical incident overdue" (docs/audio/03).</summary>
    public bool HasCriticalRoute => _routes.Any(route =>
        route.Severity == RouteSeverity.Critical || route.Traffic == RouteTrafficState.Critical);

    /// <summary>Current adaptive music bed id (docs/audio/01 + docs/audio/03).</summary>
    public string AudioMusicCueId() => new AdaptiveMusicDirector().CueFor(
        AdaptiveMusicDirector.Evaluate(CityPressure, HasCriticalRoute, Outcome != RoundTimerOutcome.None)).Id;

    /// <summary>SFX id for the last-minute timer cue (docs/audio/02); empty when not triggered.</summary>
    public string AudioSfxCueId() => IsTimerThresholdReached
        ? SfxCueTable.Resolve(SfxCueTable.TimerLastMinute)?.Id ?? string.Empty
        : string.Empty;

}
