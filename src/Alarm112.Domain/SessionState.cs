namespace Alarm112.Domain;

/// <summary>
/// Stany cyklu życia sesji gry.
/// </summary>
/// <remarks>
/// Dozwolone przejścia stanów:
/// <code>
///   Draft     → Lobby       (gracz otwiera sesję)
///   Lobby     → Countdown   (wszyscy gracze gotowi)
///   Countdown → Active      (odliczanie zakończone)
///   Active    → Recovery    (gracz rozłączył się; AI bot przejmuje rolę)
///   Recovery  → Active      (gracz wrócił; reconnect)
///   Active    → Summary     (runda zakończona — sukces lub porażka)
///   Summary   → Draft       (rematch — nowa runda z tymi samymi graczami)
///   Summary   → Archived    (sesja zamknięta, dane zachowane)
///   *         → Archived    (force-close przez admina)
/// </code>
/// Niedozwolone: Archived → jakikolwiek stan (terminal).
/// </remarks>
public enum SessionState
{
    Draft = 0,
    Lobby = 1,
    Countdown = 2,
    Active = 3,
    Recovery = 4,
    Summary = 5,
    Archived = 6
}
