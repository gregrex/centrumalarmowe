namespace Alarm112.Contracts;

/// <summary>
/// Stan panelu intake operatora (CallOperator).
/// Opisuje liczbę aktywnych zgłoszeń per stan, aktualnie wyróżnioną kartę
/// oraz ograniczenie "max kart jednocześnie widocznych" na małym ekranie.
/// </summary>
public sealed record OperatorIntakeStateDto(
    string SessionId,
    string MissionId,

    /// <summary>empty | active | escalated | fail</summary>
    string OverallState,

    /// <summary>Liczba kart per stan — do badge'ów na zakładkach.</summary>
    int EmptyCount,
    int ActiveCount,
    int EscalatedCount,
    int FailCount,

    /// <summary>Maks. kart wyświetlanych jednocześnie w trybie mobilnym portrait.</summary>
    int MaxVisibleCards,

    IReadOnlyList<OperatorIntakeCardDto> Cards,

    /// <summary>Chipy filtra kategorii (R2.15): tylko kategorie obecne w kartach, maks. 4. null = klient bez filtra.</summary>
    IReadOnlyList<OperatorIntakeCategoryOptionDto>? CategoryOptions = null
);

public sealed record OperatorIntakeCardDto(
    string IncidentId,
    string TitleKey,
    string Category,

    /// <summary>empty | active | escalated | fail</summary>
    string CardState,

    /// <summary>critical | high | medium | low</summary>
    string Priority,

    /// <summary>Sekundy pozostałe do eskalacji. null = brak timera.</summary>
    int? EscalationCountdownSeconds,

    bool RequiresSharedAction,
    string? AssignedUnitId,

    /// <summary>Etykieta kategorii dla HUDu (ASCII, maks. 14 znakow).</summary>
    string CategoryLabel = ""
);

/// <summary>
/// Chip filtra kategorii w panelu operatora: klucz serwerowy, etykieta HUD i liczba kart w kategorii.
/// </summary>
public sealed record OperatorIntakeCategoryOptionDto(
    string Key,
    string Label,

    /// <summary>Liczba kart operatora w tej kategorii w biezacej migawce.</summary>
    int Count
);
