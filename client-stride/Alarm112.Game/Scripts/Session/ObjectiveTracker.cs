using System;
using System.Collections.Generic;
using System.Linq;

namespace Alarm112.Game.Scripts.Session;

// Modeluje tracker celow misji + strumien zdarzen (feed) wg docs/ui/39 i docs/ui/44.
// Silnikowo niezalezny (brak Stride) — swietnie testowalny w Alarm112.Game.UI.Tests.
// Kontroler HUD to cienka warstwa/punkt integracji; ta klasa jest autorytetem logiki UI po stronie klienta.

public enum ObjectiveStatus
{
    Locked,
    Active,
    AtRisk,
    Completed,
    Failed,
}

public enum ObjectivePriority
{
    Low,
    Medium,
    High,
    Critical,
}

public enum FeedKind
{
    DispatchIssued,
    DispatchSuccess,
    DispatchDelayed,
    RouteBlocked,
    ObjectiveAdvanced,
    ObjectiveFailed,
    TeamWarning,
    MissionCompleteGate,
}

/// <summary>Niezmienalny snapshot celu do renderu HUD.</summary>
public sealed record ObjectiveSnapshot(
    string Id,
    string LabelKey,
    ObjectiveStatus Status,
    float Progress,
    ObjectivePriority Priority,
    string? FailConditionNote);

/// <summary>Wpis strumienia zdarzen. <see cref="Count"/> sluzi do grupowania niskiego priorytetu.</summary>
public sealed record EventFeedEntry(
    FeedKind Kind,
    string Message,
    ObjectivePriority Priority,
    DateTime AtUtc,
    string? RefId,
    int Count)
{
    public bool IsCritical =>
        Priority == ObjectivePriority.Critical ||
        Kind == FeedKind.MissionCompleteGate ||
        Kind == FeedKind.ObjectiveFailed ||
        Kind == FeedKind.RouteBlocked;
}

/// <summary>Pojedynczy cel misji. Progress jest zclampowany do 0..1.</summary>
public sealed class ObjectiveEntry
{
    public string Id { get; }
    public string LabelKey { get; internal set; }
    public ObjectiveStatus Status { get; internal set; }
    public float Progress { get; internal set; }
    public ObjectivePriority Priority { get; internal set; }
    public string? FailConditionNote { get; internal set; }

    internal ObjectiveEntry(string id, string labelKey, ObjectivePriority priority,
        ObjectiveStatus status, string? failConditionNote)
    {
        Id = id;
        LabelKey = labelKey;
        Priority = priority;
        Status = status;
        Progress = 0f;
        FailConditionNote = failConditionNote;
    }

    public ObjectiveSnapshot Snapshot() =>
        new(Id, LabelKey, Status, Progress, Priority, FailConditionNote);
}

/// <summary>
/// Autorytet logiki celow + feedu po stronie klienta. Serwer pozostaje autorytetem
/// zdarzen gry; ten tracker tylko odzwierciedla i agreguje stan dla HUD.
/// </summary>
public sealed class ObjectiveTracker
{
    public const int MaxFeedEntries = 8;
    public const double CriticalHoldSeconds = 2.0;

    private readonly List<ObjectiveEntry> _objectives = new();
    private readonly Dictionary<string, ObjectiveEntry> _byId = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<EventFeedEntry> _feed = new();

    public IReadOnlyList<ObjectiveEntry> Objectives => _objectives;
    public IReadOnlyList<EventFeedEntry> Feed => _feed;

    public event Action<ObjectiveEntry>? OnObjectiveChanged;
    public event Action<EventFeedEntry>? OnFeedEntry;
    public event Action<bool>? OnMissionGate;   // true = komplet, false = klapa

    public ObjectiveEntry Add(string id, string labelKey, ObjectivePriority priority,
        ObjectiveStatus start = ObjectiveStatus.Locked, string? failConditionNote = null)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Id celu nie moze byc pusty.", nameof(id));
        if (_byId.ContainsKey(id))
            throw new InvalidOperationException($"Cel '{id}' juz istnieje.");

        var entry = new ObjectiveEntry(id, labelKey, priority, start, failConditionNote);
        _objectives.Add(entry);
        _byId[id] = entry;
        return entry;
    }

    public ObjectiveEntry? Find(string id) =>
        _byId.TryGetValue(id, out var e) ? e : null;

    public bool Unlock(string id) => Transition(id,
        e => e.Status == ObjectiveStatus.Locked,
        e => e.Status = ObjectiveStatus.Active);

    public bool Advance(string id, float delta) => Mutate(id,
        e => e.Status is ObjectiveStatus.Active or ObjectiveStatus.AtRisk,
        e =>
        {
            e.Progress = Clamp(e.Progress + delta);
            if (e.Progress >= 1f) e.Status = ObjectiveStatus.Completed;
            if (e.Status == ObjectiveStatus.AtRisk && e.Progress > 0f) e.Status = ObjectiveStatus.Active;
        });

    public bool SetProgress(string id, float value) => Mutate(id,
        e => e.Status is ObjectiveStatus.Active or ObjectiveStatus.AtRisk,
        e =>
        {
            e.Progress = Clamp(value);
            if (e.Progress >= 1f) e.Status = ObjectiveStatus.Completed;
        });

    public bool MarkAtRisk(string id) => Transition(id,
        e => e.Status == ObjectiveStatus.Active,
        e => e.Status = ObjectiveStatus.AtRisk);

    public bool Complete(string id) => Transition(id,
        e => e.Status is ObjectiveStatus.Active or ObjectiveStatus.AtRisk,
        e =>
        {
            e.Progress = 1f;
            e.Status = ObjectiveStatus.Completed;
        });

    public bool Fail(string id) => Transition(id,
        e => e.Status is ObjectiveStatus.Active or ObjectiveStatus.AtRisk,
        e =>
        {
            e.Status = ObjectiveStatus.Failed;
            Push(FeedKind.ObjectiveFailed, "Cel niepowodzenie: " + id, ObjectivePriority.Critical,
                DateTime.UtcNow, id);
        });

    public bool IsMissionComplete =>
        _objectives.Count > 0 && _objectives.All(o => o.Status == ObjectiveStatus.Completed);

    public bool HasFailure => _objectives.Any(o => o.Status == ObjectiveStatus.Failed);

    public int CountBy(ObjectiveStatus status) => _objectives.Count(o => o.Status == status);

    public IReadOnlyList<ObjectiveSnapshot> Snapshot() =>
        _objectives.Select(o => o.Snapshot()).ToList();

    public void Push(FeedKind kind, string message, ObjectivePriority priority,
        DateTime atUtc, string? refId = null)
    {
        // docs/ui/39: wpisy niskiego priorytetu lacza sie w grupy.
        if (priority == ObjectivePriority.Low && _feed.Count > 0)
        {
            var last = _feed[^1];
            if (last.Kind == kind && last.Priority == ObjectivePriority.Low)
            {
                _feed[^1] = last with { Count = last.Count + 1, AtUtc = atUtc, Message = message };
                OnFeedEntry?.Invoke(_feed[^1]);
                return;
            }
        }

        var entry = new EventFeedEntry(kind, message, priority, atUtc, refId, 1);
        _feed.Add(entry);
        TrimFeed(atUtc);
        OnFeedEntry?.Invoke(entry);
    }

    /// <summary>Widoczne wpisy wg docs/ui/39: max 8 + krytyczne zablokowane na 2 s.</summary>
    public IReadOnlyList<EventFeedEntry> VisibleFeed(DateTime now)
    {
        if (_feed.Count <= MaxFeedEntries)
            return _feed.ToArray();

        var pinned = _feed
            .Where(e => e.IsCritical && (now - e.AtUtc).TotalSeconds < CriticalHoldSeconds)
            .ToList();

        var result = new List<EventFeedEntry>();
        // od najnowszego; pomin entries nie-bedeace-pinned gdy przekroczymy limit
        var seen = new HashSet<EventFeedEntry>();
        for (int i = _feed.Count - 1; i >= 0; i--)
        {
            if (result.Count >= MaxFeedEntries && !pinned.Contains(_feed[i]))
                continue;
            if (seen.Add(_feed[i]))
                result.Add(_feed[i]);
        }

        result.Reverse();
        return result;
    }

    public void Reset()
    {
        _objectives.Clear();
        _byId.Clear();
        _feed.Clear();
    }

    // ── internals ──────────────────────────────────────────────────────────

    private void TrimFeed(DateTime atUtc)
    {
        // Usun najstarsze NIE-pinned wpisy gdy przekraczamy limit. Pinned = krytyczne mlodsze niz 2 s.
        while (_feed.Count > MaxFeedEntries)
        {
            int idx = -1;
            for (int i = 0; i < _feed.Count; i++)
            {
                var e = _feed[i];
                bool pinnedNow = e.IsCritical && (atUtc - e.AtUtc).TotalSeconds < CriticalHoldSeconds;
                if (!pinnedNow) { idx = i; break; }
            }

            if (idx < 0) break;   // wszystko przypiete — zostaw czasowo ponad limit
            _feed.RemoveAt(idx);
        }
    }

    private bool Transition(string id, Func<ObjectiveEntry, bool> guard, Action<ObjectiveEntry> apply)
    {
        if (!_byId.TryGetValue(id, out var e) || !guard(e)) return false;
        apply(e);
        OnObjectiveChanged?.Invoke(e);
        EvaluateGate();
        return true;
    }

    private bool Mutate(string id, Func<ObjectiveEntry, bool> guard, Action<ObjectiveEntry> apply)
    {
        if (!_byId.TryGetValue(id, out var e) || !guard(e)) return false;
        apply(e);
        OnObjectiveChanged?.Invoke(e);
        EvaluateGate();
        return true;
    }

    private void EvaluateGate()
    {
        if (HasFailure) OnMissionGate?.Invoke(false);
        else if (IsMissionComplete) OnMissionGate?.Invoke(true);
    }

    private static float Clamp(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
}
