using Alarm112.Contracts;

namespace Alarm112.Game.Scripts.Session;

/// <summary>
/// Klient tras pełnego dyżuru (docs/implementation/75_FULL_SHIFT_RUNTIME.md).
/// Silnikowo niezalezny: trzyma stan dyżuru po stronie klienta, accepts results
/// z <see cref="IFullShiftApiClient"/> i eventami wypycha nowe zdarzenia do HUDu.
/// Serwer pozostaje autorytetem chronologii i gradacji.
/// </summary>
public interface IFullShiftApiClient
{
    Task<FullShiftStartResultDto?> StartAsync(string? shiftId, CancellationToken cancellationToken = default);
    Task<FullShiftStateDto?> GetStateAsync(string sessionId, CancellationToken cancellationToken = default);
    Task<FullShiftTickResultDto?> TickAsync(string sessionId, CancellationToken cancellationToken = default);
    Task<SessionReportDto?> GetReportAsync(string sessionId, CancellationToken cancellationToken = default);
}

/// <summary>Model kliencki pełnego dyżuru: fazy, postep fal i strumień nowych zgłoszeń.</summary>
public sealed class FullShiftClientModel
{
    /// <summary>Kadencja ticka dyżuru na żywo (sekundy); podobna do DispatchRefreshPolicy (5 s) tylko rzadsza.</summary>
    public const int DefaultTickIntervalSeconds = 30;

    private readonly HashSet<string> _seenInstanceIds = new(StringComparer.OrdinalIgnoreCase);

    public event Action<FullShiftStartResultDto>? OnStarted;
    public event Action<IReadOnlyList<IncidentDto>>? OnNewIncidents;
    public event Action<string>? OnPhaseChanged;
    public event Action<SessionReportDto>? OnReportAttached;

    public bool IsRunning { get; private set; }
    public string? SessionId { get; private set; }
    public string? ShiftId { get; private set; }
    public string Phase { get; private set; } = "None";
    public int ElapsedMinutes { get; private set; }
    public int TotalEvents { get; private set; }
    public int SpawnedCount { get; private set; }
    public int PendingCount { get; private set; }
    public SessionReportDto? Report { get; private set; }

    public bool IsCompleted => Phase == "Completed";

    /// <summary>Reset do stanu przed startem (nowy dyżur albo powrót do menu).</summary>
    public void Reset()
    {
        IsRunning = false;
        SessionId = null;
        ShiftId = null;
        Phase = "None";
        ElapsedMinutes = 0;
        TotalEvents = 0;
        SpawnedCount = 0;
        PendingCount = 0;
        Report = null;
        _seenInstanceIds.Clear();
    }

    /// <summary>Przyjmuje wynik startu: zapamiętuje sesję, chronologię i stan z fali zero.</summary>
    public void ApplyStart(FullShiftStartResultDto result)
    {
        ArgumentNullException.ThrowIfNull(result);

        Reset();
        IsRunning = true;
        SessionId = result.SessionId;
        ShiftId = result.Timeline.ShiftId;
        TotalEvents = result.Timeline.Events.Count;
        ApplyState(result.State);
        OnStarted?.Invoke(result);
    }

    /// <summary>Przyjmuje stan dyżuru z serwera; starszy stan (elapsed w tył) jest ignorowany.</summary>
    public void ApplyState(FullShiftStateDto state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.ElapsedMinutes < ElapsedMinutes && IsRunning)
        {
            return;
        }

        SetPhase(state.Phase);
        ElapsedMinutes = state.ElapsedMinutes;
        TotalEvents = state.TotalEvents;
        SpawnedCount = state.SpawnedEvents;
        PendingCount = state.PendingEvents;
        IsRunning = !state.IsComplete;
    }

    /// <summary>Przyjmuje wynik tyknięcia: stan + tylko nowo wyplucowe zgłoszenia (dedupe po instance id).</summary>
    public void ApplyTick(FullShiftTickResultDto tick)
    {
        ArgumentNullException.ThrowIfNull(tick);
        ApplyState(tick.State);

        var fresh = tick.SpawnedIncidents
            .Where(incident => _seenInstanceIds.Add(incident.IncidentId))
            .ToList();
        if (fresh.Count > 0)
        {
            OnNewIncidents?.Invoke(fresh);
        }
    }

    /// <summary>Dołącza raport końcowy dyżuru (jednorazowo wypychany do HUDu).</summary>
    public void AttachReport(SessionReportDto report)
    {
        ArgumentNullException.ThrowIfNull(report);
        Report = report;
        OnReportAttached?.Invoke(report);
    }

    /// <summary>Kadencja ticka: czyminęła pora na następne tickanie serwera.</summary>
    public static bool ShouldPoll(DateTimeOffset now, DateTimeOffset lastPollAt, int intervalSeconds = DefaultTickIntervalSeconds)
    {
        var safeInterval = intervalSeconds > 0 ? intervalSeconds : DefaultTickIntervalSeconds;
        return (now - lastPollAt).TotalSeconds >= safeInterval;
    }

    private void SetPhase(string phase)
    {
        if (string.Equals(Phase, phase, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        Phase = phase;
        OnPhaseChanged?.Invoke(phase);
    }
}
