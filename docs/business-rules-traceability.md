# Mapowanie reguł biznesowych -> kod -> testy

| Reguła | Implementacja (walidator/serwis) | Testy |
|---|---|---|
| BR-SESSION-001 (route/body sessionId) | `src/Alarm112.Api/Endpoints/SessionEndpoints.cs` (walidacja requestu), `src/Alarm112.Contracts/SessionActionDto.cs` | `tests/Alarm112.Api.Tests/ValidationEndpointTests.cs` |
| BR-SESSION-002 (idempotencja akcji sesji) | `src/Alarm112.Application/Services/SessionService.cs` + cache | `tests/Alarm112.Api.Tests/SessionServiceTests.cs`, `tests/Alarm112.Api.Tests/SessionEndpointTests.cs` |
| BR-DISPATCH-001 (allowed action types) | `src/Alarm112.Contracts/DispatchActionDto.cs` + endpoint validation | `tests/Alarm112.Api.Tests/ValidationEndpointTests.cs`, `tests/Alarm112.Api.Tests/V26DispatchAndHubTests.cs` |
| BR-DISPATCH-002 (cooldown per session) | `src/Alarm112.Application/Services/DispatchActionService.cs` | `tests/Alarm112.Api.Tests/DispatchActionServiceTests.cs` |
| BR-DISPATCH-003 (idempotencja per session) | `src/Alarm112.Application/Services/DispatchActionService.cs` | `tests/Alarm112.Api.Tests/DispatchActionServiceTests.cs` |
| BR-BOT-001 (bot takeover) | `src/Alarm112.Application/Services/BotDirector.cs` | `tests/Alarm112.Api.Tests/BotDirectorTests.cs` |
| BR-BOT-002 (protection window po reconnect) | `src/Alarm112.Application/Services/BotDirector.cs` + cache key | `tests/Alarm112.Api.Tests/BotDirectorTests.cs` |
| BR-CONTENT-001 (content-driven) | `src/Alarm112.Application/Services/ContentValidationService.cs`, `src/Alarm112.Api/Endpoints/ContentEndpoints.cs` | `tests/Alarm112.Api.Tests/ContentValidationServiceTests.cs`, `tests/Alarm112.Api.Tests/ContentEndpointTests.cs` |
| BR-AUDIT-001 (brak cichych wyjątków) | `src/Alarm112.Application/Services/BotDirector.cs`, `src/Alarm112.Application/Services/BotTickHostedService.cs`, `src/Alarm112.Infrastructure/Persistence/PostgresSessionStore.cs`, `client-stride/Assets/Scripts/Runtime/Session/ShowcaseMissionFlowController.cs` | `PostgresSessionStoreTests` sprawdzają fail-closed DB, `BotTickHostedServiceTests` sprawdza utrzymanie procesu po błędzie store; testy regresji endpoint/serwis + review catch policy |

## Uwagi
- Ten plik jest źródłem „co pokrywa co” przy code review i planowaniu kolejnych iteracji.
- Każda nowa reguła w `docs/business-rules.md` powinna dostać wpis w tej tabeli oraz minimum 1 test negatywny.
