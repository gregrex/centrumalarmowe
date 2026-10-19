namespace Alarm112.Domain;

/// <summary>
/// Centralna reguła przejść cyklu życia sesji. Klasa nie mutuje snapshotu —
/// tylko rozstrzyga, czy żądane przejście jest dozwolone.
/// </summary>
public static class SessionStateMachine
{
    private static readonly IReadOnlyDictionary<SessionState, SessionState[]> AllowedTransitions =
        new Dictionary<SessionState, SessionState[]>
        {
            [SessionState.Draft] = [SessionState.Lobby, SessionState.Archived],
            [SessionState.Lobby] = [SessionState.Countdown, SessionState.Archived],
            [SessionState.Countdown] = [SessionState.Active, SessionState.Archived],
            [SessionState.Active] = [SessionState.Recovery, SessionState.Summary, SessionState.Archived],
            [SessionState.Recovery] = [SessionState.Active, SessionState.Summary, SessionState.Archived],
            [SessionState.Summary] = [SessionState.Draft, SessionState.Archived],
            [SessionState.Archived] = []
        };

    public static bool TryParse(string? value, out SessionState state)
    {
        if (Enum.TryParse(value, ignoreCase: true, out state) && Enum.IsDefined(state))
            return true;

        state = default;
        return false;
    }

    public static bool CanTransition(SessionState from, SessionState to) =>
        from != to &&
        AllowedTransitions.TryGetValue(from, out var targets) &&
        targets.Contains(to);

    public static IReadOnlyCollection<SessionState> GetAllowedTransitions(SessionState from) =>
        AllowedTransitions.TryGetValue(from, out var targets) ? targets : [];
}
