# 65. Panel dyspozycji w kliencie Stride (v88, R2.13)

> Autorytet: `src/Alarm112.Application/Services/DispatchActionService.cs` (idempotencja, cooldowny,
> skutki na snapshocie sesji) oraz `OperationsBoardService.GetDispatcherStatusFromSessionAsync`
> (projekcja statusu jednostek). Klient układa kolejność, trzyma selekcje i rezerwę cooldownu
> między pullami; nie decyduje o dostępności jednostki ani nie nalicza punktów.

## Podział prawdy
- Serwer rozstrzyga: `dispatch:idem:{sessionId}:{correlationId}` (`DispatchActionService.cs:49`) chroni
  przed powtórka, `dispatch:cooldown:{sessionId}:{unitId}` (`:72`) izoluje cooldown wewnatrz sesji.
- Klient projektuje: `client-stride/Alarm112.Game/Scripts/UI/DispatchPanelModel.cs:109` (rail jednostek,
  rail zgłoszeń, selekcje, lokalna rezerwa cooldownu) oraz `ShiftHudModel.cs:225-350` (tekscie i clampy).
- Render `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:792 DrawDispatchRail` nie ma wlasnych
  progów, wlasnej kolejnosci ani wlasnej walidacji - bierze wiersze i statusy z modelu HUD.
- `OperationsBoardService.cs:23-33` (`/active-incidents`) pozostaje demo-stubem: panel bierze zgloszenia
  ze snapshotu sesji (`SessionSnapshotDto.Incidents`), tak jak panel aktywnych zdarzen (dokument 64).

## Model selekcji (engine-free)
- Kandydaci: `DispatchUnitCandidate` (`DispatchPanelModel.cs:91`) i `DispatchIncidentCandidate` (`:102`).
- Capy: `MaxVisibleUnits = 4` (`:112`), `MaxVisibleIncidents = 3` (`:113`); render HUD rysuje
  `ShiftHudModel.DispatchRowLimit = 3` (`ShiftHudModel.cs:350`), nadwyzka zostaje w licznikach.
- `Apply` (`:182`) sortuje jednostki ranga statusu -> identyfikator (`:195-209`), a zgloszenia
  ranga wagi -> czas otwarcia malejaco (`:214-220`); selekcje wskazujace poza rail sa czyszczone (`:229-236`).
- Selekcje: `SelectUnit` (`:274`), `SelectIncident` (`:286`), `SelectAction` (`:298` i `:300`),
  `CycleUnit` (`:312`), `CycleIncident` (`:326`). Identyfikator jest porownywany `OrdinalIgnoreCase`
  bez przycinania (`IndexOfUnit` `:521`), wiec ` u1 ` jest odrzucone - identycznie jak na serwerze.
- Lokalne cooldowny: slownik `_localCooldownSeconds` (`:121`) jako rezerwa miedzy pullami, `Tick` (`:255`)
  odlicza sekundy, `LocalCooldownSeconds` (`:339`) pyta o pozostały czas, `Apply` nadpisuje stanem serwera.
- Walidacja przed POST: `ValidationMessage` (`:347`) i `CanSubmit` (`:344`) mowia, czego brakuje, zanim
  request w ogole wyjdzie. Serwer i tak jest autorytetem - walidacja klienta nie dubluje decyzji serwera.
- `BuildRequest` (`:382`) sklada `DispatchActionDto` tylko dla rol z `AllowedActorRoles` (`:38`) i generuje
  `CorrelationId`, dzieki ktoremu retry HTTP jest idempotentne po stronie serwera.
- `ApplyResult` (`:424`) projektuje kod wyniku na tekst i czysci wskazania odrzucone przez serwer:
  `unit_not_found` lub `incident_closed` zeruja selekcje jednostki i zgloszenia, `ok` + `Hold` zeruje cel.
- Etykiety wynikow (`OutcomeFallback` `:508`): `ok` -> AKCJA PRZYJETA, `cooldown_active` -> JEDNOSTKA W
  COOLDOWNIE, `unit_not_found` -> JEDNOSTKA SPOZA SESJI, `ok` przy `Duplicate` -> AKCJA JUZ PRZETWORZONA.

## Dyspozycja akcji i progi cooldownu
- Klient lustruje tabele serwera: `DispatchActions.Assign` 0 s, `Reroute` 10 s, `Reinforce` 15 s,
  `Hold` 20 s (`DispatchPanelModel.cs:40-43`), score 10 / 5 / 8 / -2 (`:78`), kody drutu `assign`,
  `reroute`, `reinforce`, `hold` (`:46`). To ta sama tabela, ktora liczy `DispatchActionService.cs:88-95`
  i `ExecuteAssign` / `ExecuteReroute` / `ExecuteReinforce` / `ExecuteHold` (`:125-158`).
- `Hold` nie wymaga celu (`RequiresIncident` `:87`), pozostale akcje tak - dlatego brak zgloszenia blokuje
  wysylke dopiero na etapie walidacji, a nie na etapie renderu.
- Para kluczow cooldownu jest zgodna: zapis `dispatch:cooldown:{sessionId}:{unitId}`
  (`DispatchActionService.cs:72`) i odczyt `dispatch:cooldown:{sessionId}:{unit.Status.UnitId}`
  (`OperationsBoardService.cs:263`). Wczesniej odczyt byl liczony po atrybucie incydentu, czyli
  status HUD nigdy nie widzial cooldownu zapisanego przez serwis akcji - naprawione w produkcyji, nie w tescie.

## Siec i kadencja
- GET `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs:348 GetDispatcherStatusAsync`
  (`{base}/dispatcher-status/{id}`, kanon `/api/v1/*`) karmi rail jednostek; rejestr trasy:
  `src/Alarm112.Api/Endpoints/HudEndpoints.cs:105`.
- POST `:376 SubmitDispatchActionAsync` (`sessions/{id}/dispatch-action`, rejestr:
  `src/Alarm112.Api/Endpoints/SessionEndpoints.cs:332`) niesie ten sam `CorrelationId` przy retransmisji;
  endpoint sprawdza role (`RoleAuthorizationFailureAsync` `:365`) i oglosza envelope
  `session.dispatch-action.result` (`:373`) tylko dla wyniku nie-powtorzonego.
- Kadencja `client-stride/Alarm112.Game/Scripts/UI/DispatchRefreshPolicy.cs`: pull 5,0 s (`:15`),
  korekta 0,5 s po envelope (`:18`), `ShouldPoll` (`:20`), `NextIntervalSeconds` (`:24`), `ClampInterval` (`:28`).
  Kolejnosc tempa w sesji: kolejka wspolnych akcji 4 s < status dyspozytora 5 s < audyt botow 6 s.
- Watek gry: `GameSessionManager.cs:551 _dispatch`, kolejki `_dispatcherStatuses` i `_dispatchResults`
  (`:559-560`), `ApplyDispatcherStatus` (`:569`), `ApplyDispatchResult` (`:576`), `RequestDispatchAction`
  (`:586`), `QueueDispatchPoll` (`:623`), `TickDispatch` (`:652`) wolane w `Execute()` (`:140`);
  reset w `JoinSessionAsync` (`:179-182`). Envelope `session.snapshot.delta` (`:942`) i
  `session.dispatch-action.result` (`:986`) skracaja okno pulla.

## HUD i wejsci
- Model HUD: `ShiftHudModel.cs:227-260` pola panelu, `DispatchVisible` (`:263`) = sa jednostki z sesji,
  `DispatchSummaryText` (`:265`) liczy `n JEDNOSTKI / n WOLNE / n COOLDOWN`, `DispatchDetailText` (`:276`)
  mowi, czego brakuje (outcome -> SELEKCJA KOMPLETNA - WYSYLAJ -> BRAK OTWARTYCH ZGLOSZEN -> WYBIERZ
  JEDNOSTKE -> WYBIERZ AKCJE -> WYBIERZ ZGLOSZENIE); `SetDispatch` (`:294`) clampuje liczniki do raila,
  tnie wiersze do 3 i `null` traktuje jako reset; rekord `ShiftDispatchSnapshot` (`:408`).
- Render: `StrideHudRenderSystem.cs:714 SyncDispatchFromSession` karmi HUD, `DrawDispatchRail` (`:792`)
  rysuje wiersze jednostek (`:812`), cele (`:827`), karty akcji (`:841`), detal (`:851`) i wysylke (`:854`);
  akcenty statusu `DispatchStatusAccent` (`:863`) i wagi `DispatchSeverityAccent` (`:874`).
- Wejscia sa dwoiste i jedna tablica akcji: klawisze `U` jednostka, `I` zgloszenie, `A` przypisz,
  `R` przekieruj, `W` wzmocnij, `H` wstrzymaj, `Y` wyślij (`:209-236`); dotyk dokladnie te same
  `UiAction.DispatchPick*` / `DispatchSend` (`:1211-1237`) z hit mapy (`:1264-1283`).
- Layout `client-stride/Alarm112.Game/Scripts/UI/UiScreenLayout.cs:169-236`: szyna 240 px
  (`DispatchRailX` = `DesignWidth - 240f`), jednostka 128 px, cel 96 px, akcja 64 px, wysylka 96 px;
  wszystkie karty mieszcza sie w `ViewportScaleModel.MinTouchTargetPx = 96` i konczą się przed
  `DesignHeight = 1800`.
- Audio: `SfxCueTable.DispatchConfirm` i `DispatchReject` przy wysylce (`StrideHudRenderSystem.cs:780-784`),
  wiec gracz slyszy odmowe walidacji zanim serwer zdazy odpowiedziec.

## Straznicy
- `tests/Alarm112.Game.UI.Tests/DispatchPanelModelTests.cs` - 26 faktow: sort i capy raila, selekcje
  cykliczne i po identyfikatorze, odrzucenie białych znakow w identyfikatorze, rezerwa cooldownu i `Tick`,
  walidacja brakow, `BuildRequest` tylko dla autoryzowanych rol, projektowanie wynikow serwera i reset.
- NOWE `tests/Alarm112.Game.UI.Tests/DispatchRefreshPolicyTests.cs` - 4 fakty: pull tylko w sesji,
  korekta 0,5 s, clamp dodatni, spojnosc z tempem innych policy.
- `tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs` - 4 nowe fakty `SetDispatch_*` (razem 41): clampy
  licznikow do raila, ciecie wierszy, `null` = reset, pusta etykieta akcji = AKCJA.
- `tests/Alarm112.Game.UI.Tests/UiScreenLayoutTests.cs` - 2 nowe fakty (razem 19): kazda karta panelu
  spelnia minimum dotyku 96 px i miesci sie w projekcie pionowym; `EveryTarget()` dostaje 3 wiersze
  jednostek, 3 cele i peina karta akcji plus `DispatchSendCard()`.
- NOWE `tests/Alarm112.Api.Tests/DispatchActionServiceTests.cs` - 2 nowe fakty (razem 7) na wspoldzielonym
  cache: cooldown zapisany przez serwis akcji jest widoczny w `GetDispatcherStatusFromSessionAsync`
  (status `cooldown`, `CooldownRemainingSeconds` w przedziale) oraz pozostaje odizolowany per sesja.

## Punkty integracji i ograniczenia MVP
- Brak testu SignalR i pulli statusu na fizycznym urzadzeniu - walidacja desktopowa (build + testy modeli).
- `EtaSeconds` i `AssignedIncidentId` w projekcji serwera sa wciąż uproszczone
  (`OperationsBoardService.cs:277-278`): stałe 120 s dla `on_route` i `null` dla przypisania.
- MVP swiadomie bez osobnego ekranu historii dyspozycji, bez gestu odwolania akcji i bez
  drugiej prawdy o cooldownie - lokalna rezerwa słuzy tylko UX miedzy pullami.
- `src/Alarm112.Application/Services/OperationsBoardService.cs:131-178` (`/active-incidents` style demo)
  nie jest sciezka panelu; panel dyspozycji sesji korzysta wylacznie z `:250`.
