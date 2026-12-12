using System.Collections.Concurrent;
using Alarm112.Application.Interfaces;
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
    private readonly ConcurrentDictionary<string, ShiftRun> _runs = new(StringComparer.OrdinalIgnoreCase);

    public FullShiftSessionService(
        IFullShiftRuntimeService runtime,
        ISessionStore store,
        Func<DateTimeOffset>? utcNow = null)
    {
        _runtime = runtime;
        _store = store;
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    private sealed record ShiftRun(string SessionId, string ShiftId, DateTimeOffset StartedAt, HashSet<string> Spawned);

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

        var run = new ShiftRun(sessionId, timeline.ShiftId, now, new HashSet<string>(firstWave.Select(e => e.InstanceId), StringComparer.OrdinalIgnoreCase));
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
