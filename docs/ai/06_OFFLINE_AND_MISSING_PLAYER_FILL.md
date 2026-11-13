# Offline and missing player fill

## Scenariusze
- gracz nie dołączył do lobby,
- gracz wyszedł w trakcie,
- gracz ma wysoki ping,
- gracz AFK,
- pełny mecz botów do testu.

## Reguły przejęcia
1. Rola pusta przy starcie dostaje bota z profilu scenariusza.
2. Rola opuszczona w trakcie dostaje takeover po krótkim grace period.
3. Po powrocie gracza bot oddaje kontrolę w bezpiecznym punkcie.
4. Bot zostawia audit trail swoich działań.
5. Jeśli bez gracza jest co najmniej połowa ról (minimum 2 role), director przełącza sesję w stabilizację.

Implementacja (v54, `BotDirector.IsStabilizationMode`):
- Próg: `offlineRoles >= 2 && offlineRoles*2 >= totalRoles`; pojedyncze rozłączenie zostaje przy zwykłym takeoverze.
- W trybie stabilizacji CrisisBot podnosi próg aktywacji procedur o 1 i przy ≥3 rolach botowymi emituje marker `coordinate(signal='stabilization_hold')` zamiast eskalacyjnego alertu high_bot_backfill_alert.
- Stabilizacja jest behawioralna: bot nie zmienia `State` ani `Roles` (por. `BOT_POLICIES.md` §6); marker trafia do logu audytu `IBotActionLog`.
- Testy: `tests/Alarm112.Api.Tests/BotDirectorTests.cs` (sekcja stabilizacji: ludzka większość / bot-majority / podwyższony próg).

Implementacja klienta (v86, `client-stride/Alarm112.Game/Scripts/Session/BotFillTracker.cs`):
- Klient nie decyduje o przejęciu: projekcja rosteru z `GET /api/v1/sessions/{id}` (`RoleSlotDto.HasBot`) i audytu z `GET /api/v1/bot-activity/{id}`.
- Próg wskazany w rule 5 jest lustrzanym odbiciem progu serwera: `_expectedRoleCount > 0 && fills >= 2 && fills*2 >= expected` (`BotFillTracker.cs:70-71`) odpowiada `offlineRoles >= 2 && offlineRoles*2 >= totalRoles` (`BotDirector.cs:121-128`).
- Badge `BOTY n/total` z powodem i licznikiem akcji AI rysuje `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:664-668`; model i tłumaczenie powodu są w `client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:102-163`.
- Kadencja odświeżania: `client-stride/Alarm112.Game/Scripts/UI/BotFillRefreshPolicy.cs` (pull 6 s, korekta 0,5 s po envelope `session.player.disconnected` / `session.player.joined` / `session.snapshot.delta`).
- Strażniki: `tests/Alarm112.Game.UI.Tests/BotFillTrackerTests.cs` (15) i `tests/Alarm112.Game.UI.Tests/BotFillRefreshPolicyTests.cs` (5). Pełny opis: `docs/implementation/63_BOT_FILL_CLIENT.md`.
## Minimalny UX
- widoczny badge BOT,
- tooltip dlaczego bot przejął rolę,
- historia działań bota,
- opcja odzyskania roli przez gracza.
