# 112: Centrum Alarmowe — v26

Gra mobilna coop w reżimie real-time dispatch/management. Backend, panel operacyjny, landing page, demo dashboard i pełny content pipeline.

---

## Zawartość repozytorium

| Katalog/Plik | Opis |
|---|---|
| `src/Alarm112.Api` | Minimal API + SignalR, auth, RBAC, health endpoints |
| `src/Alarm112.AdminWeb` | Landing page (`/`), dashboard gracza (`/app`), panel admina (`/admin`) |
| `src/Alarm112.Application` | Logika aplikacyjna — 35+ serwisów content-driven, telemetry, liveops i workflow |
| `src/Alarm112.Infrastructure` | `InMemorySessionStore` i `PostgresSessionStore`, Redis cache/locks |
| `client-stride/` | Klient gry: Blazor WebAssembly (`/game`), Windows desktop, Android mobile |
| `data/` | JSON bundles: config, content, reference, art, audio, ui |
| `tests/Alarm112.Api.Tests` | Testy xUnit jednostkowe i integracyjne |
| `tests/e2e` | Playwright — testy API i AdminWeb |
| `infra/docker-compose.yml` | Stack: API, AdminWeb, PostgreSQL 16, Redis 7 |
| `infra/docker-compose.prod.yml` | Samodzielny, utwardzony stack produkcyjny |
| `infra/docker-compose.proxy.yml` | Opcjonalny Caddy gateway z TLS |
| `db/schema/` | Migracje schematu SQL |
| `db/seeds/` | Pliki seed danych |
| `tools/` | Skrypty weryfikacyjne i smoke testy |

---

## Stan projektu

Status wydania to **HOLD** zgodnie z `docs/deployment/release-inputs.json`.
Gotowość do wdrożenia wymaga przejścia wymienionych tam bramek dla konkretnej wersji źródeł.
Projekt obejmuje m.in.:

- skrypty budowania i testowania, których wynik należy potwierdzić dla bieżącej wersji,
- API ma JWT auth, RBAC (4 role), CORS, rate limiting, security headers, health endpoints,
- akcje sesji są idempotentne po `CorrelationId` — retry nie emituje duplikatów przez SignalR,
- zoptymalizowany parser payloadów sesji i dyrektor botów AI,
- zrefaktoryzowany, modularny panel operacyjny i CMS w `Alarm112.AdminWeb`,
- AI fallback (BotDirector) przejmuje brakujące role i eskaluje/rozwiązuje incydenty,
- Docker stack automatycznie aplikuje migracje SQL przez serwis `migrate`,
- AdminWeb serwuje: landing page produktu, dashboard gracza i chroniony panel admina,
- AdminWeb ma przełączanie języka dla `pl`, `en`, `de`, `es`, `fr`, `cs`, `uk` oraz fallback do `en` dla pozostałych locale UE,
- API udostępnia także lokalizowane payloady UI/content przez `lang`, m.in. `/api/localization/ui`, `/api/home-hub/localized`, `/api/campaign-chapters/localized/demo`, `/api/mission-entry/localized/demo`, `/api/mission-briefing/localized/demo`, `/api/quickplay/bootstrap/localized`, `/api/showcase-mission/localized/demo`,
- grywalny klient Blazor WebAssembly zintegrowany bezpośrednio w kontenerze webowym pod `/game/`,
- output cache na statycznych endpointach (reference-data: 5 min, city-map: 1 min).

---

## Quick Start

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
.\tools\check-prerequisites.ps1
```

### Lokalnie

Domyślnie uruchamia API i AdminWeb z kodu źródłowego oraz używa pamięciowego session store.

```powershell
.\tools\run-local.ps1
.\tools\verify-running.ps1
```

Stop:

```powershell
.\tools\stop-local.ps1
```

### Docker

```powershell
.\tools\run-docker.ps1
.\tools\verify-running.ps1
```

Stop:

```powershell
.\tools\stop-docker.ps1
```

Punkty wejścia:

- `http://localhost:5080/swagger` — dokumentacja interaktywna API
- `http://localhost:5080/health/live` — liveness probe
- `http://localhost:5080/health/ready` — readiness probe
- `http://localhost:5081/` — landing page produktu
- `http://localhost:5081/app` — dashboard gracza demo
- `http://localhost:5081/game/` — grywalny klient webowy Blazor WASM
- `http://localhost:5081/ops` — pełnoekranowy webowy dashboard operacyjny
- `http://localhost:5081/admin` — panel administracyjny

### Baza lokalna

Migracje i seed demo są aplikowane przez API przy starcie, gdy ustawione jest `ConnectionStrings__Main`.
Aby uruchomić lokalne usługi i zastosować migracje oraz dane demo:

```powershell
.\tools\db-init.ps1
```

`tools/db-reset.ps1` służy do resetowania środowiska: usuwa lokalne wolumeny
Docker bazy danych i Redis, a następnie ponownie inicjalizuje bazę. Uruchamiaj go
wyłącznie, gdy te dane można usunąć; domyślnie wymaga potwierdzenia `RESET`.

Pełne instrukcje:

- `RUN_LOCAL.md`
- `RUN_DOCKER.md`
- `FIRST_RUN_CHECKLIST.md`
- `TROUBLESHOOTING.md`
- `ENV_REFERENCE.md`
- `STARTUP_AUDIT.md`

---

## Konta demo

### Panel admina

Uwierzytelnienie Basic Auth. Ustaw zmienne środowiskowe:

```powershell
$env:AdminAuth__Username = "admin"
$env:AdminAuth__Password = "AdminDemoPass_12345"
$env:ApiAuth__Jwt__SigningKey = "local-demo-signing-key-32-chars!!"
dotnet run --project src\Alarm112.AdminWeb
```

Lub w `infra/.env`:
```
ADMIN_USERNAME=admin
ADMIN_PASSWORD=AdminDemoPass_12345
JWT_SIGNING_KEY=local-demo-signing-key-32-chars!!
```

Otwórz `http://localhost:5081/admin` i zaloguj się: `admin / AdminDemoPass_12345`

### API — gracz (tryb deweloperski)

Endpoint `POST /auth/dev-token` dostępny tylko gdy `ASPNETCORE_ENVIRONMENT=Development`:

```powershell
$body = @{ subject = "demo-player"; role = "Dispatcher" } | ConvertTo-Json
Invoke-RestMethod -Method POST http://localhost:5080/auth/dev-token -ContentType "application/json" -Body $body
```

Dostępne role: `CallOperator`, `Dispatcher`, `OperationsCoordinator`, `CrisisOfficer`

---

## Zmienne środowiskowe

| Zmienna | Wymagana | Opis |
|---|---|---|
| `POSTGRES_PASSWORD` | Tak | Hasło PostgreSQL |
| `REDIS_PASSWORD` | Tak | Hasło Redis |
| `JWT_SIGNING_KEY` | Tak (prod) | Klucz podpisywania JWT, min. 32 znaki |
| `ADMIN_USERNAME` | Tak | Login panelu admina |
| `ADMIN_PASSWORD` | Tak | Hasło panelu admina, min. 12 znaków |
| `POSTGRES_DB` | Nie | Nazwa bazy (domyślnie: `alarm112`) |
| `POSTGRES_USER` | Nie | Użytkownik DB (domyślnie: `alarm112app`) |
| `REQUIRE_AUTH` | Nie | Wymuszenie JWT (domyślnie: `false` w dev) |
| `API_PORT` | Nie | Port API (domyślnie: `5080`) |
| `ADMIN_PORT` | Nie | Port AdminWeb (domyślnie: `5081`) |

Pełny przykład: `.env.example`. Pełny opis: `ENV_REFERENCE.md`.

---

## Kontrakt akcji sesji

- `SessionActionDto.SessionId` musi zgadzać się z `{sessionId}` w URL,
- `CorrelationId` — klucz idempotencji dla retry klienta/bota,
- Retry tej samej akcji z tym samym `CorrelationId` → `200 OK` z `duplicate=true`, bez duplikatu SignalR,
- Niepoprawna akcja biznesowa → `400` z opisem przyczyny.

---

## Architektura

```
Alarm112.Api (Minimal API + SignalR)
  └── Alarm112.Application (30 serwisów, interfejsy)
        └── Alarm112.Domain (enums: Role, Severity, Category, State)
  └── Alarm112.Infrastructure (session stores: InMemory, Postgres)
  └── Alarm112.Contracts (160+ DTO)

Alarm112.AdminWeb (serwer-side proxy + static files)
  └── Landing / UserDashboard / Dashboard (HTML templates)
```

---

## Dokumentacja

| Dokument | Opis |
|---|---|
| `docs/BUILD.md` | Budowanie i weryfikacja |
| `RUN_LOCAL.md` | Uruchomienie lokalne |
| `RUN_DOCKER.md` | Docker Compose |
| `FIRST_RUN_CHECKLIST.md` | Checklista pierwszego uruchomienia |
| `TROUBLESHOOTING.md` | Typowe błędy startowe i naprawy |
| `ENV_REFERENCE.md` | Pełna lista zmiennych środowiskowych |
| `STARTUP_AUDIT.md` | Raport audytu uruchomieniowego |
| `docs/DEPLOY.md` | Wdrożenie produkcyjne |
| `docs/QA_GUIDE.md` | Procedury QA |
| `docs/RBAC_v26.md` | Role i uprawnienia |
| `docs/PRODUCTION_CHECKLIST.md` | Checklista production-ready |
| `docs/00_AUDYT_STARTOWY.md` | Audyt startowy v26 |

---

## Ograniczenia obecnej wersji

- Klient webowy ma działający vertical slice w `client-stride/Alarm112.Web` (Blazor WASM: start sesji, autorytatywny snapshot, mapa, dispatch i SignalR z reconnectem); klient Stride mobilny pozostaje targetem preview wymagającym testów urządzeniowych,
- Brak zewnętrznego systemu kont end-user OAuth2 (rejestracja, login, profil gracza) — system operuje na JWT i wewnętrznych rolach.
- Brak trwałego systemu kont end-user (rejestracja, login, profil gracza),
- AdminWeb Basic Auth — odpowiedni dla demo i etapu beta, dla produkcji zalecany provider OAuth2.
- Trasy `/admin`, `/opis` i `/instrukcja` wymagają Basic Auth; dane wdrożeniowe są przechowywane lokalnie w ignorowanym pliku `haslo.md`.
