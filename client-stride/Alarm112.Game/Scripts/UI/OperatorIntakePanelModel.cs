// Panel zgloszen operatora (rail ZGLOSZEN): selekcja karty migawki i akcja ESKALUJ
// (docs/ui/00 "Panel zgloszen", docs/implementation/66_OPERATOR_INTAKE_PANEL.md).
//
// Autorytetem jest serwer: GET /api/v1/operator-intake/{id} (OperationsBoardService) projektuje
// migawke, a POST /api/sessions/{id}/actions (SessionService.ApplyEscalation) wykonuje eskalacje
// i pilnuje idempotentnosci (CorrelationId) oraz stanu sesji. Klient NIE dubluje regul serwera:
// sklada request (walidacja lustrzana z SessionActionDto), liczy lokalne odliczanie jako UX i blokuje
// karte juz eskalowana, bo autorytet odda "is already escalated". Serwer nie ma reguly deadline,
// wiec lokalny sekundnik NIE odpala zadnej akcji - tylko porzadkuje rail i pokazuje tempo sluzb.
// Engine-free tak jak DispatchPanelModel, zeby te same reguly pinsily testy i render HUD.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Alarm112.Contracts;

namespace Alarm112.Game.Scripts.UI;

/// <summary>Akcje operatora z panelu; kod przewodowy lustrzany z SessionActionDto.ActionType.</summary>
public enum IntakeActionKind
{
    Escalate,
}

/// <summary>Slownik akcji intake: kod DTO, etykieta HUD i role uprawnione do wysylki.</summary>
public static class IntakeActions
{
    public static readonly IntakeActionKind[] Kinds =
    [
        IntakeActionKind.Escalate,
    ];

    /// <summary>Dozwolone role autora akcji - AllowedValues w SessionActionDto.Role.</summary>
    public static readonly string[] AllowedActorRoles = ["CallOperator"];

    /// <summary>Kod przewodowy akcji (escalate).</summary>
    public static string WireCode(this IntakeActionKind kind) => "escalate";

    /// <summary>Krotka etykieta karty HUD (bez polskich znakow - rail bywa ASCII).</summary>
    public static string Label(this IntakeActionKind kind) => "ESKALUJ";

    /// <summary>Drugopis skutku w jednym wierszu karty.</summary>
    public static string Detail(this IntakeActionKind kind) => "PRZEKAZ DO DYSPOZYTORA";
}

/// <summary>Karta zgloszenia - projekcja OperatorIntakeCardDto (GET operator-intake).</summary>
public sealed record IntakeCard(
    string IncidentId,
    string Title,
    string Category,
    string CardState,
    string Priority,
    int CountdownSeedSeconds,
    bool HasCountdown,
    bool RequiresSharedAction,
    string? AssignedUnitId,
    string CategoryLabel = "");

/// <summary>Stan panelu zgloszen: karty w raillu, selekcja, lokalne odliczanie i skutek ostatniej akcji.</summary>
public sealed class OperatorIntakePanelModel
{
    /// <summary>Limit kart w raillu portrait; serwer zwieksza MaxVisibleCards, my tniemy do progu mobilnego.</summary>
    public const int MaxVisibleCards = 3;

    public const string NoCardsText = "BRAK ZGLOSZEN Z SESJI";

    /// <summary>Brak kart w wybranej kategorii - komunikat specyficzny dla filtra (R2.15).</summary>
    public const string NoCardsForFilterText = "BRAK ZGLOSZEN W KATEGORII";

    /// <summary>Klucz i etykieta braku filtra; odpowiednik FallbackKey serwera, ale bez ogonkow.</summary>
    public const string AllCategoriesKey = "ALL";
    public const string AllCategoriesLabel = "WSZYSTKIE";

    /// <summary>Limit etykiety i liczby chipow - lustruje IncidentCategoryPolicy po stronie serwera.</summary>
    public const int MaxCategoryLabelLength = 14;
    public const int MaxFilterChips = 4;

    /// <summary>Serwer dla kart "active" wysyla stale 120 s; to ziarno lokalnego sekundnika.</summary>
    public const int DefaultCountdownSeconds = 120;

    private readonly Dictionary<string, int> _localCountdownSeconds = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _localCountdownOwnCards = new(StringComparer.OrdinalIgnoreCase);

    private IReadOnlyList<IntakeCard> _allCards = Array.Empty<IntakeCard>();
    private IReadOnlyList<IntakeCard> _cards = Array.Empty<IntakeCard>();
    private IReadOnlyList<OperatorIntakeCategoryOptionDto> _categoryOptions = Array.Empty<OperatorIntakeCategoryOptionDto>();
    private string _categoryFilterKey = AllCategoriesKey;

    public IReadOnlyList<IntakeCard> CardsInRail => _cards;

    public IntakeCard? SelectedCard { get; private set; }
    public IntakeActionKind? SelectedAction { get; private set; }

    public string LastOutcomeMessage { get; private set; } = string.Empty;
    public string LastResultCode { get; private set; } = string.Empty;

    public bool HasCards => _cards.Count > 0;
    public int RailCards => _cards.Count;

    public int ActiveCards { get; private set; }
    public int EscalatedCards { get; private set; }
    public int FailedCards { get; private set; }

    /// <summary>Dostepne kategorie (chipy) i biezacy filtr; ALL znaczy, ze rail pokazuje wszystkie karty.</summary>
    public IReadOnlyList<OperatorIntakeCategoryOptionDto> CategoryOptions => _categoryOptions;

    public string CategoryFilterKey => _categoryFilterKey;

    public bool CategoryFilterActive => !string.Equals(_categoryFilterKey, AllCategoriesKey, StringComparison.OrdinalIgnoreCase);

    public string CategoryFilterLabel
    {
        get
        {
            if (!CategoryFilterActive)
            {
                return AllCategoriesLabel;
            }

            var match = FindOption(_categoryOptions, _categoryFilterKey);
            return match is null ? _categoryFilterKey : match.Label;
        }
    }

    /// <summary>Licznik per kategoria do paska filtra; pusty rail daje osobny komunikat.</summary>
    public string CategorySummaryText
    {
        get
        {
            if (_categoryOptions.Count == 0)
            {
                return "KATEGORIE: BRAK ZGLOSZEN";
            }

            var parts = _categoryOptions.Select(option => $"{option.Label} {option.Count}").ToList();
            return "KATEGORIE  " + string.Join("  ", parts);
        }
    }

    /// <summary>Rola autora wysylana w SessionActionDto.Role; domyslnie operator, bo to jego panel.</summary>
    public string ActorRole { get; private set; } = "CallOperator";

    public bool ActorRoleAllowed => IntakeActions.AllowedActorRoles.Contains(ActorRole, StringComparer.OrdinalIgnoreCase);

    public string SelectedActionLabel => SelectedAction is null ? "AKCJA" : SelectedAction.Value.Label();

    public string SummaryText
    {
        get
        {
            if (!HasCards)
            {
                return CategoryFilterActive ? NoCardsForFilterText : NoCardsText;
            }

            var scope = CategoryFilterActive ? $"FILTR {CategoryFilterLabel}  KARTY {_cards.Count}" : $"KARTY {_cards.Count}";
            return $"{scope}  ESKALOWANE {EscalatedCards}  FAIL {FailedCards}";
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
    public void Apply(OperatorIntakeStateDto? state)
    {
        if (state is null)
        {
            return;
        }

        var cap = Math.Clamp(state.MaxVisibleCards <= 0 ? MaxVisibleCards : state.MaxVisibleCards, 1, MaxVisibleCards);

        var orderedCards = (state.Cards ?? Array.Empty<OperatorIntakeCardDto>())
            .Where(card => !string.IsNullOrWhiteSpace(card.IncidentId))
            .Select(card => new IntakeCard(
                card.IncidentId.Trim(),
                string.IsNullOrWhiteSpace(card.TitleKey) ? card.IncidentId.Trim() : card.TitleKey.Trim(),
                card.Category ?? string.Empty,
                (card.CardState ?? string.Empty).Trim().ToLowerInvariant(),
                (card.Priority ?? string.Empty).Trim().ToLowerInvariant(),
                Math.Max(0, card.EscalationCountdownSeconds ?? 0),
                card.EscalationCountdownSeconds is not null,
                card.RequiresSharedAction,
                card.AssignedUnitId,
                card.CategoryLabel ?? string.Empty))
            .OrderBy(card => RankState(card.CardState))
            .ThenBy(card => RankPriority(card.Priority))
            .ThenBy(card => HasLocalCountdown(card.IncidentId) ? _localCountdownSeconds[card.IncidentId] : CountdownSeed(card))
            .ThenBy(card => card.IncidentId, StringComparer.OrdinalIgnoreCase)
            .Take(cap)
            .ToList();

        _allCards = orderedCards;
        RebuildCategoryOptions(state.CategoryOptions);
        ApplyCategoryFilter();

        if (SelectedCard is not null && IndexOfCard(SelectedCard.IncidentId) < 0)
        {
            SelectedCard = null;
        }

        // Odliczanie seedujemy raz na karte "active": serwer wysyla stale te same 120 s,
        // więc nadpisywanie z przewodu zerowaloby sekundnik przy kazdym pullu.
        foreach (var card in _allCards)
        {
            if (card.CardState != "active" || !card.HasCountdown || HasLocalCountdown(card.IncidentId))
            {
                continue;
            }

            _localCountdownSeconds[card.IncidentId] = CountdownSeed(card);
            _localCountdownOwnCards.Add(card.IncidentId);
        }

        // Karta, ktora wyszla ze stanu "active", traci lokalny sekundnik - autorytet przestal ja liczyc.
        foreach (var incidentId in _localCountdownOwnCards.ToList())
        {
            var frame = _allCards.FirstOrDefault(card => string.Equals(card.IncidentId, incidentId, StringComparison.OrdinalIgnoreCase));
            if (frame is null || frame.CardState != "active")
            {
                _localCountdownSeconds.Remove(incidentId);
                _localCountdownOwnCards.Remove(incidentId);
            }
        }

        RecomputeCounters();
    }

    /// <summary>
    /// Sekundnik klienta: zdejmuje sekundy z odliczen zainicjowanych w tej sesji. Wygasniecie
    /// nie ma skutku na serwerze (brak reguly deadline w ApplyEscalation) - to tylko tempo dla gracza.
    /// </summary>
    public void Tick(DateTimeOffset nowUtc)
    {
        if (_localCountdownSeconds.Count == 0)
        {
            return;
        }

        foreach (var incidentId in _localCountdownSeconds.Keys.ToList())
        {
            if (--_localCountdownSeconds[incidentId] <= 0)
            {
                _localCountdownSeconds.Remove(incidentId);
            }
        }
    }

    /// <summary>Rola z menedzera sesji (GameSessionManager.RoleType) - decyduje, czy wolno wyslac.</summary>
    public void SetActorRole(string? role)
        => ActorRole = string.IsNullOrWhiteSpace(role) ? "CallOperator" : role.Trim();

    public bool SelectCard(string? incidentId)
    {
        var index = IndexOfCard(incidentId);
        if (index < 0)
        {
            return false;
        }

        SelectedCard = _cards[index];
        return true;
    }

    public bool SelectAction(string? wireCode) => SelectAction(KindFromCode(wireCode));

    public bool SelectAction(IntakeActionKind? kind)
    {
        if (kind is null)
        {
            return false;
        }

        SelectedAction = kind;
        return true;
    }

    /// <summary>Przeskok do nastepnej karty w raillu (klawisz / tap cykliczny).</summary>
    public bool CycleCard(int step = 1)
    {
        if (_cards.Count == 0)
        {
            return false;
        }

        var current = SelectedCard is null ? -1 : IndexOfCard(SelectedCard.IncidentId);
        var next = ((current + step) % _cards.Count + _cards.Count) % _cards.Count;
        SelectedCard = _cards[next];
        return true;
    }

    /// <summary>Sekundy z lokalnego odliczania; 0 gdy brak lub autorytet przestal liczyc karte.</summary>
    public int LocalCountdownSeconds(string? incidentId)
        => string.IsNullOrWhiteSpace(incidentId) || !_localCountdownSeconds.TryGetValue(incidentId, out var seconds) || seconds <= 0
            ? 0
            : seconds;

    /// <summary>Wartosc do wyswietlenia: lokalny sekundnik, a przed seedem ziarno z przewodu.</summary>
    public int CountdownSeconds(string? incidentId)
    {
        var local = LocalCountdownSeconds(incidentId);
        if (local > 0)
        {
            return local;
        }

        var card = _cards.FirstOrDefault(item => string.Equals(item.IncidentId, incidentId, StringComparison.OrdinalIgnoreCase));
        return card is null || !card.HasCountdown ? 0 : Math.Max(0, CountdownSeed(card));
    }

    public bool CanSubmit() => ValidationMessage().Length == 0;

    /// <summary>Pusty = request mozna wyslac; inaczej komunikat dla gracza (bez wysylki do serwera).</summary>
    public string ValidationMessage()
    {
        var card = SelectedCard;
        if (card is null)
        {
            return "WYBIERZ ZGLOSZENIE";
        }

        if (card.CardState == "escalated")
        {
            return "ZGLOSZENIE JUZ ESKALOWANE";
        }

        if (!ActorRoleAllowed)
        {
            return "ROLA NIE JEST OPERATOREM";
        }

        if (SelectedAction is null)
        {
            return "WYBIERZ AKCJE";
        }

        return string.Empty;
    }

    /// <summary>Gotowy request do serwera albo null, gdy selekcja jest niekompletna lub rolowa.</summary>
    public SessionActionDto? BuildRequest(string? sessionId, string? actorId, string? actorRole, IntakeActionKind? kind = null)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || !IsSafeSessionId(sessionId))
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(actorId) || actorId.Trim().Length > 64)
        {
            return null;
        }

        SetActorRole(actorRole);
        if (!ActorRoleAllowed)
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

        // SessionService czyta incidentId i ignoruje dodatkowe pola, wiec category przechodzi jako kontekst.
        var payload = JsonSerializer.Serialize(new
        {
            incidentId = SelectedCard!.IncidentId,
            category = SelectedCard.Category,
        });
        if (payload.Length > 1024)
        {
            return null;
        }

        return new SessionActionDto
        {
            SessionId = sessionId.Trim(),
            ActorId = actorId.Trim(),
            Role = ActorRole,
            ActionType = SelectedAction!.Value.WireCode(),
            PayloadJson = payload,
            CorrelationId = Guid.NewGuid().ToString("N"),
        };
    }

    /// <summary>Skutek z serwera (POST lub envelope) - only truth o stanie karty.</summary>
    public void ApplyResult(SessionActionResultDto? result)
    {
        if (result is null)
        {
            return;
        }

        LastResultCode = Classify(result);
        LastOutcomeMessage = Clamp(OutcomeFallback(result), 60);

        if (result.Duplicate)
        {
            return;
        }

        if (!result.Success)
        {
            return;
        }

        var incidentId = SelectedCard?.IncidentId;
        if (!string.IsNullOrWhiteSpace(incidentId))
        {
            _localCountdownSeconds.Remove(incidentId);
            _localCountdownOwnCards.Remove(incidentId);
        }
    }

    /// <summary>Zero stanu: nowe dolaczenie do sesji nie dziedziczy selekcji ani odliczen gracza.</summary>
    public void Reset()
    {
        _allCards = Array.Empty<IntakeCard>();
        _cards = Array.Empty<IntakeCard>();
        _categoryOptions = Array.Empty<OperatorIntakeCategoryOptionDto>();
        _categoryFilterKey = AllCategoriesKey;
        _localCountdownSeconds.Clear();
        _localCountdownOwnCards.Clear();
        SelectedCard = null;
        SelectedAction = null;
        LastOutcomeMessage = string.Empty;
        LastResultCode = string.Empty;
        RecomputeCounters();
    }

    private void RecomputeCounters()
    {
        var active = 0;
        var escalated = 0;
        var failed = 0;
        foreach (var card in _allCards)
        {
            if (card.CardState == "active")
            {
                active++;
            }
            else if (card.CardState == "escalated")
            {
                escalated++;
            }
            else if (card.CardState == "fail")
            {
                failed++;
            }
        }

        ActiveCards = active;
        EscalatedCards = escalated;
        FailedCards = failed;
    }

    /// <summary>
    /// Kod wyniku z komunikatu serwera (SessionActionResultDto.Message). Nie tworzymy nowej prawdy:
    /// to tylko tlumaczenie odmowy ApplyEscalation na kody uzyte w fallbackach HUD.
    /// </summary>
    private static string Classify(SessionActionResultDto result)
    {
        if (result.Duplicate)
        {
            return "duplicate";
        }

        if (result.Success)
        {
            return "ok";
        }

        var message = result.Message ?? string.Empty;
        if (message.Contains("already escalated", StringComparison.OrdinalIgnoreCase))
        {
            return "already_escalated";
        }

        if (message.Contains("already resolved", StringComparison.OrdinalIgnoreCase))
        {
            return "already_resolved";
        }

        if (message.Contains("was not found", StringComparison.OrdinalIgnoreCase))
        {
            return "incident_not_found";
        }

        if (message.Contains("not accepted while session is in state", StringComparison.OrdinalIgnoreCase))
        {
            return "session_state";
        }

        if (message.Contains("payloadJson", StringComparison.OrdinalIgnoreCase))
        {
            return "invalid_payload";
        }

        return "rejected";
    }

    private static string OutcomeFallback(SessionActionResultDto result) => Classify(result) switch
    {
        "ok" => "ZGLOSZENIE ESKALOWANE",
        "already_escalated" => "ZGLOSZENIE JUZ ESKALOWANE",
        "already_resolved" => "ZGLOSZENIE ZAMKNIETE",
        "incident_not_found" => "ZGLOSZENIE SPOZA SESJI",
        "session_state" => "SESJA NIE PRZYJMUJE AKCJI",
        "invalid_payload" => "AKCJA ODRZUCONA",
        "duplicate" => "AKCJA JUZ PRZETWORZONA",
        _ => "AKCJA ODRZUCONA",
    };

    /// <summary>Przelacznik chipa kategorii: jedno dotniecie idzie ALL -> pierwsza kategoria -> nastepna
    /// -> ALL. To, ktore kategorie w ogole sa dostepne, decyduje serwer (docs/implementation/67).</summary>
    public void CycleCategoryFilter()
    {
        if (_categoryOptions.Count == 0 || !CategoryFilterActive)
        {
            SetCategoryFilter(_categoryOptions.Count == 0 ? AllCategoriesKey : _categoryOptions[0].Key);
            return;
        }

        var index = IndexOfOption(_categoryFilterKey);
        SetCategoryFilter(index < 0 || index == _categoryOptions.Count - 1 ? AllCategoriesKey : _categoryOptions[index + 1].Key);
    }

    /// <summary>Ustawia filtr po kluczu lub etykiecie; wartosc spoza slownika wraca do ALL.</summary>
    public void SetCategoryFilter(string? key)
    {
        var candidate = (key ?? string.Empty).Trim();

        if (candidate.Length == 0 || string.Equals(candidate, AllCategoriesKey, StringComparison.OrdinalIgnoreCase))
        {
            _categoryFilterKey = AllCategoriesKey;
        }
        else
        {
            var match = FindOption(_categoryOptions, candidate);
            _categoryFilterKey = match is null ? AllCategoriesKey : match.Key;
        }

        ApplyCategoryFilter();
    }

    private void ApplyCategoryFilter()
    {
        _cards = CategoryFilterActive
            ? _allCards.Where(card => MatchesFilter(card, _categoryFilterKey)).ToList()
            : _allCards;

        if (SelectedCard is not null && IndexOfCard(SelectedCard.IncidentId) < 0)
        {
            SelectedCard = null;
        }
    }

    /// <summary>Chipy bralem z przewodu; gdy serwer ich nie podal, skladas je z kart, zeby rail
    /// nie zostawal bez filtra na starszym payloadzie.</summary>
    private void RebuildCategoryOptions(IReadOnlyList<OperatorIntakeCategoryOptionDto>? options)
    {
        var chips = new List<OperatorIntakeCategoryOptionDto>();

        if (options is not null)
        {
            foreach (var option in options)
            {
                if (option is null || option.Count <= 0 || string.IsNullOrWhiteSpace(option.Key)
                    || string.Equals(option.Key.Trim(), AllCategoriesKey, StringComparison.OrdinalIgnoreCase)
                    || chips.Count >= MaxFilterChips
                    || FindOption(chips, option.Key) is not null)
                {
                    continue;
                }

                var wireLabel = string.IsNullOrWhiteSpace(option.Label) ? option.Key.Trim() : option.Label.Trim();
                chips.Add(new OperatorIntakeCategoryOptionDto(option.Key.Trim(), Clamp(wireLabel, MaxCategoryLabelLength), option.Count));
            }
        }

        if (chips.Count == 0)
        {
            foreach (var card in _allCards)
            {
                if (string.IsNullOrWhiteSpace(card.Category))
                {
                    continue;
                }

                var known = IndexOfOptionIn(chips, card.Category);
                if (known >= 0)
                {
                    var counted = chips[known];
                    chips[known] = counted with { Count = counted.Count + 1 };
                    continue;
                }

                if (chips.Count >= MaxFilterChips)
                {
                    continue;
                }

                var cardLabel = string.IsNullOrWhiteSpace(card.CategoryLabel) ? card.Category : card.CategoryLabel;
                chips.Add(new OperatorIntakeCategoryOptionDto(card.Category, Clamp(cardLabel, MaxCategoryLabelLength), 1));
            }
        }

        _categoryOptions = chips;

        if (!string.Equals(_categoryFilterKey, AllCategoriesKey, StringComparison.OrdinalIgnoreCase)
            && FindOption(chips, _categoryFilterKey) is null)
        {
            _categoryFilterKey = AllCategoriesKey;
        }
    }

    private static OperatorIntakeCategoryOptionDto? FindOption(IReadOnlyList<OperatorIntakeCategoryOptionDto> chips, string key)
    {
        var index = IndexOfOptionIn(chips, key);
        return index < 0 ? null : chips[index];
    }

    private int IndexOfOption(string key) => IndexOfOptionIn(_categoryOptions, key);

    private static int IndexOfOptionIn(IReadOnlyList<OperatorIntakeCategoryOptionDto> chips, string key)
    {
        for (var index = 0; index < chips.Count; index++)
        {
            if (string.Equals(chips[index].Key, key, StringComparison.OrdinalIgnoreCase)
                || string.Equals(chips[index].Label, key, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    private static bool MatchesFilter(IntakeCard card, string filterKey)
        => string.Equals(card.Category, filterKey, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrEmpty(card.CategoryLabel)
                && string.Equals(card.CategoryLabel, filterKey, StringComparison.OrdinalIgnoreCase));
    private int IndexOfCard(string? incidentId)
    {
        for (var index = 0; index < _cards.Count; index++)
        {
            if (string.Equals(_cards[index].IncidentId, incidentId, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    private bool HasLocalCountdown(string incidentId)
        => _localCountdownSeconds.TryGetValue(incidentId, out var seconds) && seconds > 0;

    /// <summary>Ziarno sekundnika: wartosc z przewodu, a gdy serwer podal zero - domyslna 120 s.</summary>
    private static int CountdownSeed(IntakeCard card)
        => card.HasCountdown
            ? (card.CountdownSeedSeconds > 0 ? card.CountdownSeedSeconds : DefaultCountdownSeconds)
            : int.MaxValue;

    private static int RankState(string cardState) => cardState switch
    {
        "escalated" => 0,
        "fail" => 1,
        "active" => 2,
        _ => 3,
    };

    private static int RankPriority(string priority) => priority switch
    {
        "critical" => 0,
        "high" => 1,
        "medium" => 2,
        "low" => 3,
        _ => 4,
    };

    private static IntakeActionKind? KindFromCode(string? wireCode)
        => (wireCode ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "escalate" => IntakeActionKind.Escalate,
            _ => null,
        };

    // SessionActionDto.SessionId: ^[a-zA-Z0-9\-_]+$ - odrzucamy lokalnie, nim serwer zwroci 400.
    private static bool IsSafeSessionId(string value)
        => value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    private static string Clamp(string value, int max) => value.Length <= max ? value : value[..max];
}
