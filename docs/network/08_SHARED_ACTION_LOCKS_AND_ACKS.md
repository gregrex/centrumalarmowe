# Shared action locks i acknowledgements

## Założenie
Shared action nie może być przypadkowo wykonana dwa razy.

## Reguły sieciowe
- każda akcja ma `sharedActionId`,
- pierwszy request zakłada lock logiczny,
- ACK ma `role`, `accepted`, `isBot`,
- po quorum akcja emituje envelope `session.shared-action.resolved`.

## Bezpieczne uproszczenie MVP
- w bazowym MVP lock byl in-memory; od v51 nad cala kolejka per sesja czuwa dodatkowo IDistributedLockService (klucz sharedactions:{sessionId})
- rozproszony lock kolejki: ZROBIONE w v51; pozostaje opcjonalny fallback InMemory dla single-node/dev/test
- retry tylko idempotentne,
- brak optimistic merge dla dwóch sprzecznych shared actions na tym samym incydencie.


## Status implementacji (v49, aktualizacja v50 i v51)
- Zaimplementowane (v51): src/Alarm112.Application/Services/SharedActionCoordinator.cs jest bezstanowy - caly stan kolejki zycia mieszka w ISharedActionStateStore (InMemorySharedActionStateStore dla dev/test/single-node, RedisSharedActionStateStore gdy Redis:Url/REDIS_URL), a kazda mutacja per sesja jest serializowana semaforem lokalnym plus opcjonalnym IDistributedLockService (klucz sharedactions:{sessionId}, TTL 10 s, czas czekania 5 s). Endpointy POST i GET /api/sessions/{sessionId}/shared-actions (src/Alarm112.Api/Endpoints/SessionEndpoints.cs) sa teraz async: SubmitAsync/GetQueueAsync/CountAwaitingAckAsync.
- Stany wpisu: `pending`, `resolved`, `conflict`, `expired`. Kody wynikowe: `shared-action.pending`, `shared-action.resolved`, `shared-action.conflict`, `shared-action.expired`, `shared-action.role-not-required`.
- Envelope API doborane do kodu: `session.shared-action.resolved`, `session.shared-action.rejected` (conflict oraz role-not-required), `session.shared-action.expired`, `session.shared-action.pending`. ACK nosi `role`, `accepted`, `isBot` oraz `duplicate` (retry idempotentny nie zaklada drugiego locka).
- Progi: timeout 20 s, limit gorny 45 s liczone z requesta, retencja zamknietych wpisow 120 s. Sweep leniwy (przy submitcie i odczycie) - brak hosta tla, więc `expired` nie jest emitowane samoczynnie.
- Konflikt MVP: inny `pending` na tym samym `incidentId` => `conflict`, bez optimistic merge (zgodnie z założeniem tego dokumentu).
- Risk gate bota w wariancie MVP to whitelist typow akcji + kody `bot-assist.blocked.risk-profile`, `bot-assist.blocked.role-online`, `bot-assist.role-offline`, `bot-assist.role-empty`. Właściwa risk tolerance z profilu (`data/config/bot_profiles.json`, pole prywatne w `src/Alarm112.Application/Services/BotDirector.cs`) pozostaje follow-upem.
- Timeline trafia do `SharedActionQueueDto.Timeline` (GET kolejki), nie do `CityMapService.GetTimelineAsync` (pozostaje stub).
- Multi-node kolejki shared actions: ZROBIONE w v51. Stan w Rediszie przez ISharedActionStateStore, mutacje pod rozproszonym lockiem sharedactions:{sessionId}; gdy brak Redis:Url/REDIS_URL fallback InMemory (single-node). Rejestracja DI: src/Alarm112.Api/ServiceCollectionExtensions.cs:104-108.
- Dowod multi-node (v51): dwuwezlowe testy jednostkowe tests/Alarm112.Api.Tests/SharedActionCoordinatorMultiNodeTests.cs (4: widocznosc submit A->B, resolve z acka na B, idempotentny retry, konflikt) na wspoldzielonym InMemorySharedActionStateStore + InMemoryDistributedLockService; dwuwezlowy test integracyjny tests/Alarm112.Api.IntegrationTests/RedisSharedActionMultiNodeIntegrationTests.cs (4) na prawdziwym Rediszie, uruchamiany w CI (serwis redis:7-alpine, brama srodowiskowa ALARM112_TEST_REDIS, job postgres-integration).
- Powiazany element multi-node w v50: `src/Alarm112.Api/Services/RoundStateBroadcastHostedService.cs` nadaje `round.state` pod leader-lockiem `IDistributedLockService` (klucz `roundstate:leader`, TTL 2 s przy intervalu 3 s), aby wiele wezlow nie duplikowalo tych samych sygnaly. Sam lock kolejki shared actions jest od v51 rozproszony per sesja (patrz wyzej) - nie jest to juz uproszczenie MVP.
