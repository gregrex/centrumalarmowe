# Serwery i środowiska

## Lokalne
- API,
- DB,
- Redis,
- SignalR gateway,
- admin,
- test telemetry collector.

## QA/Staging
- pełny stack kontenerowy,
- separacja content bundle,
- testowe buildy klienta.

## Production
- API w kontenerach,
- session gateway,
- Redis,
- DB,
- storage dla bundles i telemetry export,
- panel admina,
- monitoring.

## Trwałość sesji i błędy infrastruktury
- `PostgresSessionStore` czyta i zapisuje snapshoty bez cache'u procesowego, aby węzły API nie widziały lokalnych/starych kopii i nie zgłaszały niezapisanego stanu jako trwałego.
- Błąd PostgreSQL podczas odczytu, zapisu, listowania lub usuwania propaguje się do żądania; warstwa API może zwrócić błąd serwera zamiast pomylić awarię bazy z brakiem sesji.
- Readiness sprawdza również dostęp do `session_snapshots` i kolumn używanych przez store, nie tylko możliwość połączenia z samą bazą.
- `GetOrAdd` serializuje tworzenie tego samego session ID blokadą advisory w PostgreSQL.
- `BotTickHostedService`, `SessionCleanupHostedService` i `SessionPresenceReaper` logują chwilowe problemy store/Redis i ponawiają w kolejnym cyklu; operacje klienta nie używają cache fallback dla produkcyjnego PostgreSQL.

## Retencja telemetryki
- Trwały ingest jest wyłączony, gdy `Telemetry:RetentionDays=0`; produkcyjny Compose czyta tę wartość z `TELEMETRY_RETENTION_DAYS` i domyślnie również ustawia `0`.
- Dodatnia liczba dni włącza ingest i natychmiastową, a następnie codzienną purgę rekordów starszych od cutoff. Czyszczenie obejmuje PostgreSQL i store in-memory; awaria purgi jest logowana i ponawiana w kolejnym cyklu.
- Test bazy PostgreSQL dla rekordu wygasłego, granicy cutoff i rekordu świeżego należy do `Alarm112.Api.IntegrationTests` i korzysta wyłącznie z izolowanej bazy `ALARM112_TEST_POSTGRES`.
- Konkretny produkcyjny okres retencji i politykę usuwania zatwierdza właściciel po przeglądzie prywatności.

## Porty konfigurowalne
- API_PORT
- ADMIN_PORT
- REDIS_PORT
- DB_PORT
- GATEWAY_PORT
- OTEL_PORT

## Kluczowe usługi
- auth/profile,
- gameplay session,
- content/liveops,
- analytics,
- notifications,
- bot inference / decision service.
