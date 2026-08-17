# Architecture Decision Records

Decyzje architektoniczne projektu „112: Centrum Alarmowe".  
Format: [MADR](https://adr.github.io/madr/) — Status | Kontekst | Decyzja | Konsekwencje.

| Nr | Tytuł | Status |
|----|-------|--------|
| [001](001-minimal-api-vs-controllers.md) | Minimal API zamiast Controllers | ✅ Zaakceptowany |
| [002](002-inmemory-fallback-for-dev.md) | InMemory fallback dla SessionStore w dev/test | ✅ Zaakceptowany |
| [003](003-redis-distributed-cache.md) | Redis jako distributed cache dla idempotentności i cooldownów | ✅ Zaakceptowany |
| [004](004-signalr-websocket-realtime.md) | SignalR WebSocket dla real-time synchronizacji sesji | ✅ Zaakceptowany |
| [005](005-dbup-migrations.md) | DbUp dla migracji schematu bazy danych | ✅ Zaakceptowany |
| [006](006-layered-architecture-boundaries.md) | Granice architektury warstwowej i modeli | ✅ Zaakceptowany |
| [007](007-validation-strategy.md) | Strategia walidacji transportowej i biznesowej | ✅ Zaakceptowany |
| [008](008-error-handling-policy.md) | Polityka obsługi wyjątków i błędów API | ✅ Zaakceptowany |
| [009](009-testing-strategy.md) | Strategia testowania reguł biznesowych | ✅ Zaakceptowany |
| [010](010-dto-mapping-policy.md) | Polityka mapowania DTO i normalizacji statusów | ✅ Zaakceptowany |
| [011](011-business-rules-location.md) | Lokalizacja reguł biznesowych w Application | ✅ Zaakceptowany |
| [012](012-logging-and-observability-policy.md) | Polityka logowania i obserwowalności | ✅ Zaakceptowany |

## Jak dodać nowe ADR

1. Utwórz plik `NNN-krotki-opis.md` (NNN = następny numer)
2. Użyj formatu: **Status** | **Kontekst** | **Decyzja** | **Uzasadnienie** | **Konsekwencje** | **Alternatywy odrzucone**
3. Dodaj wpis do tabeli powyżej
4. Commit razem z kodem, który implementuje tę decyzję
