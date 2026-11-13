// Klientowa projekcja kolejki wspoldzielonych akcji coop (docs/gameplay/16, docs/network/08, docs/ui/16).
//
// Engine-free on purpose so GameSessionManager, the Stride HUD and the plain unit tests share
// one queue view. The lock authority stays on the server (SharedActionCoordinator: quorum =
// all RequiredRoles, a second pending action on the same incident ends as "conflict", retries
// are idempotent). This model only mirrors that state and blocks taps that the server would
// reject anyway, because coop has to force cooperation instead of duplicated work (AGENTS.md).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Alarm112.Contracts;

namespace Alarm112.Game.Scripts.UI;

/// <summary>Pojedyncza wspoldzielona akcja: projekcja SharedActionQueueItemDto + reguly lokalnego dotyku.</summary>
public sealed record CoopSharedActionView(
    string SharedActionId,
    string IncidentId,
    string ActionType,
    string State,
    string RequestedByRole,
    IReadOnlyList<string> RequiredRoles,
    IReadOnlyList<string> AckedRoles,
    IReadOnlyList<string> BotAssistedRoles,
    string ResultCode,
    int SecondsRemaining,
    bool IsSelfInitiated,
    bool AwaitingSelfAck)
{
    /// <summary>Akcja wciaz czeka na quorum (serwer: SharedActionCoordinator.StatePending).</summary>
    public bool IsOpen => State == CoopSharedActionModel.StatePending;

    /// <summary>Asysta AI domknela lub domknie brakujacy ACK (docs/gameplay/16, bot assist).</summary>
    public bool IsBotAssisted => BotAssistedRoles.Count > 0;

    /// <summary>
    /// Lokalna rola moze dotknac ACK: nalezy do quorum i jeszcze nie odpowiedziata.
    /// Rola spoza RequiredRoles dostalaby od serwera "shared-action.role-not-required".
    /// </summary>
    public bool CanAck => IsOpen && AwaitingSelfAck;

    /// <summary>Zegar do wygasniecia w sekundach (serwer: timeout 20 s, docs/network/08).</summary>
    public string CountdownText => SecondsRemaining.ToString(System.Globalization.CultureInfo.InvariantCulture) + " s";
}

/// <summary>
/// Widok kolejki shared actions sesji. Nie zmienia stanu lokalnie - kazda zmiana przychodzi
/// z SharedActionQueueDto (GET) lub z potwierdzenia POST, tak jak w CoopLobbyModel.
/// </summary>
public sealed class CoopSharedActionModel
{
    // Stany/kody autorytetu serwera (SharedActionCoordinator) - tu tylko prezentacja i prog no-go.
    public const string StatePending = "pending";
    public const string StateResolved = "resolved";
    public const string StateConflict = "conflict";
    public const string StateExpired = "expired";

    /// <summary>Timeout requesta = prog serwera 20 s (docs/network/08: "timeout shared action nie moze byc diugi").</summary>
    public const int TimeoutSeconds = 20;

    /// <summary>Typy wspoldzielonych akcji dozwolone w MVP (docs/gameplay/16).</summary>
    public static readonly IReadOnlyList<string> AllowedActionTypes = new[]
    {
        "shared.escalate.major-incident",
        "shared.reallocate.cross-district",
        "shared.lock.high-priority-lane",
    };

    private readonly List<CoopSharedActionView> _items = new();

    public IReadOnlyList<CoopSharedActionView> Items => _items;

    public string? SessionId { get; private set; }

    /// <summary>Liczniki serwera (SharedActionQueueDto) - klient ich nie przelicza.</summary>
    public int PendingCount { get; private set; }
    public int ResolvedCount { get; private set; }
    public int ConflictCount { get; private set; }
    public int ExpiredCount { get; private set; }

    public bool HasQueue => !string.IsNullOrEmpty(SessionId);

    /// <summary>Ile akcji czeka wlasnie na ACK lokalnej roli - to napedza alert HUD.</summary>
    public int AwaitingSelfAck => _items.Count(static view => view.AwaitingSelfAck);

    public int OpenCount => _items.Count(static view => view.IsOpen);
    public int BotAssistedCount => _items.Count(static view => view.IsBotAssisted);

    /// <summary>Rozwiazane dzieki drugiej roli lub asyscie AI (wspolpraca).</summary>
    public int TeamworkResolved => _items.Count(view => view.State == StateResolved && !ResolvedSolo(view));

    /// <summary>Rozwiazane bez zadnego drugiego participate - dowod duplikacji, nie wspolpracy.</summary>
    public int SoloResolved => _items.Count(view => view.State == StateResolved && ResolvedSolo(view));

    /// <summary>Badge HUD: co grac ma do zrobienia w tym momencie.</summary>
    public string StatusText
    {
        get
        {
            if (!HasQueue || OpenCount == 0)
                return "BRAK WSPOLNYCH AKCJI";
            return AwaitingSelfAck > 0
                ? "WSPOLNA AKCJA: DO POTWIERDZENIA " + AwaitingSelfAck
                : "WSPOLNA AKCJA: CZEKA NA ZESPOL " + OpenCount;
        }
    }

    /// <summary>Sond wspolpracy: ile rozwiazan przyszto z drugq rolq (docs/gameplay/16 "nie 4 osoby klikajace te same przyciski").</summary>
    public string CooperationText
    {
        get
        {
            var closed = TeamworkResolved + SoloResolved;
            return closed == 0
                ? "WSPOLPRACA: JESZCZE BRAK"
                : "WSPOLPRACA " + TeamworkResolved + "/" + closed;
        }
    }

    /// <summary>
    /// Naklada serwerowy snapshot kolejki na lokalne widoki. Brak odpowiedzi = brak zmian
    /// (tak jak w pętli mapy runtime), bo autorytetem jest SharedActionCoordinator.
    /// </summary>
    public void Apply(SharedActionQueueDto? queue, string selfRole)
    {
        if (queue is null)
            return;

        if (!RoleType.TryNormalizeRole(selfRole, out var role))
            role = string.IsNullOrWhiteSpace(selfRole) ? RoleType.CallOperator : selfRole.Trim();

        SessionId = queue.SessionId;
        PendingCount = queue.AwaitingAck < 0 ? 0 : queue.AwaitingAck;
        ResolvedCount = queue.Resolved < 0 ? 0 : queue.Resolved;
        ConflictCount = queue.Conflict < 0 ? 0 : queue.Conflict;
        ExpiredCount = queue.Expired < 0 ? 0 : queue.Expired;

        _items.Clear();
        foreach (var item in queue.Items ?? Array.Empty<SharedActionQueueItemDto>())
        {
            if (item is null)
                continue;

            var required = Snapshot(item.RequiredRoles);
            var acked = Snapshot(item.AckedRoles);
            var assisted = Snapshot(item.BotAssistedRoles);
            var initiated = string.Equals(item.RequestedByRole, role, StringComparison.Ordinal);
            var waitsForSelf = StatePending == item.State
                && required.Contains(role, StringComparer.Ordinal)
                && !acked.Contains(role, StringComparer.Ordinal);

            _items.Add(new CoopSharedActionView(
                item.SharedActionId ?? string.Empty,
                item.IncidentId ?? string.Empty,
                item.ActionType ?? string.Empty,
                item.State ?? string.Empty,
                item.RequestedByRole ?? string.Empty,
                required,
                acked,
                assisted,
                item.ResultCode ?? string.Empty,
                item.SecondsRemaining < 0 ? 0 : item.SecondsRemaining,
                initiated,
                waitsForSelf));
        }
    }

    /// <summary>Czy na tym incydencie jest juz otwarta wspoldzielona akcja (serwer odda "conflict").</summary>
    public bool IsOpenForIncident(string incidentId)
        => _items.Any(view => view.IsOpen && string.Equals(view.IncidentId, incidentId, StringComparison.Ordinal));

    /// <summary>
    /// Prog no-go dla inicjacji: znany typ, niepusty incydent i brak otwartej akcji na tym
    /// incydencie. Duplikat bylby odrzucony przez serwer jako konflikt (docs/network/08).
    /// </summary>
    public bool CanInitiate(string actionType, string incidentId)
        => IsAllowedAction(actionType)
            && !string.IsNullOrWhiteSpace(incidentId)
            && !IsOpenForIncident(incidentId);

    /// <summary>Prog no-go dla ACK: tylko otwarta akcja, w ktorej lokalna rola jest w quorum.</summary>
    public bool CanAck(string sharedActionId, string selfRole)
        => _items.Any(view => view.CanAck
            && string.Equals(view.SharedActionId, sharedActionId, StringComparison.Ordinal)
            && RoleEquals(view, selfRole));

    public bool IsAllowedAction(string actionType)
        => AllowedActionTypes.Any(candidate => string.Equals(candidate, actionType, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Buduje request wspólnej akcji. Identyfikator jest deterministyczny (ten sam dla
    /// incidentId + actionType + rola), dzięki czemu ponowne dotkniecie jest idempotentnym
    /// retry, a nie drugim lockiem (docs/network/08). RequiredRoles musi nosic role inna niz
    /// rola inicjatora - inicjator nie zamyka sam akcji, ktora ma wymuszac wspolprace.
    /// </summary>
    public SharedActionDto? BuildRequest(
        string actionType,
        string incidentId,
        string selfRole,
        IReadOnlyList<string>? requiredRoles = null,
        bool allowBotAssist = true)
    {
        if (!CanInitiate(actionType, incidentId))
            return null;
        if (!RoleType.TryNormalizeRole(selfRole, out var initiator))
            return null;

        var required = new List<string>();
        foreach (var candidate in requiredRoles ?? PartnerRoles(initiator))
        {
            if (!RoleType.TryNormalizeRole(candidate, out var normalized))
                return null;
            if (!required.Contains(normalized, StringComparer.Ordinal))
                required.Add(normalized);
        }

        if (!required.Any(role => !string.Equals(role, initiator, StringComparison.Ordinal)))
            return null;

        var canonicalType = AllowedActionTypes.First(candidate =>
            string.Equals(candidate, actionType, StringComparison.OrdinalIgnoreCase));

        return new SharedActionDto(
            BuildSharedActionId(incidentId, canonicalType, initiator),
            incidentId.Trim(),
            canonicalType,
            initiator,
            required,
            TimeoutSeconds,
            allowBotAssist);
    }

    /// <summary>
    /// Buduje ACK tej samej akcji inna rolq: ten sam SharedActionId, ten sam incydent i typ,
    /// dzieki czemu serwer trafi w istniejacy wpis kolejki zamiast zaklada nowy lock.
    /// </summary>
    public SharedActionDto? BuildAck(CoopSharedActionView? view, string selfRole)
    {
        if (view is null || !view.IsOpen)
            return null;
        if (!RoleType.TryNormalizeRole(selfRole, out var role))
            return null;
        if (!view.RequiredRoles.Contains(role, StringComparer.Ordinal))
            return null;

        return new SharedActionDto(
            view.SharedActionId,
            view.IncidentId,
            view.ActionType,
            role,
            view.RequiredRoles,
            TimeoutSeconds,
            false);
    }

    /// <summary>Role, ktore musza potwierdzic, zeby akcja byla wspolna: wszystkie poza inicjatorem.</summary>
    public static IReadOnlyList<string> PartnerRoles(string selfRole)
    {
        var normalized = RoleType.TryNormalizeRole(selfRole, out var role) ? role : selfRole;
        return RoleType.All
            .Where(candidate => !string.Equals(candidate, normalized, StringComparison.Ordinal))
            .ToArray();
    }

    /// <summary>Slug zgodny z regex serwera (^[a-zA-Z0-9\-_]{1,128}$), deterministyczny dla idempotentnego retry.</summary>
    private static string BuildSharedActionId(string incidentId, string actionType, string role)
    {
        var builder = new StringBuilder("shared-").Append(SlugPart(incidentId)).Append('-').Append(SlugPart(actionType));
        if (!string.IsNullOrEmpty(role))
            builder.Append('-').Append(SlugPart(role));
        return builder.Length <= 128 ? builder.ToString() : builder.ToString(0, 128);
    }

    private static string SlugPart(string? raw)
    {
        var value = (raw ?? string.Empty).Trim();
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
            builder.Append(char.IsLetterOrDigit(character) ? character : '-');
        return builder.ToString();
    }

    private static IReadOnlyList<string> Snapshot(IReadOnlyCollection<string>? source)
        => source is null ? Array.Empty<string>() : source.Where(part => !string.IsNullOrEmpty(part)).ToArray();

    private static bool ResolvedSolo(CoopSharedActionView view)
    {
        var helpers = view.AckedRoles
            .Where(role => !string.Equals(role, view.RequestedByRole, StringComparison.Ordinal))
            .Concat(view.BotAssistedRoles)
            .Any();
        return !helpers;
    }

    private static bool RoleEquals(CoopSharedActionView view, string selfRole)
        => string.Equals(view.RequestedByRole, selfRole, StringComparison.Ordinal)
            || view.RequiredRoles.Contains(selfRole, StringComparer.Ordinal);
}
