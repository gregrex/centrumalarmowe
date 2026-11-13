// Client-side model of bot takeover for coop resilience (docs/ai/06, docs/network/06/11).
// Engine-free on purpose (no Stride reference) so GameSessionManager and the plain
// unit tests consume the same rules. The server (BotDirector / SessionPresenceReaper)
// decides WHEN a bot takes a role; this tracker mirrors that on the client to drive
// the visible BOT badge, the bot-action audit trail and the "stabilization" hint.
using System;
using System.Collections.Generic;
using System.Linq;
using Alarm112.Contracts;

namespace Alarm112.Game.Scripts.Session;

/// <summary>Why a role is filled by a bot (docs/ai/06 scenarios).</summary>
public enum BotFillReason
{
    EmptySlot,
    Disconnect,
    Afk,
    HighPing,
    ManualTest
}

/// <summary>Active bot takeover of a single session role.</summary>
public sealed record BotFill(string Role, BotFillReason Reason, string? ReplacedPlayer, DateTimeOffset SinceUtc);

/// <summary>Audit-trail entry for a single action performed by a bot (rule 4).</summary>
public sealed record BotAction(string Role, string ActionType, string? Summary, DateTimeOffset AtUtc);

/// <summary>
/// One takeover delta raised while reconciling with the authoritative session roster:
/// Activated=true when a bot took the role, false when a human took it back (rule 3).
/// </summary>
public sealed record BotFillChange(string Role, bool Activated, BotFill Fill);

/// <summary>
/// Tracks which roles are currently held by bots, why, and the audit trail of bot
/// actions. Reflects server signals: empty slot at start (rule 1), disconnect takeover
/// (rule 2), and player reclaim of the role (rule 3). Exposes a stabilization hint when
/// more than half the expected roster is bot-held (rule 5).
/// </summary>
public sealed class BotFillTracker
{
    public const int HistoryCapPerRole = 50;

    private readonly Dictionary<string, BotFill> _fills = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<BotAction>> _history = new(StringComparer.Ordinal);
    private int _expectedRoleCount;

    public BotFillTracker(int expectedRoleCount = 4)
    {
        if (expectedRoleCount < 0) throw new ArgumentOutOfRangeException(nameof(expectedRoleCount));
        _expectedRoleCount = expectedRoleCount;
    }

    public void SetExpectedRoleCount(int count)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        _expectedRoleCount = count;
    }

    public int ExpectedRoleCount => _expectedRoleCount;

    public int ActiveBotRoleCount => _fills.Count;

    /// <summary>
    /// Rule 5: stabilization is indicated when at least half of the roster is bot-held, with a
    /// floor of two roles so a single disconnect never reads as a stabilized shift. Mirrors the
    /// authority BotDirector.IsStabilizationMode (docs/ai/06 rule 5, docs/gameplay/07 rule 4).
    /// </summary>
    public bool IsStabilizationIndicated =>
        _expectedRoleCount > 0 && _fills.Count >= 2 && _fills.Count * 2 >= _expectedRoleCount;

    public IReadOnlyCollection<BotFill> ActiveFills => _fills.Values.ToArray();

    public bool IsBotControlled(string role) => role != null && _fills.ContainsKey(role);

    public bool TryGetFill(string role, out BotFill fill)
    {
        fill = null!;
        return role != null && _fills.TryGetValue(role, out var found) && (fill = found) != null;
    }

    /// <summary>Rule 1: an empty slot at start gets a bot from the scenario profile.</summary>
    public BotFill FillEmptyRole(string role, DateTimeOffset at) =>
        Upsert(role, BotFillReason.EmptySlot, null, at);

    /// <summary>Rule 2: a role abandoned mid-round gets a takeover after the grace period.</summary>
    public BotFill OnPlayerDisconnected(string role, BotFillReason reason, string? replacedPlayer, DateTimeOffset at) =>
        Upsert(role, reason, replacedPlayer, at);

    private BotFill Upsert(string role, BotFillReason reason, string? replacedPlayer, DateTimeOffset at)
    {
        if (string.IsNullOrWhiteSpace(role)) throw new ArgumentException("Role is required.", nameof(role));
        var since = _fills.TryGetValue(role, out var existing) && existing.SinceUtc <= at
            ? existing.SinceUtc
            : at;
        var fill = new BotFill(role, reason, replacedPlayer ?? existing?.ReplacedPlayer, since);
        _fills[role] = fill;
        return fill;
    }

    /// <summary>Rule 3: a returning player reclaims the role; the bot hands control back.
    /// History is kept (rule 4). Returns true when a takeover was actually released.</summary>
    public bool OnPlayerRejoined(string role)
    {
        if (role == null) return false;
        return _fills.Remove(role);
    }

    /// <summary>Rule 4: record a bot action for the audit trail / "bot actions" history.</summary>
    public void RecordBotAction(string role, string actionType, string? summary, DateTimeOffset at)
    {
        if (string.IsNullOrWhiteSpace(role)) throw new ArgumentException("Role is required.", nameof(role));
        if (string.IsNullOrWhiteSpace(actionType)) throw new ArgumentException("Action type is required.", nameof(actionType));
        if (!_history.TryGetValue(role, out var list))
        {
            list = new List<BotAction>();
            _history[role] = list;
        }
        list.Add(new BotAction(role, actionType, summary, at));
        if (list.Count > HistoryCapPerRole)
            list.RemoveRange(0, list.Count - HistoryCapPerRole);
    }

    public IReadOnlyList<BotAction> BotHistory(string role) =>
        role != null && _history.TryGetValue(role, out var list) ? list.ToArray() : Array.Empty<BotAction>();

    /// <summary>
    /// Reconciles the projection with the authoritative roster (GET /api/v1/sessions/{id} ->
    /// SessionSnapshotDto.Roles, rules 1-3). A role held by a bot and not by a human is (or stays)
    /// a takeover; a role held by a human releases the bot and keeps the audit trail. Only deltas
    /// are returned, so the HUD reacts without re-reading the whole roster.
    /// </summary>
    public IReadOnlyList<BotFillChange> ApplyRoleSlots(IReadOnlyCollection<RoleSlotDto>? slots, DateTimeOffset at)
    {
        var changes = new List<BotFillChange>();
        if (slots is null || slots.Count == 0)
            return changes;

        _expectedRoleCount = slots.Count;
        foreach (var slot in slots)
        {
            if (slot is null || string.IsNullOrWhiteSpace(slot.Role))
                continue;
            if (slot.HasBot && !slot.HasHuman)
            {
                var isFresh = !_fills.TryGetValue(slot.Role, out var previous);
                var fill = Upsert(slot.Role, previous?.Reason ?? BotFillReason.EmptySlot, previous?.ReplacedPlayer, at);
                if (isFresh)
                    changes.Add(new BotFillChange(slot.Role, true, fill));
            }
            else if (_fills.Remove(slot.Role, out var released))
            {
                changes.Add(new BotFillChange(slot.Role, false, released));
            }
        }
        return changes;
    }

    /// <summary>
    /// Merges the server audit trail (GET /api/v1/bot-activity/{id}, rule 4) into local history.
    /// Idempotent: the same role/action/reason/timestamp is never counted twice. Returns the number
    /// of entries that were genuinely new.
    /// </summary>
    public int MergeServerHistory(IReadOnlyCollection<BotActionLogEntry>? entries)
    {
        if (entries is null || entries.Count == 0)
            return 0;
        var added = 0;
        foreach (var entry in entries)
        {
            if (entry is null || string.IsNullOrWhiteSpace(entry.Role) || string.IsNullOrWhiteSpace(entry.ActionType))
                continue;
            if (!_history.TryGetValue(entry.Role, out var list))
            {
                list = new List<BotAction>();
                _history[entry.Role] = list;
            }
            var action = new BotAction(entry.Role, entry.ActionType,
                string.IsNullOrWhiteSpace(entry.Reason) ? null : entry.Reason, entry.Timestamp);
            if (list.Contains(action))
                continue;
            list.Add(action);
            added++;
            if (list.Count > HistoryCapPerRole)
                list.RemoveRange(0, list.Count - HistoryCapPerRole);
        }
        return added;
    }

    /// <summary>Total audit-trail entries kept for every role (HUD counter, rule 4).</summary>
    public int BotActionCount
    {
        get
        {
            var total = 0;
            foreach (var list in _history.Values)
                total += list.Count;
            return total;
        }
    }

    /// <summary>Newest recorded bot action across all roles; null when the trail is empty.</summary>
    public BotAction? LatestBotAction()
    {
        BotAction? newest = null;
        foreach (var list in _history.Values)
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (newest is null || list[i].AtUtc > newest.AtUtc)
                    newest = list[i];
            }
        }
        return newest;
    }

    /// <summary>Latest takeover by time (the role the HUD describes first). Null when idle.</summary>
    public BotFill? NewestFill()
    {
        BotFill? newest = null;
        foreach (var fill in _fills.Values)
        {
            if (newest is null || fill.SinceUtc > newest.SinceUtc)
                newest = fill;
        }
        return newest;
    }

    /// <summary>Drops every takeover and history entry (new session / rejoin). Thresholds stay.</summary>
    public void Reset()
    {
        _fills.Clear();
        _history.Clear();
    }
}
