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
| Lobby create/join/start/leave/ready/heartbeat (real coop) | API | ✅ DONE (v79, v82) | `CoopLobbyEndpoints.cs`, `LobbyService.cs`, `InMemoryLobbyStore.cs`, `LobbyStates.cs`, `LobbyPresenceOptions.cs` | CoopLobbyEndpointTests (25) | kanon `/api/v1/lobbies`, start z botami na wolne role, stan `ReadyCheck`, heartbeat i sweep presence 5..600 s (default 60 s), MVP in-memory |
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
| **Versioning API** | API | ✅ DONE | `Middleware/ApiVersioningMiddleware.cs`, `Services/ApiVersionUsageTracker.cs`, `Services/ApiVersionUsageReportHostedService.cs` | `ApiVersioningTests` (17 faktów), `ApiClientCanonicalChannelTests` (19 faktów) | kanał kanoniczny `/api/v1/<zasób>` (rewrite na trasę wewnętrzną `/api/<zasób>`), aliasy `/api/v26/<zasób>` i `/api/<zasób>` z `Deprecation`/`Sunset`/`Link`, nieznana wersja = 400 `application/problem+json`; fizyczne usunięcie aliasów = decyzja właściciela po oknie logów `Uzycie sciezek API`; w v78 caly wlasny ruch HTTP (klient Stride, AdminWeb, narzedzia, specy e2e) jest na kanonie `/api/v1/<zasób>`, a powrót do aliasów blokuje straznik kanalu |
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
| Event catalog | AdminWeb | ✅ DONE | `AdminOperationsCatalogService.cs`, `ContentBundleSchemaRules.cs`, `AdminContentEndpoints.cs`, `admin.js` | AdminOperationsCatalogTests, AdminContentBundleWorkflowTests, E2E | odczyt, edytor encji `events` i `actions` z walidacją schematu, Draft, bramki workflow, publish i rollback; priorytet Released nad plikiem |
| Zarządzanie rolami/botami | AdminWeb | ✅ DONE | `AdminOperationsCatalogService.cs`, `ContentBundleSchemaRules.cs`, `admin.js` | AdminOperationsCatalogTests, AdminContentBundleWorkflowTests, E2E | edycja polityk botów (`bots`) przez CMS z walidacją i publikacją; `roles.json` celowo read-only (id ról twardo w kodzie); hot-reload polityk bota w runtime = DONE (R2.4) |
| Edytor misji | AdminWeb | ✅ DONE | `ContentBundleSchemaRules.cs`, `AdminContentWorkflowService.cs`, `admin.js` | AdminContentBundleWorkflowTests, E2E | edycja encji `missions` (`mission.showcase.master.json`) z walidacją `difficulty`, `recommendedRoles` i timeline (`atSeconds` rosnąco); Draft, bramki workflow, publish i rollback; wpływ tylko na odczyt CMS (runtime czyta plik) |
| Telemetry | AdminWeb | ✅ DONE | `telemetry-dashboard-proxy`, `admin.js`, `Dashboard.html` | TelemetryEndpointTests, E2E | runtime + trwałe agregaty ostatnich 24 h; zewnętrzne BI/tracing poza MVP |
| Zarządzanie sesjami | AdminWeb | ✅ DONE | `AdminOperationsEndpoints.cs`, `sessions-proxy`, `session-end-proxy` | SessionEndpointTests, E2E | stronicowane listowanie, filtr stanu, kontrolowane zakończenie do `Summary` i bot takeover |
| Liveops | AdminWeb | ✅ DONE | `liveops-feedback-proxy`, `admin.js`, `Dashboard.html` | TelemetryEndpointTests, E2E | kolejka feedbacku buildów z P0–P3, ownerem, akcją i statusem; bez scheduler'a release |
| Autentykacja admina | AdminWeb | ✅ DONE | `Program.cs` | AdminDashboardEndpointTests | Basic Auth dla `/admin` i ścieżek operacyjnych |

---

## 5. Klient Stride

| Wymaganie | Komponent | Status | Pliki / kod | Test | Uwagi |
|-----------|-----------|--------|-------------|------|-------|
| Splash screen | Stride/Menu | ✅ DONE (v96) | `client-stride/Alarm112.Game/Scripts/UI/SplashScreenModel.cs` | 7 faktow SplashScreenModelTests | overlay MenuOverlay.Splash na Home; MVP bez live-statusu backendu |
| Main menu / home hub | Stride/Menu | ✅ DONE (v97) | `Menu/` | brak | |
| Lobby / wybór trybu | Stride/Lobby | ✅ DONE (v80, v83, v84) | `UI/CoopLobbyModel.cs`, `UI/CoopLobbyRefreshPolicy.cs`, `UI/UiScreenLayout.cs`, `UI/UiHitMap.cs`, `Network/SessionNetworkClient.cs`, `Session/GameSessionManager.cs`, `StrideHudRenderSystem.cs` | CoopLobbyModelTests (21), UiScreenLayoutTests (17), CoopLobbyRefreshPolicyTests (4) | zywy roster w watku gry (kolejka requestów + `OnLobbyChanged`), polling 2 s i serce 15 s, licznik `GOTOWI R/H`, karty dotyku i klawisze `C G S L`, start hosta z botami; MVP bez pola tekstowego na kod join |
| Wybór roli | Stride/Session | ✅ DONE (v93) | `UI/RoleSelectionPreview.cs`, `UI/MenuFlowController.cs`, `UI/UiScreenLayout.cs`, `UI/RoleHudLayout.cs`, `StrideHudRenderSystem.cs` | RoleSelectionPreviewTests (14) | QuickPlay prowadzi przez wybór roli; solo = gracz CallOperator + trzy boty (autorytet `VerticalSliceFactory.NormalizeRole` nietknięty); tap na chipie = zmiana obsady lokalnego gracza + bot-fill, nie fałszywe przejęcie roli serwera; MVP bez trudności/rekomendacji/bonusu/ryzyka/weak-spotów/częstotliwości jako stub (`docs/implementation/68_QUICKPLAY_ROLE_SELECTION_BOT_FILL_PREVIEW.md`) |
| Briefing scenariusza | Stride/Session | ✅ DONE (v94) | `UI/ScenarioBriefModel.cs`, `UI/MenuFlowController.cs`, `Windows/StrideHudRenderSystem.cs` | ScenarioBriefModelTests (10) | autorytetem jest `MissionFlowService.GetMissionBriefingAsync` (`src/Alarm112.Application/Services/MissionFlowService.cs`) z contentu `data/content/mission-briefing.v1.json` przez `GET /api/mission-briefing/localized/demo` (`src/Alarm112.Api/Endpoints/LocalizedContentEndpoints.cs`); klient projektuje te same fakty pionowym ekranem `DrawBriefing` (naglowek + chip trudnosci, hero, cele glowne/uboczne, ryzyka, zespol + jednostki, hotspoty, rail prelegenta, CTA START DYZURU); MVP swiadomie bez transportu briefu w `SessionNetworkClient` (punkt integracji), bez arta tla i portretu (`docs/implementation/69_MISSION_BRIEFING_PROJECTION.md`) |
| Ekran główny miasta (mapa) | Stride/Map | ✅ DONE (v95) | `UI/RuntimeMapPresentation.cs`, `UI/MapMarkerSelection.cs`, `UI/LiveRouteRenderer.cs`, `Session/GameSessionManager.cs`, `StrideHudRenderSystem.cs` | RuntimeMapPresentationTests (22), MapMarkerSelectionTests (16) | piny/trasy wylacznie z `GET /city-map` + `GET /api/v1/playable-runtime-map/demo` (render nie wymysla pozycji); v95 = zaznaczenie pinezki po dotknieciu (`docs/ui/12`): `MapMarkerSelection` wybiera najblizszy pin, sklada karte zdarzenia/jednostki + pasek statusu miasta (`docs/ui/41`) z istniejacych pinow; zaznaczenie = wskazanie lokalne, decyzje/cooldowny/wysylka na serwerze (`DispatchActionService`); MVP bez przecigania pinezki, bez warstw/filtru mapy, bez testu na fizycznym urzadzeniu (`docs/implementation/70_MAP_MARKER_SELECTION.md`) |
| Panel zgłoszeń (operator HUD) | Stride/UI | ✅ DONE (v89, v90) | `UI/OperatorIntakePanelModel.cs`, `UI/OperatorIntakeRefreshPolicy.cs`, `UI/ShiftHudModel.cs`, `UI/UiScreenLayout.cs`, `Session/GameSessionManager.cs`, `Network/SessionNetworkClient.cs`, `StrideHudRenderSystem.cs` | OperatorIntakePanelModelTests (56 + 8 InlineData), OperatorIntakeRefreshPolicyTests (5), IncidentCategoryPolicyTests (27), IncidentCategoryCatalogTests (8), ShiftHudModelTests (48), UiScreenLayoutTests (21) | autorytem jest `SessionService.ApplyEscalation` (`SessionService.cs:340`) z idempotencją `session:idem:{sessionId}:{correlationId}` (`SessionService.cs:145`); projekcja kart w `OperationsBoardService.cs:187`; kadencja 7 s z korektą 0,5 s po envelope `session.snapshot.delta`; klawisze `J E T` i dotyk na railu operatora; R2.15 domkniety w v90: slownik `data/config/incident_categories.json`, normalizacja kategorii i opcje filtra po stronie serwera oraz filtr kategorii w panelu operatora (`docs/implementation/67_OPERATOR_INTAKE_CATEGORY_FILTERS.md`); bez karty zgłoszenia po dotknięciu i bez testu SignalR na fizycznym urządzeniu |
| Panel dyspozycji (dispatcher HUD) | Stride/UI | ✅ DONE (v88) | `UI/DispatchPanelModel.cs`, `UI/DispatchRefreshPolicy.cs`, `UI/ShiftHudModel.cs`, `UI/UiScreenLayout.cs`, `Session/GameSessionManager.cs`, `Network/SessionNetworkClient.cs`, `StrideHudRenderSystem.cs` | DispatchPanelModelTests (26), DispatchRefreshPolicyTests (4), ShiftHudModelTests (41), UiScreenLayoutTests (19), DispatchActionServiceTests (7) | autorytem jest `DispatchActionService` (idempotencja `dispatch:idem:{sessionId}:{correlationId}` w `DispatchActionService.cs:49`, cooldown `dispatch:cooldown:{sessionId}:{unitId}` w `DispatchActionService.cs:72`); para kluczów zapis/odczyt sparowana w `OperationsBoardService.cs:263`; kadencja 5 s z korektą 0,5 s po envelope `session.snapshot.delta`; klawisze `U I A R W H Y` i dotyk na jednej tablicy akcji; MVP bez ekranu historii dyspozycji, bez gestu odwołania zlecenia i bez testu SignalR na fizycznym urządzeniu |
| Panel aktywnych zdarzeń | Stride/UI | ✅ DONE (v87) | `UI/ActiveEventsModel.cs`, `UI/ShiftHudModel.cs`, `Session/GameSessionManager.cs`, `StrideHudRenderSystem.cs`, `Network/SessionNetworkClient.cs` | ActiveEventsModelTests (20), ShiftHudModelTests (37) | autorytetem jest `SessionSnapshotDto.Incidents` z `GET /api/v1/sessions/{id}`, nie demo-stub `/active-incidents` (`OperationsBoardService.cs:23-33`); sort raila lustrzany z serwera (ranga wagi, czas otwarcia, id), cap 3 wiersze; progi SLA pobierane z drutu (`AdoptFromWire`, parity z `IncidentSlaPolicy`); MVP bez karty zdarzenia po dotknięciu, bez gestu przejęcia z raila i bez testu na fizycznym urządzeniu |
| Raport końca zmiany | Stride/UI/Reports | ✅ DONE (v91) | `UI/RoundReportModel.cs`, `UI/MenuFlowController.cs`, `Session/RoundWireModel.cs`, `Session/RoundFlowModel.cs`, `Session/GameSessionManager.cs`, `Windows/StrideHudRenderSystem.cs`, `UI/Reports/` | RoundWireBridgeTests (ApplyReport_CarriesNarrativeAndTrims, ApplyReport_MissingNarrativeStaysNull), RoundReportModelTests (Build_Narrative_ProducesHighlightLines, Build_NoNarrative_HighlightsEmpty), RoundFlowModelTests (FinishWithServerGrade_TrimsNarrative_AndStartClearsIt) | narracja serwera `SessionReportDto.BestMoment`/`BiggestRisk` (`SessionReportDto.cs:9-10`, `VerticalSliceFactory.cs:98-99`) przechodzi drutem klienta (`RoundWireModel.cs:49-50`, `:269`), trafia do `RoundFlowModel.BestMoment/BiggestRisk` (`:96-97`, trim `FinishWithServerGrade` `:146-147`) i jest prezentowana jako `RoundReportModel.HighlightLines` (`:26`, `NarrativeLines` `:124-130`) w `StrideHudRenderSystem.DrawReport` (`:1149`, render ` :1181-1186`); ocena `RoundGrade` pozostaje autorytetem serwera; MVP bez testu na fizycznym urzadzeniu |
| AI boty w Stride | Stride/Bots | ✅ DONE (v86) | `Session/BotFillTracker.cs`, `UI/BotFillRefreshPolicy.cs`, `UI/ShiftHudModel.cs`, `Session/GameSessionManager.cs`, `Network/SessionNetworkClient.cs`, `StrideHudRenderSystem.cs` | BotFillTrackerTests (15), BotFillRefreshPolicyTests (5), ShiftHudModelTests (31) | autorytet przejęć zostaje na serwerze (`BotDirector`, `SessionPresenceReaper`); klient projektuje roster i audyt, badge `BOTY n/total` w HUD, próg stabilizacji zgodny z `BotDirector.cs:121-128`; MVP bez ekranu historii bota, bez gestu odzyskania roli i bez testu SignalR na fizycznym urządzeniu |
| Networking / SignalR | Stride/Networking | 🟡 PARTIAL | `SessionNetworkClient.cs`, `GameSessionManager.cs` | client-contract-check, build Stride | SignalR, JoinSession/ClaimRole, reconnect i envelope są spięte; brak testu na fizycznym urządzeniu |
| Coop | Stride/Coop | ✅ DONE (v79-v85) | `Coop/` (1 plik), `UI/CoopLobbyModel.cs`, `UI/CoopLobbyRefreshPolicy.cs`, `UI/CoopSharedActionModel.cs`, `UI/CoopSharedActionRefreshPolicy.cs`, `UI/ShiftHudModel.cs`, `Session/GameSessionManager.cs`, `Network/SessionNetworkClient.cs`, `StrideHudRenderSystem.cs` | CoopLobbyEndpointTests (25), CoopLobbyModelTests (21), CoopSharedActionModelTests (15), CoopSharedActionRefreshPolicyTests (5) | lobby i wspoldzielenie akcji coop realne; badge HUD liczy kolejke; MVP bez kart dotyku inicjacji/ACK i bez testu SignalR na urzadzeniu |
| Quick play | Stride/QuickPlay | ✅ DONE (v93) | `QuickPlay/` (2 pliki), `UI/RoleSelectionPreview.cs`, `UI/MenuFlowController.cs`, `UI/UiScreenLayout.cs`, `StrideHudRenderSystem.cs` | RoleSelectionPreviewTests (14) | QuickPlay jako ekran wyboru roli / bot-fill preview; CTA START DYZURU = `UiAction.Advance` + cztery tappowalne `RoleChip`; autorytet obsady serwera nietknięty; MVP bez pól trudności/ryzyka/weak-spotów (stub w `docs/implementation/68_QUICKPLAY_ROLE_SELECTION_BOT_FILL_PREVIEW.md`) |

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
| Role-based HUD | Stride | ✅ DONE (v92) | `UI/RoleConstants.cs`, `UI/RoleHudLayout.cs`, `UI/ShiftHudModel.cs` | |
| Autentykacja API | API | ✅ DONE (v107) | `AccountEndpoints.cs`, `AuthTokenIssuer.cs`, `PlayerAccountService.cs`, `PlayerAccountLoginTests.cs` | JWT Bearer, PBKDF2 200 000 iteracji, konta graczy w repo (db/schema/028_player_accounts.sql); migracja 028 NIE wdrozona, brak OAuth2 i refresh tokena |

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
| Backend API (endpoints) | 42 | 0 | 0 |
| AI Boty | 6 | 0 | 0 |
| Session State | 5 | 0 | 0 |
| Admin Web | 10 | 0 | 0 |
| Stride Client | 13 | 1 | 0 |
| Infrastruktura | 8 | 1 | 0 |
| Content Pipeline | 4 | 0 | 0 |
| Testy | 7 | 0 | 1 |
| Role/Uprawnienia | 3 | 0 | 0 |
| Bezpieczeństwo | 4 | 1 | 0 |
| **RAZEM** | **102** | **3** | **1** |

_Pomiar talli przeliczony deterministycznie z ciala macierzy w v98 (sekcje `## 1.`..`## 10.`): status = pierwszy trafiony znacznik `DONE`/`PARTIAL`/`MISSING` w wierszu. Zamyka dlug dokumentacyjny wskazany w docs/PLAN-DOKONCZENIA-PROJEKTU.md:31. Stan ciala po v107: 102 DONE / 3 PARTIAL / 1 MISSING. Wiersz Autentykacja API przeszedl PARTIAL -> DONE (v107, konta i JWT w repo), dlatego Role/Uprawnienia ma 3 DONE / 0 PARTIAL. Pozostale PARTIAL: Redis, Networking/SignalR, Sekrety w user-secrets, jeden wiersz Stride Client; MISSING: E2E Appium (docs/REQUIREMENTS_COVERAGE_MATRIX.md:165)._
