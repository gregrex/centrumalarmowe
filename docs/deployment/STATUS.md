# Status wdrożenia

- Projekt: 112: Centrum Alarmowe
- Marketingowa nazwa produktu: 112: Centrum Alarmowe
- Slug techniczny: centrum-alarmowe
- Wybrany serwer: SERVER_2 — `gbcom2` / `51.38.129.135`
- Aktualna faza: N — publikacja i smoke test aktualnej wersji
- Stan: PACKAGE_READY_APPROVAL_PENDING — paczka `e732eae00923` zbudowana i sprawdzona lokalnie, a produkcyjny obraz to nadal v26 z niebootującym `/game/` (szczegóły w sekcji Recheck 2026-11-12)
- Ostatni odczytowy preflight: na `gbcom2` działają kontenery `centrum-alarmowe-api` oraz
  `centrum-alarmowe-web` z `/opt/apps/centrum-alarmowe`; oba są zdrowe i podłączone do
  `gbcom_proxy`.
- Bieżąca paczka została dostarczona po checksumie SHA-256, a przed każdą podmianą wykonano
  backup źródeł, `.env` i dump bazy w `/home/ubuntu/backups/centrum-alarmowe-*`.
- Kontenery `centrum-alarmowe-api/web/db` są zdrowe. Publiczne `/`, `/app`, `/game/`, strony
  prawne, `robots.txt` i `sitemap.xml` zwracają HTTP 200.
- Produkcyjny przepływ gry został sprawdzony: sesja demo, snapshot (`2` incydenty, `3` jednostki)
  i dispatch zakończyły się `accepted=true`, `resultCode=ok`.
- Chroniony `/api/admin/ads/readiness` jest wdrożony; anonimowy dostęp zwraca `401`, a panel
  administracyjny pokazuje stan konfiguracji reklam/CMP/SSV bez ujawniania sekretów.
- Publiczny callback `/api/admob/ssv/reward` jest wdrożony i bez podpisu odrzuca żądanie `400`;
  produkcyjne flagi reklam pozostają wyłączone.
- Ścieżki `/api/rewarded-ads/*` są publicznie dostępne dla anonimowego klienta wyłącznie jako
  fail-closed bramka; grant wymaga poprawnego SSV i konfiguracji produkcyjnej.
- Katalog na VPS nadal nie jest repozytorium Git; kolejne aktualizacje wykonuje się przez
  `deploy/ovh/deploy-update.sh` z checksumowaną paczką i backupem.
- Ostatnia aktualizacja przeszła przez nowy skrypt pakietowy; backupy obejmują źródła, `.env`,
  dump bazy i fragment Caddy.
- Ostatnia paczka v28: `centrumalarmowe-android-ads-20260831095936.tar.gz` (SHA-256:
  `226A4BDB52DCFA5DA377719144FA428EBC2B773D7AC2E26DF62D4D275C95E810`); backup wdrożeniowy:
  `/home/ubuntu/backups/centrum-alarmowe/20260831T095948Z`.
- Paczka nie zawiera `.env`; skrypt aktualizacji odrzuca paczki z sekretnym plikiem, który
  pozostaje wyłącznie na VPS.
- Pozostaje osobna kontrola gotowości prawnej, CMP/SSV, reklam i urządzeń mobilnych.
- Data ostatniego wdrożenia i kontroli UTC: 2026-08-31 09:59
- Read-only HTTPS recheck 2026-10-19: API `https://api.centrumalarmowe.gbcom.pl/health` and
  `/health/ready` both return 200; health reports `Alarm112.Api` v26, `status=ready`,
  `PostgresSessionStore`, and successful content/database checks. Web
  `https://centrumalarmowe.gbcom.pl/health` returns 200 (`Alarm112.AdminWeb` v26). The API
  response does not expose the deployed source SHA; this probe does not verify backup,
  restore, rollback, or the locally current source revision.
- Read-only SSH audit of `gbcom2` on 2026-10-19 found the API, web, and PostgreSQL containers
  healthy and up for seven weeks. The latest visible backup directory is
  `20260831T095948Z`; its 15 MB `source.tar.gz` passes `gzip -t` (2,578 archive entries).
  The API image was created 2026-08-31 and has no `org.opencontainers.image.revision` label.
  Backup age and absent image provenance leave current-source deployment and restore readiness
  unverified.
- `deploy/ovh/backup.sh` now creates subsequent backup roots/snapshots with mode `0700` and
  files with mode `0600` (`umask 077`), writes `SHA256SUMS`, and verifies it. Rollback verifies
  the backup before making changes. This code has not been deployed; the inspected existing
  backup directories remain mode `0775` until a separately reviewed permission change.

## Read-only runtime recheck — 2026-10-20

The API `/health` and `/health/ready` endpoints returned HTTP 200 (`status=ready`, API version `v26`); Web `/health` also returned 200. The public `/game/` and `dotnet.js` returned 200, but a headless Chromium run at a 390×844 mobile viewport remained on `ŁADOWANIE STANOWISKA…`. The deployed client requested `/game/_framework/icudt_no_CJK.lfu7j35m59.dat` and received 404, and the deployed CSP blocked the external Google Fonts stylesheet. No gameplay session or mutating request was initiated.

The current local Release bundle from source SHA `6d3750a316f5186c6e5f4ae9fd77cc6410504cad` contains that fingerprinted ICU asset; local AdminWeb served it with HTTP 200 and its `/game/` CSP includes the required style/font sources. Local Chromium rendered the game heading at 390×844 with no browser errors. This contrast indicates the remote deployment is not the current coherent source bundle. The host does not expose an exact source SHA. A reviewed deployment of the matching AdminWeb + Web bundle and a post-deploy browser smoke are still required; no production mutation was made during this recheck.

## Read-only runtime recheck — 2026-10-21

Repeated the public check without credentials or mutating requests. API `/health/ready`, AdminWeb `/health`, `/game/`, `blazor.webassembly.js`, `dotnet.js`, and fingerprinted runtime JS/WASM assets return HTTP 200. However, headless Chromium remained on `ŁADOWANIE STANOWISKA…` after 10 seconds. The live `dotnet.js` requests `/game/_framework/icudt_no_CJK.lfu7j35m59.dat`, which returns 404; Chromium reports an SRI failure (empty response body) and `Failed to start platform`. The live CSP also blocks the CSS Google Fonts import. `/game/_framework/blazor.boot.json` itself returns 404, which is expected for this .NET 10 bootstrap and is not counted as a failure; the authoritative failure is the missing ICU resource referenced by live `dotnet.js`.

On local source SHA `e7428c185567b13485a47acb9a9031931022a864`, `dotnet build src/Alarm112.AdminWeb/Alarm112.AdminWeb.csproj -c Release --no-restore` passed with 0 warnings/errors. Its Release `/game/_framework` contains `icudt_no_CJK.lfu7j35m59.dat` (1,107,168 bytes), EFIGS (550,832 bytes), and CJK (956,416 bytes); local AdminWeb code allows the game route's Google Fonts style/font sources. Started local Release API and AdminWeb with isolated CI test configuration; Chromium at 390×844 rendered title `112 / Stanowisko operatora` and `Każda sekunda ma znaczenie`, with no browser-console errors or failed framework requests. No session-start action was invoked. This confirms the current local artifact's runtime, but the production host exposes no source revision. A reviewed deployment and post-deploy browser smoke remain necessary; no production change was made.

The AdminWeb Playwright suite now has a CSP regression for this route: `/game/` permits the WebAssembly runtime and Google Fonts, while the landing page does not inherit those extra sources. The targeted test passed 1/1 against the local Release services on 2026-10-21; the `e2e-admin` CI lane runs it.

## Prepared deployment package — 2026-10-20

A source archive was prepared at `artifacts/ci/deploy/centrum-alarmowe-f40f701.tar.gz` from clean SHA `f40f70150274770fd2f04a306e90f9e83baca27d`. SHA-256: `8f5298eb1237e0521468cce520ccac730d895f44443bfae17718ee2264de6047`. It contains 1,899 entries, includes the production Compose and API/AdminWeb Dockerfiles, excludes the documented legacy trees, and contains no `.env`, keystore, certificate or private-key files.

The extracted archive passed the full Release suite (322/322), the Web Release build and the solution Release build (both 0 warnings/errors). Its AdminWeb `/game/` bundle contains the exact fingerprinted ICU data asset missing from the observed production deployment. Docker images were not built because Docker Engine did not answer; this package has not been deployed. The production host remains at API v26 and the public Web game remains stuck at its loading screen until a reviewed deployment and post-deploy browser smoke are completed.

The CI source-package builder was subsequently added and verified locally on clean SHA `39830f6b4f325815238db43a1cb6aa9f3b32bfa5`; its 1,900-entry archive checksum is `0ab37e666e35279298bdf5be37168b2708fa4ff8ca9dd6962b54b70472b77777`. Its sidecar/manifest checks pass, and the archive omits all declared legacy trees and secret-like paths. Exact-SHA hosted CI has not run yet.

The builder's regression fixture `tools/test-deployment-package.sh` now runs immediately before package creation in CI. Its local Git Bash run passed checks for clean-manifest binding, required deployment files, legacy exclusions, checksum verification, dirty-worktree rejection and `.env` rejection. Hosted exact-SHA execution remains pending.

## Hosted CI follow-up — 2026-10-21

Exact-SHA run `39596144923` on `e80f46d90d67b8370db1a0999a1bd5aeca5808ac` confirmed that the test runner wrote coverage into the unignored repository-root `coverage/` directory. The source-package guard correctly rejected that dirty worktree. CI now writes and uploads coverage beneath ignored `artifacts/ci/coverage/`.

The same run reached the iOS native link step with the pinned .NET iOS workload, but Stride 4.3.0.2507's `.ssdeps` files describe native archive paths relative to `lib/net10.0-ios26.0` even though the NuGet packages place the archives under package-root `runtimes/`. This causes missing-file linker errors for Audio, Graphics and VirtualReality. No iOS workaround is retained yet; investigate package metadata/upstream fixes before changing package contents or migration scope. Downstream Docker, E2E, PostgreSQL and attestation jobs were skipped because the required build and iOS jobs failed. No deployment or release publication occurred.

Final local package gate on SHA `3dcb731630f32253c81c3253966b96ec05fd6421` passed; the source archive has 1,901 entries, no legacy or secret-like paths and SHA-256 `16a524905484fb43e75694849ec4df0649f95fa5377ddb6a00f11cc0b677f83d`. The regression fixture and exact-source manifest checks passed. GitHub-hosted artifact publication is still pending.

Fresh local release gates on clean SHA `3f0428691c575a68a210821471488cc64a7d0f5e` passed: NuGet vulnerability audit found no known vulnerable packages in the backend solution, Web, Game or PostgreSQL integration test project; Web and solution Release builds passed with 0 warnings/errors; backend tests passed 322/322; content validation passed 46/46 and client contract validation passed 5/5. The deployment package fixture passed and the exact-source archive was generated and checksum-verified. This does not replace GitHub-hosted CI, the PostgreSQL service job, signing/provenance or staging/deployment checks.

Platform recheck on source SHA `33d866c52726f82d66f5ae4f31c8ca68e0466094`: Windows `win-x64` Release build and self-contained publish passed with 0 warnings/errors. Its unsigned validation ZIP has 636 entries, 92,829,911 bytes and SHA-256 `61f021c05935c41c18fd1a06a3cf87cec9fca463b1e2792d98ee8622c91d6302`; the CycloneDX SBOM has 71 components. Android Release APK build passed with 0 errors and 19 warnings (`XA0141` 16 KB ELF alignment and `XA4301` duplicate native libraries). The unsigned validation APK was aligned with `zipalign -P 16`, and its check passed; SHA-256 `52309c15d51b1f32b997949b2e67daba9f9cf42d45303b9e000d0136e13e9642`; CycloneDX SBOM has 156 components. ELF audit of 284 libraries / 1,092 LOAD segments found 14 below 16 KB, leaving Android blocked. CI now aligns and verifies the unsigned APK before checksum generation. Hosted CI, signed package, device/store acceptance and native library remediation remain pending.

Local runtime recheck (2026-10-21): `docker info --format '{{.ServerVersion}} {{.OperatingSystem}}'` immediately failed because the Docker Desktop Linux engine named pipe is absent. PostgreSQL integration, container builds and restore/rollback drills therefore remain unrun locally; no Docker services or production data were touched.

Proxy trust hardening prepared locally (2026-10-21): production API now requires `ForwardedHeaders:TrustedProxyHost`; `compose.production.yml` sets this to the existing `shared-caddy` alias. A read-only SSH check found Caddy currently at `172.18.0.2` on shared network `172.18.0.0/16`, which contains unrelated tenant containers, and `getent ahostsv4 shared-caddy` inside the API container resolves that alias to `172.18.0.2`. Startup resolves only Caddy and adds its exact IP to ASP.NET `KnownProxies`; it does not trust the broad shared subnet. Production rejects unrestricted forwarded-header switches. This change is not deployed; an API restart is required after Caddy's address changes so DNS is resolved again.

## Local security fix prepared — 2026-10-21

The API endpoint `GET /health/backend` returned operational details while the `/health/*` prefix was exempt from the global auth middleware. Local source now applies `AdminOnly`. Regression tests verify anonymous `401`, game-role `403`, and Admin `200`; the AdminWeb dashboard integration still retrieves live backend data using its server-side Admin JWT (targeted tests 2/2). This source change has not been deployed, so the public host's behavior is unchanged until a reviewed release is installed.

The public API health routes `/health` and `/health/ready` now return a readiness summary without the session store name or detailed checks/error messages. Detailed checks remain internal to readiness evaluation; `/health/backend` remains restricted to Admin. Health and dashboard regression tests pass 9/9. This update is local and not deployed.

The rate-limit bypass now applies only to the public `/health`, `/health/live` and `/health/ready` probes. The Admin-only `/health/backend` endpoint uses the normal global and Redis-backed rate limiters. Regression tests confirm an authenticated burst is throttled while public health remains available. This change is local and not deployed.

The auth middleware now leaves only the exact `/health`, `/health/live` and `/health/ready` probe paths public. Other `/health/*` paths require the Admin role even if a future handler is accidentally added without endpoint authorization metadata. Security endpoint tests pass 33/33; this source change is not deployed.

## Rollback exactness hardening — 2026-10-21

`rollback.sh` now removes files from newer releases before restoring the verified source archive, preventing mixed-version trees. Before any safety snapshot or mutation it requires a non-symlink application directory whose resolved final path is named `centrum-alarmowe`. The mocked rollback fixture confirms invalid checksum and unsafe target fail before mutation, and a valid restore removes a newer-only file while restoring source and `.env` and rebuilding/restarting through mock Docker. No production host or real backup was accessed; staging recovery evidence remains outstanding.

## Hosted CI result and fixes — 2026-10-21

Exact-SHA run `39595341566` on `cb6ccf2b9454dfdb7c42ef496988715329200486` passed Gitleaks, NuGet audit, backend build/tests, Web bundle check and Windows/Android validation builds. It failed the Linux PowerShell client-contract gate because a one-item pipeline result was unwrapped before `.Count`, and failed iOS because the latest workload required Xcode 27.1 while the runner had 26.6. The client checker now forces array semantics and the iOS workflow pins workload set `10.0.401`, whose installed iOS SDK 26.5.10318 targets Xcode 26.6. Docker, E2E, PostgreSQL and attestation jobs were skipped as downstream dependencies. Fixes are committed/pushed separately; a new hosted run must verify them. No deployment occurred.

## Hosted CI follow-up — run 39665862551

The corrected coverage location allowed the `build-and-test` job, source-package fixture/upload, Windows, Android, Docker and Admin E2E jobs to pass. PostgreSQL runtime integration surfaced two failures: `PostgresSessionStore.GetOrAdd` committed with an active reader under the existing-row race, and the membership test constructed a 65-character token for a `char(64)` column. The implementation now closes the reader before committing; the test now uses a distinct fixed-width hash. API E2E tests all failed because Chromium resolved `localhost` to IPv6 `::1` while the CI process did not accept that address. The API bind, health check and Playwright base URL now explicitly use IPv4 loopback. The iOS simulator compile was still running when these failures were triaged. These follow-up fixes require a new exact-SHA run; no deployment occurred.

## Local build and test recheck — 2026-11-07

Testy backendu uruchomiono lokalnie w `Release`: `dotnet test tests/Alarm112.Api.Tests` dał wynik 344/344, a `dotnet test tests/Alarm112.Api.IntegrationTests` dał 3/3 przy kontenerze PostgreSQL `alarm112-it-pg` z mapowaniem portu 5433→5432 i zmienną `ALARM112_TEST_POSTGRES`. Poprawka `PostgresSessionStore` (zamknięcie readera przed commitem) oraz testu członkostwa (porównanie przez `store.GetMember`, bo `timestamptz` zaokrągla do 1 µs) pozostały wymagane i są obecne w drzewie roboczym.

Build solution `Alarm112.sln` przeszedł bez błędów i ostrzeżeń. Solution `client-stride/Alarm112.Stride.sln` również zbudował się bez błędów, z 24 ostrzeżeniami platformowymi: `XA0141` i `XA4301` dla projektów Androida oraz `CA1416` w `client-stride/Alarm112.iOS/AppDelegate.cs`. Wynikowy assembly klienta Windows to `client-stride\Alarm112.Windows\bin\Release\net10.0-windows7.0\Alarm112.Windows.dll`. Docker Desktop 29.8.0 jest dostępny i działa; kontenery należące do innych projektów nie były dotykane.

Utworzono plan dokończenia prac `docs/PLAN-DOKONCZENIA-GRAFIKA-PETLA-MENU.md` (fazy G1-G4: grafika menu i keyart, router scen i flow menu→runtime w Stride, pętla rozgrywki z HUD, audio i polish) wraz z kamieniami milowymi M1-M4 i ryzykami. W tej turze nie zmieniano kodu produkcyjnego ani treści assetów; żadne wdrożenie na serwer `gbcom2` nie zostało wykonane.

## PC client launch smoke — 2026-11-07

Utworzono `tools/smoke-pc-client.ps1`, który uruchamia binarkę `client-stride\Alarm112.Windows\bin\Release\net10.0-windows7.0\Alarm112.Windows.exe` (162 304 bajtów, data 2026-11-07 10:41:52) w dwóch wariantach, czeka na pojawienie się okna głównego, obserwuje proces i zamyka go wymuszenie weryfikując brak pozostałości.

Wariant `stride` (domyślny): PASS, okno główne `Stride Game`, proces odpowiada, working set 134,5 MB, 83 wątki, czas życia 9,1 s, czyste zamknięcie. Wariant `winforms-fallback` (argument `--fallback`): PASS, okno główne `112: Centrum Alarmowe`, proces odpowiada, working set 85 MB, 12 wątków, czas życia 6,5 s, czyste zamknięcie. Łączny wynik: `PC client smoke PASS (2 launch variants)`.

Potwierdza to działający launch klienta na PC w obu ścieżkach. Nadal brakuje routeru scen i flow menu w warstwie Stride (`client-stride/Alarm112.Windows/StrideLocalGame.cs` dodaje tylko `StrideHudRenderSystem`), dlatego pełne przejście menu to fazy G2-G3 z `docs/PLAN-DOKONCZENIA-GRAFIKA-PETLA-MENU.md`. Żadne wdrożenie na serwer `gbcom2` nie zostało wykonane.

## Testy flow menu (Stride) — 2026-11-09

- `dotnet test tests/Alarm112.Game.UI.Tests`: 79/79 (44 `MenuFlowControllerTests` + `SceneRouterTests`, 11 `ShiftHudModelTests`, 8 `ViewportScaleModelTests`, 7 `BottomSheetModelTests`, 9 `FtueStepSequenceTests`).
- `dotnet test Alarm112.sln`: UI 79/79 i API 344/344.
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release`: 0 błędów, 0 ostrzeżeń. Pełny `client-stride/Alarm112.Stride.sln` failuje `error MSB6006: java.exe` przy pakowaniu APK — ograniczenie środowiska (brak Android SDK/Java), nie regresja kodu.
- G2/M2: logika flow `Home` → `Briefing` → `Aktywny dyżur` → `Raport` (`MenuFlowController`, `SceneRouter`, `RoleConstants`) pokryta testami bez zależności od silnika; bot-fill dla brakujących graczy wg `docs/ui/30` (AGENTS.md zasada 8).
- Flow menu jest podłączone runtime w `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs` (`MenuFlowController` + `SceneRouter`, skróty klawiszowe, skalowanie 1080x1800 do backbuffera z letterboxem i clipem); `--fallback` WinForms pozostaje certyfikowaną ścieżką awaryjną PC.
- Modele HUD engine-free w `client-stride/Alarm112.Game/Scripts/UI/`: `ViewportScaleModel`, `ShiftHudModel`, `BottomSheetModel`, `FtueStepSequence`; delegują do nich kontrolery `UIScaleManager`, `RoleHudController`, `BottomSheetController`, `FtueOnboardingController`.
- Prezentacja HUD: wysokość projektowa 1800 px z letterboxem i clipem, tick HUD 16 ms, skrót `S` otwiera i zamyka bottom sheet; animacje przejścia z limitem 0,25 s i obsługą `ReducedMotion`.
- Brak zmian w kodzie produkcyjnym backendu; żadne wdrożenie na serwer `gbcom2` nie zostało wykonane.

## Plan dokończenia (dokumentacja) — 2026-11-11
- Uzupełniono `docs/PLAN-DOKONCZENIA-PROJEKTU.md` o warstwy, Definition of Done (slice/MVP/production), ryzyka, mapę źródeł i listę zaległości.
- Zmiana wyłącznie dokumentacyjna; brak zmian w kodzie produkcyjnym; żadne wdrożenie na `gbcom2`.

## Recheck produkcji i gotowa paczka exact-SHA — 2026-11-12 (v71)

- Adres produkcyjny to `https://centrumalarmowe.gbcom.pl`; `gbcom2.pl` nie resolwuje DNS, więc nie jest używany w procedurach.
- `GET /health` zwraca 200 i `{"ok":true,"service":"Alarm112.AdminWeb","version":"v26"}`, czyli produkcja nadal stoi na obrazie v26 (ostatnia paczka v28 z 2026-08-31).
- `GET /game/` zwraca 200 i 370 B HTML, a ekran wisi na `ŁADOWANIE STANOWISKA…`.
- `GET /game/_framework/icudt_no_CJK.lfu7j35m59.dat` zwraca 404, natomiast `GET /game/_framework/dotnet.js` zwraca 200 i 50 511 B, a w treści wskazuje dokładnie `icudt_CJK.tjcz0u77k5.dat`, `icudt_EFIGS.tptq2av103.dat` i `icudt_no_CJK.lfu7j35m59.dat`.
- Wniosek: nazwy z hashami się zgadzają, w obrazie v26 brakuje plików ICU. To nie jest błędny hash ani zły link, tylko niekompletny obraz. `404 /game/_framework/blazor.boot.json` jest normalne dla .NET 10 i nie jest liczone jako błąd.
- Lokalny bundle Release ma te zasoby: `artifacts/bin/Alarm112.AdminWeb/Release/net10.0/wwwroot/game/_framework/icudt_CJK.tjcz0u77k5.dat` 956 416 B, `icudt_EFIGS.tptq2av103.dat` 550 832 B, `icudt_no_CJK.lfu7j35m59.dat` 1 107 168 B, a ich wersje `.gz` 359 741 / 220 093 / 347 783 B.
- CSP dla `/game/` w `src/Alarm112.AdminWeb/Program.cs:156-162` ma `unsafe-eval` i `wasm-unsafe-eval` (`:157`), `https://fonts.googleapis.com` w `style-src` (`:158`), `font-src 'self' https://fonts.gstatic.com data:` (`:159`) oraz `ws://localhost:5080` (`:160`); pełny łańcuch jest w `:162`, a `apiBase` w `:20`.
- Limity rate limitingu AdminWeb w `src/Alarm112.AdminWeb/Program.cs:64-126`: public 120/min, contact 10/min, admin 240/min, admin-content 240/min, admin-login 30/min. Ten ostatni limit jest przyczyną flake'ów w E2E logowania, nie regresją aplikacji.

### Paczka deploy gotowa do wdrożenia

- Paczka: `artifacts/ci/deploy/centrum-alarmowe-e732eae00923.tar.gz`, 23 799 710 B, sidecar `centrum-alarmowe-e732eae00923.tar.gz.sha256` z SHA-256 `249c5a90706518bb8955c2f127b656c25d6f185b3fac7e8d70e349a59f0abb47`.
- Lista wpisu archiwum: `artifacts/ci/deploy/archive-entries.txt`, 2256 wpisów. Manifest: `artifacts/ci/release-manifest.json` z `sourceRevision = e732eae00923e53d05d8e94c1542370088aced11`, `worktreeClean: true`, `releaseStatus: "HOLD"`.
- Rozmiar 23,8 MB wobec ~12 MB starszych paczek nie jest wadą: `git ls-tree -r -l HEAD` daje 2112 blobów i 28 663 936 B, bo doszły `Assets/Generated`, `docs/implementation/screenshots` i `assets/art/generated`.
- Budowa paczki: `& 'C:\Program Files\Git\bin\bash.exe' tools/create-deployment-package.sh`, na końcu `centrum-alarmowe-e732eae00923.tar.gz: OK`.
- Paczka jest zbudowana przed commitem dokumentacji v71. Commit v71 zmienia wyłącznie `docs/`, a obraz serwerowy Docker buduje z `src/`, dlatego paczka nie wymaga przebudowy.
- Strazniki pakietu przeszły lokalnie: `tools/test-deployment-package.sh`, `tools/test-deploy-update.sh` (6 PASS) i `tools/test-backup-verifier.sh` (7 PASS plus `SKIP` dla bitow POSIX, do potwierdzenia na Linuksie).

### Operacje do zatwierdzenia — HISTORIA (dotyczy paczki e732eae00923, ktorej NIE wdrozono) (wdrożenie na gbcom2)

**Żadna operacja zapisu na `gbcom2` nie została wykonana.** Dozwolone były wyłącznie odczyty HTTP i SSH. Poniższa kolejność czeka na zgodę użytkownika:

1. Backup na serwerze `ubuntu@51.38.129.135`, katalog `/opt/apps/centrum-alarmowe`: `bash deploy/ovh/backup.sh` (zrodla, `.env`, dump bazy).
2. Przeslanie paczki i sidecara: `scp artifacts/ci/deploy/centrum-alarmowe-e732eae00923.tar.gz artifacts/ci/deploy/centrum-alarmowe-e732eae00923.tar.gz.sha256 ubuntu@51.38.129.135:/opt/apps/centrum-alarmowe/incoming/`.
3. Weryfikacja sumy na serwerze: `sha256sum -c centrum-alarmowe-e732eae00923.tar.gz.sha256`.
4. Wdrożenie: `bash deploy/ovh/deploy-update.sh incoming/centrum-alarmowe-e732eae00923.tar.gz`.
5. Smoke po wdrozeniu: `GET /health`, `GET /game/` i `GET /game/_framework/icudt_no_CJK.lfu7j35m59.dat` (oczekiwane 200), a w przegladarce boot `/game/` w oknie 390x844.
6. Plan awaryjny: `bash deploy/ovh/rollback.sh` do kopii z kroku 1.

## Stan biezacy po R4 — smoke mobilny na emulatorze (2026-11-13, v105)

- Zmiana w repo z tej tury: src/Alarm112.Api/appsettings.Development.json:12 AllowedHosts = localhost;127.0.0.1;10.0.2.2 (dev-only). Bez tego Kestrel odpowiadal 400 z cialem 334 B text/html dla zadan z emulatora, co w Chrome wygladalo jak TypeError: Failed to fetch. Kod produkcyjny, compose i Caddy nietkniete; sekrety serwera nietkniete.
- Uruchomione lokalnie (nie sa uslugami trwalymi): dev API na 127.0.0.1:5080 (ASPNETCORE_ENVIRONMENT=Development, Security__RequireAuth=false, Cors__AllowedOrigins=http://10.0.2.2:5099,http://localhost:5099, dotnet run --no-launch-profile) i dev Web WASM na 0.0.0.0:5099. Oba procesy zostaly zatrzymane po tescie; logi i PID-y w artifacts/dev-api.log, artifacts/dev-web.log, artifacts/dev-api-pid.txt, artifacts/dev-web-pid.txt.
- Smoke mobilny (emulator-5584, AVD alarm112-qa-4k-api361, 1080x2400): POST /api/sessions/demo = 200 z sessionCode DEMO112; SignalR negotiate = 200 z cialem 316 B, GET /hubs/session = polaczenie SL ze zwolnieniem bota (Player ... reconnected ... role Dispatcher - bot released, protection window set); tap w wystanie jednostki = OPTIONS /api/v1/sessions/{id}/dispatch-action 204 i POST /api/sessions/{id}/dispatch-action 200 (DispatchAction assign unit=AMB-01 incident=INC-001 result=ok bot=False, AUDIT 200, 21 ms). Dowody: artifacts/shot-emu-5.png do artifacts/shot-emu-7.png, artifacts/curl-demo-local.txt, artifacts/ui-now.xml.
- Prod web smoke: lobby https://centrumalarmowe.gbcom.pl/game OK w pionie (badge SIEC STABILNA), CTA startu = 401 Unauthorized, bo guard Security:AllowAnonymousDemoSessions wymusza false w Production (src/Alarm112.Api/Program.cs:70 i src/Alarm112.Api/Program.cs:245, docs/network/21_RELEASE_CANDIDATE_SESSION_GUARDS.md). Guard swiadomie zostawiony. AKTUALIZACJA po v107 (sesja 97): klient web MA juz flow logowania w repo (panel `client-stride/Alarm112.Web/Pages/Index.razor:15-44`, trasy `AccountEndpoints.cs`, JWT `AuthTokenIssuer.cs`), ale produkcyjnie 401 pozostaje trafne, bo na gbcom2 nie ma tabel kont (migracja `028` NIE wdrozona) a paczka serwera to wczesniejszy build.
- Bramy wydawnicze po R4 (docs/deployment/release-inputs.json, releaseStatus: HOLD): exact-source-revision spelniona; release-build-and-tests potwierdzona lokalnie (tools/android-build-check.sh 18 OK / 0 / 0, API 586/586, UI 725/725); nuget-vulnerability-audit i client-contract-and-content-validation NIE potwierdzone (brak przelotu CI, push NIE wykonany); platform-signing-and-device-acceptance NIE spelniona i ma teraz trzy mierzalne przyczyny: gate 16 KB (zgodne=277 niezgodne=7, winne libstrideaudio.so, libfreetype.so, libstridevr.so, libmain.so, libSDL2.so), brak keystore produkcyjnego (build szedl z -p:AndroidKeyStore=false) oraz brak pakietu assetow Stride w APK (zero .sdgs, client-stride/Alarm112.Game/Assets pusty); staging-restore-and-rollback bez testow.
- Test na fizycznym urzadzeniu pozostaje niezaliczony: emulator zalicza petle gry, ale nie zastepuje akceptacji device w bramie platform-signing-and-device-acceptance. Appium E2E wciaz MISSING.
- Operacje nastepne: R5 (Google CMP/UMP i AdMob pod produkcyjne identyfikatory, platnosci, dane prawne; w logach UMP jest ostrzezenie no form(s) configured for the input app ID, wiec forma CMP nie jest skonfigurowana) oraz R4b (port proceduralnego HUD client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:24 na natywny Android, gate 16 KB, keystore, assety natywne).

## Stan biezacy po R3 — wdrozenie + rotacja sekretow + scrub (2026-11-13, v103)

- Wdrozona paczka: `artifacts/ci/deploy/centrum-alarmowe-05c720b48890.tar.gz` 24 087 905 B, SHA-256 `ad1026213368550a0fbc3af91e8e8df8d4552a7f5254c340bcd3436805670b23`, sourceRevision = HEAD `05c720b4889081fa280b731db6601fb170ac77e8`, czyste drzewo. Paczka `centrum-alarmowe-e732eae00923.tar.gz` opisana wyzej NIE zostala wdrozona.
- Host: `51.38.129.135` (gbcom2), `ubuntu@vps-49d453fc`, katalog `/opt/apps/centrum-alarmowe` = 56 MB; dysk 6,0 GB wolne (94 % uzycia). Procedura: wgranie do `incoming/`, `sha256sum -c`, `deploy/ovh/deploy-update.sh`.
- Kontenery: `centrum-alarmowe-db` (`postgres:16-alpine`), `centrum-alarmowe-api`, `centrum-alarmowe-web` healthy. `api` ma dwie sieci: `centrum_alarmowe_internal` i `gbcom_proxy`. TLS i domeny obsluguje kontener Caddy w sieci `gbcom_proxy`; `/etc/caddy/Caddyfile` nie istnieje, więc routing nie zalezy od pliku hosta.
- Migracje i dane: `schema_migrations` = 26, `seed_migrations` = 24, tabel = 59. Tabele `content_access_grants`, `content_bundle_audit`, `content_bundle_versions`, `liveops_feedback`, `session_invites`, `session_members`, `session_memberships`, `telemetry_event_log`, `telemetry_events` dostepne; `telemetry_event_log` = 0 i `session_memberships` = 0 to poprawny stan braku ruchu. Uwaga: `schema_migrations` nie ma kolumny `id`, nie sortowac po `id`. Repo od v106 niesie `db/schema/027_monetization_entitlements.sql` (tabele `monetization_purchases` i `player_entitlements`), ktora NIE zostala wdrozona: po nastepnym wdrozeniu `schema_migrations` = 27 i tabel = 61, ale stan serwera pozostaje 26 / 24 / 59 do czasu zgody. Repo od v107 niesie dodatkowo `db/schema/028_player_accounts.sql` (tabela `player_accounts`), ktora tez NIE zostala wdrozona: po wdrozeniu 027 i 028 razem `schema_migrations` = 28 i tabel = 62; stan serwera bez zmian do czasu zgody.
- Smoke HTTP 200: `https://api.centrumalarmowe.gbcom.pl/health`, `https://api.centrumalarmowe.gbcom.pl/health/ready`, `https://centrumalarmowe.gbcom.pl/health`, `https://centrumalarmowe.gbcom.pl/`, `https://centrumalarmowe.gbcom.pl/login`. Payload `/health` mówi `v26`, ale to linia kontraktu API (`src/Alarm112.Api/OperationalHealth.cs:10`, `src/Alarm112.Api/Middleware/ApiVersioningMiddleware.cs:242`), nie licznik wdrozenia; tozsamosc deployu ma isc do markera `BUILD_INFO` w `deploy/ovh/deploy-update.sh` (marker zaplanowany, NIE wykonany).
- `.env` serwera: 0600, klucze `ADMIN_PASSWORD`, `ADMIN_USERNAME`, `COMPOSE_PROJECT_NAME`, `JWT_SIGNING_KEY`, `POSTGRES_DB`, `POSTGRES_PASSWORD`, `POSTGRES_USER`; baza `alarm112_db`, user `alarm112_user`. Wpaczkach `*.env` sa blokowane straznikiem z v102 i assertem w `tools/test-deployment-package.sh`.
- Rotacja sekretow (wylacznie centrum-alarmowe): `POSTGRES_PASSWORD`, `JWT_SIGNING_KEY`, `ADMIN_PASSWORD` generowane `openssl rand -hex` na serwerze. Dokumenty trzymaja wylacznie odciski sha256[0:12] i dlugosc: nowe `1ded34da5b48`/48, `bb8ff41d2cc0`/96, `13013fb72676`/32; stare `f11d9aa951cb`/37, `31e43009266e`/69, `eda209d0dee0`/32. Backup `.env`: `/home/ubuntu/backups/centrum-alarmowe/secrets-20261113T081027Z/.env.pre-rotation` (0600, katalog 0700). Plaintext nowych sekretow do odebrania i usuniecia: `/home/ubuntu/centrum-alarmowe-secrets-20261113T081027Z.txt` (0600, 363 B).
- Weryfikacja rotacji: przez siec aplikacji (`docker run --rm --network centrum_alarmowe_internal -e PGPASSWORD=... postgres:16-alpine psql -h db -U alarm112_user -d alarm112_db`) nowe haslo daje `new_ok`, stare `28P01`; login admina 302 dla nowego i 401 dla starego; odcisk hasla w `.env` = env kontenera `db` = `ConnectionStrings__Main` w `api`. `pg_hba.conf` ma `local`, `127.0.0.1` i `::1` jako `trust`, wiec testy lokalne sa bezwartosciowe, miarodajny jest tylko przelot `scram-sha-256` przez siec aplikacji.
- Scrub: `haslo.md`, `reklamakey.txt`, `Dane serwera.txt`, `api5099.err.log`, `api5099.out.log`, `build_out.txt`, `build_output.txt`, `build_result.txt` oraz katalogi `admin-panel/`, `bots/`, `game/`, `server/` wyniesione do `/home/ubuntu/backups/centrum-alarmowe/scrub-20261113T081645Z` (0700). Referencji legacy w caddy, systemd i deploy = 0 trafien; jednostki systemd dla aplikacji nie istnieja; smoke po scrubie 200.
- Rollback: `bash /opt/apps/centrum-alarmowe/deploy/ovh/rollback.sh /home/ubuntu/backups/centrum-alarmowe/<NAJNOWSZY>`, liste kopii daje `ls -1 /home/ubuntu/backups/centrum-alarmowe/`. Kopie z tury: `20261113T073006Z` (deploy), `secrets-20261113T081027Z`, `scrub-20261113T081645Z`.
- Objaw jednorazowy: w logu `api` byl 1 blad `57P01` przy rekreacji kontenera `db` (BotTick na zamykanym polaczeniu), pozniejsze ticki czyste; do potwierdzenia oknem `docker logs --since 120s centrum-alarmowe-api | grep -ciE "unhandled|28P01|fatal"` (wzorzec wymaga cytowania w powloce).
- Bramy wydawnicze (`docs/deployment/release-inputs.json`, `releaseStatus: HOLD`): `exact-source-revision` spelniona; `release-build-and-tests` potwierdzona lokalnie (build 0/0, API 586/586, UI 725/725); `nuget-vulnerability-audit` i `client-contract-and-content-validation` NIE potwierdzone dla tej paczki (brak przelotu CI, push NIE wykonany); `platform-signing-and-device-acceptance` i `staging-restore-and-rollback` bez testow, wdrozenie na gbcom2 ich nie zamyka.
- Repo po turze: HEAD `05c720b`, kod nietkniety, zmienione dokumenty i artefakty gitignored; `push` NIE wykonany (brak tokenu do `https://github.com/gregrex/centrumalarmowe.git`).
- Operacje nastepne: marker `BUILD_INFO` w `deploy/ovh/deploy-update.sh` bez zmian w `ApiHealthReportDto` (wdrozy sie przy nastepnej paczce); R4 na emulatorze `CodexDruhMobileQaApi36` (smoke zaliczony w v105, zostaje R4b); R5 - warstwa serwerowa monetyzacji jest juz w repo (v106: trasy `/api/v1/monetization/*`, bramy fail-closed, testy 616), pozostaje wdrozenie migracji `027` oraz `028` (konta graczy, v107), dwa produkty w Play Console, service account z kluczem JSON, subskrypcja RTDN w Pub/Sub, forma CMP/UMP w konsoli AdMob oraz platnosci i dane prawne.
