# Raport wykonania instrukcji z katalogu `Prompty`

Data ostatniej aktualizacji: 2026-08-31  
Projekt: `112: Centrum Alarmowe`

## Wykonane

- przeanalizowano repozytorium, stack .NET 10, API, AdminWeb, Blazor WASM, Stride,
  Docker/Caddy, konfigurację reklam, dokumentację prawną i testy;
- dodano plan [PLAN-DOKONCZENIA-PROJEKTU.md](PLAN-DOKONCZENIA-PROJEKTU.md);
- dokończono publiczny pakiet informacyjny demo i SEO;
- zachowano rozdział domeny, gameplayu, UI, backendu, sieci i contentu;
- dodano centralną konfigurację `data/config/legal.settings.json` oraz chroniony endpoint
  `/api/admin/legal/readiness`, który blokuje gotowość produkcyjną do czasu uzupełnienia
  i zatwierdzenia wymaganych danych;
- panel administracyjny pokazuje stan tego endpointu i listę brakujących wymagań;
- procedury `deploy/ovh/backup.sh`, `deploy/ovh/deploy-update.sh` i
  `deploy/ovh/rollback.sh` są przygotowane pod faktyczny stack `/opt/apps/centrum-alarmowe`;
- aktualizacja pakietowa została wykonana przez nowy skrypt, z backupem źródeł, `.env`, bazy
  i Caddy przed podmianą.
- prompt AI Relay wideo odrzucono jako niezgodny z repozytorium — brak projektu Relay i jego API.
- `integracjaPrompt.md` wdrożono jako backendowy adapter `RelayClient`; nie tworzono atrap
  endpointów, a wywołania są fail-closed bez `RELAY_API_KEY`.
- `reklamamobile.txt` wdrożono jako serwerowy przepływ Rewarded Ads: próba jest tworzona po
  zgodzie CMP/UMP, a grant dostępu powstaje dopiero po poprawnej weryfikacji podpisu AdMob SSV;
  duplikaty `transaction_id` są idempotentne.
- prompt płatności przeanalizowano: obecne demo nie ma płatnych funkcji, kont końcowych,
  checkoutu ani subskrypcji, więc nie dodano niepotrzebnej infrastruktury płatniczej.
- boty wykonują realne akcje przez `SessionService` (`dispatch`, `escalate`, `resolve`,
  `coordinate`, `crisis_activate`), z walidacją payloadu i audytem aktywności;
  lokalny smoke potwierdził `Dispatcher -> dispatch` na sesji demo.
- E2E Playwright API + AdminWeb + klient `/game/`: `124/124 PASS` w lokalnym Docker Compose; poprawiono także
  allow-listę hostów dla proxy AdminWeb → API.

## UI/UX i treści

- landing pozostaje one-page, responsywny i mobile-first;
- sekcje publiczne mówią o współpracy, decyzjach i rezultacie zamiast o frameworkach;
- dodano linki prawne w stopce, favicon, manifest, canonical, OpenGraph, robots i sitemap;
- dodano wytyczne [content-guidelines.md](content-guidelines.md) oraz [localization.md](localization.md);
- istniejące `/opis`, `/instrukcja` i `/admin` zachowują ochronę Basic Auth zgodnie z testami.

## Strony informacyjne

Dostępne publicznie i zweryfikowane lokalnie HTTP 200:

- `/regulamin`
- `/polityka-prywatnosci`
- `/polityka-cookies`
- `/informacja-o-dostepnosci`
- `/robots.txt`
- `/sitemap.xml`

Treści są wyraźnie oznaczone jako dotyczące wersji demo i nie udają pełnej gotowości prawnej.

## Reklamy i CMP

Konfiguracja reklam pozostaje wyłączona (`adsEnabled=false`, Rewarded Ads i SSV wyłączone).
Nie dodano pozornego bannera CMP ani aktywnego skryptu AdSense. Istnieje kontrolowany, serwerowy
renderer Auto Ads, który pozostaje pusty bez produkcyjnego CMP i kompletu flag. Istniejące Android UMP i konfiguracja
  fail-closed pozostają nietknięte. Panel administracyjny ma chroniony endpoint i kartę
  gotowości reklam/CMP, bez ujawniania identyfikatorów ani sekretów. Aktywacja wymaga konfiguracji Google Privacy & Messaging,
  produkcyjnych identyfikatorów, iOS App ID, SSV i polityki dostępu do treści.
Backendowa bramka Rewarded Ads jest zaimplementowana pod `/api/rewarded-ads/*`, a callback Google
SSV pod `/api/admob/ssv/reward`; przy wyłączonych flagach oba mechanizmy pozostają fail-closed.
Android zawiera `RewardedAdCoordinator` z rzeczywistym `RewardedAd.Load/Show` oraz konfiguracją
server-side verification; bez zgody UMP lub akceptacji serwera reklama nie jest ładowana.

## Poczta kontaktowa

Formularz kontaktowy obsługuje opcjonalną wysyłkę SMTP przez zmienne środowiskowe Docker.
W lokalnym demo pozostaje wyłączona; hasło z `Prompty/Mail.txt` nie zostało zapisane ani użyte.
Brak konfiguracji lub błąd dostarczenia nie jest maskowany sukcesem — endpoint zwraca `503`.

## Platformy

- web: Blazor WASM pod `/game/`;
- Windows: domyślny natywny Stride 4.3 HUD 2D, WinForms pod `--fallback`;
- Android: Release APK/AAB z konfiguracją portrait;
- iOS: Release target kompiluje się; fizyczny test wymaga macOS/Xcode.
- lokalny Docker Compose: API, AdminWeb, PostgreSQL i Redis są uruchomione jako zdrowe
  kontenery; po poprawce Dockerfile klient `/game/` jest obecny także w obrazie AdminWeb.

## Testy i build

- `dotnet build Alarm112.sln --no-restore` — powodzenie;
- `tools/run-local.ps1` — API i AdminWeb uruchomione;
- `tools/verify-running.ps1` — API health/ready, content, sesja demo i Basic Auth — powodzenie;
- `dotnet build client-stride/Alarm112.Stride.sln --no-restore -c Release` — powodzenie dla
  Game/Web/Windows/Android/iOS targetu; Android wygenerował APK i AAB. Klient Stride używa
  wspólnych kontraktów sesji i produkcyjnego domyślnego adresu SignalR.
- nowe strony prawne/SEO — HTTP 200;
- `/opis` bez uwierzytelnienia — HTTP 401;
- `DescriptionPage_RequiresBasicAuth` — powodzenie;
- `LegalComplianceSettingsTests` — fail-closed dla profilu demo i pozytywny przypadek
  kompletnej konfiguracji;
- dashboard `/api/admin/dashboard` — stan `legal.isProductionReady=false` oraz lista
  braków są zwracane przez autoryzowany proxy.
- `tools/verify-running.ps1` na Dockerze — API live/ready (PostgresSessionStore), content,
  quickplay, showcase, sesja demo i AdminWeb — powodzenie.
- State machine sesji — `SessionStateMachine`, endpoint przejść i scenariusz `Active -> Recovery`
  zapisany w lokalnym Dockerze — powodzenie.
- runtime botów — świeża sesja demo, realny `dispatch` i wpis w `/api/v26/bot-activity` — powodzenie.
- `tests/e2e` — `npm test`, Chromium, `124/124 PASS`; w tym start dyżuru, operacje sesji i test mobilnego klienta `/game/`.
- pełny bieżący gate backendu (`tools/verify.ps1`)
  zawiera 274/274 testy zaliczone, w tym testy `RelayClientTests` 8/8, `AdSenseMarkupTests` 5/5
  oraz `RewardedAdSsvTests`/`RewardedAdEndpointTests` 7/7,
  oraz walidację contentu,
  profil prawny, AdminDashboard, SMTP i test publicznego runtime demo.
  Backend buduje się bez błędów. Android zgłasza 34 ostrzeżenia XA0141/XA4301 o stronach pamięci
  16 KB i duplikatach natywnych bibliotek zewnętrznych Stride/Silk (26 ostrzeżeń w ostatnim buildzie).

## VPS

Odczytowy preflight i kontrolowany update wykonano na `vps-49d453fc.vps.ovh.net` w katalogu
`/opt/apps/centrum-alarmowe`. Wspólny Caddy ma wpisy dla `centrumalarmowe.gbcom.pl` oraz
wariantu sslip.io. Przed podmianami wykonano backup źródeł, `.env` i bazy.

Po wdrożeniu zweryfikowano HTTPS: `/`, `/app`, `/game/`, strony prawne, `robots.txt`,
`sitemap.xml`, health/ready API oraz pełny przepływ sesji demo i dispatchu. Wszystkie ścieżki
przeszły, a dispatch zwrócił `accepted=true`. Chroniony endpoint reklam bez tokenu zwraca
`401`, zgodnie z fail-closed. `/opis` i `/instrukcja` pozostają chronione
Basic Auth zgodnie z przeznaczeniem materiałów wewnętrznych.

Instancja jest technicznie opublikowana, ale nie jest jeszcze deklarowana jako w pełni gotowa
produkcyjnie z powodu wymagań prawnych, CMP/SSV, reklam i testów urządzeń mobilnych.

## Pozostałe problemy

1. Uzupełnić i zatwierdzić dedykowane adresy kontaktowe/legal/support.
2. Zweryfikować dane spółki w aktualnym odpisie KRS przed finalną publikacją dokumentów.
3. Utrzymywać backup i przygotować powtarzalny checkout/paczkę dla kolejnych aktualizacji;
   paczka nie może zawierać `.env`.
4. Wykonać testy Android/iOS na fizycznych urządzeniach oraz rozwiązać ostrzeżenia bibliotek
   Stride dotyczące Android page size 16 KB.
5. Nie aktywować reklam przed ukończeniem CMP/UMP/SSV i przeglądem prawnym.

Projekt jest technicznie opublikowany w wersji demo, ale nie jest deklarowany jako w pełni zgodny
prawnie ani jako ukończony produkt komercyjny.
