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

    IReadOnlyList<OperatorIntakeCardDto> Cards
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
    string? AssignedUnitId
);
