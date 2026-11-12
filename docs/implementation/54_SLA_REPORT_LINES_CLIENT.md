# 54 - Wiersze SLA w raporcie klienta i parity progow gwiazdek (bez podwojnego odejmowania kary)

> Status: ZREALIZOWANE w v61 (klient, prezentacja + bramki gwiazdek). Autorytet kary pozostaje po stronie serwera (v60, `docs/implementation/53_SLA_BREACH_GRADING.md`).

## Zrodla prawdy i stan startu
- `docs/gameplay/29_OBJECTIVES_GRADING_AND_STAR_SYSTEM.md` - `2 stars: utrzymane SLA i ograniczone eskalacje`, `3 stars: wynik wzorcowy + bonusowy objective`. Dokument nie podaje zadnych liczb (ilosc naruszen, wielkosc kary).
- `docs/gameplay/31_ROUND_END_GRADING_REWARDS_AND_PROGRESS.md` - wejscia gradacji: final score, stany celow, kary, metryki czasu, straty jednostek, bonus gotowosci zespolu.
- `docs/data/02_CONTENT_BALANCE_TABLES.md` - sloty `score multipliers` i `failure thresholds`; kara SLA jest w nich jako knob liveops od v60.
- `docs/ui/48_REPORT_ROOM_POLISH_AND_DEMO_FINAL_FLOW.md` - raport ma pokazac gwiazdki, odznaki i status miasta, wiec wplyw SLA musi byc w nim czytelny, nie tylko w HUDzie.
- Luka: v60 orzekal kare w raporcie serwera, ale klient nie przenosil licznika do oceny ani nie pokazywal jej w wierszach raportu. Gracz widzial badge w HUDzie, a na raporcie zero informacji o karze.

## Przyjeta regula MVP (klient liczy tylko do prezentacji)
- Serwer odejmuje kare: `src/Alarm112.Application/Services/SessionReportGrader.cs:101-108` liczy `score = clamp(base - unitLosses * unitPenalty - slaBreaches * slaPenalty, 0, 1000)`. To jedyne miejsce, gdzie kara zmienia wynik.
- Klient NIE odejmuje kary ponownie. `RoundFlowModel.ComputeSlaPenalty` (`client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs:247-248`) istnieje tylko po to, by wiersz raportu pokazal te sama liczbe punktow, ktora odjal serwer. Podwojne odejmoscie byloby regressionem dwoch autorytetow.
- Litera oceny na raporcie klienta jest brana z litery serwera (`RoundWireMap.GradeFromReport`), bo `src/Alarm112.Contracts/SessionReportDto.cs` nie niesie pola `Score` ani `Stars`. Gwiazdki klient wyznacza sam, dlatego bramka SLA musi byc po obu stronach identyczna.
- Licznik naruszen na raporcie bierze sie z metryki `metric.incidents.sla_breaches` (uzupelniana wartoscia z oceny serwera w `src/Alarm112.Application/Factories/VerticalSliceFactory.cs:79` i `src/Alarm112.Application/Services/QuickPlayService.cs:68`), nie z ponownego liczenia stanu incydentow.

## Przeplyw danych (sciezka raportu)
1. Serwer: `IncidentSlaPolicy.EvaluateMarks` stawia trwaly znak `IncidentDto.SlaBreachedAtUtc`, `SessionReportGrader` odejmuje kare i tworzy metryke `metric.incidents.sla_breaches`.
2. Drut: `SessionReportDto.Metrics` + `Grade` trafiaja do `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:201`, ktora czyta wartosc metryki helperem `ReportMetricValue` (`:209`, bez LINQ) i staia `SlaBreachesMetricId` (`:206`). Brak metryki lub nieprawidlowy format = 0, wiec starszy payload nie wywola bledu.
3. Most: `RoundReportWire(..., int SlaBreaches = 0)` (`client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:46-47`) i `ApplyReport` -> `RoundFlowModel.FinishWithServerGrade(grade, report.SlaBreaches)` (`client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:266`).
4. Model oceny: `GradingInputs(..., int ReadinessBonus, int SlaBreaches = 0)` (`client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs:59`), `RoundFlowModel.SlaBreaches` (`:89`) i `SlaPenalty` (`:92`), zerowanie w `Start()` (`:104`), uzupelnienie w `Finish()` (`:120`) i `FinishWithServerGrade()` (`:132-136`).
5. Bramka gwiazdek: `:233-235` - trzy gwiazdki wymagaja `breaches == 0`, dwie gwiazdki `breaches <= b.MaxBreachesTwoStars`, powyzej progu jedna gwiazdka. To lustrzane odbicie `src/Alarm112.Application/Services/SessionReportGrader.cs:111-120`.
6. Wiersze raportu: `RoundReportModel.SlaLines` (`client-stride/Alarm112.Game/Scripts/UI/RoundReportModel.cs:99-117`) -> `MetricLines` (`:23`, `:50`, reset `:64`).
7. Render Stride: `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:570-588` - panel `Panel(56f, 700f, 968f, 420f, ColPanel)`, wiersze `report.MetricLines` od `y = 790f` (font 34, krok 44), nastepnie `Advice`, a ponizej `FailureLines` z guardem `if (hintY > 1056f) break;` (panel ma ograniczona wysokosc, wiersze nie moga wyjdz poza ekran 1080x1920).

## Knoby liveops po obu stronach
- `data/config/round_grading.json:14-15` - `slaPenalty` 40 i `slaMaxBreachesTwoStars` 2; ten sam plik czyta serwer (`IContentBundleLoader`) i klient.
- Klient: `RoundBalanceThresholds(..., int SlaPenalty = 40, int MaxBreachesTwoStars = 2)` (`client-stride/Alarm112.Game/Scripts/Session/RoundBalanceRules.cs:14`) jako ostatnie argumenty z defaultem, wiec stare wywolania i rownosc progow w testach nie pekaja; stale `DefaultSlaPenalty` / `DefaultMaxBreachesTwoStars` / `SlaPenaltyCeiling` / `MaxBreachesTwoStarsCeiling` (`:26-29`).
- Parser: `:76-78` czyta `slaPenalty` i `slaMaxBreachesTwoStars` przez `Clamped(int?, default, 0, ceiling)`; `IsCoherent` (`:136`) doklada `SlaPenalty >= 0 && MaxBreachesTwoStars >= 0`, wiec content z ujemna kara nie wejdzie do gry.
- clampy sa identyczne jak w `src/Alarm112.Application/Services/SessionReportGrader.cs:19-22` (0-200 pkt i 0-10 naruszen), dzieki czemu nie ma rozjazdu progu miedzy wezlem a klientem.

## Format wierszy raportu (UI po polsku, ASCII w kodzie)
- Zero naruszen: jeden wiersz `SLA: 0 naruszen - pelne punkty`.
- Co najmniej jedno: `SLA: N <odmiana> (-X pkt)` oraz wiersz limitu `Limit SLA L zachowany - max 2 gwiazdki` albo `Limit SLA L przekroczony - 1 gwiazdka`.
- Odmiana liczebnika w `RoundReportModel.BreachWord` (`:119`): 1 `naruszenie`, 2-4 `naruszenia`, 5+ `naruszen`, wyjatki 12-14 `naruszen`.
- Styl tekstow UI w repo jest bez diakrytykow (por. `Powtorz misje`), zeby render Stride i diffy pozostaly ASCII.

## Testy (baza po v61: Api.Tests 451/451, UI.Tests 243/243)
- `tests/Alarm112.Game.UI.Tests/RoundBalanceRulesTests.cs` +3: parsowanie `slaPenalty` i `slaMaxBreachesTwoStars`, klamp powyzej sufitu i ujemnej wartosci, defaulty przy braku pol w JSON.
- `tests/Alarm112.Game.UI.Tests/RoundFlowModelTests.cs` +4: bramka trzech gwiazdek przy zerze naruszen, dwie gwiazdki w progu tolerancji i jedna gwiazdka powyzniej, kara punktow slucha knoba (`ComputeSlaPenalty` z `SlaPenalty = 50`, clamp ujemnego licznika do zera), licznik i zera w `Finish` / `Start` / `FinishWithServerGrade`.
- `tests/Alarm112.Game.UI.Tests/RoundReportModelTests.cs` +4: wiersz kary i wiersz limitu przy naruszeniach, jeden czysty wiersz przy zerze, odmiana liczebnika, reset `MetricLines` w `Reset()`.
- `tests/Alarm112.Game.UI.Tests/RoundWireBridgeTests.cs` +1: `ApplyReport` z `SlaBreaches: 4` przenosi licznik do `RoundFlowModel` (`SlaBreaches = 4`, `SlaPenalty = 160`), czyli sciezka drut -> ocena jest domknieta.
- Backend bez zmian w v61, dlatego `tests/Alarm112.Api.Tests` utrzymuje 451/451 z v60.

## Swiadome uproszczenia i follow-upy
- Rezerwa offline `CriticalIncidentClock` nie liczy naruszen - swiadomie, bo kara musi byc orzekana przez serwer (v60).
- Klient nie pokazuje liczby punktow kary w scenariuszu offline (brak raportu serwera = brak metryki = 0 naruszen). To zgodne z `docs/network/*`: raport bez serwera jest placeholderem, nie druga gradacja.
- W demo (`src/Alarm112.Application/Services/RoundRuntimeService.cs:15-21`, cisnienie 57 i `inc.medical.004` o progu 75 s w wieku 47 s) licznik wynosi 0, wiec raport demo pokaze `SLA: 0 naruszen - pelne punkty`. Naprawde naruszenia pokazuja sesje live z dluzszym czasem gry.
- Nastepne zaleglosci tej warstwy: audio alarmu naruszenia spiete z feedem `incident-sla-breach` (`docs/audio/03`), `PlayableRuntimeMapDto` w kliencie, scalenie `client-stride/Alarm112.Game/Scripts/UI/LiveRouteRenderer.cs:211` (`SetCityPressure`) ze sciezka badge HUD, progi bandu cisnienia z content bundle zamiast stalych `src/Alarm112.Application/Services/CityPressurePolicy.cs:48-50`.
