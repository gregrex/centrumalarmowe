namespace Alarm112.Contracts;

public sealed record RoundStateDto(
    string SessionId,
    string RoundId,
    int Tick,
    int ElapsedSeconds,
    string Phase,
    int ActiveHumanPlayers,
    int ActiveBotPlayers,
    int OpenIncidents,
    int SharedActionsPending,
    IReadOnlyCollection<RolePanelStateDto> RolePanels,
    int SharedActionsAwaitingAck = 0,
    // Cisnienie miasta 0-100 + band (pressure.stable|elevated|critical|collapse_risk).
    // Autorytet: CityPressurePolicy (docs/gameplay/37). Konsument: HUD + audio adaptacyjne (docs/audio/03).
    int CityPressure = 0,
    string CityPressureBand = "pressure.stable",
    // SLA najpilniejszego otwartego zgloszenia (null = brak otwartych). Autorytet: IncidentSlaPolicy.
    // Zrodla: docs/data/02 (response SLA per severity), data/config/incident_sla_rules.json, docs/implementation/52.
    string? SlaIncidentId = null,
    string? SlaSeverity = null,
    int? SlaSeconds = null,
    int? SlaSecondsRemaining = null,
    bool SlaOverdue = false,
    // Liczba zgloszen z trwalym znakiem naruszenia SLA (IncidentSlaPolicy.EvaluateMarks, docs/implementation/53).
    int SlaBreaches = 0);
