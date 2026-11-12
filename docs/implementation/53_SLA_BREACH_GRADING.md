# 53 - Naruszenia SLA: trwaly znak serwera, kara punktowa i wplyw na gwiazdki

> Status: ZREALIZOWANE (v60). Uzasadnia regule gradacji SLA, ktorej dokumenty nie podawaly w liczbach.

## Zrodla prawdy i luka dokumentacyjna
- docs/gameplay/29_OBJECTIVES_GRADING_AND_STAR_SYSTEM.md:5 - „2 stars: utrzymane SLA i ograniczone eskalacje”, „3 stars: wynik wzorcowy + bonusowy objective”. Brak liczb i definicji „utrzymanego SLA” na poziomie progu.
- docs/gameplay/31_ROUND_END_GRADING_REWARDS_AND_PROGRESS.md - wejścia gradacji: final score, penalties, time metrics, unit losses. Naruszenie SLA traktujemy jako `penalty` + `time metric`.
- docs/implementation/52_INCIDENT_SLA_ON_WIRE.md - na v59 przekroczenie SLA bylo tylko sygnalem (badge + wpis `Critical` na feedzie), bez konsekwencji w ocenie.
- docs/data/02_CONTENT_BALANCE_TABLES.md - slot „response SLA per severity” zrealizowany v59; wartosci kary pozostaly puste, wiec wchodza jako konfigurowalny content (liveops), nie jako regula sztywna.

## Przyjeta regula MVP
- Naruszenie SLA = incydent, ktorego wiek (`now - OpenedAtUtc`) przekroczyl prog severity z `data/config/incident_sla_rules.json` (75/150/240/300 s). Znak jest TRWALY: `IncidentDto.SlaBreachedAtUtc` ustawiamy raz i nie zdejmujemy, nawet gdy zgloszenie zostanie pozniej obsluzone. Bez trwalego znaku raport po dyzurze nie mialby czego liczyc, bo snapshot w koncowce pokazuje glownie zamkniete incydenty.
- Kara punktowa: `score -= naruszenia * slaPenalty` (wynik clamp 0..1000). Domyslne `slaPenalty` = 40, clamp 0..200 w `ResolveThresholds` (`src/Alarm112.Application/Services/SessionReportGrader.cs:19-22,57-61,101-108`).
- Gwiazdki: 3 = 0 naruszen (wynik wzorcowy), 2 = naruszenia <= `slaMaxBreachesTwoStars` (domyslne 2, clamp 0..10). Swiadome odstepstwo od dosownego „utrzymane SLA” z docs/gameplay/29: przy progach 75 s dla criticala zero naruszen w pelnym dyzurze jest na etapie MVP nieosiagalne, a 1 star za samo ukonczenie zniecheca. Knob ustawiony na 0 przywraca brzmienie doslowne dokumentu - pozostaje do kalibracji balansu, nie do zmiany kodu.

## Autorytet i przeplyw danych
- `src/Alarm112.Application/Services/IncidentSlaPolicy.cs:121-155` - `EvaluateMarks` (oznacza tylko otwarte incydenty z `OpenedAtUtc`, wiek >= prog; istniejacego znaku nie nadpisuje) i `CountBreaches` (liczy wpisy z `SlaBreachedAtUtc`).
- `src/Alarm112.Application/Services/RoundRuntimeService.cs:134-137,165-176` - `MarkSlaBreaches` wywolany w kazdym `GetRoundStateAsync`; zapisuje snapshot do `ISessionStore` tylko gdy przybyl nowy znak (brak zbednych zapisow na kazdym ticku). Sciezka demo pozostaje z zerem naruszen.
- `src/Alarm112.Contracts/IncidentDto.cs:15` - pole `SlaBreachedAtUtc` (`DateTimeOffset?`, ostatni argument opcjonalny) = trwaly slad w domenie; `src/Alarm112.Contracts/RoundStateDto.cs:27` - `slaBreaches` (int, default 0) jako pole opcjonalne, starszy klient nie pada.
- Ocena raportu: `src/Alarm112.Application/Services/SessionReportGrader.cs:85,97-98,111-120,141-142,154` - `Grade` liczy `slaBreaches` z `IncidentSlaPolicy.CountBreaches`, odejmuje kara i liczy gwiazdki z progu tolerancji; `ServerReportGrade.SlaBreaches` trafia do konsumenta.
- Metryka w raporcie: `src/Alarm112.Application/Factories/VerticalSliceFactory.cs:79` (slot `metric.incidents.sla_breaches`, kierunek `Up`) + `src/Alarm112.Application/Services/QuickPlayService.cs:68` (wartosc metryki = `grade.SlaBreaches`, czyli telemetria serwera zamiast statycznego zera).
- Konfiguracja: `data/config/round_grading.json` (`slaPenalty`: 40, `slaMaxBreachesTwoStars`: 2) + `src/Alarm112.Application/Models/ContentJsonModels.cs:171-173`. Kazde bladujace lub nieobecne pole wraca do defaultow (fail-safe MVP).

## Klient (prezentacja, bez wlasnej logiki) - zgodnie z dokumentem 52 serwer pozostaje autorytetem
- `client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:37-38,112,136,234-238,250-251` - `RoundWireSnapshot.SlaBreaches`, wlasciwosc `RoundWireBridge.SlaBreaches` i wpis `Critical` z `RefId` = `incident-sla-breach` przy PRIROSCIE licznika (nie przy stanie), wiec jeden incydent = jeden komunikat.
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:76,187` - przekazanie licznika z drutu do mostka i HUDa.
- `client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:52,59,84` - `SlaBreaches` z clampem < 0 -> 0; `SlaText` dokleja licznik (`SLA 0:47 x2`).
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:199` - podanie licznika do modelu HUDa (badge w prawym slupku).

## Testy (baza po v60: Api.Tests 451/451, UI.Tests 231/231)
- `tests/Alarm112.Api.Tests/IncidentSlaPolicyTests.cs` +3: znak tylko dla otwartych po progu (krytyczny -75 s = znak, -74 s = brak, low -299 s = brak, `resolved` i brak `OpenedAtUtc` = brak), trwalosc po rozwiazaniu, pusta kolekcja i `CountBreaches(null)` = 0.
- `tests/Alarm112.Api.Tests/RoundRuntimeServiceTests.cs` +2: `session.live.015` (critical -200 s) - dwa wywolania `GetRoundStateAsync` zwracaja `SlaBreaches` = 1 i trwaly znak w `ISessionStore`; `session.live.016` (w terminie) - licznik 0.
- `tests/Alarm112.Api.Tests/SessionReportGraderTests.cs` +5: 1 naruszenie = kara 40 i kap do 2 gwiazdek; 3 naruszenia = 1 gwiazdka; tolerancja 0 = 1 naruszenie daje 1 gwiazdke; `ResolveThresholds` dla `slaPenalty` (null/0/210) i `slaMaxBreachesTwoStars` (null/0/15).
- `tests/Alarm112.Game.UI.Tests/RoundWireBridgeTests.cs` +2 (helper `SlaSnap` + argument `breaches`): sekwencja 0 -> 1 -> 1 -> 2 daje dokladnie dwa wpisy `incident-sla-breach` z priorytetem `Critical`; licznik z drutu widoczny w `SlaBreaches`.
- `tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs` +2: licznik w `SlaText` (`SLA 0:47 x2`, `SLA: PO TERMINIE x3`, `SLA: BRAK`) i clamp ujemnego licznika.

## Swiadome uproszczenia i follow-upy
- Tolerancja 2 naruszen dla dwoch gwiazdek to wartosc startowa do kalibracji; docelowa decyzja produktowa powinna zostac zapisana w `docs/gameplay/29` przy bilansie gwiazdek.
- Klient nie pokazuje jeszcze wplywu naruszen w liniach raportu (`RoundReportModel`) ani w podsumowaniu rundy - drut raportu (`RoundReportWire`) pozostaje bez zmian.
- Znak naruszenia jest trwaly, ale nie generuje osobnego zdarzenia telemetry; next step: emitencja do telemetry i liczenie w `docs/monetization` / liveops.
