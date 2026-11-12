# API v8: route overlay, round state i delty

## Endpointy
- `GET /api/sessions/{sessionId}/route-overlay?incidentId=...&unitId=...`
- `GET /api/sessions/{sessionId}/round-state`
- `GET /api/sessions/{sessionId}/shared-actions`
- `GET /api/sessions/{sessionId}/live-deltas`
- `GET /api/sessions/{sessionId}/units/runtime`

## Minimalne kontrakty
### route overlay
- sessionId,
- incidentId,
- unitId,
- heatmapPreset,
- segments[].

### round state
- roundId,
- tick,
- elapsedSeconds,
- phase,
- activeHumanPlayers,
- activeBotPlayers,
- openIncidents,
- sharedActionsPending,
- sharedActionsAwaitingAck,
- cityPressure,
- cityPressureBand,
- slaIncidentId,
- slaSeverity,
- slaSeconds,
- slaSecondsRemaining,
- slaOverdue,
- slaBreaches,
- rolePanels[].

### live deltas
- deltaId,
- incidentId,
- changeType,
- severity,
- status,
- timerDeltaSeconds,
- needsAttention,
- timestamp.

### units runtime
- unitId,
- callSign,
- unitType,
- status,
- currentNodeId,
- cooldownSeconds,
- etaSeconds,
- available,
- isBotBackfilled.

## Implementacja v8
Szkielet może zwracać dane hardcoded lub z JSON.


## Kolejka potwierdzeń shared actions (v49)
- `GET /api/sessions/{sessionId}/shared-actions` zwraca `SharedActionQueueDto`: `sessionId`, `awaitingAck`, `resolved`, `conflict`, `expired`, `items[]`, `timeline[]`.
- Item (`SharedActionQueueItemDto`): `sharedActionId`, `incidentId`, `requiredRole`, `state`, `requestedByRole`, `accepted`, `isBot`, `duplicate`, `requestedAtUnixSeconds`, `expiresAtUnixSeconds`, `secondsRemaining`, `reasons[]`, `timeline[]`.
- `POST /api/sessions/{sessionId}/shared-actions` zwraca envelope dobrany do `resultCode` (`session.shared-action.resolved|rejected|expired|pending`) oraz payload `{ sessionId, sharedActionId, resultCode, accepted, isBot, duplicate }`.
- `sharedActionsPending` (v43) to licznik otwartych incydentów krytycznych, `sharedActionsAwaitingAck` (v49) to liczba akcji coop oczekujących na potwierdzenie. Dwa różne sygnały UI, nie zamienniki.

### Cisnienie miasta (v58)
- `cityPressure` (int 0-100) i `cityPressureBand` (string) to pola opcjonalne `RoundStateDto`: default `0` i `pressure.stable`, wiec starszy klient nie pada.
- Autorytet: `CityPressurePolicy` w `src/Alarm112.Application/Services/CityPressurePolicy.cs`. Klient nie liczy cisnienia, tylko prezentuje (HUD) i adaptuje audio.
- Wagi skladnikow z `data/config/city_pressure_rules.json` (wrapper `cityPressure`); brak lub uszkodzony plik = defaults MVP. `CityPressureWeights.Sanitize()` klampuje kazda wage do 0-40.
- Bandy: `pressure.stable` 0-24, `pressure.elevated` 25-49, `pressure.critical` 50-79, `pressure.collapse_risk` 80-100. Tabela z `data/content/city-pressure-runtime.v1.json`, slownik z `data/reference/reference-data.v15.playableflow.json` (`city_pressure_band`).
- Progi muzyki adaptacyjnej 20/45/70 (`docs/audio/03`) to osobna oś w kliencie (`AdaptiveMusicDirector`): muzyka narasta wczesniej niz badge HUDa. Nie ujednolicac z progami bandu.
- Cisnienie leci tez broadcastem `round.state` (push v41, subskrypcja v42, leader-lock v50). Szczegóły: `docs/implementation/51_CITY_PRESSURE_RUNTIME_WIRE.md`.

### SLA incydentu (v59)
- `slaIncidentId` i `slaSeverity` (string), `slaSeconds` i `slaSecondsRemaining` (int?, `null` = serwer nie policzył SLA) oraz `slaOverdue` (bool, default `false`) to opcjonalne pola `RoundStateDto` (`src/Alarm112.Contracts/RoundStateDto.cs:21-25`), więc starszy klient nie pada na nowym drucie.
- Autorytet: `IncidentSlaPolicy` (`src/Alarm112.Application/Services/IncidentSlaPolicy.cs`) liczy pozostały czas najpilniejszego otwartego zgłoszenia; klient nie liczy SLA, tylko pokazuje badge i wpis na feedzie.
- Progi per severity z `data/config/incident_sla_rules.json` (wrapper `slaRules`); brak lub uszkodzony plik = defaulty MVP 75/150/240/300, a `IncidentSlaRules.Sanitize()` klampuje wartości do 15-1800 s.
- Pól `openedAtUtc` w `IncidentDto` (`src/Alarm112.Contracts/IncidentDto.cs:12`) jest źródłem wieku zgłoszenia; bez niego snapshot dostaje pełny próg i `slaOverdue = false`.
- Straż parytetu: `tests/Alarm112.Api.Tests/IncidentSlaPolicyTests.cs` nie pozwala rozjechać się progom z pliku z defaultami kodu; `RoundRuntimeServiceTests.cs` pilnuje licznika na sciezce `GetRoundStateAsync`.
- Ścieżka demo (`src/Alarm112.Application/Services/RoundRuntimeService.cs:18-21`) zwraca `inc.medical.004` / `critical` / 75 / 47, żeby HUD pokazał licznik bez sesji.
- Szczegóły: `docs/implementation/52_INCIDENT_SLA_ON_WIRE.md`.

### Naruszenia SLA (v60)
- `slaBreaches` (int, default `0`) to pole `RoundStateDto` (`src/Alarm112.Contracts/RoundStateDto.cs:26-27`): liczba zgloszen z trwalym znakiem naruszenia SLA w calej rundzie, więc starszy klient nie pada na nowym drucie.
- Autorytet: `IncidentSlaPolicy.EvaluateMarks` zaklada trwały znak `slaBreachedAtUtc` w `IncidentDto` (`src/Alarm112.Contracts/IncidentDto.cs:15`), a `CountBreaches` zlicza znaki (`src/Alarm112.Application/Services/IncidentSlaPolicy.cs:121-155`).
- Znak jest trwały: zamknięcie incydentu go nie kasuje, ponowne oznaczenie jest ignorowane, a brak `openedAtUtc` oznacza brak znaku.
- Zapis do store tylko przy przyroście licznika: `RoundRuntimeService.MarkSlaBreaches` (`src/Alarm112.Application/Services/RoundRuntimeService.cs:134-137,165-176`) zwraca ten sam snapshot, gdy nic nie doszło - bez turbulencji w `round.state` (leader-lock v50).
- Klient nie liczy SLA ani naruszeń: `RoundWireModel` podaje `slaBreaches` do `GameSessionManager` i `ShiftHudModel` (badge `SLA ... xN`), a na feedzie pojawia się jeden wpis `Critical` z `RefId = incident-sla-breach` wyłącznie przy przyroście (`client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:234-238`).
- Kara i gwiazdki: `SessionReportGrader` odejmuje `slaPenalty` (default 40 pkt) za każde naruszenie, wynik klampowany w 0-1000; 3 gwiazdki wymagaja `slaBreaches == 0`, 2 gwiazdki dopuszczaja `slaMaxBreachesTwoStars` naruszeń (default 2). Knoby liveops: `data/config/round_grading.json` (`slaPenalty`, `slaMaxBreachesTwoStars`).
- Ścieżka demo (bez sesji) nie ustawia licznika, więc `slaBreaches` zostaje `0` obok dema SLA z linii 18-21 `RoundRuntimeService`.
- Straż parytetu: `tests/Alarm112.Api.Tests/IncidentSlaPolicyTests.cs` (17 factów, w tym trwałość znaku) i `tests/Alarm112.Api.Tests/SessionReportGraderTests.cs` (14 factów, w tym kara i progi gwiazdek).
- Szczegóły: `docs/implementation/53_SLA_BREACH_GRADING.md`.
