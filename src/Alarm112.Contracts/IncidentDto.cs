namespace Alarm112.Contracts;

public sealed record IncidentDto(
    string IncidentId,
    string Title,
    string Category,
    string Severity,
    string Zone,
    string Status,
    // Zgloszenie otwarte o tej porze (UTC) — autorytet serwera dla SLA (docs/implementation/52).
    // Brak wartosci = stary snapshot lub test: SLA liczone od "teraz" (nie jest po terminie).
    DateTimeOffset? OpenedAtUtc = null,
    // Trwaly znak naruszenia SLA (UTC) nadany przez serwer, gdy otwarte zgloszenie przekroczylo prog
    // severity (docs/implementation/53). Rzutuje na ocene raportu: kara punktowa + bramka gwiazdek.
    DateTimeOffset? SlaBreachedAtUtc = null);
