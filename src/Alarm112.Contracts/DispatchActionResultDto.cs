namespace Alarm112.Contracts;

/// <summary>
/// Wynik akcji dyspozytora. Zawiera komunikat skutku widoczny w HUD.
/// </summary>
public sealed record DispatchActionResultDto(
    bool Accepted,

    /// <summary>ok | unit_busy | incident_closed | unit_not_found | cooldown_active | invalid_state</summary>
    string ResultCode,

    /// <summary>Czytelny komunikat skutku wyświetlany w HUD dyspozytora (max ~60 znaków).</summary>
    string OutcomeMessage,

    /// <summary>Czas blokady jednostki w sekundach. 0 jeśli brak cooldownu.</summary>
    int CooldownSeconds,

    int ScoreDelta,

    bool IsBot,

    bool Duplicate);
