# 66. Panel zgloszen operatora w kliencie Stride (v89, R2.14)

> Autorytet: `src/Alarm112.Application/Services/OperationsBoardService.cs:187 GetOperatorIntakeFromSessionAsync`
> (projekcja migawki zgloszen sesji) oraz `src/Alarm112.Application/Services/SessionService.cs:340 ApplyEscalation`
> (idempotentnosc po `CorrelationId`, autoryzacja roli, bramka stanu sesji, skutek na snapshocie).
> Klient uklada kolejnosc kart, trzyma selekcje i lokalny sekundnik miedzy pullami; nie decyduje
> o stanie incydentu, nie nalicza punktow i nie wymysla deadline'ow.

## Podzial prawdy
- Serwer rozstrzyga idempotentnosc: `session:idem:{sessionId}:{correlationId}`
  (`src/Alarm112.Application/Services/SessionService.cs:145`), a powtorka zwraca ten sam wynik z
  `Duplicate = true` (`:148`, `:157`). Drut `escalate` jest mapowany w `ApplyActionAsync` (`:188`),
  `ApplyEscalation` odrzuca brak `incidentId` w payloadzie (`:346`) i powtorna eskalacje (`:357).
- Klient projektuje: `client-stride/Alarm112.Game/Scripts/UI/OperatorIntakePanelModel.cs:127 Apply`
  (rail, selekcje, sekundnik, skutki) oraz `client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:416 SetIntake`
  (teksty i clampy licznikow).
- Render `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:964 DrawIntakePanel` nie ma wlasnych
  progow, wlasnej kolejnosci ani wlasnej walidacji - bierze wiersze i statusy z modelu HUD.
- Serwer NIE odlicza i NIE ma reguly deadline:
  `EscalationCountdownSeconds: cardState == "active" ? 120 : null`
  (`src/Alarm112.Application/Services/OperationsBoardService.cs:223`) to stale seed do UX, nie termin
  wygasniecia zgloszenia. Zgloszenie po "wygasnieciu" dalej zyje w sesji, dopuki akcji nie rozstrzygnie serwer.
- `src/Alarm112.Api/Endpoints/HudEndpoints.cs:87` (`/api/operator-intake/demo`) pozostaje demo-stubem;
  sciezka panelu to `:96` (`/api/operator-intake/{sessionId}`), kanon `/api/v1/*` rejestrowany w `:129`.

## Model selekcji (engine-free)
- Karta: `IntakeCard` (`OperatorIntakePanelModel.cs:47`). Capy: `MaxVisibleCards = 3` (`:62`), HUD rysuje
  `ShiftHudModel.IntakeRowLimit = 3` (`ShiftHudModel.cs:470`), nadwyzka zostaje w licznikach.
- `Apply` (`:127`) odrzuca karty z pustym identyfikatorem, przycina tekst, sortuje ranga stanu (`:496`:
  `escalated` 0 -> `fail` 1 -> `active` 2 -> pozostale 3), nastepnie ranga wagi (`:504`: `critical` -> `low`),
  potem seedem sekundnika (`:491`) i identyfikatorem `OrdinalIgnoreCase`; na koncu `Take(cap)`, gdzie
  `cap = Math.Clamp(state.MaxVisibleCards, 1, 3)` (`:134`) - serwer nie przeskoczy progu mobilnego.
- Selekcje: `SelectCard` (`:211`), `SelectAction(wireCode)` (`:223`), `SelectAction(kind)` (`:225`),
  `CycleCard` (`:237`). `IndexOfCard` (`:474`) porownuje bez przycinania i `OrdinalIgnoreCase`, wiec
  ` u1 ` jest odrzucone - identycznie jak na serwerze.
- `BuildRequest` (`:299`) sklada `SessionActionDto` tylko dla rol z `AllowedActorRoles = ["CallOperator"]`
  (`:34`); `IsSafeSessionId` (`:521`) przepuszcza wytacznie ASCII alfanumeryczne oraz `-` i `_` (spacje
  odpadaja), `actorId` do 64 znakow, payload do 1024 znakow, a `CorrelationId` to Guid "N" (32 znaki),
  dzieki czemu retry HTTP jest idempotentne po stronie serwera.
- Walidacja przed POST: `ValidationMessage` (`:272`) i `CanSubmit` (`:269`) mowia, czego brakuje, w
  kolejnosci: brak karty -> karta `escalated` -> zla rola -> brak akcji. Nie dubluje decyzji serwera.
- `ApplyResult` (`:350`) projektuje kod wyniku (`Classify` `:421`: `duplicate` pierwszy, potem `ok`,
  `already_escalated`, `already_resolved`, `incident_not_found`, `session_state`, `invalid_payload`, `rejected`)
  i stala etykieta HUD (`OutcomeFallback` `:462`): ZGLOSZENIE ESKALOWANE, ZGLOSZENIE JUZ ESKALOWANE,
  ZGLOSZENIE ZAMKNIETE, ZGLOSZENIE SPOZA SESJI, SESJA NIE PRZYJMUJE AKCJI, AKCJA ODRZUCONA,
  AKCJA JUZ PRZETWORZONA. Surowy tekst serwera nigdy nie trafia na ekran (patrz `Straznicy`).
- Tylko `Success && !Duplicate` zdejmuje lokalny sekundnik ze wskazanej karty (`:370-375`).
- `Reset` (`:379`) zeruje rail, selekcje i sekundnik - nowe dolaczenie do sesji nie dziedziczy stanu gracza.

## Stan karty i lokalny sekundnik
- Rezerwa miedzy pullami: slowniki `_localCountdownSeconds` i `_localCountdownOwnCards`; seed bierze sie
  z `CountdownSeedSeconds`, a gdy serwer nie podal wartosci - z `DefaultCountdownSeconds = 120` (`:67`).
  Sekundnik startuje wytacznie dla karty `active` z podanym countdownem (`HasLocalCountdown` `:487`).
- `Tick` (`:191`) zdejmuj 1 s niezaleznie od parametru `nowUtc` (zegar sesji nie jest autorytetem),
  przy wartosci <= 0 usuwa wpis ze slownika.
- `CountdownSeconds` (`:257`) zwraca wartosc lokalna albo `Math.Max(0, seed)`: po wygasnieciu lokalnym
  HUD wrocic do seedu z przewodu, a nie pokaze ujemnego lub zerowego "terminu".
- Sekundnik NIE odpala zadnej akcji, NIE kasuje karty i NIE wysyla requestu - to wylacznie wskaznik UX.
- PULL nadpisuje seed stanu serwera; karta, ktora wyszla ze stanu `active` (`escalated`, `fail`), gubi sekundnik.

## Siec i kadencja
- GET `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs:397 GetOperatorIntakeAsync`
  (`{base}/operator-intake/{id}`, timeout 8 s) karmi rail; rejestr trasy:
  `src/Alarm112.Api/Endpoints/HudEndpoints.cs:96`, kanon `/api/v1/*` widoczny w `:129`.
- POST `SessionNetworkClient.cs:426 SubmitSessionActionAsync` (`sessions/{id}/actions`, rejestr:
  `src/Alarm112.Api/Endpoints/SessionEndpoints.cs:152`) niesie ten sam `CorrelationId` przy retransmisji.
  Endpoint: walidacja DTO (`:164-172`), zgodnosc `sessionId` z trasa (`:174-180`), autoryzacja roli
  (`:182`), odmowa jako 400 z cialem `SessionActionResultDto` (`:187-188`) - klient czyta rowniez 400
  jako odpowiedz dla gracza (`:438`), a nie blad transportu. Envelope `session.snapshot.delta`
  (`:191-197`) leci tylko dla wyniku nie-powtorzonego.
- Kadencja `client-stride/Alarm112.Game/Scripts/UI/OperatorIntakeRefreshPolicy.cs`: pull 7,0 s (`:15`),
  korekta 0,5 s po envelope (`:18`), `ShouldPoll` (`:20`), `NextIntervalSeconds` (`:24`), `ClampInterval` (`:28`).
  Kolejnosc tempa w sesji: kolejka wspolnych akcji 4 s < status dyspozytora 5 s < audyt botow 6 s <
  migawka operatora 7 s.
- Watek gry: `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:693 _intake`,
  `IntakeActorId` (`:699`), kolejki `_intakeStates` / `_intakeResults` (`:701-702`), licznik
  `_intakePending` (`:703`), `ApplyOperatorIntake` (`:711`), `ApplyIntakeResult` (`:718`),
  `RequestIntakeAction` (`:728`), `QueueIntakePoll` (`:765`), `TickIntake` (`:794`) wolane w `Execute()`
  (`:141`); reset w `JoinSessionAsync` (`:184-186`). Envelope `session.snapshot.delta` (`:1081`)
  podnosi takze `_intakePullNow` (`:1091`, obok botow `:1089` i dyspozytora `:1090`), wiec skutek
  eskalacji widac u wszystkich klientow szybciej niz po pelnym pullu.

## HUD i wejscia
- Model HUD: `ShiftHudModel.cs:355-384` pola panelu, `IntakeVisible` (`:387`) = sa karty z sesji,
  `IntakeSummaryText` (`:389`) liczy `n KARTY  n AKTYWNE  ESKALACJE|BEZ ESKALACJI`, `IntakeDetailText`
  (`:400`) mowi, czego brakuje (outcome -> SELEKCJA KOMPLETNA - WYSYLAJ -> ZGLOSZENIA PO TERMINIE ->
  WYBIERZ ZGLOSZENIE -> WYBIERZ AKCJE); `SetIntake` (`:416`) clampuje liczniki do przedzialu `0..IntakeRailCards`,
  tnie wiersze/meta/stany/wagi do `IntakeRowLimit` (`:470`) i traktuje `null` jako reset;
  rekord `ShiftIntakeSnapshot` (`:549`) ma 15 pol.
- Render: `StrideHudRenderSystem.cs:323 SyncIntakeFromSession` (cialo `:804`) karmi HUD jedna prawda z
  modelu panelu; `DrawIntakePanel` (`:964`, wolane w `DrawActiveShift` `:1083`) rysuje podsumowanie
  (`:974`), wiersze kart (`:985-999`), karte akcji (`:1002-1006`), pas detalu (`:1008`) i karte
  wysylki (`:1011-1017`); akcenty stanu `IntakeStateAccent` (`:1020`) i wagi `IntakePriorityAccent` (`:1030`).
- Wejscia sa dwoiste i w jednej tablicy akcji: klawisze `J` karta, `E` eskaluj, `T` wysylaj
  (`:238-249`); dotyk dokladnie te same `UiAction.IntakePickCard` / `IntakePickAction` / `IntakeSend`
  (`:1400-1415`) generowane z hit mapy (`:1464-1473). `SubmitIntakeSelection` (`:847`) gra
  `SfxCueTable.DispatchConfirm` / `DispatchReject` (`:858-862`), wiec gracz slyszy odmowe walidacji,
  zanim serwer zdazy odpowiedziec.
- Layout `client-stride/Alarm112.Game/Scripts/UI/UiScreenLayout.cs:244-294`: panel stoi na lewym railu
  ActiveShift (`ActiveShiftLeftRailWidth` `:241` = clamp `0,20 * DesignWidth` do 220-330 px), inset 16 px
  (`:247`), offset panelu 700 px pod gornym paskiem (`:255`, `:263`), 3 sloty (`:248`) o rozstawie
  120 px (`:249`), karta 108 px (`:250`), karta akcji 64 px (`:251`), wysylka 96 px (`:252`);
  `IntakeCardRowY` (`:266`), `IntakeActionY` (`:269`), `IntakeSendY` (`:275`). Destynacje:
  `IntakeCardRow` (`:280`), `IntakeActionCard` (`:290`), `IntakeSendCard` (`:293`) z identyfikatorami
  `intake-card-{i}`, `intake-action`, `intake-send`; kartacz wyzej nie koliduje z railem zdarzen, a
  dolny kraniec wysylki (`IntakeSendY + 96` = 1400) zostaje w pionie `DesignHeight = 1800` i spelnia
  `ViewportScaleModel.MinTouchTargetPx = 96` dla kart o penej wysokosci.

## Straznicy
- NOWE `tests/Alarm112.Game.UI.Tests/OperatorIntakePanelModelTests.cs` - 27 faktow plus 8 wariantow
  `InlineData` (35 przypadkow): sort stanu i wagi w granicach capa, clamp capa (`0` -> 3, `1` -> 1),
  liczniki licza rail a nie frame serwera, trim identyfikatorow, pull nie resetuje lokalnego sekundnika,
  karta poza `active` gubi sekundnik, `Tick` i `CountdownSeconds` po wygasnieciu, `CycleCard`,
  walidacja brakow w kolejnosci, `BuildRequest` (odrzucenie identyfikatorow sesji z regexa DTO, blank/64+
  `actorId`, rol nieoperatora, selekcji niekompletnej; `kind` nadpisuje akcje, `CorrelationId` 32 znaki),
  projektowanie etykiet serwera (w tym `NeverLeaksRawServerText`) i reset.
- NOWE `tests/Alarm112.Game.UI.Tests/OperatorIntakeRefreshPolicyTests.cs` - 5 faktow: pull tylko w
  dolaczonej sesji (7,0 s), korekta 0,5 s, clamp dodatni, spojnosc tempa z pozostalymi policy,
  stabilnosc progu korekty.
- `tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs` - 4 nowe fakty `SetIntake_*` (razem 45): `null`
  czysci rail i wrocic do tekstu oczekiwania, clampy licznikow do raila, ciecie wierszy do 3,
  podsumowanie i detal zgodne z frame'em serwera.
- `tests/Alarm112.Game.UI.Tests/UiScreenLayoutTests.cs` - 2 nowe fakty (razem 21): rail zgloszen ukladany
  bez kolizji (karty -> akcja -> detal -> wysylka) i w pionie kanwy; payloady destynacji niosa
  identyfikatory kart i kod `escalate`, a identyfikatory celow sa stabilne per slot.
- `tests/Alarm112.Api.Tests` bez zmian (544 faktow): kontrakt GET/POST `operator-intake` i `actions`
  jest zgluszony w testach sesji z v87 i wczesniej; v89 nie dotykal warstwy `src/**`.

## Punkty integracji i ograniczenia MVP
- Serwer nie odlicza czasu i nie ma reguly "karta po terminie" - seed 120 s jest statyczny
  (`OperationsBoardService.cs:223`), a lokalny sekundnik sluzy wytacznie UX miedzy pullami. Pezny
  deadline eskalacji wymaga decyzji serwera (nowa regula w `SessionService`), nie klienta.
- `RequiresSharedAction` (`:224`, prawda dla incydentow `critical`) nie blokuje na tym etapie panelu
  zgloszen: wspolna akcja zycie wlasnym torem (kolejka 4 s). Sprzezenie "krytyczne zgloszenie wymusza
  akcje wspolna" to przyszly zakres, nie MVP intake.
- Tagowanie i filtry kategorii ZROBIONE w v90: slownik `data/config/incident_categories.json`
  (82 linie, osiem kategorii, tylko `Other` jako `isDefault`), normalizacja w
  `OperationsBoardService.cs:120` i `:235`, opcje filtra `CategoryOptions` w `:140` i `:263`,
  etykieta `CategoryLabel` w karcie `OperatorIntakeCardDto` (`OperatorIntakeStateDto.cs:48`);
  eskalacja stempluje klucz kanoniczny (`SessionService.cs:367-369`, `:375`), a filtr kategorii dziala
  w `OperatorIntakePanelModel.cs:536`, `:549` i `:580-633`; szczegoly w
  `docs/implementation/67_OPERATOR_INTAKE_CATEGORY_FILTERS.md`.
- Uproszczenia projekcji serwera pozostaja: `AssignedUnitId` zawsze `null` (`:225`), `OverallState`
  liczony z kart (`:228-231`), `EmptyCount` zlicza stany `empty` (`:237`).
- Brak testu SignalR i pulli migawki na fizycznym urzadzeniu - walidacja desktopowa (build Debug,
  646 testow UI, 586 testow API).
