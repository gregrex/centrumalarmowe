# E2E Tests — Alarm112 (Playwright)

Playwright E2E test suite for the `112: Centrum Alarmowe` backend API and AdminWeb panel.

## Wymagania

- Node.js 20+ (sprawdź: `node --version`)
- Uruchomione lokalne API na `http://localhost:5080`
- Uruchomiony AdminWeb na `http://localhost:5081` (opcjonalnie)

## Instalacja

```powershell
cd tests/e2e
npm install
npx playwright install chromium
```

## Uruchomienie testów

### Wszystkie testy (API + Admin)
```powershell
npm test
```

### Tylko testy API
```powershell
npm run test:api
```

### Tylko testy AdminWeb
```powershell
npm run test:admin
```

### W trybie headed (widoczna przeglądarka)
```powershell
npm run test:headed
```

## Raporty

Artefakty zapisywane są do `/artifacts/e2e/`:
- `/artifacts/e2e/report/` — HTML report (otwórz `index.html`)
- `/artifacts/e2e/results.json` — wyniki JSON
- `/artifacts/e2e/results/` — traces i screenshoty (tylko przy niepowodzeniu)

Otwórz raport HTML:
```powershell
npm run test:report
```

## Zmienne środowiskowe

| Zmienna | Domyślna | Opis |
|---|---|---|
| `API_BASE` | `http://localhost:5080` | Adres API |
| `ADMIN_BASE` | `http://localhost:5081` | Adres AdminWeb |
| `ADMIN_USERNAME` | `admin` | Login Basic-Auth AdminWeb (musi byc zgodny z `AdminAuth:Username`) |
| `ADMIN_PASSWORD` | `AdminDemoPass_12345` | Haslo Basic-Auth (musi byc zgodne z `AdminAuth:Password`) |
| `JWT_SIGNING_KEY` | `test-key-exactly-32-chars-minimum!!` | Klucz mintowanych tokenow; musi byc rowny `ApiAuth:Jwt:SigningKey` serwera |

Przykład z nadpisaniem:
```powershell
$env:API_BASE="http://localhost:5090"; npm test
```

## Struktura testów

```
tests/e2e/
  tests/
    api/
      health.spec.ts      — /health endpoint
      sessions.spec.ts    — sesja demo, snapshot, akcje i state machine
      content.spec.ts     — content/reference data endpoints
      lobby.spec.ts       — lobby endpoints
      errors.spec.ts      — obsługa błędów, Swagger UI
      flow.spec.ts        — pełny przepływ sesji
    admin/
      admin-panel.spec.ts — AdminWeb dashboard i Basic Auth
      auth.spec.ts        — Basic Auth i mint JWT dla AdminWeb
      login.spec.ts       — formularz logowania, bilet sesji i rewokacja
  playwright.config.ts
  package.json
```

Ostatni lokalny przebieg (v47, 2026-11-11, Windows + Chromium): `tests/api/` **82/82 PASS** i
`tests/admin/` **57/57 PASS** (lacznie 139/139) przy API i AdminWeb odpalonych przez `dotnet run`
na `http://localhost` (sekwencyjnie, tak jak joby CI).

## Konfiguracja dla CI

```yaml
- name: Install e2e deps
  run: cd tests/e2e && npm ci && npx playwright install --with-deps chromium
- name: Run E2E
  run: cd tests/e2e && npm test
  env:
    API_BASE: http://localhost:5080
    ADMIN_BASE: http://localhost:5081
- name: Upload artifacts
  uses: actions/upload-artifact@v4
  with:
    path: artifacts/e2e/
```


## Uruchomienie stacku lokalnie (zweryfikowane v47)

Testy admin wymagaja zywego API i AdminWeb odpalonych na `localhost` (nie `127.0.0.1`), bo
CSP AdminWeb dopuszcza `connect-src` tylko dla `http://localhost:5080` i `ws://localhost:5080`
(src/Alarm112.AdminWeb/Program.cs:135). Widoczny objaw blednego hosta to alert
`TypeError: Failed to fetch` na `/game/`.

Srodowisko musi byc identyczne po obu stronach stosu:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:Security__RequireAuth = "false"
$env:Security__Jwt__SigningKey = "ci-test-key-exactly-32-chars-min!!"
$env:ApiAuth__Jwt__SigningKey = "ci-test-key-exactly-32-chars-min!!"
$env:ApiAuth__Jwt__Issuer = "Alarm112.Api"
$env:ApiAuth__Jwt__Audience = "Alarm112.Client"
$env:ApiAuth__Role = "Admin"
$env:AdminAuth__Username = "ci-admin"
$env:AdminAuth__Password = "ci-admin-test-pass-secure"
# opcjonalne (min 32 znaki): nadaje waznosc biletom sesji miedzy restartami i replikami
$env:AdminAuth__SessionSigningKey = "ci-admin-session-signing-key-min-32-chars!!"
```

Start procesow (flaga `--no-launch-profile` obowiazkowa, inaczej `launchSettings.json`
ignoruje `ASPNETCORE_URLS`):

```powershell
$env:ASPNETCORE_URLS = "http://localhost:5080"
dotnet run --project src/Alarm112.Api --configuration Release --no-launch-profile

$env:ASPNETCORE_URLS = "http://localhost:5081"
$env:ApiBaseUrl = "http://localhost:5080"
dotnet run --project src/Alarm112.AdminWeb --configuration Release --no-launch-profile
```

Testy z tym samym kluczem JWT i tymi samymi kredensami:

```powershell
$env:API_BASE = "http://localhost:5080"
$env:ADMIN_BASE = "http://localhost:5081"
$env:ADMIN_USERNAME = "ci-admin"
$env:ADMIN_PASSWORD = "ci-admin-test-pass-secure"
$env:JWT_SIGNING_KEY = "ci-test-key-exactly-32-chars-min!!"
npm run test:api
npm run test:admin
```

### Znane ograniczenia lokalne
- Brak `JWT_SIGNING_KEY` zgodnego z `ApiAuth:Jwt:SigningKey` => HTTP `403` przy
  `POST /api/sessions/{id}/invites` w tescie rostera.
- `API_BASE` ustawiony na `127.0.0.1` przy CSP `localhost` => `TypeError: Failed to fetch`
  w tescie startu dyzuru na `/game/`.
- Limiter `admin-login` = 30 POST na minute per IP, dotyczy tylko `POST /login` w AdminWeb;
  przelaczenia login/logout w `login.spec.ts` mieszcza sie w limicie, ale wiele przebiegow
  pod rzad moze dac HTTP `429` przy kolejnym `POST /login`.
- Odpalenie obu projektow w jednym przebiegu (`npm test`) przeciw jednemu API przekracza
  globalny limiter `200 pozadan / 10 s` per IP (src/Alarm112.Api/Program.cs:176-193) =>
  HTTP `429`. CI nie ma tego problemu (osobne joby `e2e-api` i `e2e-admin` z osobnym
  procesem API), dlatego lokalnie odpal `test:api` i `test:admin` sekwencyjnie.