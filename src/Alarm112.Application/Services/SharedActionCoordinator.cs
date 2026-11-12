using System.Collections.Concurrent;
using Alarm112.Application.Interfaces;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

/// <summary>
/// Bezstanowa kolejka potwierdzan shared actions (docs/network/08, docs/gameplay/16).
/// Pierwszy request dla sharedActionId zaklada lock, quorum = wszystkie RequiredRoles,
/// retry jest idempotentne, dwa sprzeczne shared actions na tym samym incydencie nie sa laczone.
/// Stan kolejki zycia mieszka w <see cref="ISharedActionStateStore"/>; kazda mutacja per sesja
/// przebiega jako load-modify-save wewnatrz locka (lokalny semafor + opcjonalny lock rozproszony),
/// dzieki czemu wiele wezlow API utrzymuje spojna kolejke (multi-node).
/// </summary>
public sealed class SharedActionCoordinator(
    TimeProvider clock,
    IConnectionRegistry registry,
    ISessionStore sessionStore,
    ISharedActionStateStore stateStore,
    IDistributedLockService? lockService = null,
    IReadOnlyList<double>? botRiskTolerances = null,
    IContentBundleLoader? configLoader = null)
    : ISharedActionCoordinator
{
    public const string StatePending = "pending";
    public const string StateResolved = "resolved";
    public const string StateConflict = "conflict";
    public const string StateExpired = "expired";

    public const string CodePending = "shared-action.pending";
    public const string CodeResolved = "shared-action.resolved";
    public const string CodeConflict = "shared-action.conflict";
    public const string CodeExpired = "shared-action.expired";
    public const string CodeRoleNotRequired = "shared-action.role-not-required";

    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan MaxTimeout = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan FinishedRetention = TimeSpan.FromSeconds(120);

    // Lock: krotszy niz najdutszy timeout kolejki; czas oczekiwania ograniczony, by nie wieszac zadania.
    private const string LockPrefix = "sharedactions:";
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan LockWait = TimeSpan.FromSeconds(5);

    // V51c risk gate: ryzyko per typ shared action; bot assist dozwolony gdy ryzyko <= tolerancja profilu (docs/gameplay/16).
    // Upraszczanie MVP: jawna mapa kanonicznych typow z docs/gameplay/16/17; typ poza mapa = ryzyko zbyt wysokie dla bota.
    private static readonly IReadOnlyDictionary<string, double> ActionTypeRisk =
        new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["shared.lock.high-priority-lane"] = 0.2,
            ["shared.escalate.major-incident"] = 0.5,
            ["shared.reallocate.cross-district"] = 0.9
        };

    // Semafor per sesja: serializuje mutacje wewnatrz wezla niezaleenie dostepnosci locka rozproszonego.
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _localLocks = new(StringComparer.Ordinal);
    private int _timelineSequence;
    // V53: tolerancje ryzyka jako wspoldzielone zrodlo - tak samo jak BotDirector czyta data/config/bot_profiles.json.
    // jawna lista z konstruktora (testy/multi-node) ma primat; default tylko gdy brak loadera/pliku.
    private static readonly IReadOnlyList<double> DefaultRiskTolerances = new double[] { 0.25, 0.5, 0.8 }; // konservative/balanced/aggressive
    private IReadOnlyList<double>? _resolvedRiskTolerances;

    public async Task<SharedActionAckDto> SubmitAsync(string sessionId, SharedActionDto action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);
        var now = clock.GetUtcNow();
        var key = EntryKey(sessionId, action.SharedActionId);
        var riskTolerances = await ResolveRiskTolerancesAsync(cancellationToken);

        return await WithSessionLockAsync(sessionId, async () =>
        {
            var entries = await LoadEntriesAsync(sessionId, now, cancellationToken);
            SharedActionAckDto ack;

            if (entries.TryGetValue(key, out var existing))
            {
                ack = AckForExisting(existing, action, now, riskTolerances);
            }
            else
            {
                var conflict = entries.Values.FirstOrDefault(candidate =>
                    candidate.State == StatePending &&
                    string.Equals(candidate.IncidentId, action.IncidentId, StringComparison.Ordinal) &&
                    !string.Equals(candidate.SharedActionId, action.SharedActionId, StringComparison.Ordinal));

                if (conflict is not null)
                {
                    var rejected = NewEntry(sessionId, action, now);
                    rejected.State = StateConflict;
                    rejected.ResultCode = CodeConflict;
                    rejected.CompletedAtUtc = now;
                    AddReason(rejected, CodeConflict);
                    AddReason(rejected, CodeConflict + ":" + conflict.SharedActionId);
                    AddTimeline(rejected, now, "warning", action.RequestedByRole, CodeConflict, false);
                    entries[key] = rejected;
                    ack = new SharedActionAckDto(action.SharedActionId, action.RequestedByRole, false, false, CodeConflict);
                }
                else
                {
                    var entry = NewEntry(sessionId, action, now);
                    entries[key] = entry;
                    AddTimeline(entry, now, "info", action.RequestedByRole, "shared-action.requested", false);
                    AddAck(entry, action.RequestedByRole, false, "shared-action.human-ack", now);
                    TryBotAssist(entry, action.AllowBotAssist, now, riskTolerances);
                    Evaluate(entry, now);
                    ack = BuildAck(entry, action.RequestedByRole, false);
                }
            }

            await PersistAsync(sessionId, entries, now, cancellationToken);
            return ack;
        }, cancellationToken);
    }

    public async Task<SharedActionQueueDto> GetQueueAsync(string sessionId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        return await WithSessionLockAsync(sessionId, async () =>
        {
            var entries = await LoadEntriesAsync(sessionId, now, cancellationToken);

            var items = entries.Values
                .OrderBy(entry => entry.CreatedAtUtc)
                .Select(entry => new SharedActionQueueItemDto(
                    entry.SharedActionId,
                    entry.IncidentId,
                    entry.ActionType,
                    entry.State,
                    entry.RequestedByRole,
                    entry.RequiredRoles.ToArray(),
                    entry.Acks.Keys.ToArray(),
                    entry.Acks.Values.Where(ack => ack.IsBot).Select(ack => ack.Role).ToArray(),
                    entry.ReasonCodes.Distinct(StringComparer.Ordinal).ToArray(),
                    entry.ResultCode,
                    RemainingSeconds(entry, now),
                    entry.CreatedAtUtc,
                    entry.ExpiresAtUtc))
                .ToArray();

            var timeline = entries.Values
                .SelectMany(entry => entry.Timeline)
                .OrderBy(item => item.Timestamp)
                .ToArray();

            await PersistAsync(sessionId, entries, now, cancellationToken);

            return new SharedActionQueueDto(
                sessionId,
                items.Count(item => item.State == StatePending),
                items.Count(item => item.State == StateResolved),
                items.Count(item => item.State == StateConflict),
                items.Count(item => item.State == StateExpired),
                items,
                timeline);
        }, cancellationToken);
    }

    public async Task<int> CountAwaitingAckAsync(string sessionId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        return await WithSessionLockAsync(sessionId, async () =>
        {
            var entries = await LoadEntriesAsync(sessionId, now, cancellationToken);
            var count = entries.Values.Count(entry => entry.State == StatePending);
            await PersistAsync(sessionId, entries, now, cancellationToken);
            return count;
        }, cancellationToken);
    }

    /// <summary>
    /// V53: rozwiazuje tolerancje ryzyka z wspoldzielonego zrodla (data/config/bot_profiles.json) tak jak BotDirector,
    /// aby risk gate shared actions nie rozjezdzal sie z profilami botow. Jawna lista z konstruktora ma primat;
    /// default MVP zostaje tylko, gdy brak loadera/pliku lub plik jest uszkodzony.
    /// </summary>
    private async Task<IReadOnlyList<double>> ResolveRiskTolerancesAsync(CancellationToken cancellationToken)
    {
        if (botRiskTolerances is not null)
            return botRiskTolerances;

        var cached = _resolvedRiskTolerances;
        if (cached is not null)
            return cached;

        IReadOnlyList<double> resolved = DefaultRiskTolerances;
        if (configLoader is not null)
        {
            try
            {
                var profiles = await configLoader.LoadConfigAsync<BotProfilesFile>("bot_profiles.json", cancellationToken);
                var tolerances = profiles?.Profiles?
                    .Where(profile => profile.RiskTolerance > 0d && profile.RiskTolerance <= 1d)
                    .Select(profile => profile.RiskTolerance)
                    .ToArray();
                if (tolerances is { Length: > 0 })
                    resolved = tolerances;
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or System.Text.Json.JsonException)
            {
                // Brak lub uszkodzony config nie moze zatrzymac kolejki shared actions - zostaje default MVP.
            }
        }

        _resolvedRiskTolerances = resolved;
        return resolved;
    }

    private sealed record BotProfileRow(double RiskTolerance);
    private sealed record BotProfilesFile(BotProfileRow[] Profiles);

    /// <summary>
    /// Serializuje sekwencje load-modify-save dla sesji: zawsze semafor lokalny (poprawnosc wewnatrz wezla),
    /// a gdy dostepny takze lock rozproszony (spojnosc miedzy wezlami).
    /// </summary>
    private async Task<T> WithSessionLockAsync<T>(string sessionId, Func<Task<T>> operation, CancellationToken cancellationToken)
    {
        var local = _localLocks.GetOrAdd(sessionId, _ => new SemaphoreSlim(1, 1));
        await local.WaitAsync(cancellationToken);
        try
        {
            if (lockService is null)
                return await operation();

            await using var handle = await lockService.AcquireAsync(LockPrefix + sessionId, LockTtl, LockWait, cancellationToken);
            return await operation();
        }
        finally
        {
            local.Release();
        }
    }

    private async Task<Dictionary<string, Entry>> LoadEntriesAsync(string sessionId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var stored = await stateStore.LoadSessionAsync(sessionId, cancellationToken);
        var entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        foreach (var state in stored)
        {
            if (!string.Equals(state.SessionId, sessionId, StringComparison.Ordinal))
                continue;
            entries[EntryKey(state.SessionId, state.SharedActionId)] = FromState(state);
        }

        Sweep(entries, now);
        return entries;
    }

    private Task PersistAsync(string sessionId, Dictionary<string, Entry> entries, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var list = new List<SharedActionEntryState>(entries.Count);
        var ttl = TimeSpan.FromSeconds(1);
        foreach (var entry in entries.Values)
        {
            list.Add(ToState(entry));
            var deadline = entry.CompletedAtUtc is { } done ? done + FinishedRetention : entry.ExpiresAtUtc;
            var remaining = deadline - now;
            if (remaining > ttl)
                ttl = remaining;
        }

        return stateStore.SaveSessionAsync(sessionId, list, ttl, cancellationToken);
    }

    private SharedActionAckDto AckForExisting(Entry entry, SharedActionDto action, DateTimeOffset now, IReadOnlyList<double> riskTolerances)
    {
        // Idempotentny retry: akcja domknieta lub odrzucona nie wykonuje sie ponownie.
        if (IsTerminal(entry.State))
            return BuildAck(entry, action.RequestedByRole, true);

        var belongs = entry.RequiredRoles.Contains(action.RequestedByRole, StringComparer.Ordinal) ||
            string.Equals(entry.RequestedByRole, action.RequestedByRole, StringComparison.Ordinal);
        if (!belongs)
        {
            AddReason(entry, CodeRoleNotRequired);
            AddTimeline(entry, now, "warning", action.RequestedByRole, CodeRoleNotRequired, false);
            return new SharedActionAckDto(entry.SharedActionId, action.RequestedByRole, false, false, CodeRoleNotRequired);
        }

        var isRetry = entry.Acks.ContainsKey(action.RequestedByRole);
        if (!isRetry)
        {
            AddAck(entry, action.RequestedByRole, false, "shared-action.human-ack", now);
            TryBotAssist(entry, action.AllowBotAssist, now, riskTolerances);
            Evaluate(entry, now);
        }

        return BuildAck(entry, action.RequestedByRole, isRetry);
    }

    private void TryBotAssist(Entry entry, bool allowBotAssist, DateTimeOffset now, IReadOnlyList<double> riskTolerances)
    {
        if (!allowBotAssist)
            return;

        var missing = entry.RequiredRoles.Where(role => !entry.Acks.ContainsKey(role)).ToArray();
        if (missing.Length == 0)
            return;

        // Risk gate profilu bota: asysta dozwolona gdy ryzyko akcji <= tolerancja profilu sesji (docs/gameplay/16).
        // Profil sesji wybierany stabilnie tak samo jak w BotDirector (StableBotProfileSelector); typ poza mapa = ryzyko zbyt wysokie.
        var risk = ActionTypeRisk.TryGetValue(entry.ActionType, out var mappedRisk) ? mappedRisk : double.MaxValue;
        var tolerance = riskTolerances[StableBotProfileSelector.GetIndex(entry.SessionId, riskTolerances.Count)];
        if (risk > tolerance)
        {
            AddReason(entry, "bot-assist.blocked.risk-profile");
            return;
        }

        foreach (var role in missing)
        {
            // Bot potwierdza tylko gdy rola jest pusta lub offline (brak zywej obecnosci).
            if (registry.GetConnectionsForRole(entry.SessionId, role).Count > 0)
            {
                AddReason(entry, "bot-assist.blocked.role-online");
                continue;
            }

            var reason = HasHumanClaimed(entry.SessionId, role) ? "bot-assist.role-offline" : "bot-assist.role-empty";
            AddAck(entry, role, true, reason, now);
        }
    }

    private void Evaluate(Entry entry, DateTimeOffset now)
    {
        if (!entry.RequiredRoles.All(role => entry.Acks.ContainsKey(role)))
        {
            entry.State = StatePending;
            entry.ResultCode = CodePending;
            return;
        }

        entry.State = StateResolved;
        entry.ResultCode = CodeResolved;
        entry.CompletedAtUtc = now;
        AddReason(entry, CodeResolved);
        AddTimeline(entry, now, "info", entry.RequestedByRole, CodeResolved, entry.Acks.Values.Any(ack => ack.IsBot));
    }

    private void Sweep(Dictionary<string, Entry> entries, DateTimeOffset now)
    {
        foreach (var entry in entries.Values.ToArray())
        {
            if (entry.State == StatePending && now >= entry.ExpiresAtUtc)
            {
                entry.State = StateExpired;
                entry.ResultCode = CodeExpired;
                entry.CompletedAtUtc = now;
                AddReason(entry, CodeExpired);
                AddTimeline(entry, now, "critical", entry.RequestedByRole, CodeExpired, false);
            }
            else if (IsTerminal(entry.State) &&
                     entry.CompletedAtUtc is { } done &&
                     now - done > FinishedRetention)
            {
                entries.Remove(entry.Key);
            }
        }
    }

    private static SharedActionAckDto BuildAck(Entry entry, string role, bool duplicate)
    {
        var isBot = entry.Acks.TryGetValue(role, out var own) && own.IsBot;
        return new SharedActionAckDto(
            entry.SharedActionId,
            role,
            entry.State == StateResolved,
            isBot,
            entry.ResultCode,
            duplicate);
    }

    private bool HasHumanClaimed(string sessionId, string role)
    {
        var snapshot = sessionStore.TryGet(sessionId);
        return snapshot?.Roles.Any(slot =>
            string.Equals(slot.Role, role, StringComparison.Ordinal) && slot.HasHuman) ?? false;
    }

    private Entry NewEntry(string sessionId, SharedActionDto action, DateTimeOffset now) => new()
    {
        Key = EntryKey(sessionId, action.SharedActionId),
        SessionId = sessionId,
        SharedActionId = action.SharedActionId,
        IncidentId = action.IncidentId,
        ActionType = action.ActionType,
        RequestedByRole = action.RequestedByRole,
        RequiredRoles = EffectiveRoles(action),
        CreatedAtUtc = now,
        ExpiresAtUtc = now + TimeoutFor(action.TimeoutSeconds)
    };

    private static IReadOnlyList<string> EffectiveRoles(SharedActionDto action)
    {
        var roles = (action.RequiredRoles ?? Array.Empty<string>())
            .Where(role => !string.IsNullOrWhiteSpace(role))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (roles.Count == 0)
            roles.Add(action.RequestedByRole);

        return roles;
    }

    private static TimeSpan TimeoutFor(int timeoutSeconds) => timeoutSeconds <= 0
        ? DefaultTimeout
        : TimeSpan.FromSeconds(Math.Min(timeoutSeconds, MaxTimeout.TotalSeconds));

    private void AddAck(Entry entry, string role, bool isBot, string reasonCode, DateTimeOffset now)
    {
        entry.Acks[role] = new Contribution(role, isBot, reasonCode);
        AddReason(entry, reasonCode);
        AddTimeline(entry, now, isBot ? "warning" : "info", role, reasonCode, isBot);
    }

    private void AddReason(Entry entry, string reasonCode)
    {
        if (!entry.ReasonCodes.Contains(reasonCode, StringComparer.Ordinal))
            entry.ReasonCodes.Add(reasonCode);
    }

    private void AddTimeline(Entry entry, DateTimeOffset atUtc, string severity, string actorRole, string reasonCode, bool isBot)
    {
        _timelineSequence++;
        entry.Timeline.Add(new SessionTimelineItemDto(
            entry.SharedActionId + ".t" + _timelineSequence.ToString(System.Globalization.CultureInfo.InvariantCulture),
            atUtc,
            severity,
            actorRole,
            entry.SharedActionId + ":" + reasonCode,
            isBot));
    }

    private static SharedActionEntryState ToState(Entry entry) => new(
        entry.SessionId,
        entry.SharedActionId,
        entry.IncidentId,
        entry.ActionType,
        entry.RequestedByRole,
        entry.RequiredRoles.ToArray(),
        entry.CreatedAtUtc,
        entry.ExpiresAtUtc,
        entry.State,
        entry.ResultCode,
        entry.CompletedAtUtc,
        entry.Acks.Values.Select(ack => new SharedActionContributionState(ack.Role, ack.IsBot, ack.ReasonCode)).ToArray(),
        entry.ReasonCodes.ToArray(),
        entry.Timeline.ToArray());

    private static Entry FromState(SharedActionEntryState state)
    {
        var entry = new Entry
        {
            Key = EntryKey(state.SessionId, state.SharedActionId),
            SessionId = state.SessionId,
            SharedActionId = state.SharedActionId,
            IncidentId = state.IncidentId,
            ActionType = state.ActionType,
            RequestedByRole = state.RequestedByRole,
            RequiredRoles = state.RequiredRoles,
            CreatedAtUtc = state.CreatedAtUtc,
            ExpiresAtUtc = state.ExpiresAtUtc,
            State = state.State,
            ResultCode = state.ResultCode,
            CompletedAtUtc = state.CompletedAtUtc
        };

        foreach (var ack in state.Acks)
            entry.Acks[ack.Role] = new Contribution(ack.Role, ack.IsBot, ack.ReasonCode);
        entry.ReasonCodes.AddRange(state.ReasonCodes);
        entry.Timeline.AddRange(state.Timeline);
        return entry;
    }

    private static int RemainingSeconds(Entry entry, DateTimeOffset now)
    {
        if (IsTerminal(entry.State))
            return 0;
        var remaining = entry.ExpiresAtUtc - now;
        return remaining > TimeSpan.Zero ? (int)Math.Ceiling(remaining.TotalSeconds) : 0;
    }

    private static bool IsTerminal(string state) =>
        state is StateResolved or StateConflict or StateExpired;

    private static string EntryKey(string sessionId, string sharedActionId) => sessionId + "|" + sharedActionId;

    private sealed record Contribution(string Role, bool IsBot, string ReasonCode);

    private sealed class Entry
    {
        public required string Key { get; init; }
        public required string SessionId { get; init; }
        public required string SharedActionId { get; init; }
        public required string IncidentId { get; init; }
        public required string ActionType { get; init; }
        public required string RequestedByRole { get; init; }
        public required IReadOnlyList<string> RequiredRoles { get; init; }
        public required DateTimeOffset CreatedAtUtc { get; init; }
        public required DateTimeOffset ExpiresAtUtc { get; init; }
        public string State { get; set; } = StatePending;
        public string ResultCode { get; set; } = CodePending;
        public DateTimeOffset? CompletedAtUtc { get; set; }
        public Dictionary<string, Contribution> Acks { get; } = new(StringComparer.Ordinal);
        public List<string> ReasonCodes { get; } = new();
        public List<SessionTimelineItemDto> Timeline { get; } = new();
    }
}
