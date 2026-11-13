# 60 — Realne lobby coop (backend + klient Stride)

Zrodlo prawdy dla cyklu lobby coop: utworzenie, dolaczenia kodem, reconnect, start z botami. Backend jest autorytetem stanu; klient tylko projektuje `LobbyDto` na cztery sloty rol (docs/ui/30).

## Przeplyw (seq)
1. Host: `POST /api/v1/lobbies` (`CreateCoopLobbyRequestDto`: `HostRole`, `HostDisplayName`, opcjonalny `HostPlayerId`) -> `LobbyDto` w stanie `WaitingForPlayers`, kod 6 znakow do udostepnienia telefonicznie.
2. Gosc: `POST /api/v1/lobbies/{lobbyCode}/join` (`JoinCoopLobbyRequestDto`: `PlayerId`, `DisplayName`, `Role`) -> odswiezony `LobbyDto`.
3. Podglad: `GET /api/v1/lobbies/{lobbyIdOrCode}` (QuickPlayEndpoints) — akceptuje id lub kod.
4. Start (wylacznie host): `POST /api/v1/lobbies/{lobbyCode}/start` -> `CoopLobbyStartResultDto` = `Lobby` w stanie `InMatch` + gotowy `Session` (roster = ludzie `IsReady=true` + boty `bot.<rola>` na wolne role, AGENTS.md pkt 8); klient laczy sie z sesja przez `JoinSessionAsync`.
5. Wyjscie: `DELETE /api/v1/lobbies/{lobbyId}/players/{playerId}` -> `LobbyDto` po rezygnacji.
Kanony sciezek: definicje tras sa `/api/lobbies/...`, a `ApiVersioningMiddleware` (docs/implementation/59_API_VERSIONING.md) przepisuje `/api/v1/...`; klienci bija wylacznie w `/api/v1/...` (straznik `tests/Alarm112.Api.Tests/ApiClientCanonicalChannelTests.cs`).

## Mapa bledow (HTTP)
- `lobby_not_found`, `player_not_in_lobby` -> 404.
- `role_taken`, `player_in_lobby`, `lobby_started`, `lobby_code_exhausted` -> 409.
- `host_required`, `lobby_empty` -> 400.
- `TimeoutException` (konkurencja o ten sam kod) -> 409 `lobby_busy`.
Rate limiting: `fixed` na POST/DELETE.

## Backend
- `src/Alarm112.Api/Endpoints/CoopLobbyEndpoints.cs` — trasy + mapowanie wyjatkow `LobbyDomainException` (`src/Alarm112.Application/Models/LobbyDomainException.cs`).
- `src/Alarm112.Application/Services/LobbyService.cs` (`ILobbyService`) — tworzenie/zakladanie kodu (unikowy, wyczerpanie -> `lobby_code_exhausted`), dolaczenia (zajeta role -> `role_taken`), transfer hosta po wyjsciu hosta, start (boty na wolne role, kod sesji 5 znakow, `coop-<guid>`), demo lobby `LOBBY-DEMO` / kod `112ABC` (roster legacy `role.*`).
- Trwalosc: `ILobbyStore` + `InMemoryLobbyStore` (singlelon). world-state lobby nie przezywa restartu API — swiadome uproszczenie MVP; sesja po `start` zywotnosc ma wlasna (docs/network/03).
- Kontrakty: `LobbyDto`, `LobbyPlayerDto`, `LobbyStates` (`WaitingForPlayers` | `InMatch`), `CreateCoopLobbyRequestDto`, `JoinCoopLobbyRequestDto`, `CoopLobbyStartResultDto` (`src/Alarm112.Contracts/`).

## Klient Stride
- `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs` — `CreateLobbyAsync`, `JoinLobbyAsync`, `GetLobbyAsync`, `StartLobbyAsync`, `LeaveLobbyAsync`; wszystkie przez `PostJsonAsync` na kanale `/api/v1`; blad HTTP -> `null` + `Log.Warning`.
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs` — `CoopLobby` (model), `CreateCoopLobbyAsync`, `JoinCoopLobbyAsync`, `RefreshCoopLobbyAsync`, `LeaveCoopLobbyAsync`, `StartCoopLobbyAsync` (start + wejscie do sesji); `PlayerDisplayName` serialyzowany w save (DataMember 25).
- `client-stride/Alarm112.Game/Scripts/UI/CoopLobbyModel.cs` — engine-free projekcja roster: sloty wg kolejnosci `RoleType.All`; stany `PlayerAssigned` (czlowiek polaczony), `ReconnectPending` (rozlaczony), `BotAssigned`, `Open`; `HumanCount`, `ReconnectCount`, `CanStart` (host + oczekiwanie), `JoinCodeDisplay` (kod 6 -> "ABC DEF"), `StatusText` PL; `Apply(null)` = `Clear`, self sticky gdy brak `selfPlayerId`.
- `client-stride/Alarm112.Game/Scripts/UI/RoleConstants.cs` — `TryNormalizeRole` (lustro `VerticalSliceFactory.NormalizeRole`: aliasy `role.operator`, `role.dispatcher`, `role.coordinator`, `role.crisis_officer`) i `BotProfileFor` (`BOT-OPER`, `BOT-DYSPO`, `BOT-OPS`, `BOT-KRYZ`).
- `client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs` — `ApplyCoopLobby(lobby, self)`: roster -> `_slots` (`RoleSlot`), `BotFillActive` przy botach, `SelectedRole` = pierwszy czlowiek w kanonicznej kolejnosci rol; `ApplyCoopLobby(null)` -> fallback starter (1 czlowiek + 3 boty, docs/ui/30).
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs` — baner lobby na `CoopSelect`: kod join, HOST/GOSC, cztery sloty (kolory: slot wolny / bot / gracz / reconnect), occupant = `WOLNE` | profil bota (+" OFF" gdy `BotFillEnabled=false`) | nick.

## Testy
- API: `tests/Alarm112.Api.Tests/CoopLobbyEndpointTests.cs` (15 faktow) — create/join/get/start/leave, bledy 400/404/409, transfer hosta, boty w sesji po starcie.
- UI: `tests/Alarm112.Game.UI.Tests/CoopLobbyModelTests.cs` (18 faktow) — projekcja slotow, aliasy rol, reconnect, host transfer, self sticky, `JoinCodeDisplay`, statusy PL, integracja `MenuFlowController.ApplyCoopLobby`.
- E2E: `tests/e2e/tests/api/lobby.spec.ts` — migracja na `/api/v1/lobbies`.
- Baseline 2026-11-12 (v80): `dotnet build Alarm112.sln -c Release` 0/0; `dotnet test tests/Alarm112.Api.Tests -c Release` 532/532; `dotnet test tests/Alarm112.Game.UI.Tests -c Release` 456/456; `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` 0/0.

## Swiadome ograniczenia MVP
- Brak odswiezania lobby na czas (client-side polling/SignalR topic lobby) — `RefreshCoopLobbyAsync` wywolywany recznie; punkt integracji live.
- Brak kicka gracza przez hosta i braku gotowosci (`IsReady` noszone, ale nieuzywane w UI lobby).
- `InMemoryLobbyStore` — utrata lobby przy restartzie API; sesja po starcie zyje wlasnym cyklem.
- Reconnect gracza w lobby widoczny jako stan slotu; odlaczenie po `InMatch` naleza do docs/network/03 (bot fallback), nie do lobby.