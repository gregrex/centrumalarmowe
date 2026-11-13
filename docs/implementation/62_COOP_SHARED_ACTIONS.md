# Wspolne akcje coop w trakcie dyzuru (klient Stride)

Dokument opisuje projekcje kolejki wspoldzielonych akcji na klienta Stride, wprowadzona w v85.
AGENTS.md mowi wprost: coop ma wymuszac wspolprace, nie duplikacje dzialan. Autorytet tego mechanizmu
jest po stronie serwera (v61 i wczesniej); v85 dokłada wyłącznie to, co widzi i czym steruje gracz na telefonie.

## Autorytet serwera (bez zmian w tej warstwie)

- `src/Alarm112.Application/Services/SharedActionCoordinator.cs:15` jest jedynym miejscem, ktoremu wolno
  rozstrzygac akcje wspoldzielona. Kody wynikow: `shared-action.pending`, `shared-action.resolved`, `shared-action.conflict`, `shared-action.expired`, `shared-action.role-not-required`
  (`src/Alarm112.Application/Services/SharedActionCoordinator.cs:30-34`).
- Trasy: `POST /api/sessions/{sessionId}/shared-actions`
  (`src/Alarm112.Api/Endpoints/SessionEndpoints.cs:252`) i
  `GET /api/sessions/{sessionId}/shared-actions`
  (`src/Alarm112.Api/Endpoints/SessionEndpoints.cs:276`).
- Kontrakty `SharedActionDto` i `SharedActionQueueDto` pozostaly nietkniete; klient wysyla te same pola co
  wczesniejsza implementacja serwerowa, wiec nie ma dwoch prawda o stanie akcji.
- `SharedActionCoordinator.SubmitAsync` (`src/Alarm112.Application/Services/SharedActionCoordinator.cs:62`)
  liczy zgody, `GetQueueAsync` (`:114`) zwraca kolejke, `CountAwaitingAckAsync` (`:157`) podglada liczbe
  oczekujacych. Termin waznosci liczony jest na serwerze (`:382`).

## Projekcja klienta

- NOWY, engine-free `client-stride/Alarm112.Game/Scripts/UI/CoopSharedActionModel.cs:1` trzyma stanu gry
  bez zaleznosci od Stride: `CoopSharedActionView` (`:17`) z `IsSelfInitiated`, `AwaitingSelfAck`,
  `IsOpen` (`:32`), `IsBotAssisted` (`:35`), `CanAck` (`:41`) i `CountdownText` (`:44`).
- `CoopSharedActionModel` (`:51`) ma stany `pending`, `resolved`, `conflict`, `expired` (`:54-57`),
  `TimeoutSeconds = 20` (`:60`) i liste dozwolonych typow (`:63`):
  `shared.escalate.major-incident`, `shared.reallocate.cross-district`, `shared.lock.high-priority-lane`.
- Liczniki modelu: `PendingCount`, `ResolvedCount`, `ConflictCount`, `ExpiredCount`, `AwaitingSelfAck`
  (`:85`), `OpenCount` (`:87`), `BotAssistedCount` (`:88`), `TeamworkResolved` (`:91`), `SoloResolved` (`:94`).
- Teksty statusu i wspolpracy: `StatusText` (`:97`) i `CooperationText` (`:110`). Model swiadomie nie
  uzywa diakrytykow, bo trafia do bitmapowego fontu HUD.

## Reguly no-go w kliencie

- `CanInitiate` (`client-stride/Alarm112.Game/Scripts/UI/CoopSharedActionModel.cs:177`) nie pozwala inicjowac
  drugiej akcji na ten sam incydent, gdy jedna jest otwarta: to jest dokladnie zakaz duplikacji dzialan.
- `CanAck` (`:183`) odrzuca potwierdzenie wlasnej akcji i akcji, ktora nie czeka na te role. Serwer i tak
  weryfikuje, ale klient nie wysyla bezsensownych requestow.
- `BuildRequest` (`:197`) canonicalizuje typ akcji z `AllowedActionTypes` i wstawia `TimeoutSeconds` klienta,
  `BuildAck` (`:238`) buduje wyłącznie potwierdzenie dla roli gracza. `PartnerRoles` (`:258`) mowi, ktore
  role partnera sa potrzebne do danej roli - to podstawa decyzji "kogo prosze o potwierdzenie".

## Kadencja odswiezania

- NOWY `client-stride/Alarm112.Game/Scripts/UI/CoopSharedActionRefreshPolicy.cs:10` rozdziela dwie kadencje:
  pull kolejki `PollIntervalSeconds = 4.0` (`:16`) i korekte po envelope `EnvelopeCorrectionSeconds = 0.5`
  (`:19`). `ShouldPoll` (`:21`) pyta tylko gdy runda zywotna, `NextIntervalSeconds` (`:25`) splyca interwal po
  envelope, `ClampInterval` (`:29`) trzyma wartosc w sanownym przedziale.
- 4 s to celowo wolniej niz 2 s lobby: w trakcie dyzuru nie chcemy zabierac czasu renderowi, a envelope
  serwerowy i tak przychodzi asynchronicznie, pull jest tylko uzupelnieniem po reconnectcie.

## Wejscie sieci, watek gry i reconnect

- `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs:242` `GetSharedActionQueueAsync` i
  `:271` `SubmitSharedActionAsync` to jedyne wejscia HTTP dla tej funkcji.
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:354` zaczyna sekcje wspoldzielonych
  akcji: kolejka watku gry `_sharedActionSnapshots` (`:360`), wlasnosc `SharedActions` (`:373`),
  `IsSharedActionBusy` (`:376`), `OnSharedActionsChanged` (`:379`), `RequestSharedAction` (`:382`),
  `AckSharedAction` (`:399`), `ApplySharedActionQueue` (`:416`), `QueueSharedActionSubmit` (`:423`),
  `QueueSharedActionPoll` (`:450`) i `TickSharedActions` (`:480`).
- `TickSharedActions()` jest wolane w `Execute()` bezposrednio po `TickCoopLobbyAsync`
  (`client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:138`). Caly stan mutuje sie w watku
  gry; requesty HTTP ida z kolejki, wiec zadna mutacja UI nie dzieje sie poza watkiem gry.
- Envelope `session.shared-action.pending`, `resolved`, `rejected`, `expired`
  (`client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:686-689`) ustawia flage natychmiastowej
  korekty, dzieki czemu HUD nie czeka pelnych 4 s na reakcje. Stan kolejki jest czyszczony przy
  `JoinSessionAsync`, wiec reconnect nie pokazuje akcji ze starej sesji.

## HUD

- `client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:83-98` ma `SharedActionsPending`,
  `SharedActionsAwaitingAck`, `SharedActionsVisible` i `SharedActionsText` z tekstami
  `WSPOLNA AKCJA: DO POTWIERDZENIA N` oraz `WSPOLNE AKCJE W TOKU: N`. `SetSharedActions` (`:93`) clampuje
  wartosci do zera i pilnuje, by liczba oczekujacych nie przekraczala liczby otwartych.
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:277` karmi licznik wartosciami `OpenCount` i
  `AwaitingSelfAck`; badge rysuje sie w `:626-628` pod `railTop + 604f`, pomaranczowy gdy gracz ma
  potwierdzic, cyjanowy gdy to inni czekaja.

## Strazniki testowe

- NOWY `tests/Alarm112.Game.UI.Tests/CoopSharedActionModelTests.cs` - 15 faktow: projekcja kolejki, liczniki,
  zakd duplikacji na ten sam incydent, zakaz ACK wlasnej akcji, canonicalizacja typu, ACK tylko dla roli
  partnera, teksty statusu i wspolpracy, bot assist oraz stany resolved / conflict / expired.
- NOWY `tests/Alarm112.Game.UI.Tests/CoopSharedActionRefreshPolicyTests.cs` - 5 faktow, w tym spojnosc
  kadencji z `CoopLobbyRefreshPolicy.PollIntervalSeconds` i zgody z `CoopSharedActionModel.TimeoutSeconds`.
- Rozszerzony `tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs` o 4 fakty: teksty badge, clamp ujemnych
  wartosci i clamp `awaitingAck` do `pending`.
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` dostal dwa nowe wpisy `Compile Include`.
- Straznik API `tests/Alarm112.Api.Tests/SharedActionEndpointTests.cs` zostal nietkniety - serwer byl
  poprawny wczesniej, v85 nie zmienial jego API.

## Ograniczenia MVP

- Brak kart dotyku do samej inicjacji i ACK: `UiHitMap` i `UiScreenLayout` nie maja jeszcze pol dla
  wspoldzielonych akcji. Gracz widzi kolejke i licznik, inicjacja idzie przez API sesji oraz testy.
- Brak testu SignalR na urzadzeniu: envelope testowany jest na poziomie menedzera sesji, nie na physical
  deviczie (to samo ograniczenie co w R4).
- Bot assist istnieje wyłącznie po stronie serwera; klient tylko pokazuje `BotAssistedCount` /
  `IsBotAssisted`, sam nigdy nie udaje zgody gracza.
- Brak widoku historii rozstrzygniec w HUD - liczniki `ResolvedCount`, `ConflictCount`, `ExpiredCount` sa
  policzone w modelu, ale nie rysowane.

## Powiazania dokumentacyjne

- `docs/gameplay/16_COOP_TEAMPLAY.md` opisuje sen sens wspoldzielonych akcji.
- `docs/network/08_*` (siec sesji) opisuje envelope i reconnect.
- `docs/ui/16_*` opisuje uklad HUD w pionie.
- `docs/implementation/61_LOBBY_READY_PRESENCE.md` (v82-v84) i
  `docs/implementation/60_COOP_LOBBY_REAL.md` (v79-v80) pokrywaja lobby, ten dokument pokrywa runde.
- `docs/PLAN-DOKONCZENIA-PROJEKTU.md` pozycja R2.10.
