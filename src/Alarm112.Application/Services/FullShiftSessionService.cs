using System.Collections.Concurrent;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Alarm112.Contracts;
using Alarm112.Domain;

namespace Alarm112.Application.Services;

/// <summary>
/// Sesyjny runtime pełnego dyżuru: uruchamia sesje z chronologia zdarzen z
/// <see cref="IFullShiftRuntimeService"/>, wypluwa fale zdarzen do migawki sesji
/// (idempotentnie po instance id) i zwraca stan liczony od startu sesji.
/// Zrodlo: docs/implementation/75_FULL_SHIFT_RUNTIME.md.
/// </summary>
public sealed class FullShiftSessionService : IFullShiftSessionService
{
    /// <summary>Domyślny dyżur vertical slice (data/config/full_shift.json).</summary>
    public const string DefaultShiftId = "shift-full-01";

    private readonly IFullShiftRuntimeService _runtime;
    private readonly ISessionStore _store;
    private readonly Func<DateTimeOffset> _utcNow;
    private readonly IContentBundleLoader? _configLoader;
    private readonly ConcurrentDictionary<string, ShiftRun> _runs = new(StringComparer.OrdinalIgnoreCase);

    public FullShiftSessionService(
        IFullShiftRuntimeService runtime,
        ISessionStore store,
        Func<DateTimeOffset>? utcNow = null,
        IContentBundleLoader? configLoader = null)
    {
        _runtime = runtime;
        _store = store;
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        _configLoader = configLoader;
    }

    private sealed record ShiftRun(string SessionId, string ShiftId, DateTimeOffset StartedAt, HashSet<string> Spawned, int DurationMinutesCache);

    /// <summary>Tworzy sesje dyżuru: 4 role bot-obsadzone, jednostki z katalogu, zdarzenia fali zero w migawce.</summary>
    public async Task<FullShiftStartResultDto?> StartAsync(string? shiftId = null, CancellationToken cancellationToken = default)
    {
        var effectiveShiftId = string.IsNullOrWhiteSpace(shiftId) ? DefaultShiftId : shiftId.Trim();
        var timeline = await _runtime.GetTimelineAsync(effectiveShiftId, cancellationToken);
        if (timeline is null)
        {
            return null;
        }

        var now = _utcNow();
        var sessionId = $"shift-{Guid.NewGuid():N}";
        var firstWave = timeline.Events.Where(candidate => candidate.AtMinute <= 0).ToList();

        var snapshot = new SessionSnapshotDto(
            SessionId: sessionId,
            SessionCode: "SHIFT",
            State: SessionState.Active.ToString(),
            Roles: timeline.Roles.Select(role => new RoleSlotDto(role, false, true, null)).ToList(),
            Incidents: firstWave.Select(e => ToIncident(e, now)).ToList(),
            Units: BuildUnits(timeline),
            Alerts:
            [
                new HudAlertDto($"ALT-{sessionId}-START", $"Pelny dyzur start: {timeline.Events.Count} zdarzen w {timeline.DurationMinutes} min.", "Info"),
            ]);
        _store.Save(snapshot);

        var run = new ShiftRun(sessionId, timeline.ShiftId, now, new HashSet<string>(firstWave.Select(e => e.InstanceId), StringComparer.OrdinalIgnoreCase), timeline.DurationMinutes);
        _runs[sessionId] = run;

        var state = await _runtime.GetStateAsync(timeline.ShiftId, 0, cancellationToken);
        return new FullShiftStartResultDto(sessionId, snapshot.SessionCode, timeline, state!);
    }

    /// <summary>Stan dyżuru dla sesji; null gdy sesja nie zostala uruchomiona jako dyżur.</summary>
    public async Task<FullShiftStateDto?> GetStateAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        if (!_runs.TryGetValue(sessionId, out var run))
        {
            return null;
        }

        var elapsed = ElapsedMinutes(run);
        return await _runtime.GetStateAsync(run.ShiftId, elapsed, cancellationToken);
    }

    /// <summary>Dopisuje do migawki sesji nowe fale (idempotentnie) i zwraca stan po tyknięciu.</summary>
    public async Task<FullShiftTickResultDto?> TickAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        if (!_runs.TryGetValue(sessionId, out var run))
        {
            return null;
        }

        var elapsed = ElapsedMinutes(run);
        var timeline = await _runtime.GetTimelineAsync(run.ShiftId, cancellationToken);
        if (timeline is null)
        {
            return null;
        }

        var now = _utcNow();
        var snapshot = _store.TryGet(sessionId);
        var spawnedNow = new List<IncidentDto>();
        if (snapshot is not null)
        {
            var due = timeline.Events
                .Where(candidate => candidate.AtMinute <= elapsed && !run.Spawned.Contains(candidate.InstanceId))
                .ToList();
            if (due.Count > 0)
            {
                var incidents = snapshot.Incidents.ToList();
                foreach (var incidentEvent in due)
                {
                    incidents.Add(ToIncident(incidentEvent, now));
                    run.Spawned.Add(incidentEvent.InstanceId);
                }

                _store.Save(snapshot with { Incidents = incidents, LastUpdatedAt = now });
                spawnedNow = due.Select(e => ToIncident(e, now)).ToList();
            }
        }

        var state = await _runtime.GetStateAsync(run.ShiftId, elapsed, cancellationToken);
        return new FullShiftTickResultDto(state!, spawnedNow);
    }

    /// <summary>Raport dyzuru: ocena z SessionReportGrader na migawce sesji plus metryki dyżuru.</summary>
    public async Task<SessionReportDto?> GetReportAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        if (!_runs.TryGetValue(sessionId, out var run))
        {
            return null;
        }

        var snapshot = _store.TryGet(sessionId);
        if (snapshot is null)
        {
            return null;
        }

        var elapsed = ElapsedMinutes(run);
        var thresholds = SessionReportGrader.ResolveThresholds(await LoadGradingConfigAsync(cancellationToken));
        var grade = SessionReportGrader.Grade(snapshot.Incidents, snapshot.Units, thresholds);
        var spawned = snapshot.Incidents.Count;

        var metrics = new List<SessionMetricDto>
        {
            new("metric.shift.duration", "Czas dyżuru", $"{elapsed} / {run.DurationMinutesCache} min", elapsed >= run.DurationMinutesCache ? "Up" : "Stable"),
            new("metric.shift.spawned", "Wyplucowe zdarzenia", spawned.ToString(), "Stable"),
            new("metric.incidents.resolved", "Rozwiązane incydenty", grade.Resolved.ToString(), "Stable"),
            new("metric.incidents.open", "Otwarte incydenty", grade.Open.ToString(), grade.Open == 0 ? "Up" : "Down"),
            new("metric.incidents.escalated", "Eskalacje", grade.Escalated.ToString(), "Stable"),
            new("metric.incidents.sla_breaches", "Naruszenia SLA", grade.SlaBreaches.ToString(), grade.SlaBreaches == 0 ? "Up" : "Down"),
        };

        return new SessionReportDto(
            SessionId: sessionId,
            Grade: grade.Letter,
            PressurePeak: Math.Min(100, spawned * 4),
            Metrics: metrics,
            BestMoment: grade.Open == 0 ? "Wszystkie zdarzenia dyżuru domknięte." : $"Otwarte incydenty na koniec dyżuru: {grade.Open}.",
            BiggestRisk: grade.SlaBreaches > 0 ? $"Naruszenia SLA: {grade.SlaBreaches}." : "Brak trwałych naruszeń SLA w dyżurze.",
            BotTakeovers: 0);
    }

    private async Task<RoundGradingConfigJson?> LoadGradingConfigAsync(CancellationToken cancellationToken)
    {
        if (_configLoader is null)
        {
            return null;
        }

        try
        {
            return await _configLoader.LoadConfigAsync<RoundGradingConfigJson>("round_grading.json", cancellationToken);
        }
        catch (Exception exception) when (exception is FileNotFoundException or System.Text.Json.JsonException or InvalidOperationException)
        {
            return null;
        }
    }
    private int ElapsedMinutes(ShiftRun run) =>
        Math.Max(0, (int)Math.Floor((_utcNow() - run.StartedAt).TotalMinutes));

    private static IncidentDto ToIncident(FullShiftEventDto incidentEvent, DateTimeOffset now) =>
        new(
            IncidentId: incidentEvent.InstanceId,
            Title: incidentEvent.Title,
            Category: incidentEvent.Category,
            Severity: incidentEvent.Severity,
            Zone: incidentEvent.Zone,
            Status: "pending",
            OpenedAtUtc: now);

    private static List<DispatchUnitDto> BuildUnits(FullShiftTimelineDto timeline) =>
        timeline.Events
            .SelectMany(e => e.RequiredUnits)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select((unit, index) => new DispatchUnitDto(
                UnitId: $"u-{index + 1:D2}",
                UnitType: unit.StartsWith("unit.", StringComparison.OrdinalIgnoreCase) ? unit["unit.".Length..] : unit,
                Status: "available",
                Zone: "Central"))
            .ToList();
}
