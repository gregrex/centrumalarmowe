# Lobby: gotowość graczy i presence

Dokument opisuje mechanizm gotowości (`ReadyCheck`) i utrzymania obecności graczy w lobby coop,
wprowadzony w v82 po stronie API oraz w v83 i v84 po stronie klienta Stride. Status roli,
kod dołączania i start z botami opisuje `docs/implementation/60_COOP_LOBBY_REAL.md` (v79, v80).
Ten dokument opisuje wyłącznie to, co dołożyły wersje v82-v84.

## Serwer jako autorytet

- Stan `ReadyCheck` w `LobbyStatus` (`src/Alarm112.Contracts/LobbyStates.cs`) wchodzi, gdy w lobby są
  ludzie i wszyscy ludzie są gotowi. Stan `InMatch` jest nietykalny dla operacji lobby.
- Siedem nowych pól w kontraktach: `IsReady`, `IsConnected`, `LastSeenUtc` w `LobbyPlayerDto`
  (`src/Alarm112.Contracts/LobbyDtos.cs`) oraz `ReadyCount`, `NotReadyCount`, `AllHumansReady` w
  `LobbyDto`, plus flaga `IsReady` w `LobbyReadyRequestDto.cs`; `LobbyHeartbeatRequestDto.cs` rezerwuje
  miejsce na przyszłe dane diagnostyczne.
- `SetReadyAsync` w `src/Alarm112.Application/Services/LobbyService.cs` przyjmuje gotowość tylko człowieka;
  boty nigdy nie wchodzą do licznika. `HeartbeatAsync` odświeża `LastSeenUtc` i przywraca `IsConnected`.
- Sweep presence dzieje się pod tym samym `WithLobbyLockAsync` co mutacje rostera, więc gracz nie może
  zostać usunięty w trakcie sprawdzania gotowości.
- Okno presence konfiguruje `src/Alarm112.Application/Interfaces/LobbyPresenceOptions.cs`: 5..600 sekund,
  domyślnie `Lobby:ReconnectWindowSeconds` = 60 s, rejestracja w
  `src/Alarm112.Api/ServiceCollectionExtensions.cs:87`. Szeroki zakres służy testom i stagingowi;
  `docs/network/04_LOBBY_MATCHMAKING_AND_RECONNECT.md` opisuje okno reconnectu 30..90 s i domyślna 60 s
  mieści się w tym opisie.
- Trasy: `POST /api/v1/lobbies/{lobbyCode}/ready` i `POST /api/v1/lobbies/{lobbyCode}/heartbeat` w
  `src/Alarm112.Api/Endpoints/CoopLobbyEndpoints.cs`, obie pod `RequireRateLimiting("fixed")`.
  `Resolve(lobbyCode)` akceptuje identyfikator lobby albo kod sześcioznakowy.
- mapping błędów: `404 player_not_in_lobby` dla gotowości i serca wysłanych spoza rostera,
  `409 lobby_started` dla gotowości, serca i dołączenia po starcie, `409 lobby_busy` przy konkurencji o lock.

## Klient Stride

- Wszystkie requesty lobby idą przez kolejkę wątku gry w
  `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs`: `QueueLobbyRequest`,
  `ConcurrentQueue<LobbyDto?> _lobbySnapshots`, `ConcurrentQueue<CoopLobbyStartResultDto> _lobbyStarts`,
  flagi `IsCoopLobbyOpen` i `IsCoopLobbyBusy` oraz `event Action<LobbyDto?> OnLobbyChanged`.
- `TickCoopLobbyAsync` (`client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:338`) jest wołany
  w `Execute()` po `NextFrame`: rozgłasza snapshoty, dołącza gracza do sesji po starcie i pilnuje odświeżania.
- Progi odświeżania trzyma engine-free `client-stride/Alarm112.Game/Scripts/UI/CoopLobbyRefreshPolicy.cs`:
  `PollIntervalSeconds = 2.0` (linia 338) i `HeartbeatIntervalSeconds = 15.0` (linia 344). Serce jest
  rzadsze od pollingu i daje co najmniej trzy bicia w oknie reconnectu 60 s. Guard:
  `if (_network == null || !IsCoopLobbyOpen || IsCoopLobbyBusy) return;`, klucz `CoopLobbyCode ?? CoopLobbyId!`.
- Transport: `SetLobbyReadyAsync` i `HeartbeatLobbyAsync` w
  `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs` na ścieżkach względnych
  `lobbies/{kod}/ready` i `lobbies/{kod}/heartbeat` wobec bazy `/api/v1` (kanał kanoniczny z v77, v78).
- Wejścia dotyku i klawiatury: karty `LobbyCreateCard`, `LobbyReadyCard`, `LobbyStartCard`, `LobbyLeaveCard`
  oraz `LobbySlotPositionX(int)` w `client-stride/Alarm112.Game/Scripts/UI/UiScreenLayout.cs`; akcje
  `LobbyCreate`, `LobbyReady`, `LobbyStart`, `LobbyLeave` w `client-stride/Alarm112.Game/Scripts/UI/UiHitMap.cs`;
  klawisze `C` (utwórz), `G` (gotowy), `S` (start, tylko host) i `L` (opusć) w
  `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs`, aktywne poza `ActiveShift`.
- Baner lobby rysuje licznik `GOTOWI R/H` na zielono, gdy wszyscy ludzie są gotowi, pomarańczowo w pozostałych
  przypadkach, status `GOTOWY`/`CZEKA` pod slotem, CTA `GOTOWY`/`CZEKAJ`, `START` tylko dla hosta, `WYJSC`,
  skrót `SYNCHRONIZACJA` gdy w kolejce wątku gry leży request lobby oraz stopkę skrótów klawiszowych.
- Model `client-stride/Alarm112.Game/Scripts/UI/CoopLobbyModel.cs` projektuje gotowość na UI:
  `IsReadyCheck`, `ReadyCount`, `NotReadyCount`, `AllHumansReady`, `SelfIsReady`, `CanStart` także w `ReadyCheck`.

## Strażniki

- `tests/Alarm112.Api.Tests/CoopLobbyEndpointTests.cs` (25 faktów): gotowość gościa i hosta, liczniki
  gotowych i niegotowych, presence po sercu, sweep po skróconym oknie, `404 player_not_in_lobby`,
  `409 lobby_started` dla gotowości, serca i dołączenia po starcie, odrzucenie gotowości bota.
- `tests/Alarm112.Game.UI.Tests/CoopLobbyModelTests.cs` (21 faktów): projekcja slotów i aliasy ról, reconnect,
  transfer hosta, self sticky, `JoinCodeDisplay`, statusy PL, licznik gotowości w `ReadyCheck` z całym rosterem.
- `tests/Alarm112.Game.UI.Tests/CoopLobbyRefreshPolicyTests.cs` (4 fakty): progi pollingu i serca, brak requestów
  przy nieczynnym lobby, serce w oknie reconnectu.
- `tests/Alarm112.Game.UI.Tests/UiScreenLayoutTests.cs` (17 faktów): karty lobby mieszczą się w banerze i nie
  nachodzą na siebie, rząd slotów jest w banerze nad przyciskami, canvas pionowy i minimum palca dla celów.
- Baseline po v84: `dotnet test tests/Alarm112.Api.Tests -c Release` = 542/542,
  `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 465/465.

## Ograniczenia MVP

- Dołączenie kodem nie ma wejścia dotyku: kod join jest tylko wyświetlany w banerze,
  `RequestJoinCoopLobby` czeka na pole tekstowe w menu.
- Start lobby nie wymusza gotowości wszystkich graczy: host może wystartować z niegotowymi i botami.
- `InMemoryLobbyStore` - lobby nie przeżywa restartu API; trwałość jest poza MVP.
- Presence używa `TimeProvider.System`; wstrzykiwalny zegar będzie potrzebny przy testach integracyjnych
  rozkładu jazdy sesji.
- Gotowość nie jest zapisywana w sesji ani w raporcie - to stan lobby, nie rozgrywki.

## Powiązania dokumentacyjne

- `docs/network/04_LOBBY_MATCHMAKING_AND_RECONNECT.md` - wymagania lobby, matchmakingu i okna reconnectu 30..90 s.
- `docs/network/12_READYCHECK_HANDOFF_REJOIN_POSTROUND_SYNC.md` - ReadyCheck jako etap życia sesji (poza lobby).
- `docs/implementation/60_COOP_LOBBY_REAL.md` - lifecycle lobby, kod dołączania, start z botami (v79, v80).
- `docs/ui/30_ROLE_SELECTION_BOT_FILL_PREVIEW.md` - fallback do startera z botami, gdy lobby jest puste.
