# Audyt i wykonanie instrukcji z `D:\projekty_start\Prompty`

Ostatnia aktualizacja audytu: 2026-08-31.

## Zastosowane pliki

| Plik | Decyzja | Stan |
|---|---|---|
| `promptLokalny1_dokończ.txt` | zastosowano do audytu produktu, planu, UX, SEO, buildów, publikacji i testów VPS | wykonane dla aktualnego demo; pełny produkt komercyjny nadal ma jawnie opisane braki |
| `promptNapisyPorządkowanie.txt` | zastosowano do landing page, języka korzyści, lokalizacji i dokumentacji treści | landing poprawiony; język techniczny pozostaje wyłącznie w panelach i instrukcji testowej |
| `reklamaweb.txt` | zastosowano w modelu konfiguracji reklam i zasadzie fail-closed | reklamy wyłączone; brak certyfikowanego CMP i produkcyjnej aktywacji |
| `reklamamobile.txt` | zastosowano w konfiguracji Android/iOS, blokadzie Rewarded Ads i serwerowym SSV | brak produkcyjnego iOS App ID, konfiguracji Google CMP/SSV w panelu i natywnego testu urządzeniowego |
| `Reklamy.md` | przeanalizowano wymagania AdSense/AdMob i identyfikatory z pliku danych | identyfikatory są zapisane, ale reklamy pozostają wyłączone do czasu CMP/SSV |
| `Platnosci.md` | przeanalizowano, czy demo wymaga płatności | brak płatnych funkcji, kont końcowych i checkoutu; nie dodano zbędnego operatora płatności |
| `CMPweb.txt` | zastosowano jako wymaganie, aby nie tworzyć pozornego bannera | oczekuje konfiguracji Google Privacy & Messaging |
| `CMPmob.txt` | zastosowano w istniejącym Android UMP flow | iOS UMP i testy regionalne wymagają macOS/Google console |
| `prawo.txt` | zastosowano do stron informacyjnych, zakresu danych i blockerów | dane kontaktowe i kwalifikacja operatora wymagają zatwierdzenia |
| `DevOIps.txt` | zastosowano do przeglądu Compose, Caddy, deploy, backupu i smoke testów | aktualny deploy pakietowy wykonany na SERVER_2; backup i rollback są zgodne z rzeczywistą ścieżką |
| `promptvideo.txt` | nieaplikowalny | opisuje odrębne repozytorium AI Relay, którego nie ma w tym workspace |
| `integracjaPrompt.md` | zastosowano do backendowego adaptera AI Relay | `IRelayClient` obsługuje klucz po stronie serwera, idempotencję, multipart/JSON, polling, błędy i streaming; wywołania pozostają nieaktywne bez sekretu |
| `Mail.txt` | użyto wyłącznie parametrów niesekretnych | opcjonalny SMTP jest podłączony przez sekrety środowiskowe; hasło z pliku nie jest używane |
| `SerwerDane.txt` | użyto do wyboru SERVER_2 i konfiguracji adresów | SSH, backup, build i smoke test wykonane na `vps-49d453fc.vps.ovh.net`; sekrety nie trafiły do repo |
| `Nowy Dokument tekstowy.txt` | plik pusty | brak wymagań do wykonania |

## Wykonane zmiany

- dodano [plan dokończenia](PLAN-DOKONCZENIA-PROJEKTU.md);
- dodano publiczne strony: `/regulamin`, `/polityka-prywatnosci`, `/polityka-cookies`,
  `/informacja-o-dostepnosci`;
- dodano `robots.txt`, `sitemap.xml` i linki prawne w stopce;
- dodano [wytyczne treści](content-guidelines.md) i [lokalizacji](localization.md);
- zachowano Basic Auth dla `/opis`, `/instrukcja` i `/admin`;
- reklamy pozostają wyłączone do czasu spełnienia warunków CMP/SSV.
- dodano kontrolowany, serwerowy renderer AdSense Auto Ads; przy obecnych flagach `adsEnabled=false`
  i `cmpConfiguredForProduction=false` nie emituje on skryptu ani slotu reklamowego.
- formularz kontaktowy ma opcjonalną wysyłkę SMTP z konfiguracją `Mail__*`; bez sekretu działa
  tryb demo, a nieudana wysyłka zwraca `503` zamiast fałszywego potwierdzenia.
- dodano centralny `legal.settings.json`, serwis zgodności oraz chroniony endpoint
  `/api/admin/legal/readiness`; przy brakujących danych endpoint jawnie zwraca
  `isProductionReady=false` i listę wymagań.
- panel administracyjny pobiera ten stan przez autoryzowany proxy i wizualizuje blokadę
  publikacji oraz konkretne braki.
- panel administracyjny pokazuje także chroniony `/api/admin/ads/readiness`, który bezpiecznie
  raportuje stan AdSense/AdMob, CMP/UMP, SSV i identyfikatorów bez ujawniania sekretów; przy
  niepełnej konfiguracji reklamy pozostają fail-closed.
- procedury DevOps zostały ujednolicone pod `/opt/apps/centrum-alarmowe`: skrypty backupu,
  aktualizacji paczką i rollbacku zapisują kopię `.env`, źródeł, bazy i Caddy; aktualizacja
  została uruchomiona zdalnie i przebudowała API/Web.
- `tools/verify.sh` uzupełnia bashowy gate restore/build/test/content/smoke, a skrypt
  aktualizacji odrzuca paczki zawierające `.env`; obraz API ma bibliotekę Kerberos wymaganą
  przez sterownik PostgreSQL.
- klient Stride korzysta ze wspólnego `Alarm112.Contracts` dla akcji sesji, a transport
  SignalR mapuje poprawne pola `MessageType`/`IssuedAtUtc`; domyślny hub wskazuje produkcyjne API.
- dodano backendowy `RelayClient` z konfiguracją `RELAY_BASE_URL`/`RELAY_API_KEY`,
  bezpiecznym retry z zachowaniem `Idempotency-Key`, limitami uploadu, pollingiem wyników,
  obsługą capabilities i strumieniowym pobieraniem artefaktów; szczegóły opisuje
  `docs/RELAY_INTEGRATION.md`.
- dodano `IAdsVisibilityService`, który centralizuje reguły globalnej flagi, kontekstu strony,
  użytkownika anonimowego/zalogowanego, ról, typów i entitlementu bez reklam; brak subskrypcji
  pozostaje bezpiecznym domyślnym stanem.
- renderer AdSense korzysta wyłącznie z identyfikatora klienta/publishera przekazanego w konfiguracji;
  nie traktuje go jako ręcznego `data-ad-slot`.
- dodano serwerową bramkę Rewarded Ads: próby reklamowe, jednorazowe/time-bound granty dostępu,
  atomową idempotencję `transaction_id`, weryfikację podpisu ECDSA AdMob SSV na oryginalnym
  query stringu oraz publiczny callback `/api/admob/ssv/reward`; callback klienta sam nie przyznaje grantu.
- store Rewarded Ads ma implementację PostgreSQL dla produkcji i deterministyczny InMemory fallback
  dla testów; produkcyjne flagi pozostają wyłączone, więc nie są wykonywane żadne żądania Google.
- Android ma natywny `RewardedAdCoordinator`, który po bramce UMP tworzy próbę, ustawia
  `custom_data`/`user_id` SSV, pokazuje Rewarded Ad, raportuje wyłącznie callback klienta
  i oczekuje na serwerowe potwierdzenie grantu.
- warianty Compose przechodzą `docker compose config --quiet`, fragment Caddy przechodzi
  `caddy validate` na `gbcom2`, a publiczna domena odpowiada; po kontrolowanym update nowa
  wersja `/game/`, stron prawnych i SEO jest dostępna publicznie.
- domknięto domenową state machine sesji: `SessionStateMachine` wymusza dozwolone przejścia,
  endpoint `/api/sessions/{id}/state` emituje zmianę przez SignalR, a disconnect/reconnect
  prowadzi sesję przez `Recovery` z markerem takeoveru w cache.
- dodano katalog scenariuszy oraz workflow CMS dla AdminWeb: `GET /api/admin/content/scenarios`
  waliduje bundle, a endpointy workflow zapisują Draft, wymuszają bramki Validation/Playtest/Approved,
  publikują Released i obsługują rollback Archived; wersje i audyt są trwałe w PostgreSQL.
  Panel `/admin` ma edytor JSON oraz chronione proxy tych operacji.
- dodano analogiczny read-only katalog operacyjny `GET /api/admin/content/operations` oraz proxy
  AdminWeb `GET /api/admin/operations-catalog-proxy`, obejmujący typy zdarzeń, akcje, role i profile botów.
- dodano runtime telemetry `GET /api/admin/telemetry/runtime` oraz trwały event store:
  `POST /api/telemetry/events` wymaga zgody, a `GET /api/admin/telemetry/dashboard` zwraca
  ograniczone agregaty historyczne z PostgreSQL. AdminWeb ma kartę KPI i kolejkę feedbacku LiveOps
  z CRUD-em build/severity/owner/status; pełne zewnętrzne BI i distributed tracing pozostają poza MVP.
- klient Stride i klient Blazor mają consent-gated telemetry client: po wyrażeniu zgody wysyłają
  zdarzenia do tego samego endpointu, a timeout/błąd sieci nie przerywa rozgrywki; domyślnie zgoda
  jest wyłączona.
- poprawiono klienta SignalR Stride: po `JoinSession` wykonuje `ClaimRole`, obsługuje właściwe
  `session.state.changed`, ack/reject akcji oraz zdarzenia reconnect/disconnect; HUD pokazuje
  rzeczywisty stan połączenia zamiast stałego „Online”.
- boty wykonują rzeczywiste akcje przez `SessionService`: `dispatch`, `escalate`, `resolve`,
  `coordinate` i `crisis_activate`; odrzucone akcje nie są zapisywane jako aktywność bota.
- testy Playwright dla API, AdminWeb i klienta `/game/` zostały uruchomione lokalnie na Docker Compose: `124/124 PASS`;
  poprawiono także `AllowedHosts` dla komunikacji proxy AdminWeb → API w sieci Compose.
- klient Blazor `/game/` nie zatrzymuje się już na ekranie ładowania w Dockerze: AdminWeb
  dopuszcza runtime WebAssembly w CSP i serwuje pliki ICU `.dat`; test mobilny potwierdza
  dostępność CTA `ROZPOCZNIJ DYŻUR` na viewport 390×844.
- ekran sesji ma semantyczne etykiety, stany `aria-pressed` dla wybranego zgłoszenia,
  komunikat błędu jako alert, widoczne focus states i obsługę `prefers-reduced-motion`;
  E2E potwierdza start dyżuru oraz dostępność akcji wysłania jednostki na telefonie.
- AdminWeb ma chronione listowanie aktywnych sesji z filtrem stanu oraz kontrolowane
  zakończenie sesji do `Summary`; test API i E2E sprawdzają listowanie, mutację i broadcast.

## Dowody lokalne

- `dotnet build Alarm112.sln --no-restore` — powodzenie;
- `tools/verify-running.ps1` — API, content, sesja demo, AdminWeb i Basic Auth — powodzenie;
- `dotnet build client-stride/Alarm112.Stride.sln --no-restore -c Release` — powodzenie dla
  Game, Web, Windows, Android i iOS targetu; `dotnet publish` wygenerował APK i AAB, a AAB
  zawiera manifest, `classes.dex` i `BundleConfig.pb`;
- `tools/android-build-check.sh` — 16 kontroli, 0 ostrzeżeń, 0 błędów;
- strony prawne i SEO — HTTP 200;
- regresja ochrony `/opis` — test `DescriptionPage_RequiresBasicAuth` — powodzenie;
- VPS preflight i smoke test — `gbcom2` ma zdrowe kontenery `centrum-alarmowe-api/web/db`,
  wspólny Caddy i działające `centrumalarmowe.gbcom.pl`; `/`, `/app`, `/game/`, strony prawne,
  SEO, health/ready oraz sesja demo z dispatch są zaliczone.
- pełny bieżący gate backendu (`tools/verify.ps1`) zawiera 274/274 testy zaliczone, w tym 8/8
  przypadków kontraktu Relay, 5/5 testów renderer’a AdSense,
  7/7 testów przepływu Rewarded Ads/AdMob SSV,
  walidację contentu,
  profil prawny, AdminDashboard, SMTP i test publicznego runtime demo.
  Build backendu przechodzi bez błędów; build platformowy Android zgłasza 26 ostrzeżeń
  XA0141/XA4301 dotyczących bibliotek Stride/Silk i stron pamięci 16 KB, które pozostają
  blokadą do rozwiązania po stronie zależności lub aktualizacji bibliotek.
- testy `LegalComplianceSettingsTests` sprawdzają fail-closed dla niekompletnego profilu
  oraz pozytywny przypadek kompletnej konfiguracji.
- `docker compose --env-file .env -f infra/docker-compose.yml up -d --build` przebudował lokalny
  API/AdminWeb; `tools/verify-running.ps1` oraz smoke przejścia `Active -> Recovery` zakończyły się
  powodzeniem.
- `tools/docker-verify.ps1` przechodzi jako `RESULT: ALL DOCKER GATES PASS`: build/up, endpointy,
  realna akcja sesji, telemetria, LiveOps i AdminWeb; skrypt nie kasuje już wolumenów PostgreSQL.
- świeża sesja demo w Dockerze potwierdziła runtime botów: `Dispatcher` wykonał `dispatch` dla
  `INC-001`, a aktywność została zwrócona przez `/api/v26/bot-activity/{sessionId}`.
- pełny aktualny gate `tools/verify.ps1` zakończył się `274/274`, walidacją contentu i `RESULT: ALL GATES PASS`;
  `tools/verify-running.ps1` potwierdził zdrowe lokalne kontenery API/AdminWeb/PostgreSQL/Redis.

## Blokery przed deklaracją produkcji

Nie wolno deklarować pełnej gotowości prawnej, reklamowej ani produkcyjnej przed uzupełnieniem
adresów kontaktowych, zatwierdzeniem treści, konfiguracją CMP/UMP, SSV i podpisów mobilnych
oraz testami urządzeniowymi. Aktualizacja techniczna została wykonana z backupem; kolejne
aktualizacje mogą korzystać z `deploy/ovh/deploy-update.sh` i zweryfikowanej paczki; katalog VPS
nie jest repozytorium Git.
