# 112: Centrum Alarmowe — v26

Gra mobilna coop w reżimie real-time dispatch/management. Backend, panel operacyjny, landing page, demo dashboard i pełny content pipeline.

---

## Zawartość repozytorium

| Katalog/Plik | Opis |
|---|---|
| `src/Alarm112.Api` | Minimal API + SignalR, auth, RBAC, health endpoints |
| `src/Alarm112.AdminWeb` | Landing page (`/`), dashboard gracza (`/app`), panel admina (`/admin`) |
| `src/Alarm112.Application` | Logika aplikacyjna — 28 serwisów content-driven |
| `src/Alarm112.Infrastructure` | `InMemorySessionStore` i `PostgresSessionStore` |
| `data/` | JSON bundles: config, content, reference, art, audio, ui |
| `tests/Alarm112.Api.Tests` | 155 testów xUnit (unit + integracyjne) |
| `tests/e2e` | Playwright — testy API i AdminWeb |
| `infra/docker-compose.yml` | Stack: API, AdminWeb, PostgreSQL 16, Redis 7 |
| `infra/docker-compose.proxy.yml` | Opcjonalny Caddy gateway z TLS |
| `db/schema/` | 21 migracji SQL |
| `db/seeds/` | 24 pliki seed danych |
| `tools/` | Skrypty weryfikacyjne i smoke testy |

---

## Stan projektu

Projekt jest w stanie **showcase / demo-ready backend pack v26** z production-minded hardeningiem:

- build i 155 testów przechodzą (0 błędów, 0 ostrzeżeń),
- API ma JWT auth, RBAC (4 role), CORS, rate limiting, security headers, health endpoints,
- akcje sesji są idempotentne po `CorrelationId` — retry nie emituje duplikatów przez SignalR,
- AI fallback (BotDirector) przejmuje brakujące role i eskaluje/rozwiązuje incydenty,
- Docker stack automatycznie aplikuje migracje SQL przez serwis `migrate`,
- AdminWeb serwuje: landing page produktu, dashboard gracza i chroniony panel admina,
- output cache na statycznych endpointach (reference-data: 5 min, city-map: 1 min).

---

## Szybki start — lokalnie

```powershell
dotnet build Alarm112.sln
dotnet test Alarm112.sln
dotnet run --project src\Alarm112.Api
```

Endpointy API:
- `http://localhost:5080/swagger` — dokumentacja interaktywna
- `http://localhost:5080/health/live` — liveness probe
- `http://localhost:5080/health/ready` — readiness probe

### Pełna weryfikacja lokalna

```powershell
.\tools\verify.ps1
```

---

## Szybki start — Docker

```powershell
Copy-Item infra\.env.example infra\.env
# Uzupełnij wartości w infra\.env (patrz sekcja Zmienne środowiskowe)
docker compose -f infra\docker-compose.yml up -d --build
```

Punkty wejścia:
- `http://localhost:5081/` — landing page produktu
- `http://localhost:5081/app` — dashboard gracza (demo)
- `http://localhost:5081/admin` — panel administracyjny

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

Pełny przykład: `infra/.env.example`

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
  └── Alarm112.Application (28 serwisów, interfejsy)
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
| `docs/RUN_LOCAL.md` | Uruchomienie lokalne |
| `docs/RUN_DOCKER.md` | Docker Compose |
| `docs/DEPLOY.md` | Wdrożenie produkcyjne |
| `docs/QA_GUIDE.md` | Procedury QA |
| `docs/RBAC_v26.md` | Role i uprawnienia |
| `docs/PRODUCTION_CHECKLIST.md` | Checklista production-ready |
| `docs/00_AUDYT_STARTOWY.md` | Audyt startowy v26 |

---

## Ograniczenia obecnej wersji

- Klient Unity nie jest jeszcze kompletny produkcyjnie (scaffold + HUD controllers),
- Brak zewnętrznego systemu kont end-user OAuth2 (rejestracja, login, profil gracza) — system operuje na JWT i wewnętrznych rolach.
yjnie (scaffold + HUD controllers),
- Brak trwałego systemu kont end-user (rejestracja, login, profil gracza),
- AdminWeb Basic Auth — odpowiedni dla demo i etapu beta, dla produkcji zalecany provider OAuth2.
