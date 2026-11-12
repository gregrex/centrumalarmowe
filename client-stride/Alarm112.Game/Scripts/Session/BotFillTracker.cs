// Client-side model of bot takeover for coop resilience (docs/ai/06, docs/network/06/11).
// Engine-free on purpose (no Stride reference) so GameSessionManager and the plain
// unit tests consume the same rules. The server (BotDirector / SessionPresenceReaper)
// decides WHEN a bot takes a role; this tracker mirrors that on the client to drive
// the visible BOT badge, the bot-action audit trail and the "stabilization" hint.
using System;
using System.Collections.Generic;
using System.Linq;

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

    /// <summary>Rule 5: director should switch to stabilization when bots hold more than half.</summary>
    public bool IsStabilizationIndicated =>
        _expectedRoleCount > 0 && _fills.Count * 2 > _expectedRoleCount;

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
}
