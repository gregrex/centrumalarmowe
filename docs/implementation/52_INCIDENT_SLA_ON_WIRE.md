# 52 - SLA incydentu na drucie (autorytet serwera -> drut -> HUD i feed klienta)

Seria v59. Zrodlo regul: docs/data/02 (response SLA per severity), docs/gameplay/37 (eskalacja i cisnienie), docs/gameplay/09 (obslugiwanie zgloszen), docs/backend/07 (round.state), docs/ui/39 i docs/ui/44 (badge HUD), docs/network (push round.state).

## Autorytet i podzial warstw
- Serwer liczy SLA najpilniejszego otwartego zgloszenia i wysyla gotowe liczby; klient tylko prezentuje (HUD + feed). AGENTS.md pkt 3: domena nie wchodzi do UI, UI nie liczy domeny.
- src/Alarm112.Application/Services/IncidentSlaPolicy.cs - polityka domeny: `IncidentSlaRules` (critical 75, high 150, medium 240, low 300), `MinSeconds` 15 / `MaxSeconds` 1800, `Sanitize()` z clampem, `SecondsFor(severity)` (case-insensitive, severity poza slownikiem = prog `low`, zeby zla wartosc nie zerowala licznika).
- Pilnosc: najpierw severity (critical 3, high 2, medium 1, pozostale 0), potem najstarszy `OpenedAtUtc`. Dwa criticaly = licznik idzie po tym starszym.
- Otwarty incydent = status inny niz `resolved` ani `failed` (OrdinalIgnoreCase), ta sama zasada co przy cisnieniu miasta (v58).
- Liczenie: `age = floor(now - OpenedAtUtc)`, `remaining = sla - age`, `overdue = sla - age <= 0`. Granica jest domknieta: age == sla to juz PO TERMINIE.
- Inkament z `OpenedAtUtc = null` (stare snapshoty i seed bez czasu) = pelny prog, `overdue = false`, licznik startuje od nowa przy najblizszym `now`.

## Zrodlo danych: czas otwarcia zgloszenia
- src/Alarm112.Contracts/IncidentDto.cs:12 - nowe opcjonalne pole `OpenedAtUtc` (DateTimeOffset?), ostatni argument rekordu, więc starsze wywolania i starszy klient nie pada.
- Fabryki contentu ustawiaja czas otwarcia: `DemoFactory`, `VerticalSliceFactory`, `ShowcaseSessionFactory`.
- Follow-up: dynamiczny spawn w runtime (SessionService, DispatchActionService) powinien ustawiac `OpenedAtUtc` przy tworzeniu incydentu; dzis sciezka spawnowana nie ma czasu = pelny prog.

## Konfiguracja liveops
- data/config/incident_sla_rules.json - tabela `slaRules` (wiersze `sla.critical`, `sla.high`, `sla.medium`, `sla.low`) z pelnym schematem z docs/data/02: id, name, category, value, min, max, default, scenario_override_allowed, notes.
- Serwer konsumuje tylko `id` + `value` (`IncidentSlaRuleRow`); reszta jest dla panelu admina i liveops.
- `IncidentSlaPolicy.FromRows` sklada progi z wierszy: brak wiersza = default MVP, `Sla.Critical` przechodzi case-insensitive, wartosci spozza zakresu sa klampowane przez `Sanitize()`.
- Fail-safe: brak pliku albo uszkodzony JSON = defaulty MVP. Progi czytane raz i cachowane w RoundRuntimeService.

## Drut (backend -> klient)
- src/Alarm112.Contracts/RoundStateDto.cs:21-25 - `SlaIncidentId`, `SlaSeverity`, `SlaSeconds`, `SlaSecondsRemaining` (int?) i `SlaOverdue` (bool, default false). Wszystkie opcjonalne, więc starszy klient nie pada na nowym drucie.
- src/Alarm112.Application/Services/RoundRuntimeService.cs:129-130 - `GetRoundStateAsync` liczy SLA z pelnego snapshotu sesji i dokleja do payloadu (:145-149); :185-210 `ResolveSlaRulesAsync` + cache + `LoadConfigAsync("incident_sla_rules.json")`.
- Sciezka demo (:18-21 i :260-264) zwraca `inc.medical.004` / `critical` / 75 / 47, czyli srodek okna krytykala w demie.
- SLA leci tym samym broadcastem round.state co cisnienie miasta (push v41, subskrypcja v42, leader-lock v50).

## Klient (prezentacja + rezerwa offline)
- client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:30-36 - `RoundWireSnapshot` przejmuje piec pol SLA z defaultami; :126-133 `RoundWireBridge` eksponuje `SlaIncidentId`, `SlaSeverity`, `SlaSeconds`, `SlaSecondsRemaining`, `SlaOverdue` i `HasSla`; :209-235 edge feed.
- Edge feed w `ObjectiveTracker`: rising edge (termin przekroczony) = wpis `TeamWarning` o priorytecie Critical z RefId `incident-sla`, falling edge (znow w terminie albo licznik stanal) = wpis Low z tym samym RefId. Debounce liczy sie po flagi `SlaOverdue`, nie co tick, zeby feed nie zasypal HUDa.
- Flagi `SlaOverdue` bez wartosci (`SlaSecondsRemaining == null`) nie jest sygnalem - klient ignoruje taki snapshot, bo to podpis niekompletny.
- client-stride/Alarm112.Game/Scripts/Session/CriticalIncidentClock.cs - zostaje rezerwa offline i reconnectu: :18 `int? _serverSlaSeconds`, :56 `EffectiveSlaSeconds` (serwer ma pierwszenstwo), :59-60 `AdoptServerSla` (wartosc < 1 = zostaje wlasna), :65-76 `IsOverdue` liczy na `EffectiveSlaSeconds`.
- client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:68-73 - `SlaSecondsRemaining`, `SlaSeverity`, `SlaOverdue` to odczyt z mostka; :79-84 `CriticalIncidentOverdue` pyta drutu, a bez SLA na drucie schodzi na wlasny zegar; :184-185 wpija dto w snapshot i `AdoptServerSla(dto.SlaSeconds)`.
- client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:45-55 - `SlaSecondsRemaining`, `SlaSeverity`, `SlaOverdue`, `SlaText` = "SLA: BRAK" / "SLA: PO TERMINIE" / "SLA m:ss"; :75-80 `SetIncidentSla` (ujemna reszta = 0, `overdue` tylko gdy jest wartosc); :108-113 `FormatClock` z InvariantCulture (zegar nie zmienia formatu w zaleznosci od jezyka urzadzenia).
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:199 - `SyncCityPressure()` wpycha SLA do modelu HUDa; :456 badge pod "03 AKTYWNE" w kolejce zgloszen, kolor czerwony gdy po terminie, pomaranczowy w terminie.

## Dwie sciezki badge'a - swiadomie niepolaczone
- client-stride/Alarm112.Game/Scripts/UI/LiveRouteRenderer.cs:211 ma wlasne liczniki i nie jest uzywane w warstwie Stride (render idzie przez ShiftHudModel + StrideHudRenderSystem). Nie ujednolicamy na sile, patrz follow-upy v58.

## Testy po v59
- tests/Alarm112.Api.Tests/IncidentSlaPolicyTests.cs - 14 faktow: mapowanie `SecondsFor`, clamp `Sanitize`, `FromRows` (brak wierszy, mixed-case, clamp), pilnosc i najstarszy incydent, granica age == SLA, ujemna reszta, brak `OpenedAtUtc`, progi z liveops, snapshot pelny, parytet z data/config/incident_sla_rules.json (takze przedzialy min/max).
- tests/Alarm112.Api.Tests/RoundRuntimeServiceTests.cs - 3 nowe fakty: licznik po najpilniejszym otwartym zgloszeniu, przekroczenie terminu = `SlaOverdue`, brak otwartych = puste pola SLA.
- tests/Alarm112.Game.UI.Tests - CriticalIncidentClockTests (11, w tym `AdoptServerSla`), RoundWireBridgeTests (SLA: odczyt z drutu, edge rise/fall, ignorowanie flagi bez wartosci), ShiftHudModelTests (badge: BRAK, format zegara, PO TERMINIE, clamp ujemnej reszty).
- Stan suite: Api.Tests 441/441, Alarm112.Game.UI.Tests 227/227, build `client-stride/Alarm112.Windows` w Release bez bledow i ostrzezen.

## Follow-upy
- Ustawiac `OpenedAtUtc` przy dynamicznym spawnie incydentow w runtime (SessionService.cs:290, :322, :360, :395, :439 i DispatchActionService.cs:211).
- Próg `low` jako fallback dla severity poza slownikiem jest swiadomy; jezeli liveops doda nowe severity, polityka musi dostac nowa rule, inaczej dostanie najlozniejszy prog.
- Alarm audio o przekroczeniu SLA (docs/audio/03) czeka na polaczenie z feedem `incident-sla`.
