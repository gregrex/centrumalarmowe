# 59 API versioning - wersjonowanie sciezek HTTP /api (R2.6)

Data: 2026-11-12 (v77, sesja 68). Domyka ostatni otwarty punkt R2 w `docs/PLAN-DOKONCZENIA-PROJEKTU.md`:
`docs/REQUIREMENTS_COVERAGE_MATRIX.md:62` (Versioning API) z `PARTIAL` na `DONE`.

## Stan startu

- Wszystkie trasy API byly publikowane bez prefiksu wersji (`/api/sessions`, `/api/reference-data`), a linia
  wydawnicza v26 byla reprezentowana wylacznie nazwa paczki i obrazu, nie kanalem HTTP.
- Klient (klient Stride, AdminWeb, `tools/k6/load-test.js`, smoke `tools/*.sh|ps1`) bil wylacznie w sciezki bez wersji.
- Brak było jakiejkolwiek mozliwosci ogloszenia wycofania trasy: klient nie dostawal `Deprecation`, `Sunset` ani `Link`,
  a serwer nie mierzyl, ktorym kanalem idzie ruch. Bez pomiaru decyzja o usunieciu starych sciezek byla zgadywaniem.

## Rozwiazanie: trzy kanaly, jedna trasa wewnetrzna

Trasy w kodzie pozostaja bez prefiksu wersji (`/api/<zasob>`). Prefiks wersji jest kanalem publicznym, ktory
middleware `src/Alarm112.Api/Middleware/ApiVersioningMiddleware.cs` interpretuje i przepisuje na trase wewnetrzna.

| Kanal publiczny | Forma | Trasa wewnetrzna | Naglowki wersji |
|---|---|---|---|
| `/api/v1/<zasob>` | kanoniczna (v77) | `/api/<zasob>` (rewrite) | `api-version: v1`, bez deprecacji |
| `/api/v26/<zasob>` | alias linii wydawniczej v26 | `/api/<zasob>` (rewrite) | `api-version: v26`, `Deprecation`, `Sunset`, `Link` |
| `/api/<zasob>` | alias bez wersji | `/api/<zasob>` (bez rewrite) | bez `api-version`, `Deprecation`, `Sunset`, `Link` |
| `/api/v99/<zasob>` | nieznana wersja | brak (400) | `api-supported-versions`, `api-version-latest` |

Zero tras jest usuwanych lub przekladanych w rejestrach endpointow: `/api/sessions`, `/api/admin/*`, `/api/content/*`
i reszta pozostaja w `src/Alarm112.Api/Endpoints/*.cs` bez prefiksu. `/api/v1/*` i `/api/v26/*` sa forme publiczna,
nie nowa implementacja. `/api/v26/*` trafia do tej samej trasy, ktora obslugiwala line v26.

Poza `/api` nic nie jest ruszane: `/health`, `/health/ready`, `/hubs/*`, Swagger, pliki statyczne i AdminWeb
daja `TrySplit = false`, czyli nie dostaja adnotacji wersji. `OPTIONS` (preflight CORS) jest pomijany calkowicie.

## Podzial sciezki

`ApiVersioningRoutes.TrySplit` rozpoznaje wersje jako segment `v<cyfry>` (`IsVersionSegment`):

- `/api/v26/reference-data` -> wersja `v26`, zasob `/reference-data`
- `/api/reference-data` -> wersja `null`, zasob `/reference-data`
- `/api` -> wersja `null`, zasob pusty
- `/api/session` -> wersja `null` (segment `session` nie jest `v<cyfry>`), wiec `/api/sessions/{id}` nie jest mylony z wersja
- `/healthz` -> `false`, sciezka poza `/api`

Wersja jest normalizowana do malych liter, dlatego `/api/V1/...` i `/api/v1/...` to ten sam kanon.
## Naglowki odpowiedzi

Forma zgodna z RFC 9745 (`Deprecation`), RFC 8594 (`Sunset`) i RFC 8288 (`Link`):

- `api-version: v1` albo `api-version: v26` - wersja rozpoznana wejscia; kanon bez wersji jej nie dostaje.
- `Deprecation: @<unix>` - znacznik wycofania, np. `@1814313600` dla `SunsetUtc = 2027-06-30T00:00:00Z`.
- `Sunset: Wed, 30 Jun 2027 00:00:00 GMT` - HTTP-date usuniecia aliasu.
- `Link: </api/v1/reference-data>; rel="successor-version"` - nastepca; jesli ustawiono
  `ApiVersioning:DeprecationDocUrl`, dokleja sie `, <url>; rel="deprecation"`.
- `api-supported-versions: v1, v26` i `api-version-latest: v1` - tylko dla nieznanej wersji (400).

## Naglowki sa dokladane w OnStarting, nie w middleware

To nie jest drobnostka. `src/Alarm112.Api/Endpoints/ContentEndpoints.cs:12` ma `.CacheOutput(...)` (5 minut) dla
`/api/reference-data`, a odtworzony wpis output cache niesie naglowki odpowiedzi. Gdyby versioning wkladal naglowki
bezposrednio do `context.Response.Headers`, ten sam wpis cache zostalby obsluzony raz z naglowkami aliasu i potem
oddany klientowi kanonicznemu - kanon `/api/v1/reference-data` dostawalby `Deprecation` z aliasu.

Dlatego `AnnotateResponse` rejestruje callback `context.Response.OnStarting`, ktory bezposrednio przed wystartowaniem
odpowiedzi ustawia albo usuwa naglowki wedlug stanu `HttpContext.Items` z biezacego zapytania:

- `alarm112:api-version` - forma wejscia (brak klucza = kanon bez `api-version`)
- `alarm112:api-deprecation-successor` - nastepca; jego brak oznacza usuniecie `Deprecation`, `Sunset` i `Link`

Callback jest statyczny, a stan przechodzi jako krotka `(HttpResponse, string? Version, string? Successor, ApiVersioningOptions)`,
zeby nie chwytac `HttpContext` w domkniecie. Wspolny wpis cache pozostaze zamierzenie - tresc JSON jest identyczna dla
wszystkich kanalow, o formie wejscia decyduja naglowki dokladane per zapytanie.

## Kolejnosc rurociagu (jawne app.UseRouting)

`WebApplicationBuilder` wstawia `UseRouting` na sam poczatek rurociagu, wiec wybór endpointu nastepuje przed
middlewareem zarejestrowanym w `Program.cs`. Rewrite `context.Request.Path` w `UseApiVersioning()` zarejestrowanym
po `UseRouting` dzialalby za pozno: `/api/v1/reference-data` daloby 404, bo routing szukalby sciezki `/api/v1/...`.

`src/Alarm112.Api/Program.cs` ma dlatego jawne `app.UseRouting()` zaraz po `app.UseApiVersioning()`, co przenosi
moment wyboru endpointu za rewrite. Bez jawnego `UseEndpoints` - minimal hosting i tak doklada wykonanie endpointow
na koncu rurociagu. Rzeczywista kolejnosc:

`UseForwardedHeaders` -> `UseSecurityHeaders` -> `UseCorrelationId` -> `UseApiVersioning` -> `UseRouting` ->
`UseAuditLogging` -> `UseExceptionHandler` -> `UseStatusCodePages` -> Swagger -> `UseCors` -> `UseRateLimiter` ->
Redis rate limiter -> output cache -> autentykacja -> autoryzacja.

Regula utrzymania: jesli ktos usunie `UseRouting` albo przesunie `UseApiVersioning` ponownie, aliasy z prefiksem wersji
przestana trafiac w trasy. Straze: `tests/Alarm112.Api.Tests/ApiVersioningTests.cs`.

## Nieznana wersja

`/api/v99/reference-data` -> `400 Bad Request` z `application/problem+json`:

- `title`, `status`, `detail` plus rozszerzenia `requestedVersion` i `supportedVersions`
- naglowki `api-supported-versions` i `api-version-latest`

`WriteAsJsonAsync` w .NET 10 narzuca `application/json`, a RFC 7807 wymaga `application/problem+json`, dlatego
`ProblemDetails` jest serializowany recznie opcjami JSON danej aplikacji (`IOptions<JsonOptions>` z DI, fallback
`JsonSerializerDefaults.Web`) i wysylany przez `WriteAsync`.

## Pomiary uzycia (podstawa decyzji o usunieciu aliasow)

- `src/Alarm112.Api/Services/ApiVersionUsageTracker.cs` - licznik `form|METHOD|zasob` w `ConcurrentDictionary`,
  formy: `canonical`, `alias`, `unversioned`, `unsupported`. Klucze normalizowane do dwoch segmentow sciezki, zeby
  GUIDy sesji nie rozpedzaly licznika; powyzej 256 wiader nadmiar trafia do `overflow`.
- `src/Alarm112.Api/Services/ApiVersionUsageReportHostedService.cs` - raz na
  `ApiVersioning:UsageReportIntervalMinutes` (domyslne 15) zrzuca jeden wpis loga ze snapshotem posortowanym `Ordinal`.
  Wartosc `<= 0` wylacza raportowanie.
- Rejestracja: `src/Alarm112.Api/ServiceCollectionExtensions.cs:163` - `AddSingleton<ApiVersionUsageTracker>()`
  i `AddHostedService<ApiVersionUsageReportHostedService>()`.

`ApiVersionUsageTracker.Normalize` jest `internal`, a `InternalsVisibleTo` ma tylko `Alarm112.Application`, dlatego
testy sa wylacznie behawioralne (przez HTTP), a nie jednostkowe na normalizacji.

## Konfiguracja

| Klucz | Domyslne | Znaczenie |
|---|---|---|
| `ApiVersioning:CanonicalVersion` | `v1` | kanon; zawsze dokladany do akceptowanych |
| `ApiVersioning:AcceptedVersions` | `v1,v26` | lista `v<cyfry>`, separator `,`, `;` albo spacja |
| `ApiVersioning:SunsetUtc` | `2027-06-30T00:00:00Z` | ISO-8601; zrodlo `Deprecation` i `Sunset` |
| `ApiVersioning:DeprecationDocUrl` | brak | dokleja `rel="deprecation"` do `Link` |
| `ApiVersioning:UsageReportIntervalMinutes` | `15` | `<= 0` wylacza raport uzycia |

`ApiVersioningOptions.From` jest fail-closed: zly format kanonu, zly element listy albo nieparsowalny `SunsetUtc`
daja `InvalidOperationException` przy starcie procesu, wiec nie da sie wystawic polowicznie poprawnej polityki wersji.

Infrastruktura nie wymaga zmian: Caddy route `@api path /api/* /health* /hubs/*` obejmuje rowniez `/api/v1/*`
(`deploy/caddy-alarm112.conf:27`, `infra/Caddyfile:13`, `deploy/ovh/Caddyfile.project.caddy:8`); `tools/k6/load-test.js:161`
pozostaje na kanale bez wersji i jest swiadomym konsumentem aliasu.

## Testy

`tests/Alarm112.Api.Tests/ApiVersioningTests.cs` (17 faktow, dwie klasy):

- kanon `/api/v1/reference-data` ma `api-version: v1` i nie ma `Deprecation` ani `Sunset` (straze wycieku output cache)
- alias bez wersji ma `Deprecation: @<unix>` > 0, `Sunset` i `Link` z `rel="successor-version"` na `/api/v1/reference-data`, bez `api-version`
- alias `/api/v26/reference-data` ma `api-version: v26` plus pelna trojke deprecacji
- `[Theory]` dla HUD: `/api/v1/...`, `/api/v26/...` i bez wersji na `operator-intake/demo` i `dispatcher-units-cooldown/demo`
- `/api/v99/...` -> 400, `api-supported-versions`, `application/problem+json`, JSON z `title`, `status`, `requestedVersion`
- `/health` i `/health/ready` bez adnotacji wersji
- `OPTIONS /api/v26/reference-data` bez adnotacji (preflight CORS)
- `ApiVersioningOptions.From` odrzuca nieprawidlowy `SunsetUtc`; defaulty: kanon `v1`, akceptowane `v1,v26`, `IsAccepted("V26")`
- `ApiVersioningAuthTests` na `Alarm112ApiFactoryWithAuth`: `/api/v1/sessions`, `/api/v26/sessions` i `/api/sessions`
  anonimowo daja 401 - rewrite nie omija autoryzacji `RequireAuthorization("AdminOnly")`

`tests/Alarm112.Api.Tests/ApiClientCanonicalChannelTests.cs` (19 faktow, v78 - straznik kanalu klienta):

- kazdy z dwunastu plikow klienta i narzedzia ma zero `/api/(?!v\d)`, zero `/api/v26/` oraz dowod `/api/v1/`
- piec par plik-wzorzec sprawdza wyjscia w plikach z wlasnym stołem tras (`AdminProxyEndpoints.cs`, `admin.js`, `admin-panel.spec.ts`)
- caly katalog `tests/e2e/tests/api` ma wylacznie kanoniczne odwolania
- skrypt `tools/` bez `v26` w nazwie nie moze bic w alias linii wydawniczej
- helper `FindRepositoryRoot` chodzi w gore po `Alarm112.sln`, dlatego straznik dziala tylko z checkoutu repo

## Decyzje

- Rewrite na wspolna trase wewnetrzna zamiast dwoch registroow tras. Dwa rejestry (kanon i alias) dulby walidacje,
  limity i polityki autoryzacji, a klient dostalby dwie implementacje roznego kodu dla tej samej funkcji. Jeden rejestr to
  jeden zestaw limitow, audytu i ProblemDetails.
- Kanonem jest `v1`, nie `v27`. Linia v26 byla numeracja wydawnicza paczki, nie semantyka kontraktu; nowy kanal
  obiecuje stabilnosc kontraktu HTTP, a nie zgodnosc z numerem release.
- Alias bez wersji nie jest wygaszany natychmiast. Wszystkie obecne klienty (Stride, AdminWeb, k6, smoke) bija w te
  sciezki; `Deprecation` i `Sunset` daja im czas, a licznik uzycia pokaze, kto jeszcze z zywo z nich korzysta.
- Pomiary w logu zamiast metryk TSDB. Serwer nie ma otelcollector ni Prometheusa (patrz `docs/ROADMAP.md`, faza OTel),
  a decyzja o usunieciu aliasu jest jednorazowa i podejmowana przez wlasciciela produktu na podstawie loga.
- `400` zamiast `404` dla nieznanej wersji. 404 mowiloby "nie ma takiego zasobu", co wprowadza w blad; 400 z lista
  wspieranych wersji mowi wprost, ze zasob istnieje, ale forma wersji jest zla.

## Uproszczenia MVP (swiadome)

- Jedna wersja kanoniczna i brak rozgniania kontraktow miedzy wersjami: `v1` i `v26` wskazuja te same DTO.
  Versioning domyka kanaly i deprecacje, nie rownolegle schematy.
- Brak wymuszania wersji naglowkiem `api-version` ani parametrem zapytania. Forma sciezki jest jedynym kanalem;
  `api-version` jest naglowkiem informacyjnym, nie mechanizmem wyboru.
- Licznik uzycia jest w pamieci procesu i zeruje sie przy restarcie. Progi decyzji to "brak ruchu aliasem przez
  pelny cykl wydawniczy na produkcji", nie sumka z wielu restartow.
- Brak `Sunset` dla kanonu `/api/v1/*` i dla sciezek poza `/api`.
- Migracja wlasnych klientow na kanon `/api/v1/*` zostala wykonana w v78 (sekcja Migracja wlasnych klientow ponizej).
  `src/Alarm112.Api/Endpoints/HudEndpoints.cs` wystawia `*HudUrl` jako `/api/v1/<zasob>/{sessionId}`, a klient Stride,
  AdminWeb, narzedzia i specy e2e bija kanonem, wiec alias `/api/<zasob>` nie ma zywego konsumenta w kodzie wlasnym.

## Migracja wlasnych klientow (v78)

Caly wlasny ruch HTTP (klient Stride, panel AdminWeb, narzedzia, specy e2e) jest na kanonie `/api/v1/<zasob>`. Serwer
nie jest zmieniony: rejestr tras w `src/Alarm112.Api/Endpoints/*` nadal nie ma prefiksu wersji, a rewrite robi
`ApiVersioningMiddleware`.
- Klient: `client-stride/Alarm112.Web/AlarmApiClient.cs`, `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs`,
  `client-stride/Alarm112.Game/Scripts/UI/RuntimeMapPresentation.cs`.
- Panel: `src/Alarm112.AdminWeb/Services/DashboardDataFetcher.cs` (16 linii `/api/v1/`, w tym `/api/v1/bot-activity/{sessionId}`
  zamiast `v26`), `src/Alarm112.AdminWeb/Endpoints/AdminProxyEndpoints.cs` (tylko sciezki wyjsciowe do API), szablony
  `Templates/Dashboard.html` i `Templates/UserDashboard.html`, `wwwroot/js/admin.js`.
- Narzedzia i e2e: `tools/docker-verify.ps1`, `tools/verify-running.ps1`, `tools/smoke-prod.sh`, `tools/k6/load-test.js`,
  `tools/boot-local.sh`, `tools/boot-local.ps1`, `tools/client-contract-check.ps1`, `tests/e2e/tests/api/*`,
  `tests/e2e/tests/admin/admin-panel.spec.ts`.
- Straznik: `tests/Alarm112.Api.Tests/ApiClientCanonicalChannelTests.cs` (19 faktow) blokuje powrot do `/api/<zasob>`
  i `/api/v26/<zasob>` w kodzie wlasnym. Bez niego licznik uzycia aliasow z v77 jest samosprawczy, bo wlasny ruch
  trzymalby aliasy przy zyciu na zawsze.
- Swiadomie niemigrowane: trasy wlasne AdminWeb (`/api/admin/*-proxy`, `/api/public/*`, `/api/user/dashboard`,
  `/api/ops/dashboard`, `/api/admin/dashboard`) oraz skrypty panelu `user-dashboard.js`, `operations-dashboard.js`,
  `landing.js`; `src/Alarm112.Infrastructure/Relay/RelayClient.cs` (API zewnetrznego relaya gbcom); testy aliasow
  `ApiVersioningTests`, `V26DispatchAndHubTests`, `SecurityEndpointTests`; archiwalne `tools/smoke-v*` i
  `tools/smoke-rbac-v26.ps1`; definicje tras w API; `src/Alarm112.Api/Middleware/RedisRateLimiterMiddleware.cs:35`
  (matchuje po sciezce po rewrite); Caddy `@api path /api/*`; legacy katalogi `game/ play/ bots/ server/ admin-panel/`.
- Punkt krolewski testow: `tests/Alarm112.Api.Tests/AdminDashboardEndpointTests.cs:309` ma `StubApiHost` z rewrite
  `/api/v1/<zasob>` plus jawnym `app.UseRouting()`, bo `WebApplication` wstawia routing przed middleware zarejestrowany
  pozniej i fetcher panelu dostawal 404.

## Ryzyka i nastepne kroki

- Fizyczne usuniecie aliasow `/api/<zasob>` i `/api/v26/*` to decyzja wlasciciela produktu i wymaga pelnego okna
  obserwacji logow `Uzycie sciezek API` oraz ogloszenia terminu Sunset (`2027-06-30`). Migracja AdminWeb, k6, smoke, e2e
  i klienta Stride na `/api/v1/*` byla w v78, dlatego usuniecie aliasow nie jest blokowane wlasnym kodem. Termin w
  konfiguracji to deklaracja dla klientow, nie automatyczne wyciecie.
- Jawne `app.UseRouting()` jest punktem krolewskim rurociagu. Kazda zmiana kolejnosci `Use*` w `Program.cs` powinna
  byc potwierdzona suite'm `ApiVersioning` (przechodzi dopiero przy wlasciwej kolejnosci).
- Wpis output cache jest wspolny dla kanalow swiadomie. Jesli ktos doda rozne DTO per wersja, trzeba bedzie
  `SetVaryByHeader("api-version")` albo rozbic klucze cache - wtedy obecny straznik kanonu przestanie wystarczac.
- K6 i smoke nadal mierza kanal bez wersji, czyli alias. Przed usunieciem aliasow obciazeniowe powinno byc przekierowane
  na `/api/v1/*`, zeby raporty uzycia nie byly samosprawcze.