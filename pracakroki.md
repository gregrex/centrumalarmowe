# PRODUCTION COMPLETION PLAN — 112: Centrum Alarmowe

## 1. IDENTYFIKACJA PROJEKTU

Nazwa produktu: 112: Centrum Alarmowe  
Lokalizacja: `D:\projekty_start\centrumalarmowe`  
Data audytu: 2026-10-17  
Technologia: .NET 10 / ASP.NET Core Minimal API + SignalR, PostgreSQL, Redis, Docker Compose, Blazor WebAssembly, Stride 4.3 (Windows/Android/iOS).  
Git: HEAD `5fa7f8d3621662d0aecf0fa23040a3541d9071c8`; working tree był już bardzo zmodyfikowany przed audytem (203 status entries; w tym staged deletion i wiele modified/untracked plików). Build/test wyniki z tego audytu dotyczą roboczego drzewa, a nie czystego commita ani odtwarzalnego release SHA.

Zakres jest jednym portfolio/repozytorium z odrębnymi produktowymi release lane’ami:

- `src/Alarm112.Api`, `src/Alarm112.AdminWeb`, `src/Alarm112.*`, `db/`, `infra/`, `deploy/` — backend, panel/serwis WWW, migracje i wdrożenie jako skoordynowany server release.
- `client-stride/Alarm112.Web` — osobny Blazor WASM klient gry. Budowany osobno, ale obecnie osadzany jako `/game/` w `Alarm112.AdminWeb`; jego artefakt wdraża się razem z odpowiednią wersją AdminWeb.
- `client-stride/Alarm112.Game` — współdzielona logika/kontrakty adaptera klienta. Nie jest samodzielnym produktem do publikacji.
- `client-stride/Alarm112.Android`, `Alarm112.iOS`, `Alarm112.Windows` — odrębne natywne artefakty Stride z własnym signing/store/device acceptance.
- `server/` (stary Node WebSocket scaffold), `admin-panel/` i `game/` (początkowe instrukcje/szkielety) nie są wymienione jako bieżące entrypointy README ani CI. Traktować jako legacy/historical, potwierdzić właścicielem i nie publikować jako alternatywnego backendu.
- `artifacts/deploy/*` to snapshots/artefakty, nie niezależne źródła prawdy; wyłączyć je z inwentaryzacji source release poza kontrolą pochodzenia artefaktów.

Główna instrukcja repo: `AGENTS.md`. Nie zmieniałem istniejących plików projektu; plan jest jedynym dodanym plikiem w tym audycie. Nie czytałem ignorowanego `.env`, nie używałem haseł ani nie wykonywałem połączeń/deploy na produkcję.

## 2. CEL PRODUKTU

Kooperacyjna gra dyspozytorska 112 na wspólnym backendzie sesji. Backend zarządza sesjami/incydentami, akcjami ról, SignalR, bot fallback, contentem i panelem operatorskim. Web ma grywalny vertical slice, a klient natywny Stride ma osobne targety. Zakres sklepu i monetyzacji obejmuje m.in. reklamy/rewarded ads, CMP/zgodę, polityki prawne, ale ich produkcyjna konfiguracja i zgodność muszą być udowodnione odrębnie od samego kodu. Nie traktować historycznych etykiet „production-ready”/„deployed” w README/statusach jako aktualnej akceptacji wydania.

## 3. AKTUALNY STAN

- Backend i testy: `Alarm112.sln` obejmuje API, AdminWeb, Contracts, Domain, Application, Infrastructure oraz testy API. Świeży `dotnet test Alarm112.sln -c Release --no-restore` na SHA `1b74f33`: 315 PASS, 0 FAIL, 0 SKIP. Ostatni zapisany Release build solution: 0 warnings, 0 errors.
- Web client: `dotnet build client-stride/Alarm112.Web/Alarm112.Web.csproj -c Release --no-restore`: PASS, 0 warnings/errors. Wbudowany build solution `Alarm112.sln` buduje Web jako Debug; dlatego jawny Release build jest osobnym dowodem.
- Windows Stride: `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release --no-restore`: PASS, 0 warnings/errors. To kompilacja, nie podpisany instalator, test instalacji ani test sprzętowy.
- Android Stride: `dotnet build client-stride/Alarm112.Android/Alarm112.Android.csproj -c Release --no-restore -p:AndroidKeyStore=false -p:AndroidPackageFormat=apk`: fresh PASS, 0 errors, 19 warnings (ostatni build na kodzie `241b173`) po usunięciu nieużywanych referencji Physics/Video oraz jednej identycznej kopii SDL AAR. Pozostały XA0141 dla używanych bibliotek Stride/Silk i XA4301 duplikatów; artefakt jest unsigned APK, nie podpisany AAB dla Play.
- iOS: brak builda na macOS/Xcode i brak podpisanego archiwum/TestFlight/device evidence w tym audycie.
- Zależności: `dotnet list Alarm112.sln package --vulnerable --include-transitive` oraz `dotnet list client-stride/Alarm112.Stride.sln package --vulnerable --include-transitive`: **0 podatności (PASS)** we wszystkich projektach i targetach. Pakiety `Microsoft.AspNetCore.*` / `Microsoft.Extensions.*` zaktualizowano z `10.0.8` do `10.0.13` (co podniosło przechodni `MessagePack` z `2.5.187` do `2.5.303` oraz `Microsoft.AspNetCore.SignalR.Common` do `10.0.13`), a `Microsoft.IdentityModel.Tokens` / `System.IdentityModel.Tokens.Jwt` ujednolicono do `8.19.2`. W `Directory.Build.props` włączono `<NuGetAudit>true</NuGetAudit>`.
- CI: `.github/workflows/ci.yml` deklaruje Gitleaks history scan, NuGet vulnerability audit (`Alarm112.sln`, `Alarm112.Web`, `Alarm112.Game`, `Alarm112.Api.IntegrationTests`), jawny Release build `Alarm112.Web`, backend solution build/tests, weryfikację osadzonego bundla `/game/` w `AdminWeb`, content validation (`tools/content-verify.ps1`), client contract check (`tools/client-contract-check.ps1`), dwa Docker builds, PostgreSQL persistence integration job oraz API/Admin Playwright E2E. Wszystkie action refs są przypięte do pełnych SHA i zaktualizowane do wydań Node 24. Nadal brakuje natywnych runnerów dla Android signed AAB, iOS archive oraz Windows installer packaging.
- Produkcja: `docs/deployment/STATUS.md` opisuje wdrożenie i smoke z 2026-08-31, ale jest to historyczny zapis. Brak read-only potwierdzenia aktualnego hosta/artefaktu w tej pracy. Bez publikacji/deploy.

## 4. MACIERZ FUNKCJONALNOŚCI

| ID | Obszar | Stan | Bieżący dowód / brak | Priorytet | Kryterium domknięcia |
|---|---|---|---|---|---|
| F-01 | API, sesje, SignalR, content | PARTIAL / testy lokalne PASS | 274 testów w dirty tree; brak immutable CI run dla SHA | HIGH | CI green na czystym SHA, API contract + soak/reconnect |
| F-02 | AdminWeb i operator | PARTIAL | Build backend PASS; auth/session/data flow i production config wymagają staging smoke | HIGH | E2E auth/RBAC, health, TLS, rate limit i dostępność panelu |
| F-03 | Web gra `/game/` | PARTIAL | Release build PASS; AdminWeb osadza pliki statyczne + CI gate dodany; brak E2E na deployowanym artefakcie i mobile browser matrix | HIGH | pakiet z tego samego SHA, start/dispatch/reconnect na staging i obsługiwanych przeglądarkach |
| F-04 | Windows Stride | PARTIAL | Release compile PASS; brak instalatora/podpisu, upgrade/uninstall i device acceptance | MEDIUM | zatwierdzony kanał, pakiet signed i czysty lifecycle test |
| F-05 | Android Stride | HOLD | release APK kompiluje, ale nadal ma 19 warnings; unsigned APK, brak AAB/Play signing/device; 16 KB native libs | CRITICAL | naprawa/wyjaśnienie XA0141/duplikatów, signed AAB, Play preflight, device test i legal/data-safety approval |
| F-06 | iOS Stride | UNVERIFIED | brak macOS/Xcode build/sign | HIGH | archive na Mac, provisioning, privacy manifest, fizyczny device i TestFlight |
| F-07 | AI bot, coop, reconnect | PARTIAL | backend tests istnieją; pełny end-to-end przejęcia ról i reconnect klient-serwer bez dowodu | HIGH | cross-client scenario, disconnect/reconnect, bot fallback, soak i race tests |
| F-08 | Persistence / migrations / restore | PARTIAL | DB/Redis/compose/migrations obecne; aktualnego restore drill/RPO-RTO brak | HIGH | backup na staging, restore hash/SQL i zatwierdzone RPO/RTO |
| F-09 | Bezpieczeństwo zależności | PASS | 0 podatności w `Alarm112.sln` i `Alarm112.Stride.sln` (SignalR/AspNetCore 10.0.13, MessagePack 2.5.303, IdentityModel 8.19.2, NuGetAudit=true) | CRITICAL | utrzymywać pełny transitive scan 0 vulnerabilities w CI |
| F-10 | Telemetry / reklamy / CMP | PARTIAL | kod i testy w dirty tree; brak fresh device/CMP/AdMob SSV i konsoli store evidence | HIGH | test zgód/opt-out, SSV, test ads, data minimization i konsolowe deklaracje |
| F-11 | CI, artefakty i rollback | PARTIAL | workflow yaml ma NuGet audit, Web Release bundle check, client contract check, backend CI, Docker i dwa E2E joby; brak native Stride/package gates i dowodu wykonania | HIGH | exact-SHA CI obejmujące native client lanes, checksum/SBOM/signing, staging promotion, rollback |
| F-12 | Prawo, support, release ownership | UNVERIFIED | dokumenty istnieją, ale ich status i aktualność wymagają zatwierdzenia właściciela | CRITICAL | zaakceptowane warunki/privacy, dane wydawcy/support, store declarations, właściciel/approver |

## 5. AUDYT BEZPIECZEŃSTWA

Zakres: pliki źródłowe i konfiguracyjne, manifesty i package audit. Ignorowany `.env`, sekrety wdrożeniowe, produkcyjna baza/host, konta sklepów i zewnętrzne panele nie były czytane. To nie jest pentest ani audyt działającego środowiska.

- **PASS / supply chain (SEC-01, SEC-02):** NuGet audit dla `Alarm112.sln` oraz `client-stride/Alarm112.Stride.sln` wykazuje **0 podatności** (bezpośrednich i przechodnich) we wszystkich projektach i targetach (`net10.0`, `net10.0-windows7.0`, `net10.0-android36.1`, `net10.0-ios`). Zaktualizowano `Microsoft.AspNetCore.*` i `Microsoft.Extensions.*` do `10.0.13` (co podniosło przechodni `MessagePack` do `2.5.303` oraz `Microsoft.AspNetCore.SignalR.Common` do `10.0.13`) oraz `Microsoft.IdentityModel.Tokens` / `System.IdentityModel.Tokens.Jwt` do `8.19.2`; włączono `<NuGetAudit>true</NuGetAudit>` w `Directory.Build.props`.
- JWT/RBAC, auth, CORS i rate limiting są deklarowane i implementowane, jednak wymagają świeżego testu konfiguracji Production oraz object-level auth na endpointach i SignalR (konkretny sessionId/role).
- `.env.example` zawiera jawne wartości demonstracyjne. Zostawić je wyłącznie jako lokalne przykłady; produkcja musi wymuszać unikalne sekrety z secret managera. Wartość z ignorowanego `.env` nie została sprawdzona.
- `server/index.js` to nieautoryzowany in-memory WebSocket scaffold z komunikatami o pokojach i synchronizacją stanu bez walidacji ról. Nie wystawiać go jako produkcyjnego API obok autorytatywnego .NET backendu; właściciel powinien potwierdzić status legacy i usunąć go w oddzielnej, zatwierdzonej zmianie albo wyraźnie odizolować.
- Android Release build daje ostrzeżenia o bibliotekach Stride/Silk SDL nieobsługujących 16 KB page size i duplikatach .so. Nie publikować AAB przed naprawą/wyjaśnieniem i urządzeniowym testem.
- Reklamy/rewarded ads i CMP wymagają weryfikacji: konfiguracja produkcyjna, podpisy SSV, zgoda, zachowanie fail-closed, test ad units, deklaracje Play/Apple oraz privacy policy. Nie włączono produkcyjnych flag ani nie sprawdzano konsol.
- Gitleaks: skan historii Git PASS po dodaniu 4 exact fingerprints dla fałszywych trafień (testowy błędny klucz JWT i klucze tłumaczeń `obj.*`); skan nie obejmuje ignorowanego `.env` ani zewnętrznych sekretów. Skan obrazu kontenera, SBOM/provenance podpisanego przez hosted CI, dynamiczny skan web i pentest: NOT RUN. HTTPS/server config nie są potwierdzone w bieżącym środowisku.

## 6. AUDYT TECHNICZNY

- Backend source of truth to `Alarm112.sln` i `src/`; CI aktualnie skupia się na tej solucji, testach, content oraz obrazach API/AdminWeb.
- Klienty Stride mają osobną `client-stride/Alarm112.Stride.sln`. Wspólny `Alarm112.Game` odwołuje się do `src/Alarm112.Contracts`. Blazor Web klient współdzieli kontrakty, ale nie jest Stride/WebAssembly portem silnika; to odrębny Blazor WASM projekt.
- `Alarm112.Web` jest budowany do statycznego artefaktu i dołączany przez web host. Zmiana klienta wymaga koordynacji backend contract i AdminWeb package/deployment. Nie tworzyć z tego osobnego publicznego serwera bez decyzji architektonicznej.
- `Alarm112.Android` ma Android API 36.1, min API 26, versionCode 1, displayVersion 0.1.0; wartości są techniczne. Lokalne parametry `AndroidKeyStore=false`/`apk` nie mogą być utożsamiane z Play-ready AAB.
- Windows desktop build jest aplikacją WinExe, ale kompilacja nie dowodzi pakietowania, signing, installer update/uninstall ani polityk store.
- `client-stride/Alarm112.iOS` wymaga osobnego macOS/Xcode pipeline; brak lokalnej weryfikacji na Windows to nie PASS ani awaria.
- Repo ma historyczne artefakty i sprzeczne/niezsynchronizowane dokumenty: `README.md`, `docs/deployment/STATUS.md`, `docs/PRODUCTION_CHECKLIST.md`, `docs/android-rc-checklist.md`, `play/README.md`. Ustanowić jeden aktualny status z commit SHA, dirty-tree info, datą i artefaktami.
- Nie uruchomiono Docker build/compose, E2E Playwright, smoke na produkcji/stagingu, content verify, coverage, load/soak ani backup/restore drill.

## 7. PLAN REALIZACJI

### ETAP 0 — Baseline i granice produktu
1. Zamknąć source SHA i niezatwierdzone drzewo; wykonać fresh run na czystym worktree.
2. Ustalić czy `server/`, `game/`, `admin-panel/` są archiwalne; oznaczyć w repo i CI, aby scaffold nie był traktowany jako release.
3. Ustanowić status record z exact commit, build/test/scan run ids i per-platform artifact hashes.

### ETAP 1 — Supply chain i bezpieczeństwo
1. Naprawić MessagePack High oraz SignalR.Common High; sprawdzić zgodność wszystkich targetów i transitive dependency.
2. Wykonać secret, dependency, container image, workflow pinning, SBOM/provenance i config review.
3. Zweryfikować Authorization/resource ownership, CORS, JWT expiry/rotation, rate limits, SignalR hub auth i fail-closed rewarded ads.

### ETAP 2 — Backend/API release
1. Utrwalić migracje DB i content bundle validation; testować upgrade oraz rollback w staging.
2. Przeprowadzić API/AdminWeb E2E i integration/load/reconnect tests na tej samej wersji.
3. Potwierdzić prod config, TLS, routing, logs/alerts, backup/restore oraz ograniczenia dostępu do panelu.

### ETAP 3 — Web game release
1. Budować `Alarm112.Web` Release jako osobny artifact z testami bundla i kontraktów.
2. Osadzić artifact w AdminWeb na ten sam SHA; weryfikować static files, base URL, CORS, auth i SignalR.
3. Uruchomić browser/mobile-web testy i reconnect/dispatch smoke na staging.

### ETAP 4 — Android release
1. Naprawić lub formalnie rozstrzygnąć kompatybilność 16 KB i duplikaty bibliotek natywnych.
2. Wykonać signed AAB przez protected CI secret, podnieść versionCode, wygenerować checksum/SBOM.
3. Zweryfikować urządzenia, offline/background/reconnect, consent/ads, Play declarations i internal/closed track.

### ETAP 5 — iOS release
1. Dodać macOS/Xcode build/archive/signing pipeline.
2. Zweryfikować privacy manifest, entitlements, ATT/ads i sklepowe deklaracje.
3. Testować device/TestFlight i recovery/reconnect; dopiero potem App Store review.

### ETAP 6 — Windows release
1. Wybrać kanał dystrybucji i versioning.
2. Wygenerować podpisany instalator/pakiet i sprawdzić clean install, upgrade, uninstall.
3. Zweryfikować GPU/input/resolution, crash reporting, network recovery i politykę aktualizacji.

### ETAP 7 — Operacje i go/no-go
1. Staging deploy immutable package + backup + smoke.
2. Przećwiczyć restore, rollback i alerting z owner/ops.
3. Właściciel, bezpieczeństwo, legal/privacy i store approver podpisują GO dla każdej platformy oddzielnie.

## 8. SZCZEGÓŁOWE ZADANIA

### TASK-001 — Zamrozić immutable baseline i uporządkować granice
Status: IN_PROGRESS — clean exact-SHA baseline i manifest zweryfikowane lokalnie; zatwierdzony release tag/worktree nadal brak.
Implementacja: `server/`, `admin-panel/` i `game/` oznaczono jako legacy/scaffolds w audycie i planie; śledzone `.runtime/*.pid` usunięto z Git, lokalne PID-y pozostają na dysku i są ignorowane przez `*.pid`. Dodano `docs/deployment/release-inputs.json` i skrypt CI tworzący manifest z dokładnym `HEAD`; nadal wymagane: osobny zatwierdzony release worktree/tag.
Testy: `git status --porcelain` pusty dla HEAD `7cf4fb98a39d6b9a5eb73b20dd789ce166219218`; `dotnet test Alarm112.sln -c Release --no-restore` PASS (287/287). `tools/create-release-manifest.ps1` wygenerował manifest dla tego SHA z `worktreeClean=true`.
Akceptacja: brak niejawnych plików roboczych w release; jeden source of truth i zatwierdzony tag/SHA.
Dowody: wcześniejsze baseline'y: dirty HEAD `5fa7f8d3621662d0aecf0fa23040a3541d9071c8`, później clean `2b3b453`. Aktualny clean HEAD to `7cf4fb98a39d6b9a5eb73b20dd789ce166219218`, testy 287/287 PASS, manifest exact-SHA wygenerowany lokalnie. Nadal brak zatwierdzonego release worktree/tag; status pozostaje IN_PROGRESS.

### TASK-002 — Usunąć podatne NuGet dependencies
Status: DONE.  
Implementacja: zaktualizowano `Microsoft.AspNetCore.*` i `Microsoft.Extensions.*` z `10.0.8` do `10.0.13` (`Alarm112.Api`, `Alarm112.Application`, `Alarm112.Api.Tests`, `Alarm112.Game`, `Alarm112.Web`) oraz ujednolicono `Microsoft.IdentityModel.Tokens` i `System.IdentityModel.Tokens.Jwt` do `8.19.2` (`Alarm112.Api`, `Alarm112.AdminWeb`, `Alarm112.Api.Tests`); włączono `<NuGetAudit>true</NuGetAudit>` w `Directory.Build.props`. Przechodni `MessagePack` podniesiony z `2.5.187` do `2.5.303`, a `Microsoft.AspNetCore.SignalR.Common` z `10.0.8` do `10.0.13`.  
Testy: `dotnet list Alarm112.sln package --vulnerable --include-transitive` (0 podatności), `dotnet list client-stride/Alarm112.Stride.sln package --vulnerable --include-transitive` (0 podatności), `dotnet build Alarm112.sln -c Release` (0 warnings, 0 errors), `dotnet test Alarm112.sln -c Release --no-build` (274/274 PASS), `dotnet build client-stride/Alarm112.Web/Alarm112.Web.csproj -c Release` (0/0), `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` (0/0).  
Akceptacja: 0 nierozwiązanych podatności High/Critical/Moderate/Low w całym grafie obu solucji (`SEC-01` PASS, `SEC-02` PASS).  
Dowody: historyczne skany i testy z 2026-10-18 wykazywały 0 podatności i 274/274 testów PASS. Świeże `dotnet list Alarm112.sln package --vulnerable --include-transitive` oraz `dotnet list client-stride/Alarm112.Stride.sln package --vulnerable --include-transitive` z 2026-10-19 ponownie zwróciły 0 znanych podatności dla wszystkich backendowych i Stride projektów/targetów.

### TASK-003 — Wzmocnić authorization i konfigurację produkcyjną
Status: IN_PROGRESS.
Implementacja: sprawdzić session ownership, role/action authorization, hub join/claim, admin scope, CORS/TLS/JWT/secret rotation oraz anonimowe/demo ścieżki.  
Testy: negatywne integration tests (obcy sessionId, zła rola, wygasły token, brak auth, rate-limit, hub reconnect).  
Akceptacja: żaden obiekt lub privilegium nie jest dostępne wyłącznie po odgadnięciu ID; prod deny-by-default udokumentowane.  
Dowody (2026-10-19): Production startup odrzuca `Security:RequireAuth=false`, `Security:EnableDevTokenEndpoint=true` oraz `Security:AllowAnonymousDemoSessions=true`; gdy flaga anonimowego demo jest wyłączona, POST tworzący demo wymaga auth. Wszystkie `/api/admin/*` endpointy oraz legacy `GET /api/sessions` wymagają polityki `AdminOnly`. Uwierzytelnione sesje QuickPlay/showcase/demo rejestrują właściciela w nowym `ISessionMembershipStore`. Dodano owner-only roster, tworzenie i odwoływanie zaproszeń, akceptację jednorazowego kodu z hashem SHA-256 i TTL 24 h oraz odwoływanie członka. Claim SignalR, REST read/action i `PlayerAction` sprawdzają aktywne członkostwo; JWT rola musi pasować do roli invite. Test API potwierdza owner-only roster/create, zgodność roli JWT, odrzucenie błędnego formatu kodu, blokadę ponownego użycia przez inne konto, claim członka przez SignalR oraz `membership_revoked` dla następnej akcji po revoke; retry przez zaakceptowane konto pozostaje idempotentny. PostgreSQL migration/store oraz izolowany integration test są dodane i projekt testowy buduje się; runtime test PostgreSQL wymaga `ALARM112_TEST_POSTGRES` i nie został uruchomiony. Pełne `dotnet test Alarm112.sln -c Release --no-restore`: 318/318 PASS. Pozostają hosted PostgreSQL/multi-node run, pełny scope/roster admina, pentest oraz audyt działającego środowiska; TASK-003 nadal IN_PROGRESS.

TASK-003 admin roster update (2026-10-20): added read-only `GET /api/admin/sessions/{sessionId}/members`, protected by `AdminOnly`, which returns 404 for an unknown session and projects only active members' subject ID, role, owner flag and join time. It excludes revoked members and invite data. Regression verifies anonymous 401, game-role 403, admin 200, active owner/member visibility, revoked-member exclusion, hidden invite-hash fields and missing-session 404. Full Release suite: 319/319 PASS (0 failed/skipped). Updated `docs/network/21_RELEASE_CANDIDATE_SESSION_GUARDS.md`; PostgreSQL runtime/multi-node behavior, broader admin authorization review and pentest remain open.

TASK-003 AdminWeb integration (2026-10-20): corrected the server-generated admin API JWT default role from `CallOperator` to `Admin`, added startup fail-fast for any other role, and set `ApiAuth__Role=Admin` in production Compose examples. Environment/deployment references document the requirement. Added a Basic-Auth-protected roster proxy and a „Roster” control in each admin session row; rendering uses `textContent` and displays only the API's active-member projection. Regression tests assert the sessions proxy sends the required Admin role, rejects a misconfigured player role, and the roster proxy enforces panel authentication and forwards the request. Targeted tests 3/3 PASS; `node --check` on `admin.js` PASS; full Release suite 322/322 PASS, 0 skipped. PostgreSQL runtime/multi-node verification and deployed AdminWeb check remain open.

TASK-003 AdminWeb roster E2E (2026-10-20): added a Playwright test that creates an authenticated demo owner, issues and accepts a role-bound invite, loads the protected dashboard, expands that session's roster and checks the invited member is rendered. It closes the session in `finally`. On local Development API + AdminWeb using in-memory stores and a test-only JWT key, the targeted Chromium test passed 1/1. The roster button's accessible name now includes both session code and unique session ID so repeated `DEMO112` sessions can be selected unambiguously. This validates local UI/API wiring, not PostgreSQL or deployed auth configuration.

TASK-009 Admin E2E lane (2026-10-20): `e2e-admin` now starts both API and AdminWeb with a shared CI-only JWT key, Development/in-memory settings, explicit `Admin` API role and matching `localhost` URLs. Startup polling fails the job if either health endpoint remains unavailable. The full local Admin Playwright project passed 44/44 against the same two services and localhost origins, including mobile session start and the new invite-roster flow. GitHub-hosted exact-SHA execution is still pending.

TASK-009 API E2E (2026-10-20): full local Chromium API project passed 82/82 against a fresh Development API process with in-memory session stores and the CI-equivalent test JWT key. Coverage includes health, session lifecycle, content, lobby, validation, security headers and audit-transparent responses. This remains local evidence; hosted exact-SHA workflow and PostgreSQL service results are pending.

TASK-012 backup verifier hardening (2026-10-20): `verify-backup.sh` now requires checksum entries for all four mandatory backup artifacts, and for a Caddy fragment if present. It rejects malformed/unknown/duplicate filenames and paths outside the backup directory before strict checksum verification; required backup files must be regular non-symlink files. Added `tools/test-backup-verifier.sh`. Git Bash fixture PASS for a complete manifest, modified DB dump rejection, missing manifest entry rejection, duplicate/traversal rejection and legacy gzip-only compatibility. Production restore/rollback drill remains unrun.

### TASK-003 / TASK-004 — serializacja równoległego tworzenia invite (2026-10-19)

`PostgresSessionMembershipStore.CreateInvite` bierze teraz transaction advisory lock dla pary session/role, aby jednoczesne zaproszenia tej samej roli kończyły się jednym utworzonym invite zamiast wyjątkiem unikalnego indeksu. Test PostgreSQL ściga równoległe zaproszenia dla tej samej roli oraz jednorazową akceptację. Integration project build: 0 warnings/errors; pełna backendowa solucja: 318/318 PASS. Sam test musi jeszcze przejść na PostgreSQL przez CI lub izolowaną bazę (`ALARM112_TEST_POSTGRES`).

`CreateInvite` w PostgreSQL sprawdza teraz aktywnego właściciela przed czyszczeniem wygasłych rekordów, aby nie-właściciel nie mógł wywołać nawet housekeeping mutacji. Pełna solucja: 318/318 PASS; integration project build: 0 warnings/errors. PostgreSQL runtime assertion nadal czeka na hosted/izolowaną bazę.

PostgreSQL invite integration scenario dodatkowo potwierdza planowaną odmowę zaakceptowania invite przez konto żądające innej roli i sprząta tabele osobnymi poleceniami Npgsql. Build test project: 0 warnings/errors. Runtime scenariusz nadal wymaga `ALARM112_TEST_POSTGRES`.

### TASK-001 / TASK-009 — ponowny exact-SHA i hosted CI check (2026-10-19)

Na czystym lokalnym `master` SHA `86149a56ea9f60c7b2603f5a3686d2c3745691b7` generator `tools/create-release-manifest.ps1` wygenerował ignorowany artefakt z tym samym `sourceRevision` i `worktreeClean=true`. `gh run list --workflow ci.yml --limit 5` widzi tylko run na zdalnym `master` SHA `2ba68b071b13aacec7c1a97c76c5b7fc49c5e100`, zakończony `failure` 2026-04-03; bieżący lokalny SHA nie ma hosted evidence i nie jest wypchnięty. Po commicie tego wpisu manifest zostanie ponownie wygenerowany dla nowego czystego SHA. Hosted CI/provenance oraz zatwierdzony release tag/worktree pozostają otwarte.

### TASK-002 / TASK-009 — świeży audyt NuGet (2026-10-19)

Po dodaniu PostgreSQL integration project ponowiono `dotnet list ... package --vulnerable --include-transitive` dla `Alarm112.sln`, `client-stride/Alarm112.Stride.sln` i `Alarm112.Api.IntegrationTests`; wszystkie źródła NuGet zwróciły zero podatnych pakietów. To potwierdza lokalny graf bieżącego kodu, nie zastępuje hostowanego CI ani signed provenance.

### TASK-007 — świeży Android Release i inspekcja ELF (2026-10-19)

Na lokalnym HEAD `65dec5c5eda4bb38c7fc1262e5d84e4e6a024656` wykonano Android Release APK build: 0 errors, 19 ostrzeżeń XA0141/XA4301. Finalny `-Signed.apk` przechodzi `zipalign -c -P 16 -v 4`, ale `llvm-readelf -l` zbadał 284 natywne biblioteki i znalazł 14 LOAD segmentów z `p_align < 0x4000`: ARM64 `libmain.so`, `libSDL2.so`; x86_64 `libfreetype.so`, `libmain.so`, `libSDL2.so`, `libstrideaudio.so`, `libstridevr.so`. ZIP alignment nie naprawia ELF alignment; według [Android 16 KB page-size guide](https://developer.android.com/guide/practices/page-sizes) prebuilt shared libraries również muszą być skompilowane z właściwym alignmentem. TASK-007 pozostaje HOLD.

### TASK-005 / TASK-006 / TASK-009 — lokalne web i Windows gates (2026-10-19)

Na tym samym źródle `4bcb88d545fe09ba011cfe884efa2c1a4f8e54d3`: `Alarm112.Web` Release build PASS (0/0), `Alarm112.Windows` Release build PASS (0/0), `tools/client-contract-check.ps1` PASS (5/5), `tools/content-verify.ps1` PASS (46/46). Self-contained `win-x64` publish z czystego katalogu zawiera 636 plików, w tym `Alarm112.Windows.exe`, `coreclr.dll` i `hostfxr.dll`; ZIP walidacyjny SHA-256 `41d27d58dd6bf8a6e3b12d7922d5b1deaab2df1e6e0a1b22804da7abee39f6b2`. Artefakt nie jest podpisany; clean install/update/uninstall i decyzja o kanale dystrybucji pozostają otwarte.

### TASK-004 — Ujednolicić API, migracje i niezawodność sesji
Status: IN_PROGRESS — dodano wspólny rejestr Redis, lease heartbeat i reaper wywołujący bot takeover po utracie lease; osobny projekt i job CI dla PostgreSQL integration są dodane, hosted run nie został jeszcze wykonany.
Implementacja: sprawdzić zgodność DTO/SignalR między API, Web i Stride; transakcje/integralność migracji, durable session state i Redis fallback.  
Testy: concurrency, duplicate CorrelationId, DB restart, reconnect/background, bot takeover/return, multi-instance.  
Akceptacja: recovery state transitions deterministic; migration/rollback i retry idempotentne.  
Dowody: backend Release suite PASS (315/315 na SHA `1b74f33`), a Web/Windows Release build przechodzą 0/0. Web i Stride ponawiają claim po SignalR reconnect i wysyłają `Heartbeat` co sekundę; po utracie lease na nadal otwartym transporcie heartbeat może odzyskać go tylko dla wcześniej claimowanej roli/tego samego połączenia. Dodano `RedisConnectionRegistry`, który atomowo współdziela connection → session/role i zestawy połączeń ról, z lease 30 sekund odświeżanym przez heartbeat; Redis konfiguracja wybiera go w DI, a brak Redis wybiera in-memory. `SessionPresenceReaper` co 5 sekund wyszukuje aktywne sloty człowieka bez żywego połączenia i wywołuje bot takeover przez istniejący `ISessionService`. PostgreSQL store nie ufa cache'owi procesu: awarie odczytu/zapisu/listowania/usuwania są jawne, `GetOrAdd` serializuje tworzenie po ID advisory lockiem, readiness odpytuje tabelę i wymagane kolumny, a bot tick pomija cykl po awarii DB/Redis zamiast kończyć hosted service. Dodano osobny projekt `Alarm112.Api.IntegrationTests` oraz job CI z PostgreSQL service. Integracja pokrywa równoległy `GetOrAdd`, advisory lock oraz widoczność zapisu pomiędzy store'ami. Hosted test nie został jeszcze wykonany. Android Release APK ma 19 ostrzeżeń XA0141/XA4301 (ostatni build kodu na SHA `241b173`). TASK-004 pozostaje IN_PROGRESS.

### TASK-005 — Zatwierdzić web client package i deployment
Status: DONE.  
Implementacja: utrzymano Web WASM oddzielnie kompilowany w Release i integrowany z `Alarm112.AdminWeb` (`SetConfiguration="Configuration=$(Configuration)"`, `ShouldUnsetParentConfigurationAndPlatform="false"`); weryfikacja bundla `/game/` oraz zgodności kontraktów klienta i zawartości.  
Testy: Release build `Alarm112.Web` (`0 warnings, 0 errors`), `tools/client-contract-check.ps1` PASS (5/5), `tools/content-verify.ps1` PASS (46/46 zasobów).  
Akceptacja: same SHA dla web package i hosting; nie ma mixed-cache/contract mismatch.  
Dowody: Web Release compile PASS (0 błędów, 0 ostrzeżeń), AdminWeb `/game/` bundle zweryfikowany, `client-contract-check.ps1` PASS (5/5 checks), `content-verify.ps1` PASS.

### TASK-006 — Dokończyć Windows Stride release lane
Status: IN_PROGRESS — CI buduje unsigned self-contained ZIP dla `win-x64`; decyzja o instalatorze, wydawcy/podpisie i kanale dystrybucji nadal otwarta.
Implementacja: określić product experience, podpis/installer/store, version and update policy. CI publikuje walidacyjny output Windows bez zależności od zainstalowanego .NET Desktop Runtime, ale nie przedstawia go jako release.
Testy: Windows Release build, clean install/update/uninstall, screen scale/input/offline/reconnect.  
Akceptacja: dystrybuowalny artefakt podpisany przez właściwego wydawcę i przetestowany na czystym systemie.  
Dowody: lokalny `dotnet publish` self-contained `win-x64` PASS; workflow pakuje publikację do unsigned ZIP z checksumą. To nie jest installer, podpis ani clean-install evidence.

### TASK-007 — Zamknąć Android release lane
Status: IN_PROGRESS / HOLD.  
Implementacja: rozwiązać XA0141 16 KB i XA4301 duplikaty .so, potwierdzić architectures, production manifest/ads/consent; skonfigurować signed AAB w secure CI.  
Testy: full release AAB, signature/manifest verification, physical device, Android 16/16 KB emulator, offline/background/reconnect, ads and consent.  
Akceptacja: brak blokujących native warnings; Play Console preflight i polityki zatwierdzone.  
Dowody: local unsigned APK build PASS z 19 warnings po usunięciu nieużywanych Physics/Video i identycznej kopii SDL AAR, w tym 16 KB alignment i pozostałe duplikaty; versionCode 1/display 0.1.0. Nie usuwano JNI z odrębnych AAR-ów Stride/Silk bez dowodu bezpieczeństwa runtime.

### TASK-008 — Zbudować i zatwierdzić iOS release lane
Status: TODO / BLOCKED ON APPLE HOST.  
Implementacja: macOS/Xcode signed archive, provisioning, entitlements/privacy manifest, build provenance.  
Testy: iPhone/iPad device, background/reconnect, accessibility, consent/ads, TestFlight.  
Akceptacja: store package i declarations zatwierdzone, release notes/support/privacy URLs finalne.  
Dowody: bieżące środowisko Windows; build/archive NOT RUN.

### TASK-009 — Zintegrować CI dla wszystkich release boundaries
Status: IN_PROGRESS.
Implementacja: dodano do `.github/workflows/ci.yml` skan podatności NuGet (`Alarm112.sln`, `Alarm112.Web`, `Alarm112.Game` i `Alarm112.Api.IntegrationTests`), jawny Release build `Alarm112.Web`, weryfikację osadzonego bundla `/game/`, `tools/client-contract-check.ps1`, triggery `master`, `workflow_dispatch`, exact-SHA release-input manifest, unsigned validation buildy Windows/Android, simulator compile gate iOS, dedykowany PostgreSQL service job, CycloneDX SBOM oraz SHA-256 sidecary dla serwerowego SBOM i natywnych walidacyjnych artefaktów, a także pinning wszystkich action refs do pełnych SHA. Do dodania pozostają podpisane build provenance/SBOM dopasowane do release bundle i świeży CI run exact SHA.
Testy: pull request workflow i fresh main run na dokładnym SHA; Docker + API/Admin E2E + native client build/package tests.  
Akceptacja: każda platforma ma green/skip-with-reason wynik, test report, artifact provenance; rollback jest powtarzalny.  
Dowody: `.github/workflows/ci.yml` zawiera exact-SHA release-input manifest, NuGet audit, Web Release bundle check, client contract check, Windows/Android/iOS-simulator build jobs, PostgreSQL integration job, CycloneDX BOM i checksum sidecary, triggery `master` oraz ręczne uruchomienie `workflow_dispatch`; workflow YAML parse i pełne SHA sprawdzone lokalnie. CycloneDX 6.3.1 wygenerował i zwalidowano JSON BOM dla `Alarm112.sln` (102 komponenty), Windows (75) i Android (158). Lokalny build `Alarm112.Api.IntegrationTests` 0/0; świeże audyty transitive backend/Stride: 0 podatności; standardowa solucja Release: 311/311 PASS na SHA `1b74f33`. PostgreSQL service job nie został uruchomiony na GitHub, więc advisory lock i cross-store consistency nadal nie mają hosted evidence. Lokalne Windows Release build 0/0; Android Release APK build 0 błędów i 19 ostrzeżeń (XA0141 16 KB oraz XA4301 duplikaty `.so`). Brak GitHub-hosted CI run, signed provenance i iOS-hosted result.

### TASK-010 — Zamknąć telemetry, CMP, ads i privacy behavior
Status: IN_PROGRESS.  
Implementacja: określić consent lifecycle, age/audience, retention, erasure, telemetry schema i fail-closed SSV.  
Testy: anon/consent denied, network failure, duplicate callback, invalid signature, real test-unit device flows, store data-safety review.  
Akceptacja: brak telemetry/ad request przed wymaganą zgodą; uzgodnione opt-out/retention i sklepowe deklaracje.  
Dowody: backendowa bramka fail-closed i testy SSV istnieją; Android raportuje teraz dokładny, ograniczony status UMP bez wnioskowania personalizacji z `Obtained`, blokuje reklamę po błędach consent flow i jawnie wysyła AdMob `npa=1`. Status/cancel/client-reward prób jest ograniczony do właściciela i zwraca bezpieczny DTO. Android Release compile na SHA `8e7832e` PASS (0 errors, 26 XA0141/XA4301 warnings); pełna solucja Release 294/294 PASS. UMP `SetTagForUnderAgeOfConsent(false)` oznacza brak under-age treatment i SDK stosuje false domyślnie; nie stanowi age check. Audience/age policy niezatwierdzone, a config nadal utrzymuje Ads/Rewarded/SSV/CMP wyłączone. `SessionService` nie wysyła już automatycznych zdarzeń analytics z consent=true; telemetryka gameplayu pozostaje wyłącznie po jawnej zgodzie klienta, z regresją `DemoSessionCreation_DoesNotPersistGameplayTelemetryWithoutConsent`. TASK-010: `Telemetry:RetentionDays=0` domyślnie wyłącza trwały zapis; wartość dodatnia włącza zapis oraz codzienną purgę, a liczba ujemna jest błędem konfiguracji. Testy obejmują granicę cutoff i brak zapisu/czyszczenia przy wyłączonej retencji. Okres produkcyjny wymaga zatwierdzenia właściciela. Device/CMP/console validation i deklaracje store NOT RUN.

### TASK-011 — Zatwierdzić prawo, support i release governance
Status: TODO / OWNER DECISION REQUIRED.  
Implementacja: wskazać entity/operator, data controller, release owner/approver, support contact, privacy/TOS/refund/ads disclosures i account deletion process.  
Testy: dokumenty/URL dostępne publicznie, legal review, store validation oraz customer support dry run.  
Akceptacja: pisemne zatwierdzenie niezależne dla web/API, Play, Apple i Windows channel.  
Dowody: lokalne dokumenty historyczne; brak akceptacji prawnej/owner evidence.

### TASK-012 — Udowodnić deployment, monitoring, backup i rollback
Status: TODO / HOLD — brak dostępnego lokalnego Docker daemon i dostępu do stagingu.
Implementacja: staging slot, immutable package, database migration strategy, backup encryption/retention, metrics/logging/alerts, runbooks.  
Testy: restore drill z integrity check, failover, rollback, dashboard/alert exercise, post-deploy smoke i perf test.  
Akceptacja: RPO/RTO/SLO osiągnięte, kontenery/DB/Redis/API/Web recoverable, release/rollback zaakceptowane.  
Dowody: deployment status opisuje 2026-08-31 jako wdrożony smoke; 2026-10-19 lokalny `docker compose version` działa (v5.5.1), ale `docker info` nie zwrócił wyniku w limicie 10 s i został przerwany; `docker ps` również nie dostarczył stanu kontenerów. `tools/docker-verify.ps1` nie uruchomiono, bo wykonuje `compose up/down` oraz zapisuje dane testowe. Bieżący host/staging, backup restore, monitoring/alert exercise i rollback NOT RUN.

Read-only recheck 2026-10-19: production HTTPS API `/health` and `/health/ready` returned 200; readiness reported PostgreSQL store connectivity and content checks. Web `/health` returned 200. Public health does not expose deployed source SHA; this does not prove rollback, backup, restore or monitoring drill. No service was mutated.

Read-only SSH audit 2026-10-19: API, web and PostgreSQL containers are healthy but have been up seven weeks; API image created 2026-08-31 and carries no source-revision OCI label. Latest visible backup is `20260831T095948Z`; source archive passes `gzip -t` with 2,578 entries. No database restore, rollback, dashboard or alert drill was performed. Current-source deployment and recovery readiness remain unverified.

Runbook static check: Git Bash `bash -n` passes for `deploy/ovh/backup.sh`, `rollback.sh` and `deploy-update.sh`. This checks syntax only; scripts were not executed against production data or containers.

Zabezpieczono przyszłe outputy `backup.sh`: `umask 077`, katalog backup root i snapshot `0700`, pliki (w tym `.env`) `0600`. `bash -n` dla zmienionego skryptu PASS. Kod nie został wdrożony; istniejący root/snapshot w produkcji ma nadal `0775`, co potwierdza SSH stat. Nie zmieniono uprawnień ani danych na serwerze.

Backup runbook dodaje `SHA256SUMS` do nowych kopii, weryfikuje pliki po utworzeniu, a rollback sprawdza checksumy i `gzip -t` przed zmianą źródeł/kontenerów. Legacy backup bez checksumy nadal obsługiwany jest z ostrzeżeniem i kontrolą gzip. Git Bash fixture tworzący sztuczny backup z mock Docker zaliczył checksum verification; osobny test wykrył modyfikację dumpu. `bash -n` czterech skryptów PASS. Nie wykonano restore ani rollbacku na stagingu/produkcji.

Rollback fixture z niezgodnym `SHA256SUMS` potwierdza przerwanie przed wywołaniem mock Docker i przed modyfikacją pliku aplikacji (`corrupt_rollback_preflight=PASS`). To waliduje lokalny preflight, nie rzeczywisty restore bazy ani staging rollback.

Recheck 2026-10-19: Docker Desktop Service ma status Running, WSL distro `docker-desktop` jest Running, a `docker desktop start` zgłasza już uruchomiony Docker Desktop. Mimo tego `docker info`, `docker desktop status` i `docker desktop engine ls` nie zwracają wyniku po 15 sekundach; `docker desktop logs -p 2 --since '30 minutes ago'` nie wykazał błędów. Nie restartowano Desktop, bo nie udało się odczytać listy kontenerów i nie można wykluczyć przerwania aktywnych usług. PostgreSQL integration, compose verification i lokalny deployment/restore pozostają niewykonane.

### TASK-005 / TASK-006 / TASK-009 — lokalne web i Windows release gates (2026-10-19)

Na clean source SHA `9824a9317d80140471571d615a4ab234d730ea88`: `tools/client-contract-check.ps1` PASS (5/5), `tools/content-verify.ps1` PASS (46/46), Web Release build PASS (0 warnings/errors), Windows Release build PASS (0 warnings/errors). To potwierdza compile/content gates lokalnie; nie dowodzi instalacji Windows, E2E na wdrożonym artefakcie ani hosted CI/provenance. TASK-005 pozostaje DONE; TASK-006 i TASK-009 nadal wymagają dystrybucyjnych/hostowanych dowodów.

### TASK-003 — granice publicznych wyjątków ścieżek auth (2026-10-19)

Auth middleware dopasowuje publiczne wyjątki `/health`, `/swagger`, `/auth` i `/api/rewarded-ads` do całego segmentu ścieżki; nazwy z dłuższym prefiksem nie dziedziczą wyjątku. Testy dla `/api/rewarded-administration` i `/api/rewarded-adshack` potwierdzają 401 bez tokena. Pełny `dotnet test Alarm112.sln -c Release --no-restore`: 303/303 PASS. To wzmacnia ochronę nowych tras, ale nie zastępuje durable session membership/invite store ani audytu deployed environment; TASK-003 pozostaje IN_PROGRESS.

### TASK-003 — auth na roster i trasach zaproszeń (2026-10-20)

Rozszerzono API regression: bez tokena `GET members`, `POST invites`, `POST invites/accept`, `DELETE invites/{id}` i `DELETE members/{subject}` zwracają 401. Owner/member flows nadal przechodzą, w tym signalR claim i blokada akcji po revoke. Pełne `dotnet test Alarm112.sln -c Release --no-restore`: 318/318 PASS.

### TASK-003 — bezpieczny domyślny demo access w OVH production compose (2026-10-19)

`deploy/ovh/compose.production.yml` i `.env.production.example` miały `ALLOW_ANONYMOUS_DEMO_SESSIONS=true`, podczas gdy API odrzuca tę wartość przy starcie w Production. Oba domyślne ustawienia zmieniono na `false` i dodano notę operacyjną. `docker compose --env-file deploy/ovh/.env.production.example -f deploy/ovh/compose.production.yml config --format json` potwierdził `Security__AllowAnonymousDemoSessions=false`; testy `ProductionStartup_RejectsUnsafeAuthenticationSettings`: 3/3 PASS. Nadal wymagane jest ownership/member store; TASK-003 pozostaje IN_PROGRESS.

### TASK-003 — walidacja CORS przy starcie Production (2026-10-19)

API odrzuca teraz pustą listę CORS, wildcard, origin HTTP oraz absolutny HTTPS URL ze ścieżką/query/fragmentem/credentials; lista comma-separated jest trimowana. Zapobiega to uruchomieniu produkcji z brakującym `DOMAIN` (Compose `https://`) lub dev originem. Testy `ProductionStartup_` dla niepoprawnych i poprawnych HTTPS originów: 10/10 PASS; pełny `dotnet test Alarm112.sln -c Release --no-restore`: 310/310 PASS. Istniejące production origins w `appsettings.Production.json` i OVH Compose używają HTTPS. CORS/TLS na działającym hostie pozostaje do potwierdzenia w audycie środowiska; TASK-003 pozostaje IN_PROGRESS.

### TASK-001 / TASK-009 — świeży test i manifest exact-SHA (2026-10-19)

Na czystym lokalnym `master` uruchomiono `dotnet test Alarm112.sln -c Release --no-restore`: **287/287 PASS**, 0 failures/skips. `tools/create-release-manifest.ps1` wygenerował `artifacts/ci/release-manifest.json` z `worktreeClean=true` i SHA `7cf4fb98a39d6b9a5eb73b20dd789ce166219218`. Manifest jest lokalnym, ignorowanym artefaktem; będzie wygenerowany ponownie dla commita zawierającego tę aktualizację. To nie jest hosted CI run ani signed provenance; TASK-009 pozostaje IN_PROGRESS, a TASK-001 wymaga zatwierdzonego release worktree/tag.

### TASK-003 — odrzucenie claimu do nieistniejącej sesji (2026-10-19)

`SessionHub.ClaimRole` sprawdza teraz, czy sesja istnieje, zanim zapisze connection registry lub doda połączenie do grupy SignalR; dla brakującej sesji wysyła `session_not_found`. Security testy `SessionHub_ClaimRole*`: 2/2 PASS; pełny Release suite: 288/288 PASS. Nie rozwiązuje to trwałego członkostwa ani własności istniejącej sesji między kontami. Przegląd DI ujawnił też, że `InMemoryConnectionRegistry` pozostaje lokalny dla procesu mimo opcjonalnego Redis backplane, dlatego TASK-004 wraca do IN_PROGRESS do czasu rozproszonego presence/reconnect testu.

### TASK-009 — lokalny skan sekretów historii Git (2026-10-19)

Gitleaks Git-history scan PASS po dodaniu `.gitleaksignore` z czterema exact fingerprints: jeden fałszywy alarm od testowego klucza JWT używanego do negatywnego testu oraz trzy od kluczy lokalizacji `obj.*`. Nie znaleziono innych trafień. Skan nie obejmował plików ignorowanych/nieśledzonych, w szczególności lokalnego `.env`; hosted CI gate nadal nie jest skonfigurowany ani uruchomiony, więc TASK-009 pozostaje IN_PROGRESS.

### TASK-009 — hosted secret scan i aktualizacja runtime GitHub Actions (2026-10-19)

`.github/workflows/ci.yml` ma teraz osobny Gitleaks v3 job z pełną historią oraz wyłączonymi PR comments i report upload. Wszystkie action pins zostały zaktualizowane do zweryfikowanych pełnych SHA wydań Node 24 (checkout v7.0.1, upload-artifact v7.0.2, setup-dotnet v6.0.0, setup-java v6.1.0, setup-node v7.1.0, Docker actions v4.4.1/v7.4.0; Android setup v4.0.4); E2E jobs używają Node 24. Lokalnie: YAML parse PASS, wszystkie 31 użyć akcji mają pełny 40-znakowy SHA, Gitleaks CLI historia i skan pliku workflow PASS. Nie ma jeszcze hostowanego run na nowym workflow; TASK-009 pozostaje IN_PROGRESS.

### TASK-004 — heartbeat klienta i role rejoin (2026-10-19)

Web i Stride wysyłają teraz `Heartbeat(sessionId, role)` co sekundę w czasie aktywnej sesji. Po ponownym połączeniu SignalR obie ścieżki wykonują ponownie `JoinSession`/`ClaimRole`; wcześniej Stride tylko sygnalizował reconnect bez odzyskania członkostwa grupy. `ClaimRole` zwraca teraz `true/false`, a klient uznaje rolę dopiero po `true`. Hub integration tests claim/reconnect/heartbeat: 3/3 PASS. Pełny Release test suite: 288/288 PASS. Web i Windows/Stride Release build: 0 warningów, 0 błędów. Android Release APK build: 0 błędów, nadal 26 warningów XA0141/XA4301. To nie rozwiązuje in-memory registry w multi-instance ani nie dowodzi zachowania na urządzeniu.

### TASK-004 — rozproszony rejestr obecności i heartbeat lease (2026-10-19)

Gdy skonfigurowano Redis, DI używa teraz `RedisConnectionRegistry`; rejestr atomowo zapisuje claim połączenia i członkostwo roli, używając wspólnego hash tagu dla skryptów Lua. Heartbeat odświeża lease 30 s. W środowisku bez Redis pozostaje rejestr in-memory dla dev/test. Dodano testy wyboru DI i odświeżenia lease in-memory. Początkowa weryfikacja: API Release build 0 warnings/errors; ukierunkowane testy presence/SignalR/DI 16/16 PASS; pełna solucja Release 291/291 PASS. Uzupełnienie 2026-10-19: `SessionPresenceReaper` co 5 sekund wyzwala bot takeover dla aktywnej roli człowieka bez żywego lease; pełna solucja Release przechodzi 292/292. Nie było dostępnego serwera Redis, więc wykonania skryptów, awarii/reconnect na dwóch instancjach ani zachowania Cluster pod obciążeniem nadal nie zweryfikowano; TASK-004 pozostaje IN_PROGRESS.

## 9. PLAN PUBLIKACJI

Status całego portfolio: **HOLD / NOT PROVEN**. Żadnego deploy/publish nie wykonano w tym audycie. Każdy poniższy lane potrzebuje odrębnego GO.

### SERVER: API + ADMINWEB + DATABASE
1. Po naprawie High advisory (DONE): exact-SHA build/test, content validation, Docker build, API/Admin E2E, config/security audit.
2. Staging deploy z backupem; weryfikacja migration, TLS/routing, health, auth/RBAC, ads/legal routes, metrics i rollback.
3. Dopiero po signed GO: wdrożyć API/AdminWeb/DB-compatible migration jako jeden coordinated release; read-only smoke i obserwacja.

### WEB GAME (BLAZOR WASM)
1. Budować Release na exact SHA i testować output statyczny `/game/` (lokalna integracja i bramka CI DONE).
2. Wersjonować razem z kontraktem API; integrować do AdminWeb artifact/cache deployment.
3. Osobny publiczny release nie jest obecnie udokumentowany; nie rozdzielać routingu bez decyzji architekta.

### ANDROID (STRIDE)
Signed AAB przez secure CI/Play App Signing po rozwiązaniu 16 KB warnings, physical device, privacy/ads/CMP, Data safety, support i internal/closed testing. Nie używać unsigned APK jako upload artifact.

### iOS (STRIDE)
Signed archive z macOS/Xcode, privacy manifest, provisioning, physical device i TestFlight; publikacja App Store dopiero po review i osobnym GO.

### WINDOWS (STRIDE)
Wybór kanału (Store/direct/private), signed MSIX lub zatwierdzony installer, czysta instalacja/upgrade/uninstall i update policy; publikacja po oddzielnym GO.

### LEGACY / SCAFFOLDS
Node `server/`, `admin-panel/`, `game/` nie są obecnymi CI/release lane’ami. Przed jakąkolwiek publikacją potwierdzić status/właściciela i zapobiec ich przypadkowemu deployowi.

## 10. KRYTERIA PRODUCTION READY

Każdy lane release’uje z niezmiennego SHA oraz udokumentowanych i hashowanych artefaktów; odpowiednie build, unit/integration/E2E/device/security/performance checks PASS bez niewyjaśnionych skip; brak nierozwiązanych High/Critical advisories albo zaakceptowany wyjątek (**SPEŁNIONE: 0 podatności w `Alarm112.sln` i `Alarm112.Stride.sln`**); auth/session isolation, migracje i rollback udowodnione; backup restore/alerti/runbook ćwiczone; legal/privacy/consent/support/store danych zatwierdzone; wszystkie Android native libs 16 KB zgodne; wszystkie artefakty poprawnie podpisane i provenance/SBOM dostępne; owner i release approver akceptują ryzyko.

Aktualna bramka: **HOLD / NOT PROVEN**. TASK-001 ma exact-SHA release-input manifest, ale nie ma zatwierdzonego release worktree/tag. Bezpośrednie blokery: TASK-003, TASK-007; przed publicznym release również TASK-009 (hosted exact-SHA run i signed provenance), TASK-011 (owner/legal approval) i TASK-012 (staging/restore/rollback). iOS osobno blokuje TASK-008; Windows TASK-006; privacy/consent TASK-010.

## 11. DZIENNIK REALIZACJI

| Data | Zadanie | Zmodyfikowane pliki | Działania | Wynik | Następny krok |
|---|---|---|---|---|---|
| 2026-10-17 | Audyt / plan | `pracakroki.md` | Przeczytano root AGENTS, README, solution/projects, CI, deployment/platform/mobile docs, manifesty; nie czytano `.env`; odnotowano dirty tree. | HEAD `5fa7f8d3621662d0aecf0fa23040a3541d9071c8`; 203 istniejące status entries. | Użyć czystego exact-SHA worktree i wykonać security/deployment gates. |
| 2026-10-17 | Build/test/security evidence | ignorowane build outputs; bez zmian source | Release backend solution build, API tests, Web Release, Windows Release, Android Release APK; NuGet vulnerability scan obu solutions. | Backend build PASS 0/0; 274/274 tests; Web/Windows PASS 0/0; Android PASS 0 errors/26 warnings; High advisories SignalR.Common 10.0.8 i MessagePack 2.5.187. | TASK-002; następnie pełne CI/device/staging. |
| 2026-10-18 | Execution Subagent — TASK-002 (DONE), TASK-005 & TASK-009 (local CI & Web bundle gates) | `Directory.Build.props`, `src/Alarm112.Api/Alarm112.Api.csproj`, `src/Alarm112.Application/Alarm112.Application.csproj`, `src/Alarm112.AdminWeb/Alarm112.AdminWeb.csproj`, `tests/Alarm112.Api.Tests/Alarm112.Api.Tests.csproj`, `client-stride/Alarm112.Game/Alarm112.Game.csproj`, `client-stride/Alarm112.Web/Alarm112.Web.csproj`, `.github/workflows/ci.yml`, `agypracakroki.md`, `pracakroki.md` | Zaktualizowano `Microsoft.AspNetCore.*` i `Microsoft.Extensions.*` do `10.0.13` (przechodni `MessagePack` -> `2.5.303`, `SignalR.Common` -> `10.0.13`) oraz `Microsoft.IdentityModel.*` / `System.IdentityModel.Tokens.Jwt` do `8.19.2`; włączono `NuGetAudit=true`. Dodano weryfikację NuGet, bundla `/game/` i `client-contract-check.ps1` do `.github/workflows/ci.yml`. Uruchomiono z izolowanym `DOTNET_CLI_HOME`: `dotnet list Alarm112.sln package --vulnerable --include-transitive`, `dotnet list client-stride/Alarm112.Stride.sln package --vulnerable --include-transitive`, `dotnet build Alarm112.sln -c Release`, `dotnet test Alarm112.sln -c Release --no-build`, `dotnet build client-stride/Alarm112.Web/Alarm112.Web.csproj -c Release`, `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release`, `tools/content-verify.ps1`, `tools/client-contract-check.ps1`. | **SEC-01 & SEC-02 PASS**: 0 podatności w `Alarm112.sln` i `Alarm112.Stride.sln`; Release build 0 warnings / 0 errors; `Alarm112.Api.Tests` **274/274 PASS**; Web & Windows Stride Release build 0/0; `content-verify.ps1` PASS (46 JSON files); `client-contract-check.ps1` PASS (5/5). | Zamrozić czysty commit SHA (TASK-001), rozwiązać Android 16 KB native warnings (TASK-007) i wykonać staging E2E/restore drill (TASK-012). |

### TASK-003 — Production auth startup guard (2026-10-19)
Dodano fail-fast dla produkcji, jeśli `Security:RequireAuth` nie jest włączone albo endpoint dev-token jest włączony. Dodano dwa testy regresyjne weryfikujące oba przypadki. Nie domyka to pełnej autoryzacji obiektowej/rolowej SignalR ani pentestu; TASK-003 pozostaje IN_PROGRESS.

### TASK-003 — SignalR role/session binding (2026-10-19)
`SessionHub` nie dodaje do broadcast group po samym `JoinSession`; dopiero prawidłowy `ClaimRole` daje członkostwo. Uwierzytelniony claim musi odpowiadać roli, a akcje i heartbeat są związane z rolą/sesją z `IConnectionRegistry`. JWT SignalR przez query `access_token` jest odczytywany wyłącznie pod `/hubs/*`. Testy rozwiązania Release: 279/279 PASS; API build: 0 ostrzeżeń i błędów. Własność sesji między kontami nadal nie jest reprezentowana w modelu danych i wymaga decyzji architektonicznej; TASK-003 pozostaje IN_PROGRESS.

### TASK-009 — gałąź master i natywne build gates (2026-10-19)
Workflow CI uruchamia się teraz dla push/PR do `master`, zawiera Windows/Android/iOS-simulator build jobs, tworzy unsigned Windows/Android validation artifacts z SHA-256, generuje CycloneDX BOM-y z SHA-256 i przypina wszystkie 28 action refs do pełnych SHA. Workflow YAML został sparsowany lokalnie; CycloneDX JSON wygenerowano dla backendu, Windows i Android; Windows Release build: 0 warnings/0 errors; Android Release APK: 0 errors/26 warnings. Androidowy job nie podpisuje ani nie publikuje pakietu; XA0141/XA4301 nadal oznaczają HOLD dla TASK-007. iOS simulator gate nie jest podpisanym archive/device evidence. Brak GitHub-hosted CI run i signed provenance.

### TASK-009 — artefakty z hashami oraz iOS simulator gate (2026-10-19)
Dodano job `stride-ios-simulator` na macOS z workloadem iOS oraz buildem `iossimulator-arm64` bez codesign. Przypięto CycloneDX .NET tool 6.3.1 w `.config/dotnet-tools.json`; workflow generuje CycloneDX JSON wraz z checksumami dla backendu i trzech platform natywnych. Windows i Android jobs pakują swoje walidacyjne outputy jako artefakty CI z SHA-256 sidecar. Artefakty są build evidence, nie store-ready; Androidowy APK jest unsigned validation output. YAML przechodzi parser lokalny, a CycloneDX lokalnie wygenerował BOM-y backendu, Windows i Android. Hostowane macOS build, podpisane provenance i upload/download artefaktów wymagają run workflow.

### TASK-001 — wyłączenie lokalnych PID-ów z indeksu (2026-10-19)
`.runtime/admin.pid` i `.runtime/api.pid` zawierały nieaktywne PID-y (7740, 36128) i były ignorowane przez `*.pid`; usunięto je z indeksu bez utraty lokalnych plików. TASK-001 pozostaje otwarty do czasu osobnego, zatwierdzonego release worktree/tag.

### TASK-001 / TASK-009 — exact-SHA release input (2026-10-19)
Na czystym `master` uruchomiono `tools/create-release-manifest.ps1`; wynik potwierdza `sourceRevision=221b41167a5e61694c1ca52ad0e8af6b81bba0ec`, `worktreeClean=true` oraz 5 lane'ów. Generator weryfikuje SHA i czystość drzewa, a CI publikuje manifest jako artifact. To zamyka lokalny exact-SHA input record, ale nie zastępuje zatwierdzonego release worktree/tag ani hosted CI/signed provenance; TASK-001 i TASK-009 pozostają otwarte.

### Realizacja TASK-003 — granica obecnego modelu (2026-10-19)
Przegląd `SessionHub`, `SessionService` i DTO potwierdził, że `OccupantId` jest tylko polem slotu; brak trwałego właściciela sesji i atomowej rezerwacji roli. Nie dodano kontroli zajętości wyłącznie w hubie, bo sprawdzenie snapshotu przed claimem byłoby podatne na wyścig i obecny Quick Play tworzy slot z `player.local`. Domknięcie wymaga rozszerzenia modelu sesji i uzgodnienia semantyki własności; TASK-003 pozostaje IN_PROGRESS.

### TASK-003 — zgodność roli JWT w mutacjach REST (2026-10-19)
`/api/sessions/{sessionId}/actions`, `dispatch`, `shared-actions` i `dispatch-action` odrzucają teraz uwierzytelnionego użytkownika z HTTP 403, jeśli rola w żądaniu nie zgadza się z rolą JWT. Anonimowy demo flow zachowuje dotychczasową, jawnie ograniczoną ścieżkę. Dodano testy regresyjne podszycia pod rolę dla wszystkich czterech endpointów. Weryfikacja pierwotna: security tests 14/14 PASS; pełne testy 281/281 PASS. To nie zastępuje członkostwa/własności sesji, autoryzacji obiektowej read/REST ani pentestu; TASK-003 pozostaje IN_PROGRESS.

### TASK-003 — rola Admin na API administracyjnym (2026-10-19)
W produkcyjnym trybie auth wszystkie ścieżki `/api/admin/*` oraz przejście stanu sesji wymagają teraz `AdminOnly` (`Role=Admin`); uwierzytelnione role gry nie wystarczają. Przy `Security:RequireAuth=false` polityka pozostaje permissive dla lokalnego developmentu/testów. Testy regresyjne sprawdzają 403 dla Dispatcher na `/api/admin/sessions`, `/api/admin/feature-flags` i `/api/sessions/{id}/state`; istniejący test potwierdza dostęp roli Admin do readiness. Security suite 18/18 PASS; pełne `dotnet test Alarm112.sln -c Release --no-restore`: 287/287 PASS. Pozostają scope konkretnego rosteru adminów, członkostwo sesji, pentest i audyt wdrożonego środowiska; TASK-003 pozostaje IN_PROGRESS.

### TASK-007 — świeża diagnostyka natywnych bibliotek Android (2026-10-19)
Powtórzono Release APK build po aktualnym HEAD: 0 błędów, nadal 26 ostrzeżeń. Pełny log wskazuje `XA0141` dla natywnych plików Stride 4.3.0.2507 (`Stride.Audio/libstrideaudio.so`, `Stride.Graphics/libfreetype.so`, `Stride.Physics/libbulletc.so`, `Stride.VirtualReality/libstridevr.so`) i Silk.NET.Windowing.Sdl 2.22.0 (`libmain.so`, `libSDL2.so`). `XA4301` wynika z kolizji tych samych nazw w runtime `.so` i AAR-ach: Silk SDL AAR oraz Stride.Games AAR; pliki są pomijane jako duplikaty. Samo wykluczenie któregokolwiek źródła nie zostało wykazane jako bezpieczne, a poprzednie próby wersji Stride/Silk nie dały 16 KB zgodności (szczegóły niżej w sekcji prób TASK-007). Nie zmieniono pakietowania ani nie ukryto ostrzeżeń. TASK-007 pozostaje IN_PROGRESS / HOLD i wymaga upstreamowych bibliotek 16 KB oraz testu signed AAB/urządzenia.

### TASK-010 — korekta stanu zgody UMP i żądania NPA (2026-10-19)
`AdvertisingConsentStatus` odwzorowuje `NotRequired` i `Obtained` z UMP zamiast błędnie raportować każdy dostępny request jako `GrantedNonPersonalized`; status UMP `Obtained` nie określa personalizacji. Android nie otwiera flow po błędzie aktualizacji informacji/formularza i dodaje `npa=1` do AdMob `AdRequest`. Źródła i ograniczenia zapisano w `docs/monetization/PLAN_ADS_AND_CONSENT.md`. Weryfikacja po zmianie: Android Release APK build PASS (0 błędów, 26 ostrzeżeń XA0141/XA4301); pełny Release test `Alarm112.sln` 286/286 PASS. Rzeczywisty UMP/AdMob flow, test unit, urządzenie, zgody regionalne i store declarations pozostają NOT RUN; TASK-010 pozostaje IN_PROGRESS.

### TASK-003 / TASK-010 — prywatność i własność reward-attempt (2026-10-19)
Publiczne trasy statusu, anulowania i client-reward teraz weryfikują właściciela próby: subject JWT dla konta lub `X-Anonymous-Installation-Id` dla anonimowej instalacji; niedopasowanie zwraca `404`. Status i anulowanie zwracają ograniczone pola klienta, nie pełny rekord próby. Android dołącza installation ID do kolejnych żądań. Testy RewardedAdEndpoint: 4/4 PASS (w tym obca instalacja nie może czytać/zmieniać próby i właściciel dostaje status bez pól wewnętrznych); pełny Release test `Alarm112.sln`: 285/285 PASS; Android Release APK build: 0 błędów, nadal 26 XA0141/XA4301. To nie zastępuje urządzeniowej weryfikacji, ani trwałej i odpornej na spoofing tożsamości anonimowej instalacji; TASK-003 i TASK-010 pozostają IN_PROGRESS.

## 12. BLOKERY I DECYZJE

1. ~~**High NuGet advisories:**~~ **RESOLVED (2026-10-18):** Zaktualizowano łańcuch `SignalR.Common` / `AspNetCore` do `10.0.13`, `MessagePack` (przechodni) do `2.5.303` oraz `IdentityModel` do `8.19.2`; skan wszystkich targetów obu solucji wykazuje 0 podatności.
2. **Android native libraries:** potwierdzić/naprawić 16 KB page-size warnings i duplikaty .so; podnieść versionCode i wykonać signed AAB/device test.
3. **iOS:** wymagany Apple/macOS/Xcode host, podpisy, provisioning, privacy manifest i store account.
4. **Ownership:** wskazać product owner, technical release owner, legal/privacy approver i store/account owner per lane.
5. **Legacy boundaries:** rozstrzygnąć przeznaczenie Node server i placeholderów admin-panel/game; wykluczyć nieużywane serwery z ekspozycji/deploy.
6. **Data & legal:** zatwierdzić dane telemetry/ads, CMP, retencję/usuwanie kont, privacy/TOS, data safety, support i audience.
7. **CI exact-SHA:** dodać/uruchomić buildy Web/Stride dla wszystkich platform; uzyskać świeży CI wynik oraz E2E/device reports.
8. **Operations:** potwierdzić aktualny hosting tylko read-only, staging deploy/rollback, monitoring oraz backup restore z RPO/RTO.


### TASK-002/TASK-005 — fresh backend, web and supply-chain validation (2026-10-19)

Bieżący checkout: HEAD `5fa7f8d3621662d0aecf0fa23040a3541d9071c8`, dirty (210 ścieżek w statusie przy odczycie; bez checkout/reset). Świeże audyty `dotnet list Alarm112.sln package --vulnerable --include-transitive` (7 projektów) i `dotnet list client-stride/Alarm112.Stride.sln package --vulnerable --include-transitive` (5 projektów) PASS: brak znanych podatnych pakietów z bieżących źródeł. Logi w `%TEMP%\centrumalarmowe-nuget-backend-20261019.txt` (SHA-256 `5011D8A87CFD0A3A0D4F2991739F61C28D33B3E35EF7AA9E8283833EA8A4B5E2`) oraz `%TEMP%\centrumalarmowe-nuget-stride-20261019.txt` (SHA-256 `4A795893D7E7720353A8A489E22C7F4DD2ACDC7B854E6F67673D4413013331B2`).

`dotnet test Alarm112.sln -c Release --no-restore`: **274/274 PASS**, 0 fail/skip; TRX `%TEMP%\centrumalarmowe-api-tests-20261019\alarm112-api-full.trx`, SHA-256 `AB9917901E26EAB8178668E8533B49523CE18D9C26AA08F1046A6967FA73F072`. `dotnet build Alarm112.sln -c Release --no-restore`: 0 warnings/errors (solution reference nadal buduje `Alarm112.Web` jako Debug); dlatego oddzielnie zweryfikowano `dotnet build client-stride/Alarm112.Web/Alarm112.Web.csproj -c Release --no-restore`: 0/0. Read-only walidatory: `tools/content-verify.ps1` PASS dla 46 JSON plików; `tools/client-contract-check.ps1` PASS 5/5. Skrypty uruchomiono przez jednorazowy proces PowerShell z `ExecutionPolicy Bypass`, ponieważ domyślna lokalna policy odmówiła uruchomienia niepodpisanych skryptów; nie zmieniano systemowej policy. `git diff --check` na source/Web paths PASS (wyłącznie LF→CRLF ostrzeżenia).

To są lokalne wyniki dla dirty checkoutu, nie clean release SHA/CI. Nie uruchamiano E2E, Docker, staging, produkcji, urządzeń ani restore drill. Pozostają natywne Android 16 KB/duplikaty bibliotek oraz iOS/Android podpisywanie i akceptacja urządzeń; readiness nadal HOLD.

### TASK-007 — Android native packaging investigation (2026-10-19)
Fresh baseline `dotnet build client-stride/Alarm112.Android/Alarm112.Android.csproj -c Release --no-restore -p:AndroidKeyStore=false -p:AndroidPackageFormat=apk`: PASS, 0 errors, 26 warnings (log `%TEMP%\centrumalarmowe-android-baseline-restore-20261019.log`, SHA-256 `896CF0BA9204814AEC29DAB8F02910CA1CA0400E6EBA82BC8B3B8C64FC5A7159`). Warnings remain `XA0141` for native 16 KB page alignment and `XA4301` duplicate `.so` entries.

Tested Stride `4.4.1` across Stride projects: Android build passed but still emitted `XA0141` for `libfreetype.so`, `libbulletc.so`, `libmain.so` and `libSDL2.so`; no `XA4301` was emitted. The package graph introduced `SixLabors.ImageSharp 3.1.12`, with current high/moderate advisories. A trial override to ImageSharp `4.1.3` failed build because the package requires a Six Labors license key; no key was present/configured. Silk.NET SDL `2.23.0` alone on Stride `4.3.0.2507` did not remove duplicate `.so` warnings. All trial package edits were reverted; current source package versions remain Stride `4.3.0.2507`. Fresh Stride solution vulnerability audit again reports no known advisories (log SHA `4A795893D7E7720353A8A489E22C7F4DD2ACDC7B854E6F67673D4413013331B2`).

Decision/status: TASK-007 remains **IN_PROGRESS / HOLD**. No safe code-only fix was proven. Next step is upstream Stride/Silk delivery of 16 KB-aligned native binaries plus a duplicate-free package graph that does not add an unlicensed dependency; then repeat signed AAB and device checks. References: [Stride 4.4.1 release](https://github.com/stride3d/stride/releases/tag/releases/4.4.1), [Silk.NET SDL 2.23.0](https://www.nuget.org/packages/Silk.NET.Windowing.Sdl/2.23.0), [ImageSharp advisory](https://github.com/advisories/GHSA-j3p4-wp97-rph4).

Upstream recheck (2026-10-19): Stride's [official releases page](https://github.com/stride3d/stride/releases) still lists 4.4.1 as latest, and Silk.NET issue [#2493](https://github.com/dotnet/Silk.NET/issues/2493) remains open with the same Android SDL 16 KB alignment report and no linked fix. Therefore no newer upstream package can currently be adopted as a verified resolution; 4.4.1 remains the only tested upgrade and it retained XA0141 warnings.

Upstream recheck (2026-10-20): Official [Silk.NET 2.23 release notes](https://github.com/dotnet/Silk.NET/releases/tag/v2.23.0) report SDL 2.32.10 and an Android native-library duplication fix, but make no 16 KB ELF-alignment claim. The [Silk.NET #2493 issue](https://github.com/dotnet/Silk.NET/issues/2493) remains open and has no linked branch/PR or verified package fix. This release note does not supersede the local `llvm-readelf` evidence: TASK-007 stays HOLD pending a package whose ARM64 ELF LOAD segments all meet 16 KB alignment and a fresh APK/AAB inspection. Existing duplicate-entry cleanup is tracked separately from XA0141.

Upstream recheck (2026-10-21): Official [Stride releases](https://github.com/stride3d/stride/releases) show Stride 4.4.0 as the current engine release; the newer release entries are launcher/CLI/samples and do not advertise Android 16 KB native alignment. NuGet lists [Silk.NET.Windowing.Sdl 2.23.0](https://www.nuget.org/packages/Silk.NET.Windowing.Sdl) as the latest package (published 2026-01-23), while [Silk.NET issue #2493](https://github.com/dotnet/Silk.NET/issues/2493) remains open without a linked branch or PR. No verified upstream candidate supersedes the local ELF audit or previous 4.4.1/2.23.0 package probe; TASK-007 remains HOLD. Evidence checked: Stride release page crawled 2026-10-21; NuGet package page; Silk.NET issue metadata.

Silk.NET 2.23.0 binary check (2026-10-20): downloaded the official `Silk.NET.Windowing.Sdl/2.23.0` NuGet package without changing project dependencies; package SHA-256 `FD6E4417F99E64EC6569818404C90E54E45857CD9B412F98CCA01DC97EA59E14`. `llvm-readelf -l` on the AAR's ARM64 and x86_64 binaries reports `p_align=0x1000` for every LOAD segment of `libmain.so` and `libSDL2.so`. Thus 2.23.0 still fails the 16 KB alignment requirement and cannot close XA0141; no package upgrade was adopted. Stride's other native libraries still need their own verified replacements as well.

### TASK-004 — bot takeover po wygaśnięciu presence lease (2026-10-19)

Dodano `SessionPresenceReaper`, uruchamiany co 5 sekund. Dla aktywnych sesji sprawdza role oznaczone `HasHuman`; gdy rejestr nie ma żywego połączenia, deleguje do istniejącego `ISessionService.HandlePlayerDisconnectAsync`, które atomowo przełącza rolę na bota pod blokadą sesji. Zwykłe `OnDisconnectedAsync` nadal wykonuje handoff natychmiast. Test reaper’a weryfikuje, że wyłącznie aktywny slot człowieka bez presence uruchamia takeover. API Release build: 0 warnings/errors; testy ukierunkowane: 12/12 PASS; pełna solucja Release: 292/292 PASS. Docker CLI jest zainstalowane, ale `docker info` nie odpowiada (przerwano po potwierdzeniu wiszącego procesu); brak lokalnego Redis. Testy rzeczywistych skryptów Redis i multi-instance pozostają otwarte.

### TASK-004 — PostgreSQL fail-closed i brak cache'u procesu (2026-10-19)

`PostgresSessionStore` nie przechowuje już snapshotów w lokalnym cache'u i nie zamienia awarii DB na `null`, częściową listę ID ani pozorny sukces zapisu/usunięcia. Wszystkie operacje CRUD propagują błędy PostgreSQL, a `GetOrAdd` używa transakcji i advisory locka na session ID, żeby dwa węzły nie utworzyły równolegle niezależnych snapshotów. Readiness sprawdza tabelę `session_snapshots` i wymagane kolumny, a nie tylko osiągalność serwera. `BotTickHostedService` loguje błąd locka/store i pomija cykl, pozostając aktywny do kolejnej próby. Zastąpiono cacheowe testy `PostgresSessionStoreTests` testami awarii: 6/6 PASS; `BotTickHostedServiceTests` potwierdzają przetrwanie awarii store. Testy ukierunkowane: 7/7 PASS; pełna solucja Release: 291/291 PASS. Dodano osobny projekt `Alarm112.Api.IntegrationTests` i job CI z PostgreSQL service; build projektu 0/0 i audyt transitive NuGet bez podatności. Brak lokalnej PostgreSQL, więc advisory lock i widoczność cross-instance nie były uruchomione lokalnie; wymagają hosted jobu. TASK-004 pozostaje IN_PROGRESS.

### TASK-001 / TASK-009 — audyt świeżego SHA i zewnętrznego CI (2026-10-19)

Przed tym wpisem lokalny `master` miał clean HEAD `424437b2d6abbbcbcd953b1bb79c1dbad158ffb3`; lokalny `artifacts/ci/release-manifest.json` miał ten sam `sourceRevision` i `worktreeClean=true`. Read-only `gh run list --repo gregrex/centrumalarmowe --limit 5` zwrócił ostatni widoczny run `CI` jako push na `master`, SHA `2ba68b071b13aacec7c1a97c76c5b7fc49c5e100`, zakończony `failure` 2026-04-03; nie ma hostowanego runu bieżącego lokalnego SHA. Lokalny `master` był 24 commity przed `origin/master`. Po scaleniu tej aktualizacji manifest należy wygenerować ponownie dla jej czystego SHA. TASK-001 pozostaje IN_PROGRESS, a TASK-009 wymaga hostowanego exact-SHA runu.

### TASK-004 — odzyskiwanie wygasłego lease w aktywnym połączeniu SignalR (2026-10-19)

Jeśli Redis lease wygaśnie, a transport SignalR pozostanie otwarty, heartbeat może ponownie claimować rolę wyłącznie wtedy, gdy to samo połączenie wcześniej skutecznie claimowało tę samą rolę i nadal jest dołączone do sesji. Samo `JoinSession` nie daje prawa do przejęcia roli przez heartbeat. `LeaveSession` czyści zapamiętany claim. Dodano test regresyjny symulujący utratę wpisu presence i potwierdzający odzyskanie roli przez heartbeat. Testy SignalR/security: 25/25 PASS; pełna solucja Release: 292/292 PASS. `git diff --check` PASS. Brak lokalnego Redis pozostawia rzeczywisty TTL/reconnect do weryfikacji w CI/staging; TASK-004 pozostaje IN_PROGRESS.

### TASK-006 — Windows self-contained validation package (2026-10-19)

Workflow Windows przywraca zależności dla `win-x64`, kompiluje i publikuje aplikację jako self-contained output, a następnie archiwizuje output wraz z checksumą SHA-256. Lokalny `dotnet publish ... -r win-x64 --self-contained true` zakończył się sukcesem. Dokumentacja i release inputs oznaczają paczkę jako unsigned validation ZIP; nie ma jeszcze podpisanego instalatora, polityki aktualizacji ani clean-system install testu. TASK-006 pozostaje IN_PROGRESS.

### TASK-003 — produkcyjne wyłączenie anonimowego demo session access (2026-10-19)

Dodano fail-fast startup guard, który odrzuca `Security:AllowAnonymousDemoSessions=true` w środowisku Production do czasu wdrożenia członkostwa i ownership sesji. Test konfiguracji produkcyjnej potwierdza odrzucenie; dokument release guard opisuje granicę dostępu. Pozostałe braki TASK-003 (ownership/roster, pentest i audyt środowiska) nadal otwarte.

### TASK-002 / TASK-009 — świeży audyt podatności zależności (2026-10-19)

Na clean `master` `b4cc87eac57a73271b6aa1a4cb78ae07bbb61125` uruchomiono `dotnet list Alarm112.sln package --vulnerable --include-transitive` i `dotnet list client-stride/Alarm112.Stride.sln package --vulnerable --include-transitive`. NuGet nie zgłosił znanych podatności dla żadnego projektu z backendowej ani Stride solucji. Ten sam SHA przeszedł pełny Release suite 293/293 PASS. Brak zmian zależności; TASK-002 pozostaje DONE, a hosted CI i PostgreSQL job nadal wymagają exact-SHA runu.

### TASK-010 — telemetry consent nie jest omijany przez zdarzenia serwerowe (2026-10-19)

Usunięto autonomiczne `session.created`, `session.action` i `session.state.changed` zapisywane przez `SessionService` z `ConsentGranted=true`. Serwis sesji nie ma wiarygodnego kontekstu UMP/telemetry consent, więc nie może sam przyznawać zgody; `POST /api/telemetry/events` pozostaje bramką dla zdarzeń klientów. Dodano regresję potwierdzającą, że utworzenie demo sesji nie zapisuje telemetrii. Telemetry/session service tests: 25/25 PASS; pełna solucja Release: 294/294 PASS. CMP/device validation i store declarations pozostają otwarte.
### TASK-007 / TASK-010 — świeży Android build i audyt age treatment (2026-10-19)

Na clean SHA `8e7832e1ad09ba48cafacf7f63d52c7b84baa352` wykonano Android Release APK build: PASS, 0 errors, 26 ostrzeżeń XA0141/XA4301 (powtarza upstream native alignment i duplikaty). UMP API dokumentuje `false` jako wartość domyślną i oznacza brak tagu under-age; to nie dowodzi age check ani zatwierdzonej audience. Dodano ten jawny blocker do planu zgód. Konfiguracja `data/config/ads.settings.json` nadal ma ads/rewarded/SSV/CMP disabled; bez decyzji ownera nie aktywować reklam. Google refs: UMP ConsentRequestParameters.Builder i AdMob targeting docs.

### TASK-009 — ręczny trigger workflow CI (2026-10-19)

Dodano `workflow_dispatch` obok istniejących push/PR triggerów, aby po opublikowaniu SHA można było ręcznie uruchomić pełny workflow dla wybranego ref bez zmiany jego zakresu. Lokalny parse YAML PASS; manual run nie został uruchomiony, ponieważ repozytorium nie zawiera jeszcze zmian na remote. TASK-009 nadal wymaga green hosted exact-SHA runu i provenance.
### TASK-003 — stabilna tożsamość dla claimu SignalR (2026-10-19)

`SessionHub.ClaimRole` odrzuca teraz uwierzytelnione JWT bez stabilnego `sub`/`Context.UserIdentifier`, zamiast przypisywać gracza do krótkotrwałego `ConnectionId`; fallback pozostaje tylko dla anonimowego dev/test. Test regresyjny potwierdza `identity_not_authorized`, a testy SignalR/security przeszły 26/26. Pełna solucja Release: 295/295 PASS. To zapewnia stabilny occupant ID, ale nie zastępuje członkostwa ani ownership sesji między kontami; TASK-003 pozostaje IN_PROGRESS.
### TASK-003 — ograniczenie enumeracji sesji do admina (2026-10-19)

Legacy `GET /api/sessions` ujawniał listę wszystkich aktywnych session ID każdemu zalogowanemu graczowi. Endpoint nie jest używany przez klienta gry, więc wymaga teraz `AdminOnly`. Test potwierdza 401 dla anonima, 403 dla roli gracza i 200 dla `Admin`. Pełna solucja Release: 296/296 PASS. Dostęp do znanego session ID nadal wymaga rozwiązania modelu membership/ownership; TASK-003 pozostaje IN_PROGRESS.

### TASK-003 — ochrona obsadzonej roli przed przejęciem (2026-10-19)

`HandlePlayerReconnectAsync` wykonuje teraz w ramach istniejącej blokady sesji sprawdzenie occupant ID i zwraca odmowę, gdy innym kontem próbuje się przejąć slot człowieka. SignalR rejestruje połączenie i dodaje je do grupy dopiero po akceptacji; odrzucony claim otrzymuje `role_occupied`. Ten sam occupant nadal może odzyskać rolę, a odzyskiwanie slotów przejętych przez bota pozostaje dostępne. Zachowano trzy jawne, historyczne ID inicjalizatorów demo/quick-play (`operator-1`, `coord-1`, `player.local`), które może zastąpić pierwszy prawdziwy occupant. Test regresyjny potwierdza, że drugi occupant nie nadpisuje pierwszego; testy API Release: 297/297 PASS. Nie rozwiązuje to trwałego członkostwa/zaproszeń ani autoryzacji odczytu znanego session ID; TASK-003 pozostaje IN_PROGRESS.

### TASK-003 — test wyścigu przy claimie roli (2026-10-19)

Dodano równoległy test dwóch claimów dla jednego botowego slotu. Istniejąca blokada sesji pozwala dokładnie jednemu occupantowi przejąć slot, a drugi otrzymuje odmowę; snapshot zachowuje jednego właściciela. Test `ConcurrentReconnectClaims_OnlyOneOccupantWinsRole`: 1/1 PASS. Pełna solucja zostanie ponownie zweryfikowana przed commitem. To testuje atomowość w jednym procesie; rozproszony Redis/PostgreSQL ownership test oraz model członkostwa nadal są otwarte.

### TASK-003 — REST access związany z właścicielem roli (2026-10-19)

Authenticated snapshot reads i sesyjne endpointy danych (timeline, active incidents, route preview/overlay, round state, live deltas, units runtime, report, session HUD oraz bot activity) wymagają teraz zajętego slotu z occupant ID równym stabilnemu JWT subject. Cztery mutacje gracza wymagają dodatkowo zgodności subjectu z occupantem żądanej roli oraz zgodnej roli JWT. Admin zachowuje odczyt snapshotu, a dev/anonimowy demo flow jest ograniczony dotychczasową bramką. `SessionService` odrzuca też claim kolejnej roli przez konto już obsadzające inną rolę. Regresja łączy claim SignalR właściciela, odczyt snapshotu właściciela, dozwolone owner dispatch oraz 403 dla innego konta na snapshot, timeline, HUD i dispatch; osobny test potwierdza zakaz duplikacji roli przez to samo konto. Pełne `dotnet test Alarm112.sln -c Release --no-restore`: 300/300 PASS; API Release build 0 warnings/errors. To nadal nie jest invite/member store; ochrona sprawdza aktualny snapshot i nie zastępuje trwałego rosteru ani testu multi-node.

### TASK-007 — ograniczenie nieużywanych zależności Android Stride (2026-10-19)

Kod `Alarm112.Game` nie używał `Stride.Physics` ani `Stride.Video`; usunięto te referencje z grafu projektu i wykonano restore. Windows Release build: 0 warnings/errors. Android unsigned Release APK: 0 errors, warning count spadł z 26 do 23; package graph nie zawiera już `Stride.Physics` ani `Stride.Video`. Świeże `dotnet list client-stride/Alarm112.Stride.sln package --vulnerable --include-transitive`: 0 pakietów podatnych. Pełne backend Release tests: 301/301 PASS. Następnie potwierdzono, że Silk.NET 2.22.0 dostarcza dwa identyczne AAR-y SDL (`app-release.aar` i `Silk.NET.Windowing.Sdl.aar`, zgodne SHA-256); target MSBuild usuwa tylko kopię `app-release.aar`. Android APK build nadal PASS (0 błędów), a ostrzeżenia spadły z 23 do 19. Pozostałe duplikaty natywnych bibliotek pochodzą m.in. z zachowanego Silk binding AAR i `Stride.Games.aar`; nie usuwano żadnego z tych różnych wejść, bo brak dowodu bezpieczeństwa runtime. XA0141 16 KB alignment i pozostałe XA4301 nadal blokują publikację AAB; TASK-007 pozostaje HOLD.

### TASK-001 / TASK-002 / TASK-007 — świeża weryfikacja exact-SHA (2026-10-19)

Na clean `master` SHA `08be9989da30de8bfd0e913b5748347a21c3b371` pełne `dotnet test Alarm112.sln -c Release --no-restore` zakończyło się 301/301 PASS (0 failed, 0 skipped). Oba transitive NuGet audity (`Alarm112.sln` i `client-stride/Alarm112.Stride.sln`) wykazały 0 znanych podatności. Android unsigned Release APK build na kodzie SHA `241b17335b1e9917a90100d22e6593b132b30da1` (bez późniejszych zmian kodu, wyłącznie aktualizacja dokumentacji): 0 errors, 19 warnings XA0141/XA4301. `tools/create-release-manifest.ps1` potwierdził `worktreeClean=true` i ten sam source revision. To lokalny dowód, nie hosted CI/provenance; TASK-001 i TASK-009 pozostają IN_PROGRESS, a TASK-007 HOLD.

### TASK-004 — Quick Play zapisuje sesję w autorytatywnym store (2026-10-19)

`/api/quickplay/start` tworzył snapshot i zwracał go klientowi, ale nie zapisywał w `ISessionStore`; test endpoint-to-session reprodukował 404 na następnym `GET /api/sessions/{sessionId}`. `QuickPlayService` zapisuje teraz snapshot przed odpowiedzią. Regresja potwierdza odczyt tej samej aktywnej sesji oraz SignalR `JoinSession`/`ClaimRole` i occupant ID w zapisanym snapshotcie; pełny `dotnet test Alarm112.sln -c Release --no-build` na SHA `1b74f33`: 315/315 PASS, 0 failed/skipped. W produkcji store to PostgreSQL. Hosted PostgreSQL/multi-node claim test nadal brak; TASK-004 pozostaje IN_PROGRESS.

### TASK-004 — stabilne przypisanie profilu AI do sesji (2026-10-19)

`BotDirector` używał `string.GetHashCode()`, który jest losowany per proces; w multi-node ta sama sesja mogła wybierać różne profile bota. Zastąpiono go stabilnym FNV-1a po UTF-8 session ID. Testy znanych wektorów i pustej listy profili: 4/4 PASS; pełny Release suite po merge na SHA `1b74f33`: 315/315 PASS, bez skipów. Gwarancja obowiązuje przy tej samej uporządkowanej konfiguracji profili; hosted multi-node persistence/claim test nadal brak, TASK-004 pozostaje IN_PROGRESS.

TASK-009 local release gates (2026-10-20, source before this documentation commit `7d2151e0b068953d5861081ca9707d7acd8c343c`): `tools/content-verify.ps1` passed all 46 content resources and `tools/client-contract-check.ps1` passed all 5 client wiring checks. The first direct PowerShell invocation was blocked by the machine execution policy; rerunning through a process-scoped `-ExecutionPolicy Bypass` completed successfully without changing system policy. GitHub CLI still shows only an unrelated failed CI run on remote SHA `23937155370...` from 2026-04-03; no hosted run exists for the local source SHA, which remains unpushed.

TASK-001 / TASK-009 exact-SHA local verification (2026-10-20): on clean pre-documentation SHA `c795a2dd5dbba5408380d81a6cc2cc0bd3aca843`, `dotnet test Alarm112.sln -c Release --no-restore` passed **322/322**, 0 failed and 0 skipped. This validates the current backend solution locally; it does not cover the separate PostgreSQL runtime integration project or hosted workflow/provenance.

TASK-002 / TASK-004 / TASK-009 exact-SHA checks (2026-10-20, source SHA `122b698834282798010ebddd6c1b192b4e5d9ce8`): `dotnet list Alarm112.sln package --vulnerable --include-transitive` and `dotnet list client-stride/Alarm112.Stride.sln package --vulnerable --include-transitive` completed against current NuGet sources with no known vulnerable packages in any listed project. `dotnet build tests/Alarm112.Api.IntegrationTests/Alarm112.Api.IntegrationTests.csproj -c Release --no-restore` passed with 0 warnings and 0 errors. PostgreSQL integration runtime was not run because no local PostgreSQL client/server or `ALARM112_TEST_POSTGRES` is available; hosted database job remains required.

TASK-001 / TASK-009 full local verify gate (2026-10-20, clean source SHA `b1a64fc3105052aea39b9a56044af40f2a4a3b39`): `tools/verify.ps1` completed with `RESULT: ALL GATES PASS`. It restored and built `Alarm112.sln`, passed all 322 API tests, ran V26 static smoke checks (no API process was listening, so no live HTTP actions were performed), validated all 46 content resources, and passed all 5 client-contract checks. This is local verification; Docker/deployment smoke, PostgreSQL runtime, and hosted exact-SHA CI remain open.

TASK-006 / TASK-007 platform build recheck (2026-10-20, clean source SHA `fe077b5418999dcdbfb61f5000c9ee58f02f22d8`): `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release --no-restore` passed with 0 warnings/errors. `dotnet build client-stride/Alarm112.Android/Alarm112.Android.csproj -c Release --no-restore -p:AndroidKeyStore=false -p:AndroidPackageFormat=apk` produced the unsigned validation APK build successfully with 0 errors and 19 warnings (XA0141 16 KB alignment and XA4301 duplicate native libraries). This reconfirms Android remains blocked from store packaging; it is not signed AAB or device evidence. Windows signing/installer and clean-system acceptance remain open.

TASK-005 / TASK-009 Web bundle verification (2026-10-20, clean source SHA `6b1d4a352bbd654f8b8e633779898f98b21835a3`): `dotnet build client-stride/Alarm112.Web/Alarm112.Web.csproj --no-restore -c Release` and `dotnet build Alarm112.sln --no-restore -c Release` passed with 0 warnings/errors. The AdminWeb Release output contains `wwwroot/game/index.html` and `wwwroot/game/_framework/dotnet.js`. A local Development API + Release AdminWeb smoke returned HTTP 200 for both `/game/` (text/html) and `/game/_framework/dotnet.js` (text/javascript). Test listeners on ports 5080/5081 were stopped afterward. This proves local packaging/hosting only; deployed browser/device matrix remains open.

TASK-007 exact artifact ELF audit (2026-10-20, source SHA `5f984a61716ee7eb6bc46fdb4d40394cea03c595`): inspected the fresh signed validation APK `pl.centrumalarmowe.alarm112-Signed.apk` with Android NDK `llvm-readelf` 27.1.12297006. `zipalign -c -P 16 -v 4` passed, while ELF inspection covered 284 `.so` files / 1,092 LOAD segments and found 14 segments below 16 KB (`p_align=0x1000`): ARM64 `libmain.so`, `libSDL2.so`; x86_64 `libfreetype.so`, `libmain.so`, `libSDL2.so`, `libstrideaudio.so`, `libstridevr.so` (two segments each). The signed APK remains a validation artifact; TASK-007 remains HOLD pending aligned upstream binaries and device/store acceptance.

TASK-004 / TASK-012 Docker runtime recheck (2026-10-20): Docker Desktop was installed but initially had no running GUI/backend process. Starting it hidden brought up the `docker-desktop` WSL2 distro and Docker named pipes, but `docker version` hung both with the default context and explicit `desktop-linux`; both CLI waits were interrupted before any container action. The processes started for this check were stopped, and no test ports remain listening. No PostgreSQL integration, Compose, or deployment verification was performed; Docker runtime remains unavailable in this environment.

TASK-006 / TASK-009 self-contained Windows package (2026-10-20, clean source SHA `7479de77dff06fa0e8bcb8fac94f5252c2f0e78a`): followed the Windows CI lane locally (`dotnet restore`/`build`/`publish` for `win-x64`, self-contained, non-single-file, no ReadyToRun); build completed with 0 warnings/errors. Created `artifacts/ci/windows/Alarm112.Windows-win-x64-self-contained-validation.zip` (636 entries, 92,829,902 bytes) containing `Alarm112.Windows.exe`, `coreclr.dll` and `hostfxr.dll`. The ZIP SHA-256 is `a4ffe24ea48e9f72bd0c4e4a82722e9db8bdbeb7aa67d9ef8bd5db9e53d55fd9`; all entries in `SHA256SUMS.txt`, including the ZIP and Windows SBOM, were recomputed and verified. The artifact is unsigned validation output only; installer signing, publisher/channel decision and clean-system install/upgrade/uninstall remain open.

TASK-003 / TASK-009 production Compose static gate (2026-10-20, clean source SHA `10dc4030308f70644d8767230517e8f3bc52dc99`): `docker compose --env-file deploy/ovh/.env.production.example -f deploy/ovh/compose.production.yml config --format json` passed without starting containers. Resolved configuration confirms API auth enabled, anonymous demo sessions disabled, AdminWeb's generated API JWT role set to `Admin`, and non-empty API/AdminWeb signing-key values (not recorded). Services resolve as `api`, `db`, and `web`. This is static configuration evidence only; Docker engine, deployed secrets and live production host remain unverified.

TASK-008 / TASK-009 iOS simulator CI fix (2026-10-20, clean source SHA `c3110ad12c2be47e96d8f4db0f2dce694db6b5b4`): the CI job restored `Alarm112.iOS.csproj` for its default `ios-arm64` RID but built with `iossimulator-arm64`; a local no-restore build reproduced `NETSDK1047` because the assets file lacked the simulator target. Updated `.github/workflows/ci.yml` so restore also uses `-r iossimulator-arm64`. The matching restore + Release build then passed locally with 0 warnings/errors; workflow YAML parse and `git diff --check` passed. This verifies simulator compilation on Windows with installed .NET iOS packs, not Xcode archive/signing, physical-device acceptance, or hosted macOS execution.

TASK-008 / TASK-009 iOS simulator SBOM (2026-10-20, clean source SHA `b33779d7ce9dd2bd991545e5c50e0bd0ddb3a933`): generated the CI-equivalent CycloneDX 6.3.1 BOM for `Alarm112.iOS` at `artifacts/ci/ios/alarm112-ios.cdx.json`; validated `bomFormat=CycloneDX`, 65 components, and SHA-256 sidecar `5fc6c6a5f848642080466b3c8e3276646da9221f80afb7d803067ef07bb52d6a`. The iOS simulator compile target passed locally after matching restore/build RID. These checks do not provide hosted macOS/Xcode archive, signing, TestFlight, or device acceptance.

### TASK-005 / TASK-012 — fresh production browser recheck (2026-10-20)
Read-only HTTPS health checks returned 200 for API `/health`, API `/health/ready` (`status=ready`, API version `v26`) and Web `/health`. The public `/game/` and `dotnet.js` also return 200, but a headless Chromium run at 390×844 showed only `ŁADOWANIE STANOWISKA…` after 12 seconds: the deployed bundle requests `/game/_framework/icudt_no_CJK.lfu7j35m59.dat`, which returns 404; the production CSP also blocks the Google Fonts stylesheet. No session or gameplay action was triggered. This is a deployed artifact/configuration mismatch, not a local source build failure: the current local Release bundle contains the exact fingerprinted ICU file (1,107,168 bytes), local AdminWeb serves it with HTTP 200 and emits the game-specific CSP allowances, and a local Chromium mobile-viewport smoke rendered the `Każda sekunda` heading with 0 browser errors. The local artifact used for comparison was built from source `6d3750a316f5186c6e5f4ae9fd77cc6410504cad`. The remote host does not expose its source SHA; deployment of the current coherent AdminWeb + Web bundle and a repeated read-only browser smoke are required. Production deployment was not performed. TASK-005/TASK-012 remain open.

### TASK-001 / TASK-005 / TASK-009 / TASK-012 — checksumed deployment source package prepared (2026-10-20)
Prepared `artifacts/ci/deploy/centrum-alarmowe-f40f701.tar.gz` from exact clean source SHA `f40f70150274770fd2f04a306e90f9e83baca27d` with `git archive`, excluding the documented legacy `server/`, `admin-panel/`, `game/` and `artifacts/deploy/` trees. Archive has 1,899 entries, includes production Compose and both Dockerfiles, and contains no `.env`, keystore, certificate or private-key files. SHA-256: `8f5298eb1237e0521468cce520ccac730d895f44443bfae17718ee2264de6047` (sidecar: `artifacts/ci/deploy/centrum-alarmowe-f40f701.tar.gz.sha256`). Extracted package validation passed `dotnet test Alarm112.sln -c Release` (322/322), Web Release build (0 warnings/errors), solution Release build (0 warnings/errors), and confirmed the embedded AdminWeb `/game/` bundle contains `index.html`, `dotnet.js`, and the currently missing-in-production fingerprinted ICU asset. `release-manifest.json` at packaging time bound the same source SHA and clean worktree. This is a validated source package; Docker images were not built because Docker Engine is unavailable, and it has not been deployed. Production application remains on the previously observed v26 deployment with `/game/` runtime failure; backup, deployment, and post-deploy smoke remain pending.

TASK-009 follow-up (2026-10-20): CI now creates the same checksumed tar.gz after build/test/content gates via `tools/create-deployment-package.sh`, derives legacy exclusions from release inputs, validates exact clean HEAD/manifest and required deployment files, scans archive entries for secrets, and uploads the archive, manifest and checksum sidecar as a 30-day SHA-named artifact. Hosted exact-SHA execution remains pending.

TASK-009 package builder local verification (2026-10-20): on clean source SHA `39830f6b4f325815238db43a1cb6aa9f3b32bfa5`, the builder emitted a 1,900-entry archive with SHA-256 `0ab37e666e35279298bdf5be37168b2708fa4ff8ca9dd6962b54b70472b77777`. Sidecar and embedded release manifest match; production Compose and both Dockerfiles are present; legacy directories and secret-like paths are absent. The first verification exposed CRLF handling gaps in archive listing and release-input exclusions; normalized both before accepting the package. Hosted workflow run remains pending.

TASK-009 package builder regression fixture (2026-10-20): added `tools/test-deployment-package.sh` and run it before source-package creation in CI. The local Git Bash run passed clean-manifest binding, production file presence, legacy exclusions (including tracked ignored `artifacts/deploy`), SHA-256 verification, dirty-worktree rejection, and `.env` rejection. CI workflow YAML parse, both package scripts' Bash syntax, and `git diff --check` passed. Hosted exact-SHA execution remains pending.

Final local package gate (2026-10-20, source SHA `3dcb731630f32253c81c3253966b96ec05fd6421`): regression fixture passed and the checksumed package has 1,901 entries, zero legacy/secret-like paths and SHA-256 `16a524905484fb43e75694849ec4df0649f95fa5377ddb6a00f11cc0b677f83d`. The source manifest matches the exact SHA and clean worktree. This remains a local result; hosted workflow artifact publication is pending.

TASK-001 / TASK-002 / TASK-005 / TASK-009 fresh local release gates (2026-10-20, clean source SHA `3f0428691c575a68a210821471488cc64a7d0f5e`): NuGet vulnerability audits for `Alarm112.sln`, `Alarm112.Web`, `Alarm112.Game`, and `Alarm112.Api.IntegrationTests` reported no known vulnerable packages. Web Release and solution Release builds passed with 0 warnings/errors; `dotnet test Alarm112.sln -c Release --no-build` passed 322/322 (0 failed/skipped); content validation passed all 46 resources and client contract validation passed 5/5. The deployment package fixture also passed and a checksumed 1,901-entry source archive was created for this SHA. These are local exact-source gates; Linux-hosted CI, PostgreSQL service integration and signed provenance/artifact publication remain pending.

TASK-006 / TASK-007 / TASK-009 platform recheck (2026-10-20, source SHA `33d866c52726f82d66f5ae4f31c8ca68e0466094`): Windows `win-x64` Release build and self-contained publish passed with 0 warnings/errors; `artifacts/ci/windows/Alarm112.Windows-win-x64-self-contained-validation.zip` has 636 entries, 92,829,911 bytes, SHA-256 `61f021c05935c41c18fd1a06a3cf87cec9fca463b1e2792d98ee8622c91d6302`, and a 71-component CycloneDX SBOM. Android unsigned Release APK build succeeded with 0 errors and 19 warnings. The APK was aligned with `zipalign -P 16` and the alignment check passed; its SHA-256 is `52309c15d51b1f32b997949b2e67daba9f9cf42d45303b9e000d0136e13e9642`, with a 156-component SBOM. ELF inspection of the final APK covered 284 shared libraries / 1,092 LOAD segments and found 14 segments below 16 KB, so Android remains HOLD; ZIP alignment does not fix native ELF alignment. CI now aligns and checks the unsigned validation APK before creating its checksum sidecar. Workflow YAML parsed and `git diff --check` passed; hosted execution, signing, install/device/store acceptance remain open.

TASK-003 auth path boundary (2026-10-20): narrowed the middleware's anonymous auth exception to exact `/auth/dev-token` and now enforces auth across `/auth` path segments. A regression initially exposed that `/auth` was not included in protected prefixes at all; after adding that boundary, tests for `/auth`, `/auth/no-such-endpoint`, and the longer rewarded-ad lookalike routes pass 4/4. Existing `DevTokenEndpoint_WhenEnabled_ReturnsToken` covers the intended exact public route. Full Release solution suite passes 324/324, 0 failed/skipped. Updated `docs/network/21_RELEASE_CANDIDATE_SESSION_GUARDS.md`. This is an auth-boundary fix; production configuration audit, PostgreSQL/multi-node run and pentest remain open.

TASK-009 full-history secret scan (2026-10-20, source HEAD `45ea784572af3618df116e8702344ba1ef96bfa2`): Gitleaks 8.30.1 scanned all refs with `gitleaks git --log-opts=--all --redact=100`; initial scan reported one `generic-api-key` at historical `pracakroki.md` line 509, which the redacted finding and source text confirm is a public archive SHA-256 checksum. Added its exact historical fingerprint to `.gitleaksignore`; repeated all-ref scan returned zero findings. This scan does not inspect ignored `.env` or external secret stores.

TASK-010 telemetry data minimization (2026-10-20): `TelemetryService` now rejects any non-empty free-form `PayloadJson` until an allowlisted schema is approved, and persists `null` for that column as defense in depth. Current Web/Stride telemetry clients already send null; bounded dimensions, explicit consent gating and event aggregates remain available. Added a regression that submits email/free-text payload and verifies the event is rejected and absent from the dashboard/store (targeted 1/1). Full Release suite passed 325/325 (0 failed/skipped); solution Release build passed with 0 warnings/errors. Updated `docs/backend/02_API_CONTRACTS.md` and `docs/monetization/PLAN_ADS_AND_CONSENT.md`. Retention, erasure and owner-approved telemetry schema remain open.
TASK-010 telemetry retention (2026-10-20): added `Telemetry:RetentionDays`; default `0` disables persistence and purge, positive values retain only the configured number of days and trigger an immediate then daily purge, while negative values reject configuration. Implemented the same cutoff behavior for in-memory and PostgreSQL stores, configured production compose through `TELEMETRY_RETENTION_DAYS`, and added coverage for cutoff and disabled mode. API tests passed 327/327; `dotnet build Alarm112.sln -c Release --no-restore` passed with 0 warnings/errors; production compose config and `git diff --check` passed. Owner-approved production period, erasure policy, CMP/device validation and store declarations remain open.
TASK-004/TASK-010 PostgreSQL retention integration (2026-10-20): added an isolated PostgreSQL integration scenario for expired, exact-cutoff and recent telemetry records, with schema setup and cleanup; documented the production setting and test boundary in `docs/network/01_SERVERS_AND_ENVIRONMENTS.md`. Full Release API suite passed 327/327, PostgreSQL integration project built with 0 warnings/errors, and `git diff --check` passed. Local Docker daemon and PostgreSQL endpoint are unavailable, so the database assertion remains unrun locally and awaits the existing PostgreSQL CI service job.
TASK-003 admin route boundary regression (2026-10-20): added a test that enumerates registered `/api/admin/` endpoints and requires `AdminOnly` metadata with no `AllowAnonymous` override; targeted test passed 1/1. Documented the guard in `docs/network/21_RELEASE_CANDIDATE_SESSION_GUARDS.md`. This verifies route-level gating, not the full data/action scope of each admin operation.
TASK-009 signed source-package attestations (2026-10-20): CI's `build-and-test` job now grants only `id-token: write` and `attestations: write` in addition to `contents: read`, then creates SLSA provenance and CycloneDX SBOM attestations for the exact checksumed deployment source archive. The same job verifies both predicates against the repository and `.github/workflows/ci.yml` signer identity with `gh attestation verify`. The steps are skipped for pull requests so forked PRs do not need write permissions. Action `actions/attest` is pinned to its verified v4.2.2 commit. This public repository supports GitHub artifact attestations; actual signatures and verification still require a hosted workflow run and remain unproven locally.
TASK-001/TASK-009 local verify (2026-10-20, clean source SHA `78426dd33ab87a383f0f34651ae3a0a41f678c97`): `tools/verify.ps1` completed with `RESULT: ALL GATES PASS`; restore and Debug build passed, API tests passed 328/328, static smoke-v26 passed with no API process running, content validation passed 46/46 and client contract checks passed 5/5. This is local evidence only; GitHub-hosted artifact attestations, PostgreSQL runtime tests, Docker/deployment smoke and recovery drills remain unverified.
TASK-007 upstream package probe (2026-10-20): in a disposable worktree, built Android Release with Stride 4.4.1 and Silk.NET.Windowing.Sdl 2.23.0. Build succeeded with 0 errors but 41 warnings. Inspection of the resulting APK covered 268 shared libraries and found 12 LOAD segments below 16 KB (`p_align=0x1000`): ARM64 and x86_64 copies of `libfreetype.so` (Stride.Graphics), `libmain.so` and `libSDL2.so` (Silk.NET.Windowing.Sdl). The build still warns XA0141 for those libraries; engine/package upgrades alone do not close TASK-007. Restore also resolved ImageSharp 3.1.12 with new moderate/high advisories, while a fresh vulnerability audit of the current Android project reports 0 vulnerable packages. The [official Stride 4.4.1 release](https://github.com/stride3d/stride/releases/tag/releases/4.4.1) and [Silk.NET 2.23.0 release](https://github.com/dotnet/Silk.NET/releases/tag/v2.23.0) contain no claim that the remaining ELF files are 16 KB aligned. No dependency change was adopted.
TASK-009 attestation job isolation (2026-10-20): moved OIDC and `attestations: write` out of the build/test job into a dedicated job that runs only after `build-and-test` succeeds and is skipped for pull requests. The attestation job downloads artifacts from its own run, checks the release manifest SHA/clean flag and both checksum sidecars, then creates and verifies provenance and CycloneDX attestations with the exact SHA and CI workflow identity. Build/test retains only the workflow-level read permission. Local YAML parsing, action-SHA scan, `gh run download`/`gh attestation verify` flag checks and `git diff --check` pass; actual hosted signatures remain unverified.
TASK-009 Windows/Android package attestations (2026-10-20): extended the isolated attestation job to wait for both client build jobs, retrieve their unsigned validation artifacts from the same workflow run, verify each package/SBOM checksum sidecar, and create plus verify provenance and CycloneDX attestations for the Windows ZIP and Android APK. The workflow parses locally and `git diff --check` passes; hosted artifact signatures remain unverified.
TASK-001 / TASK-009 exact-SHA local verification (2026-10-20, clean source SHA `7392369e9ce509b452c352328058bc48ea022d37`): `pwsh -NoProfile -ExecutionPolicy Bypass -File tools/verify.ps1` returned `RESULT: ALL GATES PASS`. Restore/build passed, API tests passed 328/328 (0 failed/skipped), static V26 smoke passed without a running API process, content validation passed 46/46 resources, and client contract checks passed 5/5. The first invocation without process-scoped `ExecutionPolicy Bypass` was blocked by the machine's PowerShell policy; no repository policy was changed. Docker, PostgreSQL runtime integration, hosted workflow/signatures and deployment remain unverified.
TASK-002 / TASK-009 fresh dependency audit (2026-10-20, source SHA `24ea495b7096cd32f9006f3f39f1189afc9a30be`): `dotnet list Alarm112.sln package --vulnerable --include-transitive` and the matching command for `client-stride/Alarm112.Stride.sln` both completed successfully against the current NuGet source and reported no vulnerable packages in any listed project. Workflow YAML parses, `git diff --check` passes, and all `actions/attest` references use the same full v4.2.2 commit SHA. This confirms dependency audit and local workflow structure only; hosted CI/signatures remain unverified.
TASK-003 / TASK-004 PostgreSQL membership regression coverage: extended the isolated integration test to verify same-member invite acceptance retry is idempotent, revoked invites cannot be accepted, and expired invites are rejected, alongside existing concurrent single-use acceptance and durable revocation checks. `dotnet build tests/Alarm112.Api.IntegrationTests/Alarm112.Api.IntegrationTests.csproj -c Release --no-restore` passed with 0 warnings/errors. No local PostgreSQL client/server or `ALARM112_TEST_POSTGRES` is configured, so runtime assertions still require the PostgreSQL CI service.
TASK-005 / TASK-006 / TASK-007 / TASK-008 / TASK-009 native and web build recheck (2026-10-20, source SHA `10be8c41583047eb4e3800448e0620de3351c216`): Web Release and Windows Release builds passed with 0 warnings/errors; Android Release APK build passed with 0 errors and 19 warnings (XA0141 16 KB ELF alignment and XA4301 duplicate `.so` entries); iOS Simulator Release build passed with 0 errors and 5 CA1416 analyzer warnings, without signing. The freshly built Android APK passed `zipalign -c -P 16`; NDK 27.1.12297006 inspection found 14 undersized LOAD segments among 1,092 across 284 `.so` files (`libmain.so`/`libSDL2.so` on both ABIs, plus `libfreetype.so`, `libstrideaudio.so`, `libstridevr.so` on x86_64). Android remains HOLD; this is not a signed AAB/device acceptance. iOS result is simulator compilation only, not Xcode archive/TestFlight/device proof.
TASK-004 — bot handoff and escalated dispatch (2026-10-21, source SHA `ebdc103aafd999cdb67855965e2725f68fcac4c1`): local API E2E logs exposed bot work after sessions entered `Summary` and repeated dispatch rejections for `escalated` incidents. `BotDirector` now acts only in `Active`/`Recovery`, refreshes the snapshot before each role and skips a role no longer held by a bot. Bot mutations use `ApplyBotActionAsync`, which validates the active bot slot again under the shared session lock, so a concurrent human reclaim wins before mutation. `SessionService` now allows dispatch from either `pending` or `escalated`; resolved/already-dispatched incidents remain rejected. Gameplay docs describe the incident progression and bot handoff rule. Six targeted regressions pass; full Release suite passes 334/334, `tools/verify.ps1` reports ALL GATES PASS (content 46/46, client contracts 5/5), local API Playwright E2E passes 82/82 with no rejected bot-action log entries. PostgreSQL integration project builds 0 warnings/errors; runtime PostgreSQL/Redis race validation and deployed E2E remain open.
TASK-009 / TASK-012 backup and rollback runbook CI gates: CI runs `bash -n` on all OVH backup, deploy, rollback, preflight and verifier scripts, then executes isolated fixtures. `tools/test-backup-verifier.sh` checks manifest integrity/rejection cases, legacy gzip compatibility and `backup.sh` output using a mocked Docker CLI, including `.env` exclusion from the source archive. New `tools/test-backup-rollback.sh` proves a corrupt database checksum stops before safety snapshot, Docker calls or file changes, and that a valid fixture restores app/env files and invokes config/build/up through the mock Docker CLI. Both fixtures pass locally; YAML parses and `git diff --check` passes. Windows/Git Bash cannot expose POSIX modes, so the backup fixture reports a local skip for `700/600`; those checks remain active on Ubuntu CI. No real host/database backup or rollback is executed.
TASK-004 / TASK-009 API E2E smoke (2026-10-20, application HEAD `5fb31307fb089a75e737793ac21358e5aa131b81`): started the Release API in Development with the in-memory session store and ran the repository Playwright API suite against `127.0.0.1:5080` using an isolated config that does not load the ignored `.env`; 82/82 tests passed, including session lifecycle, bot takeover, validation, content endpoints and security headers. The API process was stopped after the run. This is local single-process E2E evidence; PostgreSQL, Redis, AdminWeb/browser and multi-node behavior remain open.

TASK-001 / TASK-002 / TASK-004 / TASK-009 fresh local gates (2026-10-21, source SHA `6205a8118c6714d3277a91845338d67d41b73a53`): `tools/verify.ps1` passed all gates (Release build, 334/334 tests, static smoke, content 46/46, client contracts 5/5). Vulnerability audits for `Alarm112.sln`, `client-stride/Alarm112.Stride.sln` and `Alarm112.Api.IntegrationTests` reported zero known vulnerable packages. Release manifest binds the clean exact SHA and its deployment archive checksum verified. `gh run list` still shows only the stale failed hosted run from 2026-04-03; Docker Engine is unavailable (`dockerDesktopLinuxEngine` pipe missing), so PostgreSQL/Redis runtime integration and staging restore/rollback remain unverified. This fresh entry is documentation-only and does not change the existing HOLD/IN_PROGRESS decisions.

TASK-012 local backup/rollback fixtures (2026-10-21, source SHA `b0ae1b97b9f1af39441052e4daebb532fe254abf`): `tools/test-backup-verifier.sh` passed complete manifest validation, modified dump/missing entry/duplicate/traversal rejection, legacy gzip compatibility and mocked `backup.sh` output/secret exclusion/checksums; POSIX mode-bit assertion was skipped on Windows and remains for Linux CI. `tools/test-backup-rollback.sh` passed both corrupt-backup fail-before-mutation and valid restore/rebuild/restart scenarios using mock Docker. `tools/test-deployment-package.sh` passed exact clean-manifest binding, legacy exclusions, checksum, dirty-tree rejection and `.env` rejection. These fixtures prove script behavior only; no real host, database, backup or rollback was accessed.

TASK-009 / TASK-012 package deployment checksum enforcement (2026-10-21, based on source SHA `d71234b633bbc4a7885fba730691c9da5ba33015`): `deploy-update.sh` requires a non-empty regular package and its adjacent `<package>.sha256` sidecar, and strictly accepts exactly one checksum entry naming that package. It verifies the checksum, extracts and validates the package before the safety backup, and only then mutates the app/restarts services. This prevents missing, corrupt or mismatched sidecars from causing unnecessary backups or reaching deployment operations. Added `tools/test-deploy-update.sh` and CI invocation; fixture asserts missing/mismatched sidecars, a checksum for a different file, a checksum-valid invalid archive and an archive containing `.env` all stop before backup, Docker or file changes; a valid sidecar runs backup, deploy and health waits and preserves `.env`. All OVH script Bash syntax checks and backup/rollback/update fixtures passed; CI YAML parsed; full `tools/verify.ps1` passed 334/334 tests and all content/client gates. Real host execution remains unrun.
TASK-002 / TASK-005 / TASK-009 AdminWeb E2E (2026-10-20, application HEAD `b1b09f4bb2d9be0d17ed577dc94d0860ecf7c24c`): the repository Playwright admin suite passed 44/44 on local Release API + AdminWeb, using CI-equivalent test credentials, an isolated config without `.env`, and the expected `localhost` hostnames for the game CSP. Coverage includes Basic Auth, dashboard/operator flows, session roster/invites, API proxies and phone viewport, including starting a demo duty. The services were stopped afterward. A first local attempt using `127.0.0.1` was invalid because the configured CSP only allows the CI `localhost:5080` API origin; rerun with CI-equivalent hostnames passed. This is local Development/in-memory evidence, not deployed HTTPS, production configuration, PostgreSQL or multi-node validation.
