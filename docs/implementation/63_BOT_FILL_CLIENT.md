# 63. Uzupełnienie botów w kliencie Stride (v86, R2.11)

> Status: DONE lokalnie (v86, sesja 77). Autorytetem pozostaje serwer; klient tylko projektuje jego decyzje na HUD.
> Dokumenty powiązane: `docs/ai/06_OFFLINE_AND_MISSING_PLAYER_FILL.md`, `docs/implementation/62_COOP_SHARED_ACTIONS.md`, `docs/implementation/BOT_POLICIES.md`.

## Reguła podziału prawdy
- Serwer decyduje, **kiedy** bot przejmuje rolę: `src/Alarm112.Application/Services/BotDirector.cs` plus `SessionPresenceReaper` (grace period, AFK, wysoki ping).
- Klient nie tworzy drugiej prawdy: nie uruchamia własnego timera przejęcia i nie zgaduje powodu. Bierze roster z `GET /api/v1/sessions/{id}` oraz audyt z `GET /api/v1/bot-activity/{id}`.
- `client-stride/Alarm112.Game/Scripts/Session/BotFillTracker.cs` jest projekcją: stan `Roles` z snapshotu sesji źródłem, `RoleSlotDto.HasBot` mówi, że rolę trzyma bot.

## Próg stabilizacji (parity z serwerem)
- Serwer: `BotDirector.cs:121-128` — `offlineRoles >= 2 && offlineRoles*2 >= totalRoles`.
- Klient: `BotFillTracker.cs:70-71` — `_expectedRoleCount > 0 && _fills.Count >= 2 && _fills.Count*2 >= _expectedRoleCount`.
- Świadomie `>=`, nie `>`: przy czterech rolach i dwóch botach sesja jest w stabilizacji po obu stronach. Wersja z `>` rozjeżdżała się dokładnie przy parzystym podziale, więc badge HUD przeczyłby logice bota.
- Klient poznaje `expectedRoleCount` z rosteru (`ApplyRoleSlots` bierze go z liczby slotów), więc reconnect nie potrzebuje osobnego wołania konfiguracyjnego.

## Kadencja odświeżania
- `client-stride/Alarm112.Game/Scripts/UI/BotFillRefreshPolicy.cs`: `PollIntervalSeconds = 6.0`, `EnvelopeCorrectionSeconds = 0.5`, `ShouldPoll(elapsed, roundActive)`, `NextIntervalSeconds`, `ClampInterval`.
- 6 s a nie 4 s (shared actions) ani 2 s (lobby): roster i audyt bota nie są ścieżką decyzji gracza, a każde odświeżenie to dwa żądania HTTP w trakcie aktywnego dyżuru.
- Envelope `session.player.disconnected`, `session.player.joined` i `session.snapshot.delta` ustawiają `Interlocked.Exchange(ref _botFillPullNow, 1)`, więc korekta badge przychodzi w oknie 0,5 s, a nie po pełnej kadencji.

## Przepływ danych
1. Wątek renderu: `StrideHudRenderSystem.cs:278` woła `SyncBotFillFromSession()` (`:285`) w `SyncCityPressure()`, guard `if (_session is null)` oraz `controlled == 0` zeruje badge.
2. Wątek gry: `GameSessionManager.Execute()` (`:139`) woła `TickBotFills()` (`:581`), który najpierw opróżnia kolejki `_botRosterSnapshots` i `_botActivitySnapshots` (`:515-516`), potem decyduje o kolejnym pullu.
3. Sieć: `QueueBotFillPoll` (`:548`) zgłasza `_botFillPending`, robi oba GET-y i wrzuca odpowiedzi do kolejek; aplikacja stanu dzieje się **wyłącznie** w wątku gry.
4. Model HUD: `ShiftHudModel.SetBotFill` (`:129`) z clampem `Controlled` do `[0, BotTotalRoles]` i tłumaczeniem powodu `ReasonLabel` (`:155`).
5. Rysowanie: `StrideHudRenderSystem.cs:664-668` — badge pod `railTop + 636f` (pomarańczowy `ColOrange` dla stabilizacji, `ColGreen` dla zwykłego uzupełnienia), linia detalu pod `railTop + 666f` w `ColMuted`.

## Teksty HUD
- Badge: `BOTY 2/4  •  STABILIZACJA DYŻURU` albo `BOTY 1/4  •  AI UZUPEŁNIA ZESPÓŁ`.
- Detal: `dispatcher: gracz odłączony  •  AKCJE AI: 7  •  OSTATNIA: unit.dispatch`. Powody: `wakat`, `gracz odłączony`, `gracz AFK`, `wysokie opóżnienie`, `test ręczny`; nieznany klucz daje neutralne `uzupełnienie składu`.
- Diakrytyki w tekstach są dopuszczalne, bo bitmapowy font klienta obsługuje zakres użyty w `ShiftHudModel.cs`; model pozostaje engine-free i jest testowany bez Stride.

## Audyt i historia
- `HistoryCapPerRole = 50` (`BotFillTracker.cs:43`) — limit na rolę, nie na sesję, żeby długi dyżur nie rósł w nieskończoność.
- `MergeServerHistory` (`:165`) jest idempotentne: ten sam `BotActionLogEntry` z dwóch pulli nie podwaja licznika, a pusty `Reason` daje `Summary = null` zamiast pustego ciagu w UI.
- `Reset` (`:231`) przy `JoinSessionAsync` (`GameSessionManager.cs:174-176`) czyści przejęcia i audyt, ale zostawia próg ról; reconnect nie pokaże botów ze starej sesji.

## Strażniki
- `tests/Alarm112.Game.UI.Tests/BotFillTrackerTests.cs` (15 faktów) — projekcja rosteru na przejęcia, zwalnianie roli przez gracza, zachowanie powodu przy odświeżeniu, licznik ról z rosteru, idempotentność audytu i cap, `Reset`, wybór najnowszej akcji i najnowszego przejęcia między rolami, zgodność progu stabilizacji.
- `tests/Alarm112.Game.UI.Tests/BotFillRefreshPolicyTests.cs` (5 faktów) — kadencja tylko w aktywnej rundzie, korekta po envelope, clamp, spoistość z progiem trackera.
- `tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs` (31 faktów, w tym 4 nowe) — teksty badge i detalu, clampy, fallback etykiety, ukrycie badge przy `null`.
- Build `client-stride/Alarm112.Windows/Alarm112.Windows.csproj` jest jedynym straznikiem `Scripts/Network/**` i `Alarm112.Windows/**`, bo testy UI ich nie kompilują. To dokładnie wykryło dwa błędy w v86: literal interpolacji zapisany apostrofem zamiast cudzysłowu w `SessionNetworkClient.cs:295` i `:322` (CS1056, CS1012) oraz błędny diakrytyk w etykiecie `HighPing` w `ShiftHudModel.cs:160`.

## Ograniczenia MVP (świadome)
- Brak osobnego ekranu historii bota: audyt jest policzony (`BotActionEntries`) i skrócony do najnowszej akcji, a szczegóły zostają w `IBotActionLog` po stronie serwera.
- Brak kart dotyku do odzyskania roli: gracz odzyskuje rolę przez dołączenie do sesji, gest `ODZYSKAJ ROLĘ` nie ma jeszcze miejsca w `UiHitMap` i `UiScreenLayout`.
- Brak testu SignalR i pulli rosteru na fizycznym urządzeniu (wspólny bloker z R4), więc zachowanie envelope na realnym łączu nie jest zmierzone.
- `Afk` i `HighPing` klasyfikuje serwer; klient nie ma własnego pomiaru pingu w tym torze.
