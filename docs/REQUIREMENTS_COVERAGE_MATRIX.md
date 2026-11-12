# Requirements Coverage Matrix — 112: Centrum Alarmowe

> Ostatni przegląd: 2026-08-31
> Wersja repo: aktualny vertical slice / demo produkcyjne
>
> Uwaga: starsze wpisy `MISSING` w tej macierzy pochodziły z audytu bazowego.
> Bieżący dowód stanu znajduje się w `docs/PROMPTY-AUDYT.md` i `docs/RAPORT-KONCOWY.md`.

## Legenda statusów
| Status | Opis |
|--------|------|
| ✅ DONE | Zaimplementowane i zweryfikowane |
| 🟡 PARTIAL | Zaimplementowane częściowo — szkielet / stub |
| ❌ MISSING | Brak implementacji |
| 🔲 OUT-OF-SCOPE | Celowo wykluczone z aktualnego zakresu (uzasadnienie w kolumnie Uwagi) |

---

## 1. Backend API (`src/Alarm112.Api`)

| Wymaganie | Backend | Status | Pliki / kod | Test | Uwagi |
|-----------|---------|--------|-------------|------|-------|
| Health endpoint | API | ✅ DONE | `Program.cs:/health` | smoke-v26 | wersja v26 |
| Swagger UI | API | ✅ DONE | `Program.cs` | brak | ok dla dev |
| Sesja demo (POST /api/sessions/demo) | API | ✅ DONE | `SessionService.cs` | brak | in-memory |
| Pobranie sesji (GET /api/sessions/{id}) | API | ✅ DONE | `SessionService.cs` | brak | in-memory |
| Akcja na sesji (POST /api/sessions/{id}/actions) | API | ✅ DONE | `SessionService.cs:ApplyActionAsync` | 264/264 | dispatch/escalate/resolve/coordinate/crisis_activate mutują snapshot lub alerty, idempotencja CorrelationId |
| SignalR: JoinSession | API | ✅ DONE | `SessionHub.cs` | brak | |
| SignalR: session.envelope push | API | ✅ DONE | `Program.cs` | brak | |
| Reference data | API | ✅ DONE | `ReferenceDataService.cs` | brak | |
| Theme pack / menu flow | API | ✅ DONE | `ThemePackService.cs` | brak | |
| Home hub / campaign overview | API | ✅ DONE | `HomeFlowService.cs` | brak | |
| Campaign chapters | API | ✅ DONE | `CampaignEntryService.cs` | brak | |
| Mission briefing | API | ✅ DONE | `MissionFlowService.cs` | brak | |
| Mission runtime | API | ✅ DONE | `MissionRuntimeService.cs` | brak | |
| Playable runtime map | API | ✅ DONE | `PlayableRuntimeService.cs` | brak | |
| Dispatcher loop | API | ✅ DONE | `PlayableRuntimeService.cs` | brak | |
| Recovery decision cards | API | ✅ DONE | `QuasiProductionDemoService.cs` | brak | |
| Post-round report | API | ✅ DONE | `MissionFlowService.cs` | brak | |
| City map | API | ✅ DONE | `CityMapService.cs` | brak | |
| Dispatch command | API | ✅ DONE | `CityMapService.cs` | brak | |
| Lobby create/get | API | ✅ DONE | `LobbyService.cs` | brak | |
| Quick play bootstrap/start | API | ✅ DONE | `QuickPlayService.cs` | brak | |
| Content validation | API | ✅ DONE | `ContentValidationService.cs`, `ContentValidationCatalog.cs` | 264/264 | katalog wymaganych plików i walidacja wszystkich JSON bundle |
| Admin scenario catalog | API | ✅ DONE | `AdminContentEndpoints.cs`, `AdminScenarioCatalogService.cs` | AdminScenarioCatalogTests | chroniony read-only odczyt, walidacja i revision `scenarios.catalog.json` |
| Admin scenario workflow | API | ✅ DONE | `AdminContentWorkflowService.cs`, `024_content_workflow.sql` | AdminContentWorkflowTests, ContentEndpointTests | trwałe wersje, walidacja, bramki Draft/Validation/Playtest/Approved i baseline Released |
| Admin scenario publish/rollback API | API | ✅ DONE | `AdminContentEndpoints.cs`, `PostgresAdminContentWorkflowStore.cs` | AdminContentWorkflowTests | publikacja tylko Approved, rollback tylko Archived, audyt operacji |
| Admin operations catalog | API | ✅ DONE | `AdminContentEndpoints.cs`, `AdminOperationsCatalogService.cs` | AdminOperationsCatalogTests | chroniony read-only odczyt i walidacja zdarzeń, akcji, ról i profili botów |
| Admin bot takeover | API | ✅ DONE | `AdminOperationsEndpoints.cs`, `SessionService.cs` | SessionEndpointTests | chroniona operacja disconnect roli, przejście do Recovery i aktywacja bota |
| Admin runtime telemetry | API | ✅ DONE | `AdminContentEndpoints.cs`, `AdminRuntimeTelemetryService.cs` | AdminRuntimeTelemetryTests | bounded aggregates z aktualnych snapshotów sesji; bez udawania historycznego BI |
| Telemetry event ingest/dashboard | API | ✅ DONE | `TelemetryEndpoints.cs`, `TelemetryService.cs`, `025_telemetry_liveops.sql` | TelemetryEndpointTests | zgoda użytkownika, trwały event log PostgreSQL, agregaty okna czasowego |
| LiveOps feedback API | API | ✅ DONE | `TelemetryEndpoints.cs`, `LiveOpsFeedbackService.cs`, `025_telemetry_liveops.sql` | TelemetryEndpointTests | create/list/update z severity, owner, rekomendacją i statusem |
| Real Android build endpoints | API | ✅ DONE | `RealAndroidBuildService.cs` | brak | |
| Near-final slice flow | API | ✅ DONE | `NearFinalSliceService.cs` | brak | |
| Showcase demo flow | API | ✅ DONE | `ShowcaseDemoService.cs` | brak | |
| Internal test pack | API | ✅ DONE | `InternalTestService.cs` | brak | |
| Final handoff | API | ✅ DONE | `FinalHandoffService.cs` | brak | |
| **CORS** | API | ✅ DONE | `Program.cs` | testy API | polityka środowiskowa |
| **Error handling middleware** | API | ✅ DONE | `Program.cs` | testy API | ProblemDetails |
| **Rate limiting** | API | ✅ DONE | `Program.cs` | testy security | fixed window |
| **Structured logging / correlation ID** | API | ✅ DONE | middleware | smoke/logi | |
| **Versioning API** | API | 🟡 PARTIAL | `Endpoints/`, `/api/v26/*` | 264/264 | starsze endpointy `/api/` współistnieją z wersjonowanymi ścieżkami |
| **Input validation** | API | ✅ DONE | kontrakty `DataAnnotations`, walidacja endpointów | 264/264 | walidacja transportowa i semantyczna |
| **Session state transition** | API | ✅ DONE | `SessionStateMachine.cs`, `POST /api/sessions/{id}/state` | SessionServiceTests | allow-lista przejść, zapis snapshotu i broadcast SignalR |

---

## 2. AI Boty (`IBotDirector` / `BotTickHostedService`)

| Wymaganie | Komponent | Status | Pliki / kod | Test | Uwagi |
|-----------|-----------|--------|-------------|------|-------|
| Bot fallback dla każdej roli | Application | ✅ DONE | `BotDirector.cs` | BotDirectorTests | strategie dla 4 ról i realne akcje sesji |
| BotTick hosted service | API | ✅ DONE | `BotTickHostedService.cs` | BotTickHostedServiceTests | cykl 2 s, leader lock 1,5 s, odporność na błąd store |
| Profil bota z JSON | Application | ✅ DONE | `BotDirector.cs` | BotDirectorTests | ładuje bot_profiles.json; `style`, `cooldownMs` i `riskTolerance` sterują akcjami |
| Pacing ról po cooldownie (`cooldownMs`) | Application | ✅ DONE | `BotDirector.cs:ApplyRoleCooldownAsync` | BotDirectorTests | klucz `bot:cooldown:{sessionId}:{role}`, per sesja i per rola, `0` wyłącza pacing |
| AI takeover po disconnectcie gracza | Application | ✅ DONE | `SessionService`, `SessionHub`, `IConnectionRegistry` | BotDirectorTests, SignalRHubTests | takeover, marker cache i okno ochronne po reconnect |
| Bot wykonuje realne akcje na sesji | Application | ✅ DONE | `BotDirector.cs:ExecuteBotTickAsync` | BotDirectorTests | akcje przechodzą przez `SessionService.ApplyActionAsync` |

---

## 3. Session State Machine

| Wymaganie | Komponent | Status | Pliki / kod | Test | Uwagi |
|-----------|-----------|--------|-------------|------|-------|
| Stany: Draft→Lobby→Countdown→Active→Recovery→Summary→Archived | Domain | ✅ DONE | `SessionState.cs`, `SessionStateMachine.cs` | SessionServiceTests | centralna allow-lista przejść i endpoint mutacji |
| Idempotentne akcje (CorrelationId) | API | ✅ DONE | `SessionService.cs` | testy sesji | Redis/in-memory deduplication |
| RealtimeEnvelopeDto push po akcji | API | ✅ DONE | `Program.cs` | brak | |
| Heartbeat SignalR | API | ✅ DONE | `SessionHub.cs` | brak | |
| Reconnect / takeover | API | ✅ DONE | `SessionHub.cs`, `SessionService.cs` | SignalRHubTests, SessionServiceTests | role wracają do gracza, bot oddaje sterowanie |

---

## 4. Panel Admina (`src/Alarm112.AdminWeb`)

| Wymaganie | Komponent | Status | Pliki / kod | Test | Uwagi |
|-----------|-----------|--------|-------------|------|-------|
| Health endpoint | AdminWeb | ✅ DONE | `Program.cs` | brak | |
| Dashboard | AdminWeb | ✅ DONE | `Program.cs`, `Dashboard.html` | AdminDashboardEndpointTests | sesje, content, incydenty, jednostki, boty, flags, legal, ads |
| Zarządzanie scenariuszami | AdminWeb | ✅ DONE | `Dashboard.html`, `admin.js`, workflow proxy | AdminContentWorkflowTests, E2E | edytor JSON, Draft, bramki review, publish i rollback; bez zapisu do pliku źródłowego |
| Event catalog | AdminWeb | 🟡 PARTIAL | `AdminOperationsCatalogService.cs`, `AdminContentEndpoints.cs`, `admin.js` | AdminOperationsCatalogTests, E2E | odczyt i walidacja typów zdarzeń/akcji; brak edytora i publikacji |
| Zarządzanie rolami/botami | AdminWeb | 🟡 PARTIAL | `AdminOperationsCatalogService.cs`, `admin.js` | AdminOperationsCatalogTests, E2E | odczyt ról i profili botów; brak edycji polityk |
| Telemetry | AdminWeb | ✅ DONE | `telemetry-dashboard-proxy`, `admin.js`, `Dashboard.html` | TelemetryEndpointTests, E2E | runtime + trwałe agregaty ostatnich 24 h; zewnętrzne BI/tracing poza MVP |
| Zarządzanie sesjami | AdminWeb | ✅ DONE | `AdminOperationsEndpoints.cs`, `sessions-proxy`, `session-end-proxy` | SessionEndpointTests, E2E | stronicowane listowanie, filtr stanu, kontrolowane zakończenie do `Summary` i bot takeover |
| Liveops | AdminWeb | ✅ DONE | `liveops-feedback-proxy`, `admin.js`, `Dashboard.html` | TelemetryEndpointTests, E2E | kolejka feedbacku buildów z P0–P3, ownerem, akcją i statusem; bez scheduler'a release |
| Autentykacja admina | AdminWeb | ✅ DONE | `Program.cs` | AdminDashboardEndpointTests | Basic Auth dla `/admin` i ścieżek operacyjnych |

---

## 5. Klient Stride

| Wymaganie | Komponent | Status | Pliki / kod | Test | Uwagi |
|-----------|-----------|--------|-------------|------|-------|
| Splash screen | Stride/Menu | 🟡 PARTIAL | `Menu/` (29 plików) | brak | szkielety |
| Main menu / home hub | Stride/Menu | 🟡 PARTIAL | `Menu/` | brak | |
| Lobby / wybór trybu | Stride/Lobby | 🟡 PARTIAL | `Lobby/` (3 pliki) | brak | |
| Wybór roli | Stride/Session | 🟡 PARTIAL | `Session/` (24 pliki) | brak | |
| Briefing scenariusza | Stride/Session | 🟡 PARTIAL | `Session/` | brak | |
| Ekran główny miasta (mapa) | Stride/Map | 🟡 PARTIAL | `Map/` (13 pliki) | brak | |
| Panel zgłoszeń (operator HUD) | Stride/UI/Huds | 🟡 PARTIAL | `UI/Huds/` (4 pliki) | brak | |
| Panel dyspozycji (dispatcher HUD) | Stride/UI/Huds | 🟡 PARTIAL | `UI/Huds/` | brak | |
| Panel aktywnych zdarzeń | Stride/UI | 🟡 PARTIAL | `UI/` | brak | |
| Raport końca zmiany | Stride/UI/Reports | 🟡 PARTIAL | `UI/Reports/` (7 pliki) | brak | |
| AI boty w Stride | Stride/Bots | 🟡 PARTIAL | `Bots/` (4 pliki) | brak | |
| Networking / SignalR | Stride/Networking | 🟡 PARTIAL | `SessionNetworkClient.cs`, `GameSessionManager.cs` | client-contract-check, build Stride | SignalR, JoinSession/ClaimRole, reconnect i envelope są spięte; brak testu na fizycznym urządzeniu |
| Coop | Stride/Coop | 🟡 PARTIAL | `Coop/` (1 plik) | brak | minimalny |
| Quick play | Stride/QuickPlay | 🟡 PARTIAL | `QuickPlay/` (2 pliki) | brak | |

---

## 6. Infrastruktura

| Wymaganie | Komponent | Status | Pliki / kod | Test | Uwagi |
|-----------|-----------|--------|-------------|------|-------|
| Docker Compose (api, admin, db, redis) | infra | ✅ DONE | `docker-compose.yml` | brak | |
| Porty z .env | infra | ✅ DONE | `.env.example`, `docker-compose.yml` | brak | |
| Dockerfile API | API | ✅ DONE | `src/Alarm112.Api/Dockerfile` | brak | |
| Dockerfile AdminWeb | AdminWeb | ✅ DONE | `src/Alarm112.AdminWeb/Dockerfile` | brak | |
| Healthchecks w docker-compose | infra | ✅ DONE | `infra/docker-compose.yml` | verify-running | |
| Wolumeny dla bazy danych | infra | ✅ DONE | `infra/docker-compose.yml` | compose | |
| DB migracje | db | ✅ DONE | `db/schema/001_init.sql...025` | verify-running, PostgreSQL journal | 024 dodaje CMS, 025 trwały event log telemetrii i feedback LiveOps |
| Redis jako store | infra | 🟡 PARTIAL | `RedisDistributedCacheService`, `RedisDistributedLockService` | smoke Docker | Redis obsługuje cache/lock/backplane; trwały snapshot sesji jest w PostgreSQL |
| Caddy reverse proxy | infra | ✅ DONE | `deploy/ovh/Caddyfile.project.caddy` | public smoke | shared `gbcom_proxy` |

---

## 7. Content Pipeline

| Wymaganie | Komponent | Status | Pliki | Test | Uwagi |
|-----------|-----------|--------|-------|------|-------|
| JSON bundles content-driven | data | ✅ DONE | `data/content/*.json` | content-verify.ps1 | |
| Reference data bundles | data | ✅ DONE | `data/reference/*.json` | smoke | |
| Content validation endpoint | API | ✅ DONE | `ContentValidationService.cs`, `ContentValidationCatalog.cs` | 264/264 | sprawdza wymagane katalogi/pliki i wszystkie JSON-y |
| Content verify script | tools | ✅ DONE | `tools/content-verify.ps1` | — | |

---

## 8. Testy

| Wymaganie | Komponent | Status | Pliki | Wynik | Uwagi |
|-----------|-----------|--------|-------|-------|-------|
| Smoke testy per wersja | tools | ✅ DONE | `tools/smoke-v*.ps1`, `.sh` | PASS | sprawdzają build, endpointy, content, demo i dispatch |
| API integration tests | tests | ✅ DONE | `tests/Alarm112.Api.Tests` | 274/274 | endpointy sesji, bezpieczeństwa, reklam, prawne, SMTP, Relay, katalogi, telemetryka i CMS workflow |
| E2E Playwright (web) | tests | ✅ DONE | `tests/e2e` | 124/124 | API + AdminWeb + klient `/game/`; Chromium w lokalnym Dockerze |
| E2E Appium (mobile) | tests | ❌ MISSING | — | — | brak; OUT-OF-SCOPE v26 |
| Unit tests | tests | ✅ DONE | `tests/Alarm112.Api.Tests` | 274/274 | testy domenowych serwisów, adapterów, telemetryki, workflow CMS i operacji sesji |
| verify.ps1 (real build+test) | tools | ✅ DONE | `tools/verify.ps1` | 274/274 | restore/build/test/content/smoke; `RESULT: ALL GATES PASS` |
| verify.sh (real build+test) | tools | ✅ DONE | `tools/verify.sh` | — | odpowiednik bash |
| docker-verify.ps1 | tools | ✅ DONE | `tools/docker-verify.ps1` | Docker smoke | build/up, sesja+dispatch, telemetria/LiveOps, AdminWeb i bezpieczne down bez kasowania wolumenu |

---

## 9. Role i uprawnienia

| Wymaganie | Komponent | Status | Pliki | Uwagi |
|-----------|-----------|--------|-------|-------|
| 4 role (CallOperator, Dispatcher, OperationsCoordinator, CrisisOfficer) | Domain | ✅ DONE | `RoleType.cs` | |
| Role-based HUD | Stride | 🟡 PARTIAL | `UI/Huds/` | |
| Autentykacja API | API | 🟡 PARTIAL | `Program.cs`, JWT Bearer | testy security | mechanizm i polityki są gotowe, wymaganie pozostaje opcjonalne per środowisko |

---

## 10. Bezpieczeństwo

| Wymaganie | Status | Uwagi |
|-----------|--------|-------|
| CORS | ✅ DONE | konfiguracja środowiskowa |
| Rate limiting | ✅ DONE | fixed window |
| Input sanitization | ✅ DONE | DataAnnotations + walidacja kontraktów |
| Sekrety w user-secrets | 🟡 PARTIAL | .env.example istnieje, bez secrets w repo |
| HTTPS | ✅ DONE | Caddy + publiczne domeny |

---

## Podsumowanie statystyk

| Kategoria | DONE | PARTIAL | MISSING |
|-----------|------|---------|---------|
| Backend API (endpoints) | 41 | 1 | 0 |
| AI Boty | 5 | 0 | 0 |
| Session State | 5 | 0 | 0 |
| Admin Web | 6 | 3 | 0 |
| Stride Client | 0 | 14 | 0 |
| Infrastruktura | 8 | 1 | 0 |
| Content Pipeline | 4 | 0 | 0 |
| Testy | 6 | 1 | 1 |
| Role/Uprawnienia | 1 | 2 | 0 |
| Bezpieczeństwo | 4 | 1 | 0 |
| **RAZEM** | **77** | **23** | **3** |
