using Alarm112.Contracts;
using Alarm112.Domain;

namespace Alarm112.Application.Factories;

/// <summary>
/// Tworzy predefiniowaną sesję showcase z polską treścią — 4 incydenty, 5 jednostek, 4 role.
/// Używana przez <c>POST /api/v26/showcase/start</c> do demonstracji operatora i dyspozytora.
/// </summary>
public static class ShowcaseSessionFactory
{
    public static SessionSnapshotDto Create(string sessionId) =>
        new(
            SessionId: sessionId,
            SessionCode: "SHOWCASE26",
            State: SessionState.Active.ToString(),
            Roles: new[]
            {
                new RoleSlotDto("CallOperator", true, false, "operator-showcase"),
                new RoleSlotDto("Dispatcher", false, true, null),
                new RoleSlotDto("OperationsCoordinator", true, false, "coord-showcase"),
                new RoleSlotDto("CrisisOfficer", false, true, null)
            },
            Incidents: new[]
            {
                // OpenedAtUtc seeduje licznik SLA (autorytet serwera, docs/implementation/52).
                new IncidentDto("INC-S01", "Niedrożność dróg oddechowych — dziecko",     "Medical", "Critical", "Śródmieście",  "pending", OpenedAtUtc: DateTimeOffset.UtcNow.AddSeconds(-5)),
                new IncidentDto("INC-S02", "Pożar mieszkania — ul. Lipowa 12",           "Fire",    "High",     "Wola",         "pending", OpenedAtUtc: DateTimeOffset.UtcNow.AddSeconds(-20)),
                new IncidentDto("INC-S03", "Kolizja tramwajowa — 3 rannych",             "Police",  "Medium",   "Praga-Południe", "pending", OpenedAtUtc: DateTimeOffset.UtcNow.AddSeconds(-45)),
                new IncidentDto("INC-S04", "Osoba poszkodowana pod gruzami — budowa",    "Rescue",  "Critical", "Bemowo",       "pending", OpenedAtUtc: DateTimeOffset.UtcNow.AddSeconds(-10))
            },
            Units: new[]
            {
                new DispatchUnitDto("AMB-S01",   "Ambulance",  "available", "Śródmieście"),
                new DispatchUnitDto("AMB-S02",   "Ambulance",  "available", "Praga-Południe"),
                new DispatchUnitDto("FIRE-S01",  "FireTruck",  "available", "Wola"),
                new DispatchUnitDto("POL-S01",   "Police",     "available", "Centrum"),
                new DispatchUnitDto("RESCUE-S01","RescueTeam", "available", "Bemowo")
            },
            Alerts: new[]
            {
                new HudAlertDto("ALT-S01", "Tryb SHOWCASE — dane demonstracyjne", "Info"),
                new HudAlertDto("ALT-S02", "Bot przejął rolę Dyspozytora i Oficera Kryzysowego", "Warning")
            });
}
