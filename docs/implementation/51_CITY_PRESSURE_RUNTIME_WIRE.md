# 51 - Cisnienie miasta w runtime wire (polityka serwera -> drut -> HUD i audio)\\
\\
Seria v58. Zrodlo reguly: docs/gameplay/37 (skladniki cisnienia), docs/gameplay/31 (pasma bandow), docs/audio/03 (progi muzyki), docs/ui/39 i docs/ui/44 (badge HUD), docs/network (round.state).\\
\\
## Autorytet i podzial warstw\\
- Serwer liczy cisnienie miasta (0-100) i band, klient tylko prezentuje (HUD) i adaptuje audio. AGENTS.md pkt 3: domena i gameplay nie ida do UI, UI nie liczy domeny.\\
- src/Alarm112.Application/Services/CityPressurePolicy.cs - skladniki i wagi domyslne: perOpenIncident 6, perHighIncident 4, perCriticalIncident 9, noAvailableUnits 18, perUnavailableUnit 2, perCriticalAlert 5, perHighAlert 3, alertCap 12.\\
- Zrodlo wag z liveops: data/config/city_pressure_rules.json (wrapper "cityPressure"). CityPressureWeights.Sanitize() klampuje kazda wage do 0-40, zeby wpis liveops nie zepsul HUDa.\\
- Fail-safe: brak pliku albo uszkodzony JSON (IOException | InvalidOperationException | JsonException) = defaults MVP; wagi czytane raz i cachowane w RoundRuntimeService.\\
\\
## Progi bandu - decyzja z tej sesji\\
- Bandy: pressure.stable 0-24, pressure.elevated 25-49, pressure.critical 50-79, pressure.collapse_risk 80-100. Slownik: data/reference/reference-data.v15.playableflow.json (city_pressure_band).\\
- Tabela progow zycie w content bundle: data/content/city-pressure-runtime.v1.json (bands + modyfikatory traffic_heavy +8, weather_rain +4, media_spike +6, successful_dispatch -5).\\
- Kod serwera: CityPressurePolicy.ElevatedAt 25, CriticalAt 50, CollapseAt 80; BandKey(p): < 25 stable, < 50 elevated, < 80 critical, >= 80 collapse_risk. Wczesniejsza wersja v58 miala progi 20/45/70 z docs/audio/03, czyli rozjazd z contentem - to zostalo naprawione.\\
- Straz parytetu: tests/Alarm112.Api.Tests/CityPressurePolicyTests.cs - BandThresholds_MatchCityPressureRuntimeContent przechoda caly przedzial 0-100 przez bandy z JSONa, a BandKey_MapsThresholdsToReferenceBands pilnuje granic 24/25, 49/50, 79/80.\\
- Progi muzyki 20/45/70 z docs/audio/03 zostaja w AdaptiveMusicDirector jako osobna warstwa: muzyka ma narastac wczesniej niz badge HUDa. To swiadome rozdzielenie dwoch osi, nie blad do ujednolicenia.\\
- Follow-up: niech polityka serwera czyta progi prosto z content bundle (dzis to stale const, a rozjazd odcina test parytetu).\\
\\
## Drut (backend -> klient)\\
- src/Alarm112.Contracts/RoundStateDto.cs:17-18 - CityPressure (int) i CityPressureBand (string, default pressure.stable) jako pola opcjonalne, wiec starszy klient nie pada.\\
- src/Alarm112.Application/Services/RoundRuntimeService.cs:120 oraz :134-135 - GetRoundStateAsync liczy cisnienie z pelnego snapshotu sesji i dokleja BandKey.\\
- Sciezka demo (RoundRuntimeService.cs:215-216) zwraca DemoCityPressure 57, wiec band critical - swiadomie pokazuje srodek pasma critical w demie.\\
- Cisnienie leci tez broadcastem round.state (push v41, subskrypcja klienta v42, leader-lock v50).\\
\\
## Klient (prezentacja i audio)\\
- client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:17 i :29 - RoundWireSnapshot.CityPressure oraz CityPressureBand; RoundWireBridge (line 94) trzyma wartosc i band, PressureRank (line 118): elevated 1, critical 2, collapse_risk 3, pozostale 0.\\
- RoundWireBridge:177-191 - rising edge (rang < 2 -> >= 2) doklada na feed ObjectiveTracker wpis Critical z RefId "city-pressure", falling edge (>= 2 -> < 2) wpis Low z tym samym RefId. Debounce liczy sie po rangu bandu, nie po co 1 procent, zeby feed nie zasypal HUDa.\\
- client-stride/Alarm112.Game/Scripts/Session/CriticalIncidentClock.cs:12 - przyblizenie SLA krytykala: DefaultSlaSeconds 75 (ktory klampuje < 1 do 75), Track(id, priority, nowUtc) liczy tylko priorytety krytyczne (OrdinalIgnoreCase, pierwszy czas otwarcia zostaje), Close i Reset kasuja, IsOverdue(nowUtc) true przy >= SLA.\\
- client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:64-69 - CityPressure, CityPressureBand i CriticalIncidentOverdue to odczyt z mostka drutu; :167 wpija dto w RoundWireSnapshot.\\
- client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:54-57 - SetCityPressure(int, string?) klampuje 0-100, pusty band to pressure.stable; CityPressureText = "MIASTO: <etykieta> <wartosc>%"; nieznany band dostaje etykiety STABILNE, ale sam band zostaje w modelu.\\
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:165 i :187-208 - SyncCityPressure() kopiuje cisnienie, band i flaga overdue z GameSessionManager, PressureAccent(band) dobiera kolor (collapse_risk i critical czerwony, elevated pomaranczowy, reszta cyan); :448 badge w linii 03 JEDNOSTKI.\\
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:168 i :217 - ApplyMusicForState() wola AudioCoordinator.ApplyRuntime(cityPressure, criticalIncidentOverdue, roundEnded), a ten przeklada progi 20/45/70 na cue IdleShift / BusyShift / Escalation / Crisis / Aftermath.\\
\\
## Dwie sciezki badge'a - swiadomie niepolaczone\\
- client-stride/Alarm112.Game/Scripts/UI/LiveRouteRenderer.cs:211 ma wlasne SetCityPressure(int) i progi >= 50 oraz >= 80, ale klasa nie jest uzywana w warstwie Stride (renderuje ShiftHudModel + StrideHudRenderSystem). Nie ujednolicamy jej na sile.\\
- Aktualna sciezka live: drut -> GameSessionManager -> ShiftHudModel -> StrideHudRenderSystem. LiveRouteRenderer to sciezka testowa/planowana dla pelnego runtime.\\
\\
## Testy po v58\\
- tests/Alarm112.Api.Tests/CityPressurePolicyTests.cs - 13 faktow (skladniki, sanitize, alert cap, fail-safe configu, BandKey z granicami, parytet z content bundle).\\
- tests/Alarm112.Game.UI.Tests - CriticalIncidentClockTests (8 faktow), RoundWireBridgeTests (5 faktow cisnienia w setupie drutu), ShiftHudModelTests (5), AudioClientWiringTests (1: SetMission + SetCityPressure 10 / 30 / 80 -> IdleShift / BusyShift / Crisis). Suite UI 213/213, Api.Tests 424/424.\\
\\
## Punkty integracji i zaleglosci\\
- PlayableRuntimeMapDto (incidents, units, routes, CityPressure) nie jest jeszcze prezentowany w kliencie - pelna prezentacja runtime przed nami.\\
- CriticalIncidentOverdue to przyblizenie po stronie klienta, bo drut nie nosi deadlineow incydentow. Docelowe SLA: pola serwerowe w RoundStateDto, wtedy zegar klienta jest rezerwa offline.\\
- Polyphony SFX, panel mute / master gain oraz assety client-stride/Alarm112.Windows/Assets/Audio/*.wav|.ogg|.mp3 - docs/implementation/50_AUDIO_BRIDGE_AND_MIX_IMPLEMENTATION.md.\\\
