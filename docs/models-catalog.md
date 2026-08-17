# Katalog modeli (warstwy i reguły)

## 1. Domain (enumy i semantyka)
| Typ | Plik | Wymagania / ograniczenia | Znaczenie biznesowe |
|---|---|---|---|
| Enum | `SessionState` | cykl `Draft -> ... -> Archived` | kontrola life-cycle sesji |
| Enum | `RoleType` | 4 role stałe | rozdział odpowiedzialności coop |
| Enum | `IncidentCategory` | skończony katalog kategorii | routing i balans jednostek |
| Enum | `IncidentSeverity` | Low/Medium/High/Critical | priorytetyzacja reakcji |

## 2. Contracts DTO (transport)
| Typ | Plik | Wymagane pola | Walidacje |
|---|---|---|---|
| Request DTO | `SessionActionDto` | `SessionId, ActorId, Role, ActionType, CorrelationId` | regex SessionId, allowed values dla Role/ActionType, limity długości |
| Request DTO | `DispatchActionDto` | `SessionId, ActorId, ActorRole, ActionType, UnitId, CorrelationId` | regex SessionId/UnitId, allowed values, `IncidentId` opcjonalny dla `hold` |
| Response DTO | `SessionActionResultDto` | `Success, SessionId, ActionType, Message` | spójny kontrakt odpowiedzi akcji |
| Response DTO | `DispatchActionResultDto` | `Accepted, ResultCode, OutcomeMessage, CooldownSeconds, ScoreDelta, IsBot, Duplicate` | komunikat HUD + status techniczny |
| Aggregate DTO | `SessionSnapshotDto` | `SessionId, SessionCode, State, Roles, Incidents, Units, Alerts` | snapshot sesji dla API i SignalR |

## 3. Pseudoelementy encji (runtime/session)
- `SessionSnapshotDto` pełni rolę **runtime aggregate** (nie ORM entity).
- Persystencja:
  - InMemory: `ConcurrentDictionary` (`InMemorySessionStore`).
  - PostgreSQL: tabela `session_snapshots` z kolumną `snapshot jsonb`.

## 4. ViewModel / UI model
- AdminWeb używa szablonów HTML + JS; modele widoku są mapowane z endpointów API.
- Brak dedykowanej klasy `ViewModel` w C# (rendering server-side templates z danymi API).

## 5. Value Object (rekomendowane do wyodrębnienia)
Do formalizacji w kolejnych etapach:
1. `SessionId` (regex + długość + semantyka).
2. `CorrelationId` (walidacja formatu/unikalności kontekstowej).
3. `RoleName` (canonical mapping aliasów).
4. `IncidentStatus` i `UnitStatus` (katalog kontrolowany zamiast surowych stringów).

## 6. Relacje modeli
- `SessionSnapshotDto` 1..* `RoleSlotDto`.
- `SessionSnapshotDto` 1..* `IncidentDto`.
- `SessionSnapshotDto` 1..* `DispatchUnitDto`.
- `DispatchActionDto` wpływa na `IncidentDto.Status` i `DispatchUnitDto.Status`.

## 7. Zasada separacji warstw
- Nie mieszamy modeli persystencji (DB) z kontraktami API.
- `Domain` opisuje semantykę, `Contracts` przenosi dane, `Infrastructure` mapuje na storage.
