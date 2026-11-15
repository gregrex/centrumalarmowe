# 74. Konta graczy i logowanie klienta web (v107, R6)

> Autorytet: serwer jest jedynym zrodlem prawdy o tozsamosci gracza. Klient WASM trzyma wylacznie token dostepu wydany przez API i nigdy nie deklaruje tozsamosci w ciele zadania, bo tozsamosc wynika z claimu `sub`. Dodanie kont NIE otwiera sprzedazy z `docs/implementation/73_MONETIZATION_ENTITLEMENTS.md`: `data/config/monetization.settings.json:2-3` wciaz ma `monetizationEnabled false` i `killSwitch true`.

## Podzial warstw (bez mieszania)
- Model i domena: `src/Alarm112.Application/Models/PlayerAccountModels.cs` (69 linii, CRLF) - `PlayerAccount` :7, `RegisterPlayerAccountRequest` :18, `LoginPlayerAccountRequest` :23, `PlayerAccountProfile` :28, `PlayerAccountAuthResult` :37, `PlayerAccountRoles` :45, `PlayerAccountErrorCodes` :60 z siedmioma kodami :62-68.
- Kontrakty warstw: `src/Alarm112.Application/Interfaces/IPlayerAccountService.cs` (16 linii) oraz `src/Alarm112.Application/Interfaces/IPlayerAccountStore.cs` (19 linii).
- Logika domenowa: `src/Alarm112.Application/Services/PlayerAccountService.cs` (192 linii) - walidacja, hashowanie, porownanie staleczasiowe, licznik logowania.
- Infra i persistence: `src/Alarm112.Infrastructure/Persistence/PostgresPlayerAccountStore.cs` (159 linii), `src/Alarm112.Infrastructure/Persistence/InMemoryPlayerAccountStore.cs` (55 linii).
- API i siec: `src/Alarm112.Api/Endpoints/AccountEndpoints.cs` (116 linii), `src/Alarm112.Api/Services/AuthTokenIssuer.cs` (70 linii), `src/Alarm112.Api/Endpoints/AuthEndpoints.cs` (37 linii, przepisany na wspolnego wydawce tokenow).
- Klient WASM: `client-stride/Alarm112.Web/PlayerAuthClient.cs` (207), `client-stride/Alarm112.Web/PlayerAuthState.cs` (51), `client-stride/Alarm112.Web/PlayerAuthMessageHandler.cs` (21), `client-stride/Alarm112.Web/Pages/Index.razor` (336), `client-stride/Alarm112.Web/wwwroot/css/app.css` (25 linii).
- DI: `src/Alarm112.Api/ServiceCollectionExtensions.cs:151` store Postgres, :153 store in-memory, :154 serwis, :155 `AuthTokenIssuer` jako Singleton. Mapowanie tras: `src/Alarm112.Api/Program.cs:440`.
- Content i baza: migracja `db/schema/028_player_accounts.sql` (19 linii, LF).

## Trasy, kody i mechanika JSON
- `POST /api/accounts/register` w `src/Alarm112.Api/Endpoints/AccountEndpoints.cs:21` zwraca 201 z lokalem `/api/accounts/me` :31 oraz profilem BEZ tokena. Walidacja mapowana per pole :33-46 jako ValidationProblem dla pol: `username_invalid`, `password_too_short`, `password_too_long`, `display_name_invalid`; duplikat loginu to 409 `username_taken`. Trasa ma `RequireRateLimiting("fixed")` :47.
- `POST /api/accounts/login` :49 wywoluje `AuthenticateAsync` :58; zly material = 401 `invalid_credentials` :60-61; brak klucza JWT = 500 z komunikatem o braku klucza podpisu :66. Sukces to `accessToken`, `tokenType` Bearer, `expiresIn` 43200, `expiresAtUtc` i `account` :68-75, tez z limitem `fixed` :76.
- `GET /api/accounts/me` :78 czyta wylacznie `sub` albo `ClaimTypes.NameIdentifier` :83-85; brak claimu = 401 `subject_required` :88, brak konta = 404 `account_not_found` :93. Profil wraca przez `ToPayload` :102.
- Allowlista globalnej bramy z `src/Alarm112.Api/Program.cs:307` dostala `/api/accounts/register` :323 i `/api/accounts/login` :324 obok `/auth/dev-token` :322. `/api/accounts/me` swiadomie NIE jest na allowliscie, wiec bez JWT konczy na 401.

## Hasla: PBKDF2, staly czas, zero plaintextu
- Parametry w `src/Alarm112.Application/Services/PlayerAccountService.cs`: prefix `pbkdf2` :19, salt 16 B :20, hash 32 B :21, `Iterations = 200_000` :22, SHA-256 :160, salt z `RandomNumberGenerator` :159. Zapis ma postac `pbkdf2$iter$saltB64$hashB64` :161.
- Haslo miesci sie w 10-1024 znakach :23-24; login 3-32 znaki i regex `^[a-z0-9._-]+$` :28, normalizacja do dolnych liter :140 oraz `IsUsernameShape` :143.
- `AuthenticateAsync` :90 nie rozroznia braku konta od zlego hasla, bo oba daja `invalid_credentials` :101 i :108. Gdy konta nie ma, i tak liczy sie weryfikacja na `DummyPasswordHash` :35 przez :100, zeby czas odpowiedzi nie sygnalizowal istnienia konta.
- Porownanie idzie przez `CryptographicOperations.FixedTimeEquals` :188; `VerifyPassword` :164 akceptuje tylko itercje >= 1000 :169, a `ToProfile` :137 nigdy nie wynosi hasha do JSON.

## JWT gracza (AuthTokenIssuer)
- `src/Alarm112.Api/Services/AuthTokenIssuer.cs:12` to wspolny wydawca tokenow dla logowania graczy i dla `POST /auth/dev-token`. W `src/Alarm112.Api/Endpoints/AuthEndpoints.cs:18` zostala bramka (NotFound gdy `Security:EnableDevTokenEndpoint` jest false), walidacja roli przez `PlayerAccountRoles.IsValid` i delegacja do `TryIssue`; duplikowany kod JWT oraz lokalna tabela `ValidRoles` znikely.
- Klucz `Security:Jwt:SigningKey` :14, Issuer `Alarm112.Api` :15, Audience `Alarm112.Client` :16. `IsConfigured` :21 wymaga klucza o dlugosci co najmniej 32 znaki, wiec bez konfiguracji nie ma zadnego wydanego tokena; `TryIssue` :27 zwraca false przy braku klucza albo pustym `subject` :38.
- Claimy: `sub` :44 rowna sie `account_id`, `ClaimTypes.Name` :45 oraz `ClaimTypes.Role` :48-52 wyliczone z `PlayerAccountRoles.All` w `ToProfile` :137. Role NIE leza w bazie, to swiadome uproszczenie MVP odzwierciedlone w migracji 028.
- Zycie tokenu gracza to 12 h (`LoginTokenLifetime` :17 w `src/Alarm112.Api/Endpoints/AccountEndpoints.cs`), dev-token pozostaje 1 h. Brak claimu `nbf` oznacza waznosc od razu, co pilnuje `Login_TwelveHourTokenHasNoEarlyNotBeforeClaim`.

## Sesja w kliencie WASM (localStorage i restore)
- `client-stride/Alarm112.Web/PlayerAuthClient.cs`: klucz localStorage `alarm112.player.session` :19, `RegisterAsync` :22, `LoginAsync` :32, `RestoreAsync` :51, `LogoutAsync` :115, zapis :123-127, kasowanie :141. Bledy JS i JSON sa obsluzone bez wywrocenia apki: `JSException` :61, `InvalidOperationException` :65, `JsonException` :78, `HttpRequestException` :108, wlasny blad `PlayerAuthException` :207.
- `client-stride/Alarm112.Web/PlayerAuthState.cs`: pola sesji :10-15, `IsAuthenticated` :17, `AccountLabel` :22, zdarzenie `Changed` :28, `SignIn` :30, `Clear` :41. To jedyny stan tozsamosci w kliencie, bez drugiej kopii tokenu.
- `client-stride/Alarm112.Web/PlayerAuthMessageHandler.cs:16-17` dokleja `Bearer` tylko gdy naglowek nie jest ustawiony recznie i stan jest zalogowany. Dlatego rejestracja `AddHttpClient<AlarmApiClient>` z handlerem w `client-stride/Alarm112.Web/Program.cs:13-14` nie zmienia zachowania tras anonimowych.
- `client-stride/Alarm112.Web/Program.cs:9` czyta `ApiBaseUrl` z konfiguracji, a `ResolveApiBaseAddress` :21-31 daje `http://localhost:5080` dla `localhost`, `127.0.0.1` i `::1`, poza tym `api.<host>`. Rejestrowane sa `PlayerAuthClient` :15, `SessionHubClient` :16, `PlayerAuthState` jako Scoped :17 i handler jako Transient :18.

## Most do sesji i SignalR (domkniecie luki z R4)
- `src/Alarm112.Api/Endpoints/SessionEndpoints.cs:84` przyjmuje `CreateDemoSessionRequest(string? Role)` :473, waluje role :89 przez `ValidMembershipRole` :463 i rejestruje wlasciciela sesji pod `sub` tokena z rola z ciala :94-98. Zalogowany gracz jest wlascicielem sesji, a nie anonimem - to domyka przyczyne 401 z smoke produkcyjnego.
- `client-stride/Alarm112.Web/AlarmApiClient.cs` ma `CreateDemoSessionAsync(string? role = null)` i POSTuje obiekt z pola `role`; `client-stride/Alarm112.Web/Pages/Index.razor:208` podaje `selectedRole`, a `:288` bierze `ActorId = AuthState.AccountId ?? "web-operator"` oraz `:289` `ActorRole = selectedRole`.
- `client-stride/Alarm112.Web/SessionHubClient.cs:10` dostaje `PlayerAuthState`, a `:32-34` ustawia `options.AccessTokenProvider`. SignalR 10.x odrzuca `Func` zwracajacy `string?` oraz `ValueTask`, wiec provider zwraca `Task.FromResult` - to konkretna puapka wersjonowania pakietu, nie kwestia stylu.
- `client-stride/Alarm112.Web/Pages/Index.razor`: panel `auth-panel` :15-44 jest PRZED `primary-cta` :45; `OnAfterRenderAsync` :104 podpina `Changed` :109 i wywoluje `RestoreAsync` :110; `ZALOZ KONTO` :36, `ZALOGUJ` :37, `WYLOGUJ` :20, komunikat `auth-message` :42, role w `select` :26-34; `Dispose` :326 odpina zdarzenie :328. Pas `telemetry-consent` :48-50 pozostaje nietkniety.
- `src/Alarm112.AdminWeb/Program.cs:156-162` rozroznia `/game` w CSP i zezwala `connect-src` na self, `http://localhost:5080`, `ws://localhost:5080`, `https:` i `wss:`; katalogi klienta mapowane sa na `/game` :236-252. Logowanie WASM do dev API przechodzi przez te CSP bez luzowania `script-src`.

## Baza danych (migracja 028)
- `db/schema/028_player_accounts.sql` (19 linii, LF) tworzy `player_accounts`: `account_id varchar(64)` jako PK, `username varchar(32)`, `display_name varchar(64)`, `password_hash varchar(200)`, `created_at_utc`, `last_login_at_utc` nullable i `audit_data jsonb`.
- Checki wymuszaja to, co aplikacja, wiec bledna wartosc nie przejdzie nawet poza serwisem: `ck_player_accounts_username` (dolne litery, 3-32, regex `^[a-z0-9._-]+$`), `ck_player_accounts_display_name` (1-64), `ck_player_accounts_password_hash` z `like pbkdf2` i przedzialem 20-200 znakow. Do tego `uq_player_accounts_username` oraz czesciowy indeks `ix_player_accounts_last_login`.
- `src/Alarm112.Infrastructure/Persistence/PostgresPlayerAccountStore.cs` nie zapisuje plaintextu ani roli; `audit_data` zostaje pustym JSON i jest PUNKTEM INTEGRACJI dla RODO, czyli eksportu i usuniecia konta.
- Wdrozenie jest krokiem czlowieka: gbcom2 ma `schema_migrations` 26 i 59 tabel. Po wdrozeniu 027 oraz 028 bedzie 28 migracji i 62 tabele, czyli 59 plus dwie monetizacyjne plus jedna kont graczy.

## Straznicy i pomiar
- `tests/Alarm112.Api.Tests/PlayerAccountLoginTests.cs` (302 linii, CRLF) ma 16 `Fact`: 201 bez tokena w odpowiedzi, 401 `invalid_credentials` dla zlego hasla i dla nieznanego konta z identycznym kodem, 409 `username_taken`, 400 per pole dla hasla i loginu, 401 bez tokena oraz profil rowny `sub` tokena, hash w repozytorium jako PBKDF2 ale nigdy plaintext, 12 h bez wczesnego `nbf`, sesja demo z rola z ciala i z claimu, 400 dla nieznanej roli, dev-token 1 h z zadana rola i 400 dla zlej roli dev-tokena.
- Fixture `tests/Alarm112.Api.Tests/Alarm112ApiFactoryWithAuth.cs` (w repo od `83affbd` z 2026-10-19) wlacza `Security:RequireAuth` wraz z kluczem JWT, wiec testy ida przez realna brame, a nie obok niej.
- Mierniki po v107: `dotnet test tests/Alarm112.Api.Tests -c Release` = 632/632, poprzednio 616, a przyrost 16 to wlasnie nowe testy kont; `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 725/725. Kontrakt API wciaz v26 (`src/Alarm112.Api/OperationalHealth.cs:10`, `src/Alarm112.Api/Middleware/ApiVersioningMiddleware.cs:242`).
- Weryfikacja bez przegladarki: `http://localhost:5081/game/` = 200 z cialem 374 B, `game/css/app.css` = 200 z 8596 B i dwooma trafieniami `auth-panel`. Computer Use dla WebView nie jest dostepny, totez test reczny na emulatorze pozostaje PUNKTEM INTEGRACJI.

## Ograniczenia MVP i punkty integracji
- Brak OAuth2, OIDC i Play Games: logowanie to wylacznie login plus haslo, wiec R6 pozostaje czesciowo otwarte mimo dzialajacego flow klienta web.
- Brak refresh tokena: po 12 h klient wymaga ponownego logowania przez `RestoreAsync` i localStorage. Brak odzyskiwania hasla, brak 2FA, brak usuwania konta i brak eksportu RODO.
- Blokada brute-force to wylacznie `RequireRateLimiting("fixed")` :47 i :76 w `src/Alarm112.Api/Endpoints/AccountEndpoints.cs`. Wlasny limiter per konto to PUNKT INTEGRACJI.
- `client-stride/Alarm112.Web/Pages/Index.razor` nosi 29 znakow z diakrytykami jako dziedzictwo wczesniejszych tur; wszystkie NOWE pliki tej tury sa w pelni ASCII, a dokumentacja zostaje bez CJK.
- E2E Appium wciaz jest `MISSING` (`docs/REQUIREMENTS_COVERAGE_MATRIX.md:165`), wiec panel logowania nie ma testu na urzadzeniu mimo dzialajacego klienta web.

