# CHANGELOG.md — Historia zmian

> Format: [Keep a Changelog](https://keepachangelog.com/en/1.0.0/)

---

## [v108] - 2026-12-12 - Runtime pełnego dyżuru: katalog 24 typow zdarzen i chronologia 20-30 zdarzen (vertical slice)

- Zakres: plan dokończenia krok 2 ("jeden pełny dyżur w jednym mieście z 20-30 zdarzeniami", docs/implementation/01_VERTICAL_SLICE_SCOPE.md). Katalog data/config/incidents.catalog.json rozszerzony z 8 do 24 typow zdarzen (kategorie z data/config/incident_categories.json, wagi z enum IncidentSeverity, jednostki z data/content/dispatch-unit-types.json).

- Treść: NOWY data/config/full_shift.json — pełny dyżur w jednym mieście: 45 minut, 7 fal, 24 zdarzenia (kazdy typ katalogu raz), 4 role, botFillEmptySlots. NOWY runtime src/Alarm112.Application/Services/FullShiftRuntimeService.cs z kontraktem IFullShiftRuntimeService i DTO src/Alarm112.Contracts/FullShiftDtos.cs: ValidateAsync (katalog 20-30 typow, unikalne id, kategoria/waga/strefa/jednostki, referencje fal, harmonogram 20-30 zdarzen), GetTimelineAsync (deterministyczna chronologia, instance id shift-full-01-Exxx), GetStateAsync (faza Active/Completed, spawned/pending w minucie). Fail-safe bez wyjątkow przy braku plikow (AGENTS.md punkt 5, wzorzec IncidentCategoryCatalog). Rejestracja DI w src/Alarm112.Api/ServiceCollectionExtensions.cs.

- Testy: tests/Alarm112.Api.Tests/FullShiftRuntimeTests.cs — 12 faktow (walidacja zakomentowanych plikow, determinizm, okno dyżuru, stan w minucie, fail-safe). Pomiar: dotnet build Alarm112.sln -c Release 0 błędów/0 ostrzeżeń (z -p:NuGetAudit=false przez przedturbowa podatność NuGet Microsoft.Bcl.Cryptography 10.0.2); tests/Alarm112.Api.Tests 644/644; tests/Alarm112.Game.UI.Tests 725/725. Dokument: docs/implementation/75_FULL_SHIFT_RUNTIME.md. Granice MVP: wplatanie dyżuru do migawki sesji i HUD to następny krok; brak endpointow REST/Hub.

- Integracja sesyjna (dopełnienie tej samej tury): NOWY src/Alarm112.Application/Services/FullShiftSessionService.cs (kontrakt IFullShiftSessionService) — StartAsync tworzy sesje dyżuru (4 role bot, jednostki z requiredUnits, zdarzenia fali zero w migawce), TickAsync dopisuje kolejne fale idempotentnie po instance id (OpenedAtUtc = czas tyknięcia, licznik SLA docs/implementation/52), GetStateAsync liczy elapse od startu. Trasy src/Alarm112.Api/Endpoints/FullShiftEndpoints.cs: POST /api/v1/full-shift/start, GET /api/v1/full-shift/{sessionId}/state, POST /api/v1/full-shift/{sessionId}/tick (rejestracja pod /api/... — kanal /api/v1 przepisuje ApiVersioningMiddleware; rate limiting fixed; 404 shift_not_found/session_not_found). DI w ServiceCollectionExtensions. Testy: FullShiftSessionServiceTests (6, wstrzykiwany zegar) i FullShiftEndpointTests (6, WebApplicationFactory). Pomiar: build Alarm112.sln 0/0; Api.Tests 656/656; Game.UI.Tests 725/725. Granice: klient Stride jeszcze nie konsumuje tras dyżuru; grading raportu dyżuru pod istniejący raport sesji to następny krok.

- Raport dyżuru (dopełnienie tej samej tury): IFullShiftSessionService.GetReportAsync liczy ocenę SessionReportGrader na migawce sesji (progi round_grading.json, fail-safe) i zwraca SessionReportDto z metrykami dyżuru (metric.shift.duration, metric.shift.spawned, resolved/open/escalated/sla_breaches). Trasa GET /api/v1/full-shift/{sessionId}/report (404 session_not_found, rate limiting). DI: FullShiftSessionService z IContentBundleLoader. Testy: +2 serwis (null; resolved=1 po oznaczeniu incydentu), +2 endpoint (200 grade; 404). Dowód live: start -> report grade=F, spawned=3, open=3 (raport w aktach Sprawy managera). Pomiar: build 0/0; Api.Tests 660/660; Game.UI.Tests 725/725.

- Klient Stride (dopełnienie tej samej tury): NOWY client-stride/Alarm112.Game/Scripts/Session/FullShiftClientModel.cs — IFullShiftApiClient (kontrakt tras dyżuru) i silnikowo niezalezny FullShiftClientModel (stan: sesja/faza/elapsed/postep fal; eventy OnStarted/OnNewIncidents/OnPhaseChanged/OnReportAttached; dedupe po instance id; ignorowanie starszych stanów; ShouldPoll z kadencja 30 s; Reset). NOWY client-stride/Alarm112.Game/Scripts/Network/HttpFullShiftApiClient.cs — bezstanowy adapter REST /api/v1/full-shift/.... Testy: tests/Alarm112.Game.UI.Tests/FullShiftClientModelTests.cs (8 faktow). Pomiar: build Alarm112.Game/Windows/sln 0/0; Game.UI.Tests 733/733; Api.Tests 660/660. Granica: petla HUD nie wywoluje jeszcze modelu z runtime gry.

- Pętla runtime dyżuru w Stride (dopełnienie tej samej tury): NOWY client-stride/Alarm112.Game/Scripts/Session/FullShiftRuntimeScript.cs (AsyncScript) — StartShiftAsync + pętla ticków /api/v1/full-shift/... w kadencji TickIntervalSeconds, po Completed raport do Model.AttachReport; kody LastError full_shift.*; Cancel anuluje pętlę (wzorzec SessionNetworkClient). Punkt integracji: attach do encji GameManager w scenie + subskrypcja eventów Model przez StrideHudRenderSystem (wiring sceny = editor Stride). Emulator: AVD-y alarm112-* istnieją, adb puste — odbiór na emulatorze następny krok. Pomiar: build Game/Windows/sln 0/0; Game.UI.Tests 733/733.

## [v107] - 2026-11-13 - R6 konta graczy i logowanie klienta web: PBKDF2, JWT Bearer, panel logowania WASM i most do sesji

- Zakres i zgody: tura domyka luke wskazana w v105 i v106 - klient WASM nie mial flow logowania, kazda sesja startowala jako anonimowa. Wykonane w ramach wczesniejszych zgod usera (R3 wdrozenie na gbcom2, K5 porzadki paczek, R4 smoke na emulatorze, odczyt D:\\projekty_start\\Prompty\\*, rotacja sekretow z v103). Kontrakt pozostaje na v26 bez bumpa: dochodza nowe sciezki, semantyka starych pozostal bez zmian.

- Warstwa aplikacyjna (domena bez UI i sieci): src/Alarm112.Application/Interfaces/IPlayerAccountService.cs :6-15 jako kontrakt serwisu, src/Alarm112.Application/Interfaces/IPlayerAccountStore.cs jako kontrakt trwalosci, src/Alarm112.Application/Models/PlayerAccountModels.cs 69 linii jako rejestr DTO bez zaleznosci od EF i Npgsql. Rejestracja w src/Alarm112.Api/ServiceCollectionExtensions.cs :151 store Postgres, :153 fallback InMemory, :154 serwis, :155 AuthTokenIssuer jako Singleton.

- Hasla w src/Alarm112.Application/Services/PlayerAccountService.cs: PBKDF2-SHA256 z salt 16 B :20, hash 32 B :21, 200 000 iteracji :22, format zapisu pbkdf2$v2$iteracje$salt$hash :161 w kolumnie do 200 znakow. Weryfikacja stalego czasu :188 (FixedTimeEquals), minimalna liczba iteracji przy odczycie :169. Dummy hash :35 z weryfikacja :100 dla nieistniejacego loginu, aby nie wyciekala rozniczasowa odpowiedz na zly login. Walidacja loginu regex :28 i minimum 3 znaki :25, haslo 10-1024 :23-24, normalizacja loginu :140, limit dlugosci display_name :61. Identyfikator konta acct- plus GUID :68.

- Trasy API w src/Alarm112.Api/Endpoints/AccountEndpoints.cs: POST /api/accounts/register :21 zwraca 201 Created na /api/accounts/me :31, mapa bledow :33-46 (username_and_password_required, username_invalid, username_taken, password_invalid, display_name_invalid). POST /api/accounts/login :49 wywoluje AuthenticateAsync :58, zly material = 401 invalid_credentials :60-61, brak klucza JWT = 500 :66. GET /api/accounts/me :78 chroniony straznikiem, brak subjectu = 401 subject_required :88, brak wiersza = 404 account_not_found :93. Obie trasy pisane z limitem RequireRateLimiting fixed :47 i :76.

- JWT w src/Alarm112.Api/Services/AuthTokenIssuer.cs: klucz z konfiguracji Security:Jwt:SigningKey :14, issuer Alarm112.Api :15, audience Alarm112.Client :16, wymagana dlugosc klucza 32 B :21. TryIssue :27 z guardem :38, sub :44, name :45, role w claimach :48, SigningCredentials :55, WriteToken :66. Czas zycia 12 h (LoginTokenLifetime :17 w AccountEndpoints.cs). Brak claimu nbf i brak refresh tokena - odstepstwo zapisane w doc 74.

- Straznik i allowlista w src/Alarm112.Api/Program.cs: brama requireAuth :307, wyjatki /auth/dev-token :322, /api/accounts/register :323, /api/accounts/login :324, a anon-demo :325 tylko gdy ALLOW_ANONYMOUS_DEMO_SESSIONS. Mapowanie tras w :440 app.MapAccountEndpoints(). Trasa developerska w src/Alarm112.Api/Endpoints/AuthEndpoints.cs :18 zwraca 404 gdy bramka dev-tokena jest wylaczona.

- Trwalosc: db/schema/028_player_accounts.sql (19 linii, LF) tworzy tabele player_accounts z account_id varchar(64) jako kluczem glownym, username varchar(32), display_name varchar(64), password_hash varchar(200), created_at_utc, last_login_at_utc oraz audit_data jsonb. Checki ck_player_accounts_username, _display_name i _password_hash z wymuszeniem formatu pbkdf2 oraz dlugosci 20-200, unikalnosc uq_player_accounts_username, indeks czesciowy ix_player_accounts_last_login. Role NIE sa w bazie - pozostaja w domenie sesji. Implementacje: src/Alarm112.Infrastructure/Persistence/PostgresPlayerAccountStore.cs 159 linii oraz InMemoryPlayerAccountStore.cs 55 linii jako fallback.

- Klient web WASM (client-stride/Alarm112.Web): PlayerAuthClient.cs 207 linii z kluczem localStorage alarm112.player.session :19, rejestracja :22, logowanie :32, RestoreAsync :51, LogoutAsync :115, zapis :123-127 i removeItem :141; obsluga JSException :61, InvalidOperationException :65, JsonException :78, HttpRequestException :108 oraz wlasny PlayerAuthException :207. PlayerAuthState.cs 51 linii jako stan scoped z wydarzeniem Changed. PlayerAuthMessageHandler.cs 21 linii dokleja naglowek Authorization do kazdego wywolania AlarmApiClient. Rejestracja w client-stride/Alarm112.Web/Program.cs :13-18 oraz ResolveApiBaseAddress :21-31.

- Panel logowania w client-stride/Alarm112.Web/Pages/Index.razor (336 linii): blok auth-panel :15-44 przed primary-cta :45, pola auth-input :24, wybor roli auth-role :26-34, przyciski ZALOZ KONTO :36 i ZALOGUJ :37, etykieta ZALOGOWANY :19 oraz WYLOGUJ :20, komunikat auth-message :42. OnAfterRenderAsync :104 podpina Changed :109 i przywraca sesje RestoreAsync :110; rejestracja :116, logowanie :143, wylogowanie :170, start sesji StartSessionAsync :201 przez CreateDemoSessionAsync :208. Dispose :326 odpina Changed :328. Style w client-stride/Alarm112.Web/wwwroot/css/app.css :10-25 z pasmem @media (max-width:850px) :25.

- Most do sesji i SignalR (domkniecie luki R4): client-stride/Alarm112.Web/SessionHubClient.cs :10 przyjmuje PlayerAuthState, a :32-34 ustawia options.AccessTokenProvider jako lambda zwracajaca Task.FromResult - SygnalR 10.x odrzuca bezposrednie Func zwracajace string?. Actor sesji w Index.razor :288-289 bierze ActorId z AuthState.AccountId (fallback web-operator) oraz ActorRole z panelu. Serwer: src/Alarm112.Api/Endpoints/SessionEndpoints.cs :84 POST /api/sessions/demo, walidacja roli :89, ownerRole :94, RegisterOwner :98, ValidMembershipRole :463, CreateDemoSessionRequest :473.

- Testy: tests/Alarm112.Api.Tests/PlayerAccountLoginTests.cs 302 linii z 16 metodami Fact, ktore mierza ksztalt hasla PBKDF2, staly czas weryfikacji, mape bledow 400/401/404/500, brak plaintextu w logach, claimy sub i role w JWT oraz brak nbf. Testy UI w tests/Alarm112.Game.UI.Tests pozostaly zielone bez zmian w kodzie UI.

- Dokumentacja: nowy docs/implementation/74_PLAYER_ACCOUNTS_AND_WEB_LOGIN.md (64 linie, LF, zero BOM, zero CJK) jako autorytet R6 z podzialem warstw, mechanika JSON, slowami PBKDF2, JWT, sesja WASM, mostem do sesji, migracja 028, straznikami i ograniczeniami MVP. Aktualizacje: docs/CHANGELOG.md:7 ten wpis, docs/11_POSTEP_PRAC.md sesja 97, docs/FILE_INDEX.md wpisy plikow auth, docs/PLAN-DOKONCZENIA-PROJEKTU.md:136 zamkniecie luki klienta WASM, docs/deployment/STATUS.md:181 i :191 stan migracji, docs/REQUIREMENTS_COVERAGE_MATRIX.md:179 wiersz autentykacji.

- Odstepstwa MVP i blokady wydawnicze: brak OAuth2, OIDC i Play Games; brak refresh tokena (zyje 12 h); brak odzyskiwania hasla; brak usuwania konta i eksportu RODO (audit_data jsonb to tylko zaczepka); brak 2FA; ochrona brute-force to wylacznie RequireRateLimiting fixed. Migracja 028 NIE zostala wdrozona na gbcom2 - bez tabeli kont API produkcyjne pozostaje fail-closed dla anon-demo. Decyzje wydawnicze (Play Console, service account, RTDN, CMP/UMP, keystore, push) zostaja po stronie human.
## [v106] - 2026-11-13 - R5 monetyzacja i entitlementy: maszyna stanow Play Billing po stronie serwera, bramy fail-closed, gotowosc wydawnicza i brama produkcyjna

- Zakres i zgody: tura realizuje zgode usera na odczyt D:\projekty_start\Prompty\* jako INPUTY R5. Wczesniejsze zgody zostaly wykonanie: R3 (wdrozenie na gbcom2), K5 (porzadki paczek) i rotacja sekretow w v103, R4 (smoke na emulatorze) w v105. Sekrety pozostaja zamaskowane: dokumenty trzymaja wylacznie odciski sha256[0:12] i dlugosci, nie wartosci.

- Domena (nowy plik src/Alarm112.Application/Models/MonetizationModels.cs): MonetizationPurchaseState (Pending, Purchased, Acknowledged, Verified, Refunded, Revoked) :10, PlayerEntitlementSource (PlayPurchase, Promotion, Administrator) :22, EntitlementKeys.ads_free i EntitlementKeys.content_premium :30. Prog wydawniczy: MonetizationProduct.IsConfiguredForProduction :50 wymaga niepustego playProductId, a MonetizationSettings.IsProductionConfigured :72 dodatkowo pakietu, weryfieria Play i powiadomienia RTDN. IsSellingAllowed = MonetizationEnabled AND NOT KillSwitch AND IsProductionConfigured :79. MissingProductionRequirements :82 zwraca nazwy brakow przez nameof, wiec panel admina nie zgaduje.

- Logika sprzedazy (src/Alarm112.Application/Services/EntitlementService.cs:1): bramy licza sie przed jakimkolwiek wywolaniem sieciowym. Kolejnosc EvaluateSellGuards :266-292 daje kody kill_switch_active, monetization_disabled, monetization_not_configured, unknown_product, platform_not_supported, consumable_not_supported, product_not_configured, purchase_token_required. Dopiero potem wchodzi weryfier: brak konfiguracji = MonetizationVerificationResult.NotConfigured, a endpoint zwraca 503 service_unavailable :75. Idempotentnosc oparta o unikalny purchase_token_hash :96-98, RestorePurchasesAsync :165 oraz RevokePurchaseAsync :242-247 (purchase_not_found; powod "refund" ustawia stan Refunded).

- Trasy gracza (src/Alarm112.Api/Endpoints/MonetizationEndpoints.cs:1, plik CRLF): GET /api/v1/monetization/catalog, POST /api/v1/monetization/verify, GET /api/v1/monetization/entitlements, POST /api/v1/monetization/restore. Zarejestrowane w src/Alarm112.Api/Program.cs:453. Trasy admina (src/Alarm112.Api/Endpoints/MonetizationAdminEndpoints.cs:1): GET /api/v1/admin/monetization/readiness i POST /api/v1/admin/monetization/purchases/revoke, obie .RequireAuthorization("AdminOnly") :54 i :69, mapowanie src/Alarm112.Api/Program.cs:452. Rejestracja zaleznosci w src/Alarm112.Api/ServiceCollectionExtensions.cs:141-147 (PostgresEntitlementStore dla polaczenia, InMemoryEntitlementStore jako fallback, MonetizationConfigurationService, UnavailablePurchaseVerifier, EntitlementService, EntitlementContextService).

- Anty-spoofing: tozsamosc bierze wylacznie ResolveSubjectId w src/Alarm112.Api/Endpoints/MonetizationEndpoints.cs:126-130 z ClaimTypes.NameIdentifier albo sub. Cialo zadania NIE ma pola SubjectId, wiec klient nie podszyje sie pod czyje konto (sekcje 38 i 44 Platnosci.md). Globalna brama autoryzacji z src/Alarm112.Api/Program.cs:307-349 ma allowliste (/health, /swagger, /auth/dev-token, /api/sessions/demo, /api/admob/ssv/reward, /api/rewarded-ads/**), a tras /api/monetization/* swiadomie na niej NIE ma: przy Security:RequireAuth=true anonim dostaje 401 nim dotrze do logiki monetyzacji.

- Token zakupu nigdy nie lezy w bazie jawnym tekstem: PostgresEntitlementStore (src/Alarm112.Infrastructure/Persistence/PostgresEntitlementStore.cs:1) zapisuje wylacznie purchase_token_hash char(64) jako SHA-256, z unikalnym indeksem. Stan przechodzi przez purchase_state, a flagi is_verified i is_acknowledged decyduja o uprawnieniu.

- Baza (db/schema/027_monetization_entitlements.sql:1, LF): dwie nowe tabele monetization_purchases i player_entitlements wraz z checkami stanow, unikalnoscia aktywnego orderu uq_monetization_purchases_active_order, unikalnoscia aktywnego uprawnienia uq_player_entitlements_active i indeksami pod zapytania gracza oraz TTL. Migracja JEST w repo, ale NIE zostala wdrozona - to osobny krok za zgoda (serwer ma schema_migrations = 26 i 59 tabel).

- Most do reklam: IEntitlementContextService (src/Alarm112.Application/Interfaces/IEntitlementContextService.cs:1) i EntitlementContextService (src/Alarm112.Application/Services/EntitlementContextService.cs:1) podpina uprawnienia pod AdsViewerContext bez logowania. RewardedAdEndpoints (src/Alarm112.Api/Endpoints/RewardedAdEndpoints.cs:46) czyta IsPaidSubscriber albo IsAdFree, a brama reklam z src/Alarm112.Infrastructure/Advertising/AdsConfigurationService.cs:16 zostaje fail-closed dopoki adsEnabled i cmpConfiguredForProduction sa false (data/config/ads.settings.json). PUNKT INTEGRACJI: web (Blazor) nie nosi tozsamosci gracza, wiec nie wola ApplyToAdsViewerAsync, a klient WASM nie ma flow logowania (src/Alarm112.Api/Endpoints/AuthEndpoints.cs:18 = wylacznie POST /auth/dev-token).

- Konfiguracja: data/config/monetization.settings.json:2-3 ma monetizationEnabled = false i killSwitch = true, a oba produkty (remove_ads_lifetime oraz premium_mission_pack) maja puste playProductId, wiec configuredProducts = 0 z 2. Identyfikatory AdMob pozostaja w data/config/ads.settings.json, w tym adSensePublisherId, adMobPublisherId, appId i rewardedAdUnitId, ale reklamy, SSV i CMP sa wyjete fail-closed.

- TESTY (tests/Alarm112.Api.Tests/MonetizationEntitlementTests.cs:1, plik CRLF): trzy klasy swiadomie rozne. MonetizationEntitlementTests to maszyny stanow bez HTTP. MonetizationEndpointTests :407 dziala przy RequireAuth=false i pilnuje: pusty katalog przy aktywnym kill switchu, 503 bez weryfieria, 401 bez claimu sub, puste uprawnienia bez zweryfikowanego zakupu, walidacja cial verify i restore oraz raport wylaczonej monetyzacji bez bramy HTTP. MonetizationAdminEndpointTests pilnuje admina: readiness wylicza braki, revoke dla nieznanego orderu nie tworzy nic, revoke wymaga obu identyfikatorow, a ProductionGate trzyma /api/monetization/* zamkniete dopoki nie ma kont graczy :572-576 (PUNKT INTEGRACJI R6). Helper MonetizationTestTokens :596-627 buduje token HmacSha256 z ClaimTypes.Role i JwtRegisteredClaimNames.Sub.

- DECYZJA: podzial klas testowych nie jest kosmetyka. Przy RequireAuth=true monetyzacja celowo NIE jest na allowliscie, dlatego testy logiki (bez bramy) i testy postawy produkcyjnej (z brama) musza miescic sie w innych fixture. Druga decyzja: brak weryfieria Play nie daje falszywego sukcesu - serwer mowi 503, a sprzedaz i tak pozostaje zamknieta przez kill switch.

- Kontrakt API bez zmian: wciaz v26 (src/Alarm112.Api/OperationalHealth.cs:10, src/Alarm112.Api/Middleware/ApiVersioningMiddleware.cs:242); monetyzacja to nowe trasy w istniejacym kontrakcie, bez podnoszenia wersji.

- MIERNIKI: build Alarm112.sln -c Release = 0 errors 0 warnings; dotnet test tests/Alarm112.Api.Tests -c Release = 616/616 (bylo 586, przyrost 30); dotnet test tests/Alarm112.Game.UI.Tests -c Release = 725/725; bash tools/android-build-check.sh = 18 OK / 0 warnings / 0 failures.

- Dokumentacja: docs/implementation/73_MONETIZATION_ENTITLEMENTS.md:1 (NOWY dokument 79 linii), ten plik docs/CHANGELOG.md:7 (NOWY blok [v106], [v105] przesuniety), docs/FILE_INDEX.md sekcja V106, docs/11_POSTEP_PRAC.md NOWA Sesja 96, docs/PLAN-DOKONCZENIA-PROJEKTU.md sekcja R5 i mierniki, docs/deployment/STATUS.md wzmianka o migracji 027.

- Uwagi: push NIE wykonany (brak tokenu do origin). Migracja 027 czeka na wdrozenie za zgoda. Do domkniecia R5 zostaja decyzje czlowieka: dwa produkty w Play Console, service account z kluczem JSON, subskrypcja RTDN w Pub/Sub, forma CMP/UMP w konsoli AdMob oraz R6 (OAuth2 i flow logowania klienta WASM). Zostaje rowniez zmiana hasla biuro@gbcom.pl oraz scp i usuniecie pliku /home/ubuntu/centrum-alarmowe-secrets-20261113T081027Z.txt.


## [v105] - 2026-11-13 - R4 smoke mobilny na emulatorze: pelny dyzur WASM palcem, dispatch REST plus SignalR, most R4b i gate 16 KB

- Zakres i zgody: tura realizuje zgode usera R4 = emulator. R3 (deploy), K5 (porzadki) i rotacja sekretow wykonano wczesniej, a zgoda na odczyt D:\projekty_start\Prompty\* dotyczy R5. Uzycie emulatora: emulator-5584 = AVD alarm112-qa-4k-api361 (1080x2400, x86_64, API 36.1 playstore), adb z C:\Android\Sdk\platform-tools\adb.exe. emulator-5580 (AiTrainer_Tablet_API36) swiadomie nietkniety, bo to inny projekt.

- Dev stack (reprodukowalny): API z ASPNETCORE_ENVIRONMENT=Development, ASPNETCORE_URLS=http://127.0.0.1:5080, Security__RequireAuth=false, Cors__AllowedOrigins=http://10.0.2.2:5099,http://localhost:5099 oraz dotnet run --project src/Alarm112.Api --no-build -c Debug --no-launch-profile. Bez --no-launch-profile launchSettings.json przejmuje porty (62849 i 62851), wiec ASPNETCORE_URLS nie dziala. Web to Blazor WASM (client-stride/Alarm112.Web/Program.cs:5, ResolveApiBaseAddress w client-stride/Alarm112.Web/Program.cs:17) hostowany z ASPNETCORE_URLS=http://0.0.0.0:5099. Emulator wchodzi na host przez 10.0.2.2, a CORS z src/Alarm112.Api/Program.cs:141-151 (WithOrigins plus AllowCredentials) wystarcza bez zmian w kodzie.

- ZMIANA W REPO (dev-only): src/Alarm112.Api/appsettings.Development.json:12 AllowedHosts z localhost;127.0.0.1 na localhost;127.0.0.1;10.0.2.2. Przyczyna byla mierzalna: host 10.0.2.2 dostawal 400 z cialem 334 B text/html (Request finished ... 400 334 text/html w artifacts/dev-api.log), a w Chrome objawem bylo tylko TypeError: Failed to fetch. Po fixie zadania z emulatora koncza sie 200.

- Przywrocone po tescie: client-stride/Alarm112.Web/wwwroot/appsettings.json ma znow ApiBaseUrl jako pusty string (czasowo bylo http://10.0.2.2:5080), CRLF zachowany. Diff repo po turze to wylacznie linia AllowedHosts.

- DOWOD PELNEJ PETLI NA EKRANIE DOTYKOWYM: POST http://127.0.0.1:5080/api/sessions/demo zwraca 200 z sessionCode DEMO112 (artifacts/curl-demo-local.txt). SignalR: OPTIONS /hubs/session/negotiate = 204, POST negotiate = 200 z cialem 316 B, GET /hubs/session?id=..., a w logu Player ... reconnected to session demo-0e6be88844064c03b076708e39075edf role Dispatcher - bot released, protection window set. To dowod, ze regula z AGENTS.md (brak gracza = bot, powrot gracza = zwolnienie bota) dziala takze wierszem mobilnym.

- Interakcja palcem: trzy swipe (input swipe 540 1900 540 800 500) wyciagaja panel dyzuru, a tap w (942,1688) trafia w przycisk wystania AMB-01. Lancuch serwerowy: OPTIONS /api/v1/sessions/.../dispatch-action = 204, POST /api/sessions/.../dispatch-action = 200 z cialem 231 B, log DispatchAction assign session=demo-0e6be88844064c03b076708e39075edf unit=AMB-01 incident=INC-001 result=ok bot=False oraz AUDIT POST ... dispatch-action 200 w 21 ms. UI po tapie: karta INC-001 Critical - pending przechodzi w Critical - dispatched, a AMB-01 Ambulance - available przechodzi w Ambulance - on-route (artifacts/shot-emu-6.png przed tapem, artifacts/shot-emu-7.png po tapie).

- Prod web smoke: lobby https://centrumalarmowe.gbcom.pl/game renderuje sie poprawnie w pionie z badge SIEC STABILNA (artifacts/shot-web-2.png), ale CTA startu dyzuru dostaje 401 Unauthorized (artifacts/shot-web-3.png). Przyczyna jest swiadoma i udokumentowana: guard Security:AllowAnonymousDemoSessions wymusza false w Production (src/Alarm112.Api/Program.cs:70 i src/Alarm112.Api/Program.cs:245, docs/network/21_RELEASE_CANDIDATE_SESSION_GUARDS.md).

- WNIOSKI PRODUKTOWE: na produkcji mobilny web bez konta gracza = tylko lobby, pelny dyzur wymaga konta, a klient WASM nie ma flow logowania. To realny blocker liveops i monetyzacji, dlatego wchodzi do R5.

- Natywny klient Stride = blocker (dowody, nie opinia): cold start APK konczy sie SDL: Finished main function po okolo 0,58 s bez renderu (artifacts/logcat-cold.txt), a warm start daje FATAL Cannot allocate SDL Window: Android only supports one window, wiec przed kazdym startem trzeba am force-stop. W APK nie ma pakietu assetow Stride: tar -tf nie pokazuje zadnego .sdgs (artifacts/apk-list.txt), repo nie ma *.sdf, *.sdpkg ani *.stridepackage, a client-stride/Alarm112.Game/Assets jest pusty. client-stride/Alarm112.Game/Scripts/Bootstrap/GameBootstrapper.cs:20 i client-stride/Alarm112.Game/Scripts/Bootstrap/GameBootstrapper.cs:45 wymagaja Content.LoadAsync<Scene> dla Scenes/LobbyScene, wiec natywny klient nie ma co renderowac.

- Most pod R4b: client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:24 jest w pelni proceduralny - SpriteBatch(GraphicsDevice, 1, 1) w client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:102 i Texture.New2D 1x1 w client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:103, zero SpriteFont i zero Content.Load, 2162 linie. Przeszkody przeniesienia: SupportedOSPlatform windows7.0 w client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:23 i client-stride/Alarm112.Windows/StrideLocalGame.cs:7, internal sealed oraz editorowy StrideActivity w client-stride/Alarm112.Android/MainActivity.cs:28. DECYZJA: port code-first HUD na natywny Android = osobny ticket R4b, nie robiony w tej turze.

- Gate 16 KB = twardy blocker sklepu: pomiar artifacts/check-apk-16k.mjs daje zgodne=277 niezgodne=7, a winne sa libstrideaudio.so, libfreetype.so, libstridevr.so, libmain.so i libSDL2.so. APK: client-stride/Alarm112.Android/bin/Release/net10.0-android36.1/pl.centrumalarmowe.alarm112-Signed.apk 33 409 284 B, sha256 eaf5c2d427f7 (12 hex). Build przez dotnet publish z -p:AndroidKeyStore=false przy JAVA_HOME z Android Studio jbr.

- MIERNIKI PO v105: bash tools/android-build-check.sh = 18 OK, 0 warnings, 0 failures; dotnet test tests/Alarm112.Api.Tests -c Release = 586/586 (exit 0, artifacts/test-api.log); dotnet test tests/Alarm112.Game.UI.Tests -c Release = 725/725 (exit 0, artifacts/test-ui.log); Appium E2E wciaz MISSING.

- Puapki utrwalone: launchSettings.json nadpisuje ASPNETCORE_URLS; AllowedHosts w Development.json daje 400 z 334 B text/html zamiast bledu sieci, wiec diagnoze trzeba czytac z artifacts/dev-api.log; uiautomator dump potrafi zwic drzewo dostepnosci Chrome do samego WebView po swipe, wowczas bounds liczy sie ze zrzutu ekranu; zrzuty tylko adb screencap plus adb pull, bo przekierowanie w PowerShell uszkadza binaria; am start -W bez am force-stop daje falszywy FATAL SDL one-window.

- Sprzatanie i stan: procesy dev API (PID 85960) i Web (PID 16256) zatrzymane Stop-Process; emulator-5584 zostaje odpalony; prod serwera nietkniety. push NIE wykonany. Dalej = R5 (CMP/UMP, AdMob, platnosci, prawo) oraz R4b (port HUD na natywny Android, gate 16 KB, keystore, assety natywne).
## [v104] - 2026-11-13 - Marker tozsamosci wdrozenia (BUILD_INFO) + naprawa literalu ALTER USER

- deploy/ovh/deploy-update.sh - po walidacji checksum zapamieta EXPECTED_SHA (deploy/ovh/deploy-update.sh:39), a po skopiowaniu paczki zapisuje marker "$APP_DIR/BUILD_INFO" z polami package, sha256, deployed_utc i host (deploy/ovh/deploy-update.sh:56-58). Marker mowi, ktora paczka realnie stoi na serwerze; nie zmienia kontraktu API (ApiHealthReportDto bez zmian, wersja v26 bez zmian).

- rollback.sh czysci APP_DIR (find -mindepth 1 -maxdepth 1 -exec rm -rf) i wklada drzewo z backupu (tar -xzf + cp -a), więc BUILD_INFO podaza za rollbackiem: po rollbacku marker opisuje przywrócona paczke, nie te, ktora wczesniej probowala wdrozenie.

- tools/test-deploy-update.sh:134-138 - nowe asercje w scenariuszu "valid package": BUILD_INFO istnieje, pole package zgadza sie z nazwa paczki, sha256 w markerze rowna sie sha256 wdrozonej paczki, deployed_utc ma format ISO 8601 UTC.

- Test ujemny (mutacja): usuniecie bloku markera z deploy-update.sh daje "FAIL: deploy did not write the BUILD_INFO identity marker." z exit 1; po przywróceniu pliku znow 6/6 PASS. Harness wiec rzeczywiscie pilnuje markera, a nie tylko przechodzi.

- .gitignore - wpis BUILD_INFO (marker powstaje w katalogu aplikacji), zeby nie trafil do indexu przy lokalnym odpaleniu skryptu; plik pozostal w CRLF.

- BUG NAPRAWIONY (skrypt rotacji, artifacts/, gitignored): artifacts/server-rotate-secrets.sh wstawial nowe haslo w ALTER USER w podwojnych cudzyslowach, przez co Postgres traktowal haslo jako identyfikator (blad, nie zmiana hasla). Teraz linia 37 eskapuje apostrofy do literalu SQL, a linia 38 buduje ALTER USER z nazwa usera w cudzyslowach podwojnych i haslem w cudzyslowie pojedynczym. Dowod poprawnosci: artifacts/test-escape-sql.sh dla hasla z apostrofem zwraca poprawna poste SQL z podwojonym apostrofem; bash -n = exit 0. Samej rotacji to nie zepsulo, bo faktyczne wdrozenie przeszlo przez skrypt server-fix-rotation.sh z poprawnym cytatem.

- Mierniki po v104 (harnessy deployowe, Git Bash): tools/test-deploy-update.sh 6 PASS / 0 FAIL; tools/test-backup-rollback.sh 3 PASS / 0 FAIL; tools/test-backup-verifier.sh 7 PASS / 0 FAIL; tools/test-deployment-package.sh "Deployment package builder tests passed" exit 0. Kod C# nietkniety, więc build 0/0, API 586/586 i UI 725/725 pozostaja aktualne.

- Uwagi: marker wejdzie na gbcom2 dopiero przy nastepnym wdrozeniu (wdrozona paczka 05c720b48890 zawiera jeszcze stary deploy-update.sh bez markera). push NIE wykonany (brak tokenu do origin). Dalej = R4 emulator i R5 reklamy, platnosci, prawo.
## [v103] - 2026-11-13 - R3 wdrozenie na gbcom2 + rotacja sekretow + scrub serwera (K5/R3)

- Zakres: tura operacyjna po zgodach usera (R3 = deploy na gbcom2, K5 = porzadki, R4 = emulator, rotacja sekretow = tak, czytanie D:\projekty_start\Prompty\* = zgoda). Kod produkcyjny nietkniety, wdrozono dokladnie HEAD 05c720b4889081fa280b731db6601fb170ac77e8.

- Wdrozenie gbcom2 (ubuntu@51.38.129.135, katalog /opt/apps/centrum-alarmowe): paczka artifacts/ci/deploy/centrum-alarmowe-05c720b48890.tar.gz 24 087 905 B, SHA-256 ad1026213368550a0fbc3af91e8e8df8d4552a7f5254c340bcd3436805670b23 zweryfikowany na serwerze, procedurawdrozenia deploy/ovh/deploy-update.sh, kopie robocze w /home/ubuntu/backups/centrum-alarmowe/ (m.in. 20261113T073006Z). Kontenery centrum-alarmowe-db, -api, -web w stanie healthy.

- Migracje i dane po wdrozeniu: schema_migrations = 26, seed_migrations = 24, tabel = 59. Dostepne nowe tabele warstw coop/telemetrii/CMS: content_access_grants, content_bundle_audit, content_bundle_versions, liveops_feedback, session_invites, session_members, session_memberships, telemetry_event_log, telemetry_events. Liczby telemetry_event_log = 0 i session_memberships = 0 sa poprawne (brak ruchu produkcyjnego po migracji), nie bledy.

- Rotacja sekretow wylacznie tenanta centrum-alarmowe: nowe wartosci generowane openssl rand -hex na serwerze, nigdy w repo. Odciski sha256[0:12] i dlugosc, nowe: POSTGRES_PASSWORD 1ded34da5b48 (48), JWT_SIGNING_KEY bb8ff41d2cc0 (96), ADMIN_PASSWORD 13013fb72676 (32). Odciski stare: f11d9aa951cb (37), 31e43009266e (69), eda209d0dee0 (32). Stary .env zabezpieczony w /home/ubuntu/backups/centrum-alarmowe/secrets-20261113T081027Z/.env.pre-rotation (plik 0600, katalog 0700).

- Kanala odbioru nowych sekretow: /home/ubuntu/centrum-alarmowe-secrets-20261113T081027Z.txt (0600, 363 B) do sciagnicia scp i usuniecia z serwera; wartosci nie trafiaja do repo ani dokumentow, dokumenty trzymaja wylacznie odciski.

- Weryfikacja rotacji (pomiar): polaczenie przez siec aplikacji docker run --rm --network centrum_alarmowe_internal -e PGPASSWORD=... postgres:16-alpine psql -h db -U alarm112_user -d alarm112_db daje new_ok dla nowego hasla, a stare jest odrzucane SQLSTATE 28P01. Logowanie panelu admina: nowe haslo HTTP 302, stare HTTP 401. Spoistosc configu: odcisk POSTGRES_PASSWORD w .env = zmienna srodowiska kontenera db = ConnectionStrings__Main w kontenerze api (1ded34da5b48). Dane nietkniete: 26/24/59.

- Metodologia pomiaru (wazne): pg_hba.conf ma local, 127.0.0.1 i ::1 jako trust, wiec lokalne testy hasla sa bezwartosciowe; miarodajny jest wylacznie przelot przez siec aplikacji po scram-sha-256.

- Smoke po rotacji (HTTP 200): https://api.centrumalarmowe.gbcom.pl/health, https://api.centrumalarmowe.gbcom.pl/health/ready, https://centrumalarmowe.gbcom.pl/health, https://centrumalarmowe.gbcom.pl/, https://centrumalarmowe.gbcom.pl/login.

- Scrub serwera: do /home/ubuntu/backups/centrum-alarmowe/scrub-20261113T081645Z (katalog 0700) wyniesiono pliki haslo.md, reklamakey.txt, Dane serwera.txt, api5099.err.log, api5099.out.log, build_out.txt, build_output.txt, build_result.txt oraz katalogi legacy admin-panel/, bots/, game/, server/. /opt/apps/centrum-alarmowe = 56 MB; dysk 6,0 GB wolne (94 % uzycia).

- Kontrola referencji legacy: rg -l po plikach caddy, systemd i deploy = 0 trafien dla przeniesionych sciezek; brak jednostek systemd dla aplikacji; /etc/caddy/Caddyfile nie istnieje, Caddy dziala w kontenerze w sieci gbcom_proxy, zatem przeniesienie katalogow nie moglo wyciec do routingu. Smoke po scrubie ponownie 200.

- Decyzja wersyjna: v26 w OperationalHealth.cs:10 i alias /api/v26 w src/Alarm112.Api/Middleware/ApiVersioningMiddleware.cs:242 (ApiVersioning:AcceptedVersions = v1,v26) to linia kontraktu API oraz asercja w tests/Alarm112.Api.Tests/ApiVersioningTests.cs, tests/Alarm112.Api.Tests/AdminDashboardEndpointTests.cs, tests/e2e/tests/api/health.spec.ts i tests/e2e/tests/admin/admin-panel.spec.ts. Nie podbijamy do v27; tozsamosc deployu ma isc do markera BUILD_INFO (nazwa paczki, SHA, UTC) w deploy/ovh/deploy-update.sh bez zmian w ApiHealthReportDto. Marker jest zaplanowany, NIE wykonany.

- Znalezisko narzedziowe tlumaczace wczesniejsza awarie deployu: core.autocrlf na Windows dokladal CRLF do plikow .sh w archiwum (2301 bajtow CR w deploy/ovh/deploy-update.sh), a bash na serwerze tlumaczyl to jako CR jako command not found. Przyczyna byla w paczce, nie w aplikacji; naprawa w [v101] przez .gitattributes i straz CRLF w tools/create-deployment-package.sh:65.

- Luki do zamkniecia poza kodem: haslo skrzynki biuro@gbcom.pl w D:\projekty_start\Prompty\SerwerDane.txt i D:\projekty_start\Prompty\Mail.txt NIE zostalo zrotowane (brak dostepu do konsoli poczty), wymaga zmiany recznej przez usera. D:\projekty_start\Prompty\kluczegooglemobile.txt zawiera odciski certyfikatu APK (MD5 dl 47, SHA1 dl 59), nie sekrety. Plaintexty innych tenantow (Abelado) pozostawione bez zmian, poza zakresem tego repo.

- Objaw jednorazowy: w logu api pojawil sie bledny odcisk 57P01 przy rekreacji kontenera db (BotTick trafil na zamykane polaczenie); pozniejsze ticki czyste. Do potwierdzenia oknem logow: docker logs --since 120s centrum-alarmowe-api | grep -ciE unhandled|28P01|fatal.

- Porzadki lokalne: usunieto 114 plikow (689,6 MB) paczek i sidecarow artifacts/ci/deploy starszych niz wdrozona; zostala paczka centrum-alarmowe-05c720b48890.tar.gz 24 087 905 B z sidecarem; katalog 23,1 MB. Artefakty sa gitignored i odtwarzalne przez tools/create-deployment-package.sh.

- Pomiar biezacy po v103 (swiezy, locale PL): dotnet build Alarm112.sln -c Release = 0 bledow / 0 ostrzezen; dotnet test tests/Alarm112.Api.Tests -c Release = 586/586; dotnet test tests/Alarm112.Game.UI.Tests -c Release = 725/725. Kod nietkniety, dlatego mierniki zgodne z [v100].

- Dokumenty: ten plik dostaje [v103] oraz domyka brakujace wpisy [v101] i [v102]; docs/deployment/STATUS.md dostaje blok biezacy (poprzedni oznaczony jako historyczny); docs/PLAN-DOKONCZENIA-PROJEKTU.md sekcje R3 ZROBIONE i R4 mapa emulatora plus metryki po v103; docs/FILE_INDEX.md sekcja V103; docs/11_POSTEP_PRAC.md Sesja 93.

- Uwagi: push NIE wykonany (brak tokenu do origin https://github.com/gregrex/centrumalarmowe.git na tej maszynie); drzewo czyste, HEAD 05c720b. Dalej = marker BUILD_INFO w deploy/ovh/deploy-update.sh, R4 emulator, R5 reklamy, platnosci i prawo.

## [v102] - 2026-11-13 - Straz *.env w pakierce deploy + usuniecie SELECTED_SERVER.env

- Zakres: tools/create-deployment-package.sh wyklucza z archiwum wszystkie wpisy *.env (wczesniej wyjety byl tylko dokladny .env); tools/test-deployment-package.sh dostaje straznika assertujacego brak jakiegokolwiek wpisu *.env na liscie paczki (+17 linii testow).

- docs/deployment/SELECTED_SERVER.env usuniety z drzewa jako duplikat danych serwera: keys SELECTED_SERVER, SELECTED_SERVER_NAME, SELECTED_SERVER_IP, SELECTED_SERVER_SSH_HOST, SELECTED_AT_UTC. Wartosci nie sa sekretami kryptograficznymi, ale plik nie moze krazyc w paczkach deploy ani powielac autorytetu docs/deployment/release-inputs.json. W historii commita pozostaje (usuniecie przez git rm, operacja odwracalna).

- Weryfikacja: straznik przelokalnie zielony, kazda pozniejsza paczka (w tym wdrozona w [v103]) jest budowana juz z tym straznikiem. Kod aplikacyjny nietkniety; mierniki bez zmian.

## [v101] - 2026-11-13 - Normalizacja CRLF (.gitattributes) + straz CRLF w pakierce + manifest bez BOM

- Przyczyna: git core.autocrlf = true na Windows dokladal CRLF do plikow .sh w archiwum; paczka centrum-alarmowe-285aa1c04f4a.tar.gz miala 2301 bajtow CR w deploy/ovh/deploy-update.sh, a bash na gbcom2 zglaszal blad command not found na linii z CR. To byla przyczyna wczesniejszej awarii wdrozenia, nie regresja kodu aplikacji.

- Zmiany: .gitattributes 41 linii (text=auto z wyjatkami binarnymi i wymuszonym eol=lf dla .sh); tools/create-deployment-package.sh +8 linii strazy CRLF w kalibrach .sh (liczenie przez tr -d -c CR i wc -c, bez zalamania pipefail na grep -q); tools/create-release-manifest.ps1 pisze manifest bez BOM (UTF-8 BOM lamal parser JSON w CI); tools/test-deployment-package.sh +16 linii asercji CRLF i naprawiony harness.

- Weryfikacja: lokalne strazniki tools/test-deployment-package.sh zielone; paczki zbudowane po v101 nie zawieraja CR w plikach .sh, co odblkowalo wdrozenie opisane w [v103]. Kod aplikacyjny nietkniety; mierniki bez zmian.
## [v100] - 2026-11-13 - Commit skumulowanych warstw v73-v97 + usuwanie legacy (K5)

- Zakres: tura porzadkowa decyzja usera (K5 = porzadki wykonaj). Commit 57b6678 wkłada do historii skumulowane warstwy v73-v97 (API/UI/klient/tools/data, 169 zmian w drzewie) wraz z dokumentacja v98-v99. Commit 32aa2f2 usuwa katalogi legacy game/, play/, bots/, server/, admin-panel/ i plik koniec, zastapione przez src/ oraz client-stride/.

- Bezpieczenstwo: usuniecie wykonanie przez git rm -r (operacja w historii, odwracalna). Katalog server/ doczyszczony rowniez z dysku (pozostalosc node_modules). Aktywne Alarm112.sln wskazuje wylacznie src/ i tests/ - zadna usunieta sciezka nie byla referencowana, dlatego usuniecie nie ruszylo kodu.

- Autorytet zaleznosci: docs/deployment/release-inputs.json pole legacyExcluded zachowane (serwery CI nadal odrzucaja te sciezki w paczkach, mimo ze katalogow juz nie ma w drzewie).

- Pomiar biezacy po K5 (swieze, locale PL): dotnet build Alarm112.sln -c Release = 0 bledow / 0 ostrzezen; dotnet test tests/Alarm112.Api.Tests -c Release = 586/586; dotnet test tests/Alarm112.Game.UI.Tests -c Release = 725/725.

- Weryfikacja pokrycia (niezalezne przeliczenie ciala macierzy): 106 wierszy = 101 DONE / 4 PARTIAL / 1 MISSING, zgodnie z tabela RAZEM w docs/REQUIREMENTS_COVERAGE_MATRIX.md:197.

- Uwagi: push NIE wykonany (brak tokenu do origin https://github.com/gregrex/centrumalarmowe.git na tej maszynie). Stan drzewa po K5 = czysty, HEAD 32aa2f2. Sekrety: w historii i drzewie repo brak wartosci sekretnych (git log -S nie zwraca trafien), config trzyma sekrety przez zmienne srodowiska. Dalej = R3 (wdrozenie na gbcom2, zgoda usera otrzymana) i R4 (emulator zamiast fizycznego urzadzenia).

## [v99] - 2026-11-13 - Aktualizacja metryk PLAN + literowka (docs-only)

- Zakres: tura porzadkowa dokumentacji (bez zmian w kodzie). Zamknieto dlug dokumentacyjny wskazany w docs/PLAN-DOKONCZENIA-PROJEKTU.md:70 - przestarzala sekcja Status i mierniki (stan po v61) z nieaktualnymi liczbami (451/451 API, 243/243 UI) zastapiona zwartym blokiem stan po v98 z aktualnymi, zweryfikowanymi miernikami; PLAN nie duplikuje juz logu per-wersji (jedno zrodlo historii to docs/CHANGELOG.md).
- Poprawka: literowka w przypisie talli - docs/REQUIREMENTS_COVERAGE_MATRIX.md:211 z wdocs na w docs.
- Autorytet: liczby 725/725 (UI), 544/544 (API), build 0/0 i pokrycie 101/4/1 zgodne z docs/CHANGELOG.md [v97] i [v98]; kod nietkniety.
- Dokumenty: docs/PLAN-DOKONCZENIA-PROJEKTU.md sekcja Status i mierniki (linia 227) przepisana; docs/REQUIREMENTS_COVERAGE_MATRIX.md:211 literowka; ten plik dostaje [v99]; docs/FILE_INDEX.md sekcja V99; docs/11_POSTEP_PRAC.md Sesja 91.
- Uwagi: kod nietkniety; UI 725/725, API 544/544, build 0/0 aktualne; push NIE wykonany; w drzewie lacznie v73-v99. Dalej = R3 (zapis na gbcom2) wymaga ZGODY usera; R4/R5 = blokery sprzetowe i decyzyjne.

## [v98] - 2026-11-13 - Spojnosc talli pokrycia + checkpoint K2 (docs-only)

- Zakres: tura porzadkowa dokumentacji (bez zmian w kodzie). Skorygowano przestarzala tabele `## Podsumowanie statystyk` w docs/REQUIREMENTS_COVERAGE_MATRIX.md:197 (wczesniej wskazana jako dlug dokumentacyjny w docs/PLAN-DOKONCZENIA-PROJEKTU.md:31). Deterministycznie przeliczono statusy per sekcja z ciala macierzy.
- Autorytet: przeliczenie wylacznie o wierszach ciala (sekcje `## 1.`..`## 10.`), bez zgadywania; legenda (linie 12-14) wykluczona; ZADEN wymaganie nie zostal zamkniety kodem w tej turze.
- Pomiar ciala: 101 DONE, 4 PARTIAL (Networking/SignalR - fizyczne urzadzenie; Redis - smoke Docker; Autentykacja API - opcjonalna per srodowisko; Sekrety user-secrets - poprawne przez konstrukcje), 1 MISSING (E2E Appium OUT-OF-SCOPE). Tabela skorygowana: Backend API 42/0/0, AI Boty 6/0/0, Session State 5/0/0, Admin Web 10/0/0, Stride Client 13/1/0, Infrastruktura 8/1/0, Content Pipeline 4/0/0, Testy 7/0/1, Role/Uprawnienia 2/1/0, Bezpieczenstwo 4/1/0; RAZEM 101/4/1.
- Checkpoint K2: ostatni PARTIAL w kliencie (home hub :115) domkniety w v97. K2 wyczerpany; pozostale PARTIAL nie sa kubelek model+test+render. R0/R1/R2 lokalnie zamkniete; dalsza pelna oś postepu wymaga zgody usera na R3 (zapis na gbcom2) - brak zgody = brak operacji zapisu.
- Dokumenty: docs/REQUIREMENTS_COVERAGE_MATRIX.md tabela skorygowana + przypis; docs/PLAN-DOKONCZENIA-PROJEKTU.md odswiezony pomiar pokrycia i zamkniecie dlugu talli; ten plik dostaje [v98]; docs/FILE_INDEX.md sekcje V98; docs/11_POSTEP_PRAC.md Sesja 90.
- Uwagi: kod nietkniety - UI 725/725 i build 0/0 aktualne; API 544/544 bez zmian; push NIE wykonany; w drzewie lacznie v73-v98.

## [v97] - 2026-11-13 - Home hub (K2: home hub docs/REQUIREMENTS_COVERAGE_MATRIX.md:115)

- Zakres: menu Home nie mialo warstwy centrum gotowosci (profil, mety, hero continue/quick, siatka kart, status transportu). Dodano silnikowo-niezalezny model home hub i projekcje w renderze Home; wiersz docs/REQUIREMENTS_COVERAGE_MATRIX.md:115 (Main menu / home hub) przeszedl PARTIAL -> DONE (v97). src/** nietkniety.
- Autorytet: home hub to projekcja klienta; liczby mety (poziom/XP/waluty/sygnaly) naleza do serwera meta/progression (docs/ui/20), VerticalSlice() to wierny mirror MVP, a SessionNetworkClient nie ma transportu mety = punkt integracji. Wejscia pozostaja w hit-ramach HomeWidgetRow (continue/quick to widgety menu); hero i siatka to prezentacja disjoint z inputem (wzorzec v95/v96).
- Implementacja: NOWY engine-free client-stride/Alarm112.Game/Scripts/UI/HomeHubModel.cs (enum HomeTransport {Offline,Reconnecting,Online}; record HomeMetaSnapshot + VerticalSlice(); recordy HomeCell/HeroCard/HomeCard; class HomeHubModel: Load/SetTransport/VersionBuildLabel, TopBar(), ContinueCard()/QuickPlayCard(), CardGrid(), StatusLabel() z priorytetem transport->reward->locked->coop->active->first launch, StatusIsWarning(), TransportLabel()). MenuFlowController.cs: pole HomeView (HomeHubModel). StrideHudRenderSystem.cs: DrawHome() przepisany (top-bar + meta TopBar(), hero continue/quick, siatka CardGrid() 2x2, status + TransportLabel(); zachowana lista WIDZETY przez HomeWidgetRow i stopka VersionBuildLabel + hint).
- Pomiar biezacy: dotnet test tests/Alarm112.Game.UI.Tests = 725/725 z bazy 712 (trzynascie faktow HomeHubModelTests), dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Debug = 0 bledow i 0 ostrzezen; src nietkniety, wiec baza API 544/544 bez zmian.
- Straznicy: tests/Alarm112.Game.UI.Tests/HomeHubModelTests.cs - trzynascie faktow (mirror offline+warning, TopBar cztery wiersze, ContinueCard brak/dostepna, QuickPlay, CardGrid campaign 0/1 vs locked warn, coop unavailable warn, reward pending, priorytet StatusLabel, first launch vs returning, TransportLabel trzy stany, Load(null)+VersionBuildLabel).
- Dokumenty: ten plik dostaje [v97]; NOWY docs/implementation/72_HOME_HUB.md; docs/FILE_INDEX.md dostaje sekcje V97; docs/REQUIREMENTS_COVERAGE_MATRIX.md:115 zamyka sie do DONE (v97); docs/PLAN-DOKONCZENIA-PROJEKTU.md zamyka home hub w K2 (kubelek K2 domkniety) i podnosi baseline UI do 725.
- Decyzje projektowe: home hub jako projekcja na autorytecie Home/MenuFlowController (liczby = serwer meta, VerticalSlice mirror, Load/SetTransport punkt integracji); SetTransport = uczciwy offline/reconnect; hero (continue/quick) i siatka prezentuja, ale nie podwajaja wejsc (wejcia zostaja przez hit-ramy HomeWidgetRow); WinForms DemoScreen nietkniety; src/** nietkniety.
- Uwagi: push NIE wykonany; w drzewie roboczym lacznie v73-v97 (commity czekaja na zgode usera). MVP: bez zywego stanu party/XP/walut/nagrod (Load/SetTransport = punkt integracji z serwera meta), bez animacji/arta kart, bez home hub w WinForms DemoScreen, bez testu na fizycznym urzadzeniu.

## [v96] - 2026-11-13 - Ekran splasza startowego (K2: splash docs/REQUIREMENTS_COVERAGE_MATRIX.md:114)

- Zakres: gra startowala od razu do menu Home bez ekranu powitalnego - nie bylo splasza z brandingiem i wczesna meta builda/statusu. Dodano silnikowo-niezalezny model splasza i projekcje jako pelnoekranowy overlay na Home; wiersz docs/REQUIREMENTS_COVERAGE_MATRIX.md:114 (Splash screen) przeszedl PARTIAL -> DONE (v96). src/** nietkniety.
- Autorytet: splash to prezentacja klienta (branding + meta builda), NIE autorytet serwera sesji. Autorytet nawigacji menu pozostaje w MenuFlowController/Home; RequestNavigate(Home) jest wywolywany PRZED splaszem, wiec pod spodem splasza autorytet Home dziala normalnie. Domyslny status backendu to szczery "BACKEND: TRYB LOKALNY" dopoki klient nie potwierdzi polaczenia.
- Implementacja: NOWY engine-free client-stride/Alarm112.Game/Scripts/UI/SplashScreenModel.cs (record SplashCue(Label,Value) + class SplashScreenModel: consty Title "112", Subtitle "CENTRUM ALARMOWE", Tagline, VersionLabel "0.1.0", BuildLabel "vertical-slice", CtaLabel "DALEJ"; BackendModeLabel (domyslnie BACKEND: TRYB LOKALNY), NoteBackendReachable(bool) (przelacza POLACZONY/LOKALNY jako punkt integracji), Cues() zwraca 4 wiersze WERSJA/BUILD/STATUS/WEJSCIE). MenuFlowController.cs: enum MenuOverlay zyskal Splash (None, Splash, Ftue, Settings), pole SplashView, StartSplash() oraz dismiss splasza jako pierwsza galaz w Advance(). UiScreenLayout.cs: SplashDismissTarget() = pelnoekranowa ramka tapu (Advance). StrideHudRenderSystem.cs: DrawSplash() (Fill ColNavy, Title ColRed, Subtitle ColWhite, Tagline ColMuted, petla Cues() label ColMuted + value ColCyan, karta CTA ColPanel + akcent ColRed, footer BUILD + BuildLabel); DrawOverlay() gaiaz if Overlay==Splash PRZED tlem 0.55f; LoadContent() StartSplash() po RequestNavigate(Home); RebuildHitMap() gaiaz Splash -> SplashDismissTarget().
- Pomiar biezacy: dotnet test tests/Alarm112.Game.UI.Tests = 712/712 z bazy 705 (siedem faktow SplashScreenModelTests), dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Debug = 0 bledow i 0 ostrzezen; src nietkniety, wiec baza API 544/544 bez zmian.
- Straznicy: tests/Alarm112.Game.UI.Tests/SplashScreenModelTests.cs - siedem faktow (branding Title/Subtitle/Tagline, VersionLabel, domyslny status LOKALNY, toggle POLACZONY/LOKALNY przez NoteBackendReachable, Cues() = 4 wiersze, rzed STATUS sledzi toggle).
- Dokumenty: ten plik dostaje [v96]; NOWY docs/implementation/71_SPLASH_SCREEN.md; docs/FILE_INDEX.md dostaje sekcje V96; docs/REQUIREMENTS_COVERAGE_MATRIX.md:114 zamyka sie do DONE (v96); docs/PLAN-DOKONCZENIA-PROJEKTU.md zamyka splash w K2 i podnosi baseline UI do 712.
- Decyzje projektowe: splash jako overlay MenuOverlay.Splash na inicjalnym Home, NIE jako nowy stan MenuFlowState - mniejszy ripple w routerze, overlay ma juz plumbing wejsc (Advance) i Draw, a Home pozostaje autorytetem pod spodem; VersionLabel to pojedynczy numer builda bedacy punktem integracji z Alarm112.Android/Ads/RewardedAdCoordinator.clientAppVersion.
- Uwagi: push NIE wykonany; w drzewie roboczym lacznie v73-v96 (commity czekaja na zgode usera). MVP: splash bez live-statusu backendu (NoteBackendReachable = punkt integracji, nie podlaczony do drutu), bez animacji/arta logo i VFX, bez splasza w WinForms DemoScreen, bez synchronizacji VersionLabel z manifestem, bez testu na fizycznym urzadzeniu.

---

## [v95] - 2026-11-13 - Zaznaczanie pinezek mapy miasta (K2: mapa miasta)

- Zakres: mapa miasta rysowala piny i trasy (autorytet drutu), ale dotkniecie pinezki nic nie robilo — nie bylo karty zdarzenia/jednostki (`docs/ui/12`) ani paska statusu miasta (`docs/ui/41`). Dodano silnikowo-niezalezny model zaznaczenia i projekcje w renderze; wiersz `docs/REQUIREMENTS_COVERAGE_MATRIX.md:119` (mapa miasta) przeszedl `PARTIAL` → `DONE (v95)`. `src/**` nietkniety.
- Autorytet: geometrie i encje mapy definiuje drut — `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs` (`PullRuntimeMapAsync`) laczy `GET /city-map` (`CityMapDto`, geometria wezlow/tras, raz+retry) z `GET /api/v1/playable-runtime-map/demo` (`PlayableRuntimeMapDto`: Incidents/Units/Routes/CurrentZoneId). Render nie wymysla pozycji; autorytet prezentacji `client-stride/Alarm112.Game/Scripts/UI/RuntimeMapPresentation.cs` (22 straznikow) i drut sa nietkniete. Decyzje, cooldowny i wysylke zastepow realizuje serwer (`DispatchActionService`).
- Implementacja: NOWY engine-free `client-stride/Alarm112.Game/Scripts/UI/MapMarkerSelection.cs` (record `MapSelectionCard(Kind,EntityId,Title,StateLine,BadgeLine,HintLine)` + `static class MapMarkerSelection`: stale `DefaultTolerance` (0.06), `ResolveNearestMarker` (najblizszy pin w 0..1 w zasiegu, tie-break dolny indeks przy rownym dystansie), `ResolveMarkerAt`, `IsPresent` (autoczyszczenie), `BuildCard`/`BuildCardFor` (Badge/Hint zalezy od `IsCritical` znaczenie-od-typu: zdarzenie = severity, jednostka = bot-backfill, tak jak ustawia `RuntimeMapPresentation.Rebuild`), `StatusStrip` (liczy TYLKO piny: `ZGLOSZENIA n  KRYTYCZNE c  ZESPOLY u  BOTY b`). Render `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs`: pole `_selectedMapEntity`; w `HandlePointerInput` blok — przy `ActiveShift` i punkcie w `_mapRect` normalizuje wspolrzedne i ustawia `_selectedMapEntity` (disjoint z hit-ramami, panel nie traci); w `DrawRuntimeMap` highlight zaznaczonego pinu, pasek `StatusStrip` u gory mapy, karta (Panel + akcent `ColCyan` + 3 linie), autoczyszczenie gdy encja znika z drutu.
- Pomiar biezacy: `dotnet test tests/Alarm112.Game.UI.Tests` = 705/705 z bazy 689 (szesnascie faktow `MapMarkerSelectionTests`), `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Debug` = 0 bledow i 0 ostrzezen; `src` nietkniety, wiec baza API 544/544 bez zmian.
- Straznicy: `tests/Alarm112.Game.UI.Tests/MapMarkerSelectionTests.cs` — szesnascie faktow (`ResolveNearestMarker` tie-break i tolerancja, `ResolveMarkerAt`, `IsPresent`, `BuildCard`/`BuildCardFor` dla zdarzenia i jednostki, `StatusStrip`); `RuntimeMapPresentationTests` (22) nietkniete.
- Dokumenty: ten plik dostaje `[v95]`; NOWY `docs/implementation/70_MAP_MARKER_SELECTION.md`; `docs/FILE_INDEX.md` dostaje sekcje V95; `docs/REQUIREMENTS_COVERAGE_MATRIX.md:119` zamyka sie do `DONE (v95)`; `docs/PLAN-DOKONCZENIA-PROJEKTU.md` zamyka mape w K2 i podnosi baseline UI do 705.
- Decyzje projektowe: zaznaczenie = wskazanie lokalne (podswietlenie + karta + pasek), NIE akcja gry — decyzje i wysylka zostaja na serwerze; autoczyszczenie stalego zaznaczenia = edge case `docs/ui/12` (self-healing przy nowej rundzie); `RuntimeMapPresentation` i drut zostaly nietkniete (projekcja renderu nie zmienia autorytetu).
- Uwagi: push NIE wykonany; w drzewie roboczym lacznie v73–v95 (commity czekaja na zgode usera). MVP: brak gestu przecigania pinezki, brak warstw/filtru mapy, brak akcji „wybierz jednostke i wyslij” z karty (punkt integracji `DispatchActionService`), brak paska media-tension/pojemnosci (brak zrodla w drucie mapy), brak testu na fizycznym urzadzeniu.

---

## [v94] - 2026-11-13 - Briefing scenariusza jako projekcja autorytetu serwera w pionowym ekranie briefu (K2: briefing)

- Zakres: ekran Briefing przestal byc hardcodowanym szkieletem. Wczesniej `MenuFlowController.OpenBriefing` ustawial statyczny komunikat, a `StrideHudRenderSystem.DrawBriefing` rysowal fakty rozjechane z autorytetem serwera (bylo: „WIECZOR, DWA ZGLOSZENIA"; serwer niese misje `mission.01.03`, `storm_night`, `high`, 14 min). Dodano model projekcji i pelna projekcje sekcji `docs/ui/33`; wiersz `docs/REQUIREMENTS_COVERAGE_MATRIX.md:118` (briefing scenariusza) przeszedl `PARTIAL` → `DONE (v94)`. `src/**` nietkniety.
- Autorytet: fakty briefu definiuje serwer — `src/Alarm112.Application/Services/MissionFlowService.cs` (`GetMissionBriefingAsync`) czyta `data/content/mission-briefing.v1.json` i serwuje `GET /api/mission-briefing/localized/demo` jako `MissionBriefingDto`/`LocalizedMissionBriefingDto` (`src/Alarm112.Api/Endpoints/LocalizedContentEndpoints.cs`). Klient nie wymysla faktow: `MissionBriefSource.VerticalSlice()` jest wiernym lustrem tego contentu. Autorytetu serwera nie ruszono.
- Implementacja: NOWY engine-free `client-stride/Alarm112.Game/Scripts/UI/ScenarioBriefModel.cs` (record `MissionBriefSource` = mirror DTO + statyczne `VerticalSlice()`; `static class ScenarioBriefModel` z wlasciwosciami `MissionId/Title/DifficultyLabel/DifficultyIsHard/EstimatedLabel/WeatherLabel/TimeLabel/PrimaryObjectiveLines/SecondaryObjectiveLines/RiskLines/HotspotLines/RecommendedRoleChips/UnitChips/HasSecondaryObjectives/HasSpeaker/HotspotsPresent/SpeakerLine/HeroSummary`, `Load(source)` z null-fallbackiem i statycznymi mapperami `TitleFor/MapDifficulty/MapWeather/MapTime/MapEstimated/ObjectiveLabel/RiskLabel/UnitLabel/HotspotLabel/MapSpeakerLine/RoleChip` (klucz contentu -> etykieta PL, nieznany klucz -> surowy klucz, nigdy pusty); `RoleChip` uzwa `RoleHudLayout.For(role).Title` z normalizacja aliasow z v92); `client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs` dostal pole `BriefView` (`ScenarioBriefModel`), a `OpenBriefing` laduje `MissionBriefSource.VerticalSlice()` zamiast hardcode; `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs` `DrawBriefing` rysuje sekcje z `_flow.BriefView` (naglowek z chipem trudnosci, hero, CELE GLOWNE/UBOCZNE, RYZYKA chips-wrap, ZESPOL I JEDNOSTKI, MAPA: HOTSPOTY, rail prelegenta `HasSpeaker`, CTA `BriefingStartCard`); hit-mapa `BriefingStartCard` (`client-stride/Alarm112.Game/Scripts/UI/UiScreenLayout.cs`) nietknieta.
- Pomiar biezacy: `dotnet test tests/Alarm112.Game.UI.Tests` = 689/689 z bazy 679 (dziesiec faktow `ScenarioBriefModelTests`), `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Debug` = 0 bledow i 0 ostrzezen; `src` nietkniety, wiec baza API 544/544 bez zmian.
- Dokumenty: ten plik dostaje `[v94]`; NOWY `docs/implementation/69_MISSION_BRIEFING_PROJECTION.md`; `docs/FILE_INDEX.md` dostaje sekcje V94; `docs/REQUIREMENTS_COVERAGE_MATRIX.md:118` zamyka sie do `DONE (v94)`; `docs/PLAN-DOKONCZENIA-PROJEKTU.md` zamyka briefing w K2 i podnosi baseline UI do 689.
- Decyzje projektowe: brief to projekcja autorytetu serwera, nie osobny kanon; brak transportu briefu w `SessionNetworkClient` to swiadomie zaznaczony punkt integracji (AGENTS.md 7), dopoki klient nie wywola `GET /api/mission-briefing/localized`; mapery statyczne mialy prefiks `Map*`, bo kolizowaly z wlasciwosciami (CS0102).
- Uwagi: push NIE wykonany; w drzewie roboczym lacznie v73-v94 (commity czekaja na zgode usera). MVP bez transportu briefu w drucie, bez arta tla i portretu prelegenta, bez lokalizacji etykiet briefu i bez testu na fizycznym urzadzeniu.

---

## [v93] - 2026-11-13 - QuickPlay jako ekran wyboru roli + bot-fill preview (K2: wybór roli + quick play)

- Zakres: ekran QuickPlay przestal byc szkieletem i zostal realnym ekranem wyboru roli z podgladem obsady (bot-fill preview). Wczesniej `MenuFlowState.QuickPlay` odpalal tylko komunikat statusu, a wiersze `docs/REQUIREMENTS_COVERAGE_MATRIX.md:117` (wybór roli) i `:127` (quick play) zostaly `PARTIAL`. Dodano model, render i hit-mape, aby quick play prowadzil przez wybor roli zgodnie z `docs/ui/30`. `src/**` nietkniete.
- Autorytet: sklad-role dyzuru definiuje serwer (`src/Alarm112.Application/Factories/VerticalSliceFactory.cs:105-113` `NormalizeRole`, case-sensitive; solo = gracz jako CallOperator plus trzy boty AI). Klient nie przejmuje roli serwera: tap na chipie przelacza obsade lokalnego gracza i uzupelnienie botami tylko lokalnie; autorytetu `VerticalSliceFactory` nie ruszono.
- Implementacja: NOWY `client-stride/Alarm112.Game/Scripts/UI/RoleSelectionPreview.cs` (engine-free: `record RoleCardPreview(Role,Title,StateLabel,Occupant,BotPreview,Selected)` + `static class RoleSelectionPreview` z `StateLabel(SlotState)` (PL etykiety), `Build(IReadOnlyList<RoleSlot>?,string?)`, `RosterSummary` (przeciazenie dla `RoleSlot` i dla `RoleCardPreview`), `PreviewSolo(string?)` - cztery karty, CallOperator jako GRACZ, reszta BOT); `client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs:174` `StartQuickPlay` wywoluje `InitializeSlots(coop:false)` i ustawia `SZYBKI DYZUR - wybierz role.`, `MoveSelection :248` obsluguje `RoleSelection` i `QuickPlay`; `client-stride/Alarm112.Game/Scripts/UI/UiScreenLayout.cs` dostal stale `QuickPlayStartY`/`QuickPlayStartHeight` oraz `QuickPlayStartCard()` (CTA START DYZURU = `UiAction.Advance`); `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs` dostal `case MenuFlowState.QuickPlay` w `Draw`, metode `DrawQuickPlayRoleSelection()` z helperem `RoleCardAccent(string)` oraz case `QuickPlay` w `RebuildHitMap` (CTA + cztery `RoleChip`).
- Pomiar biezacy: `dotnet test tests/Alarm112.Game.UI.Tests` = 679/679 z bazy 665 (czternascie faktow `RoleSelectionPreviewTests`), `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Debug` = 0 bledow i 0 ostrzezen; `src` nietkniety, wiec baza API 544/544 bez zmian.
- Straznicy: `tests/Alarm112.Game.UI.Tests/RoleSelectionPreviewTests.cs` - czternascie faktow (etykiety stanu `SlotState`, `Build` z `Slots` i selected, `RosterSummary` w obu przeciazeniach, `PreviewSolo` = CallOperator/GRACZ + trzy boty z `BotProfileFor`, cap `RoleType.All`).
- MVP: bez pol trudnosci scenariusza, rekomendacji roli, bonusu/ryzyka, weak-spotow i czestotliwosci komunikacji bota - pola nie maja zrodla w config (`data/config/bot_profiles.json` = id/style/cooldownMs/riskTolerance; `ai_bots.json` = id/level/riskTolerance/explainActions; `hud_layouts.json` = role->panele), wiec zostaly oznaczone jako punkt integracji w `docs/implementation/68_QUICKPLAY_ROLE_SELECTION_BOT_FILL_PREVIEW.md`.

---

## [v92] - 2026-11-13 - Role-based HUD: dominanty paneli wg roli w klienckim HUD (R2.17)

- Zakres: klient Stride przestal rysowac HUD niezaleznie od roli. Zgodnie z `docs/ui/01_UI_ROLE_HUDS.md` kazda z 4 rol ma 1-2 dominanty; wczesniej lewy rail (intake/zdarzenia), mapa i prawy rail (dyspozycja) byly podkreslane tak samo dla kazdej roli. Dodano pojedyncze zrodlo prawdy o dominantach i jego projekcje w renderze. `src/**` nietkniete.
- Autorytet: role gracza definiuje serwer (`src/Alarm112.Application/Factories/VerticalSliceFactory.cs:105-113` `NormalizeRole`, case-sensitive); klient tylko projektuje emfaze prezentacji i nie gate'uje hit-testow ani interakcji (geometria `UiScreenLayout` bez zmian). Klient jest celowo LENIWYM supersetem normalizacji (`RoleType.TryNormalizeRole`: Trim + ToLowerInvariant), a zla migawka roli wraca do CallOperator (`ShiftHudModel.SetRole`).
- Implementacja: `client-stride/Alarm112.Game/Scripts/UI/RoleHudLayout.cs` (engine-free record: `Role`/`Title`/`IntakeDominant`/`DispatchDominant`/`EventsDominant`/`CityPressureDominant` + `DominantCount`; `For(rawRole)` normalizuje przez `RoleType.TryNormalizeRole`, fallback CallOperator); `client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:62` (nowe wlasciwosci `RoleHudLayoutFor`/`RoleHudTitle` wyprowadzone z `Role`, bez zmian `SetRole`/`Role`/`IsPanelVisible`); `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs` `DrawActiveShift` (tytul roli w top-barze ` :1069` + dekoracyjne akcenty dominant `ColCyan` na gorze rai lewego ` :1078`, mapy ` :1121` i rai prawego ` :1108`; brak zmian hit-map).
- Pomiar biezacy: `dotnet test tests/Alarm112.Game.UI.Tests` = 665/665 z bazy 651 (czternascie faktow: `RoleConstantsTests` 6 + `RoleHudLayoutTests` 8), `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Debug` = 0 bledow i 0 ostrzezen; `src` nietkniety, wiec baza API 544/544 bez zmian.
- Straznicy: `RoleConstantsTests` (`All`, kanoniczne, aliasy `role.*`, Trim+case-insensitive, unknown->false/empty, `BotProfileFor` 4 profile+default); `RoleHudLayoutTests` (dominanty per rola wg docs/ui/01, alias przed emfaza, fallback Operator, zasada 1-2 dominanty, projekcja `ShiftHudModel.RoleHudLayoutFor`).
- MVP: emfaze to akcent dekoracyjny (cienki gorny pasek regionu + tytul roli), nie przepisywanie ukladu ani hit-testow; lokalizacja etykiet i pelna edytor-sterowana kompozycja paneli = punkty integracji.

---

## [v91] - 2026-11-13 - Raport koncowy dyzuru: narracja serwera (BestMoment/BiggestRisk) w ekranie raportu (R2.16)

- Zakres: klient Stride przestal gubic narracje raportu konceowa dyzuru. Serwer niesie ja w `SessionReportDto.BestMoment`/`BiggestRisk` (`src/Alarm112.Contracts/SessionReportDto.cs:9-10`, wartosciami `VerticalSliceFactory.cs:98-99`), a wczesniej ginela na drucie klienta. Sciezka end-to-end: `Session/RoundWireModel.cs` (`RoundReportWire` dostaje opcjonalne `string? BestMoment`/`BiggestRisk` ` :49-50`; `RoundWireBridge.ApplyReport` przekazuje je do `FinishWithServerGrade` ` :269`), `Session/RoundFlowModel.cs` (pola `BestMoment`/`BiggestRisk` ` :96-97`, reset w `Start` ` :109-110`, `FinishWithServerGrade(...,string?,string?)` ` :138` z trimem i pustym->null ` :146-147`), `Session/GameSessionManager.cs` (`ApplyReport` ` :962` przekazuje `report.BestMoment/BiggestRisk` ` :967`), `UI/RoundReportModel.cs` (`HighlightLines` ` :26`, `NarrativeLines` ` :124` z etykietami `NAJLEPSZY MOMENT:`/`NAJWEKSZE RYZYKO:` ` :127-130`), `Alarm112.Windows/StrideHudRenderSystem.cs` (`DrawReport` ` :1149` renderuje `HighlightLines` pomiedzy metrykami SLA a porada ` :1181-1186`, kolor `ColOrange` dla `NAJWEKSZE` inaczej `ColGreen`, guard `lineY>1020f`).
- Autorytet: serwer pozostaje autorytetem wyniku i narracji (ocena `RoundGrade` liczona na serwerze); klient tylko prezentuje, nie liczy. `src/**` nietkniete.
- Pomiar biezacy: `dotnet test tests/Alarm112.Game.UI.Tests` = 651/651 z bazy 646 (piec faktow narracji), `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Debug` = 0 bledow i 0 ostrzezen; `src` nietkniety, wiec baza API 544/544 bez zmian.
- Straznicy: `RoundWireBridgeTests.ApplyReport_CarriesNarrativeAndTrims`/`_MissingNarrativeStaysNull` (` :158`, ` :170`), `RoundReportModelTests.Build_Narrative_ProducesHighlightLines`/`_NoNarrative_HighlightsEmpty` (` :138`, ` :158`), `RoundFlowModelTests.FinishWithServerGrade_TrimsNarrative_AndStartClearsIt` (` :195`).
- Uwagi: push NIE wykonany; w drzewie roboczym lacznie v73-v91 (commity czekaja na zgode usera). MVP bez karty raportu po dotyku na physical deviczie i bez lokalizacji etykiet HUD (bez diakrytykow).

---

## [v90] - 2026-11-12 - Slownik kategorii zgloszen, normalizacja po stronie serwera i filtr kategorii w panelu operatora (R2.15)

**Zakres**
- Slownik contentu: NOWY `data/config/incident_categories.json` (82 linie, `categories` `:2`) z osmioma pozycjami `Medical`, `Fire`, `Police`, `Hazmat`, `Transit`, `WaterRescue`, `Crisis`, `Other` (jeden `Other` jako `isDefault`), polami `id`, `key`, `label`, `orderIndex`, `isDefault`, `scenario_override_allowed`, `notes` i etykietami HUD bez diakrytykow (`MEDYCZNE`, `POZAR`, `POLICJA`, `CHEMICZNE`, `KOMUNIKACJA`, `WODNE`, `KRYZYSOWE`, `INNE`).
- Reguly normalizacji: NOWY `src/Alarm112.Application/Services/IncidentCategoryPolicy.cs` (219 linii) - `IncidentCategoryEntry` (`:8`), `IncidentCategoryRow` (`:14`), `IncidentCategoryRules` (`:27`) z capami `MaxEntries = 8` (`:29`), `MaxLabelLength = 14` (`:30`), `MaxFilterChips = 4` (`:31`) i kluczem awaryjnym `FallbackKey = "Other"` / `FallbackLabel = "INNE"` (`:32-33`); `Sanitize` (`:36`) odrzuca puste klucze i etykiety, przycina etykiety (`:58-60`), deduplikuje `OrdinalIgnoreCase` (`:52`), sortuje po `OrderIndex` i kluczu (`:71-73`), tnie do osmiu (`:74`) i domyka jednym `Other` (`:80`, `:141`); `Resolve` (`:97`) rozpoznaje klucz (`:106-112`), etykieta (`:114-121`) i forme zageszczona (`Compact` `:147`, blok `:125-133`), a brak trafienia daje `Other` (`:135-141`); `Default` (`:157`, wpisy `:158-166`), `FromRows` (`:170`) oraz `OptionsFor` (`:190`) liczacy chipy po kartach (`:200-211`) z capem (`:216`).
- Fail-safe contentu: NOWY `src/Alarm112.Application/Services/IncidentCategoryCatalog.cs:9` z `GetRulesAsync` (`:19`), cache `_resolvedRules` (`:12`, zapis `:40`), odczytem przez `IContentBundleLoader` (`:31`) i odwolaniem do slownika domyslnego przy `IOException`, `InvalidOperationException` lub `JsonException` (`:34`); kontrakt `src/Alarm112.Application/Interfaces/IIncidentCategoryCatalog.cs:8`; rejestracja singleton w `src/Alarm112.Api/ServiceCollectionExtensions.cs:105`.
- Kontrakt bez lamania klientow: `src/Alarm112.Contracts/OperatorIntakeStateDto.cs` dostaje `CategoryOptions` (`:27`, domyslnie `null`) w migawce, `CategoryLabel` (`:48`, domyslnie pusty) w karcie `OperatorIntakeCardDto` (`:30`) oraz NOWY `OperatorIntakeCategoryOptionDto(Key, Label, Count)` (`:54`). Trasy `src/Alarm112.Api/Endpoints/HudEndpoints.cs:96` i `src/Alarm112.Api/Endpoints/SessionEndpoints.cs:152` bez zmian.
- Serwer jako autorytet: `src/Alarm112.Application/Services/OperationsBoardService.cs` pobiera reguly w `:88` (demo) i `:217` (sesja) przez `ResolveCategoryRulesAsync` (`:271`), stempluje karte `entry = rules.Resolve(...)` (`:120-123`, `:235`) z `Category: entry.Key` i `CategoryLabel: entry.Label` (`:235-245`), wystawia `CategoryOptions` (`:140`, `:263`), a stub nieznanej sesji zwraca puste chipy (`:214`). `src/Alarm112.Application/Services/SessionService.cs` dostaje `IIncidentCategoryCatalog?` jako piaty argument (`:36`, pole `_categories` `:29`); `ApplyEscalationAsync` (`:343`) normalizuje kategorie z payloadu (`:367-369`) i zapisuje `i with { Status = "escalated", Category = category.Key }` (`:375`); `ActionPayload` zyskal `string? Category = null` (`:554`), a bez katalogu serwer uzywa `Default()` (`:471-474`).
- Klient: filtr kategorii w `client-stride/Alarm112.Game/Scripts/UI/OperatorIntakePanelModel.cs` - `_allCards` (`:84`) trzyma rail przed filtrem, `_categoryOptions` (`:86`) i `_categoryFilterKey` (`:87`) trzymaja chipy i wybor, `Apply` (`:179`) liczy sekundnik (`:219`) i lookup karty (`:233`) z listy pelnej, `RebuildCategoryOptions` (`:580-633`) odrzuca puste etykiety, klucz `all`, licznik zero i duplikaty, tnie do `MaxFilterChips = 4` (`:76`), derivuje chipy z kart gdy serwer ich nie dal (`:603-624`) i kasuje filtr po zniknieciu kategorii (`:630-633`); `CycleCategoryFilter` (`:536`), `SetCategoryFilter` (`:549`, `:553-563`), `ApplyCategoryFilter` (`:566-570`), `MatchesFilter` (`:659-662`) porownuje klucz albo etykieta, `CategorySummaryText` (`:126`), `NoCardsForFilterText` (`:68`), `SummaryText` z `FILTR <ETYKIETA>` (`:156`) i reset filtra w `Reset` (`:438-441`).
- Geometria i HUD: `client-stride/Alarm112.Game/Scripts/UI/UiScreenLayout.cs` dostaje `IntakeFilterHeight = 44f` (`:251`), `IntakeFilterY()` (`:269`) rowne `IntakePanelTop() + 56f` oraz `IntakeFilterCard()` (`:304-305`) z id `intake-filter` i akcja `UiAction.IntakeCycleFilter` (`client-stride/Alarm112.Game/Scripts/UI/UiHitMap.cs:41`); `client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs` dostaje `IntakeFilterText` (`:387`), `IntakeCategorySummaryText` (`:389`) i `IntakeFilterActive` (`:391`) z resetem (`:442-444`), mapowaniem migawki (`:477-479`) i nowymi parametrami `ShiftIntakeSnapshot` (`:578-580`); `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs` podpiecza klawisz `F` (`:252`), pola migawki (`:848-850` w `SyncIntakeFromSession` `:808`), render paska filtra (`:994-999` w `DrawIntakePanel` `:972`), case `IntakeCycleFilter` (`:1432-1433`) i hit mape palca (`:1485`).

**Testy**
- NOWE `tests/Alarm112.Api.Tests/IncidentCategoryPolicyTests.cs` (378 linii, 27 faktow): capy i sort slownika, deduplikacja, clamp etykiety, dokladnie jeden klucz domyslny, `Resolve` po kluczu, etykiecie i formie zageszczonej, wpadka na `Other`, liczniki i cap czterech chipow w `OptionsFor`.
- NOWE `tests/Alarm112.Api.Tests/IncidentCategoryCatalogTests.cs` (191 linii, 8 faktow): slownik z pliku, cache jednego odczytu, fail-safe na uszkodzonym JSON i na brak pliku, zgodnosc `data/config` z limitami regul.
- ROSNIACE: `tests/Alarm112.Api.Tests/V26DispatchAndHubTests.cs` +4 fakty (razem 32, 571 linii) o chipach demo w limitach HUD, karcie demo z kategoria slownikowa i jej etykieta, chipach sesji ze slownika oraz braku chipow dla nieznanej sesji; `tests/Alarm112.Api.Tests/SessionServiceTests.cs` +3 fakty (razem 29, 564 linie) o tagowaniu `water-rescue` na `WaterRescue`, spadku `ufo` na `Other` i braku `category` w payloadzie; `tests/Alarm112.Game.UI.Tests/OperatorIntakePanelModelTests.cs` do 56 faktow plus `Theory` z osmioma `InlineData` (819 linii); `tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs` do 48 faktow (680 linii); `tests/Alarm112.Game.UI.Tests/UiScreenLayoutTests.cs` bez nowych faktow (21 faktow, 343 linie) - `IntakeFilterY() == IntakePanelTop() + 56f` jest asertowane w `UiScreenLayoutTests.cs:295`.

**Weryfikacja**
- `dotnet test tests/Alarm112.Api.Tests/Alarm112.Api.Tests.csproj` - 586/586 (baza 544 plus 35 faktow slownika, 4 fakty projekcji i 3 fakty eskalacji).
- `dotnet test tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` - 646/646 (baza 614 plus 32 fakty filtra i prezentacji).
- `dotnet build src/Alarm112.Api/Alarm112.Api.csproj -c Debug` - 0 bledow, 0 ostrzezen; `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Debug` - 0 bledow, 0 ostrzezen.
- Dokumentacja: NOWY `docs/implementation/67_OPERATOR_INTAKE_CATEGORY_FILTERS.md`; `docs/CHANGELOG.md` dostaje `[v90]`; `docs/FILE_INDEX.md` dostaje sekcje V90; `docs/REQUIREMENTS_COVERAGE_MATRIX.md:120` dostaje filtry kategorii; `docs/PLAN-DOKONCZENIA-PROJEKTU.md` zamyka kubelek K1; `docs/implementation/66_OPERATOR_INTAKE_PANEL.md` wymienia zastrzezenie R2.15 na realizacje v90.

**Uwagi**
- push NIE wykonany; w drzewie roboczym lacznie v73-v90 (commity czekaja na zgode usera).
- MVP swiadomie bez filtra wielokrotnego, bez szukania tekstem i bez nadpisywania slownika per scenariusz (`scenario_override_allowed` jest na tym etapie metadana contentu). Limit czterech chipow wynika z wysokosci pionowego raila; kategorie spozza chipow pozostaja widoczne pod filtrem `ALL`.
- Bez testu SignalR i filtrowania na fizycznym urzadzeniu (walidacja desktopowa); `SendActionAsync` w kliencie, trasy `HudEndpoints.cs:87,96,129` i `SessionEndpoints.cs:152` oraz tabela `## Podsumowanie statystyk` w `docs/REQUIREMENTS_COVERAGE_MATRIX.md:197` pozostaja nietkniete.
## [v89] - 2026-11-12 - Panel zgloszen operatora w kliencie Stride: rail kart z lokalnym sekundnikiem, eskalacja przez akcje sesji i autorytet serwera

**Zakres**
- NOWY, engine-free `client-stride/Alarm112.Game/Scripts/UI/OperatorIntakePanelModel.cs` (525 linii): `IntakeActionKind` (`:20`) z tabela lustrzana z serwera (`Kinds` `:28`, `AllowedActorRoles = ["CallOperator"]` `:34`, `WireCode` = `escalate` `:37`, `Label` = `ESKALUJ` `:40`, `Detail` = `PRZEKAZ DO DYSPOZYTORA` `:43`); karta `IntakeCard` (`:47`); capy `MaxVisibleCards = 3` (`:62`), `NoCardsText` (`:64`) i `DefaultCountdownSeconds = 120` (`:67`); `Apply` (`:127`) z clampem progu (`:134`), sortem `RankState` (`:496`) -> `RankPriority` (`:504`) -> seed sekundnika -> identyfikator (`:148-151`) i capem (`:152`); selekcje `SelectCard` (`:211`), `SelectAction` (`:223`, `:225`) i `CycleCard` (`:237`); lokalny sekundnik `Tick` (`:191`) odejmuje sekunde i usuwa karty po terminie, `CountdownSeconds` (`:257`) bierze wartosc lokalna albo seed z drutu; walidacja `CanSubmit` (`:269`) i `ValidationMessage` (`:272`); `BuildRequest` (`:299`) z payloadem `{incidentId, category}` (`:328-332`), lustrzanym `SessionActionDto` (`:338-346`) oraz `CorrelationId` dla idempotentnego retry; `ApplyResult` (`:350`) projektujacy kody serwera na etykiety (`Classify` `:421`, `OutcomeFallback` `:462`) i gaszacy sekundnik tylko dla przyjetej eskalacji (`:370-375`); `Reset` (`:379`), `IndexOfCard` (`:474`, `OrdinalIgnoreCase` bez przycinania), `CountdownSeed` (`:491`) oraz `IsSafeSessionId` (`:521`).
- NOWY `client-stride/Alarm112.Game/Scripts/UI/OperatorIntakeRefreshPolicy.cs` (30 linii): pull `PollIntervalSeconds = 7.0` (`:15`), korekta `EnvelopeCorrectionSeconds = 0.5` (`:18`), `ShouldPoll` (`:20`), `NextIntervalSeconds` (`:24`), `ClampInterval` (`:28`). Najwolniejsza z kadencji HUD (coop 4 s, dyspozycja 5 s, boty 6 s), bo kolejka operatora zmienia sie rzadziej niz statusy jednostek.
- Autorytet zostaje na serwerze: projekcja `src/Alarm112.Application/Services/OperationsBoardService.cs` - `GetOperatorIntakeStateAsync` (`:79`, sciezka demo) i `GetOperatorIntakeFromSessionAsync` (`:187`) z mapa statusu karty (`:202-208`) oraz wagi (`:209-215`); karta `OperatorIntakeCardDto` (`:217-225`) z `Category` wprost z incydentu (`:220`), `EscalationCountdownSeconds = 120` tylko dla `active` (`:223`), `RequiresSharedAction` tylko dla `critical` (`:224`) i `AssignedUnitId: null` (`:225`); migawka `OperatorIntakeStateDto` (`:233-242`) z `MaxVisibleCards: 3` (`:241`) i `EmptyCount` (`:237`). Wykonanie w `src/Alarm112.Application/Services/SessionService.cs` - idempotencja `session:idem:{sessionId}:{correlationId}` (`:145`) z `Duplicate = true` (`:148`, `:157`), mapowanie `"escalate"` (`:188`) oraz `ApplyEscalation` (`:340`) z parsowaniem payloadu (`:342`), odmowa braku `incidentId` (`:346`), odmowa podwojnej eskalacji (`:355-357`), mutacja statusu (`:362`), alertem (`:367`) i wynikiem (`:369`). Trasy: `src/Alarm112.Api/Endpoints/HudEndpoints.cs:96` (GET `/api/operator-intake/{sessionId}`, kanon `/api/v1/operator-intake/{id}` `:129`) i `src/Alarm112.Api/Endpoints/SessionEndpoints.cs:152` (POST `/api/sessions/{sessionId}/actions` z walidacja body (`:164-172`), sparowaniem `sessionId` (`:174-180`), autoryzacja roli (`:182`), odmowa 400 z cialem `SessionActionResultDto` (`:187-188`) i envelope `session.snapshot.delta` (`:190-197`)).
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs`: `_intake` (`:693`), `Intake` (`:696`), `IntakeActorId` (`:699`), kolejki `_intakeStates` i `_intakeResults` (`:701-702`), `_intakePending` (`:703`) i `_intakePullNow` (`:704`), `ApplyOperatorIntake` (`:711`), `ApplyIntakeResult` (`:718`) z alertem (`:724`), `RequestIntakeAction` (`:728`), `QueueIntakePoll` (`:765`, GET `:772`), `TickIntake` (`:794`, korekta `:815`, `:820-821`) wolane w `Execute()` (`:141`); reset w `JoinSessionAsync` (`:184-186`); skrocenie okna pulla po envelope `session.snapshot.delta` (`:1081`, `_intakePullNow` `:1091`).
- `client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:352-467`: pola panelu (`:355-384`), `IntakeVisible` (`:387`), `IntakeSummaryText` (`:389`), `IntakeDetailText` (`:400`), `SetIntake` (`:416`) z clampem licznikow do raila, cieciem wierszy do `IntakeRowLimit = 3` (`:470`) i resetem dla `null`; rekord `ShiftIntakeSnapshot` (`:549`).
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs`: `SyncIntakeFromSession` (`:804`) w passie renderu (`:323`), `SubmitIntakeSelection` (`:847`) z audio `SfxCueTable.DispatchReject` (`:858`) i `DispatchConfirm` (`:862`), `DrawIntakePanel` (`:964`) z summary (`:974`), kartami (`:985-999`), karta akcji (`:1002-1006`), detalem (`:1008`) i karta wysylki (`:1011-1017`); akcenty `IntakeStateAccent` (`:1020`) i `IntakePriorityAccent` (`:1030`); panel w ukladzie ActiveShift (`:1083`); klawisze `J` karta (`:238`), `E` akcja (`:242`), `T` wysylka (`:246`); casey `IntakePickCard` / `IntakePickAction` / `IntakeSend` (`:1400-1415`) i hit mapa dotyku (`:1464-1473`). Layout `client-stride/Alarm112.Game/Scripts/UI/UiScreenLayout.cs:241-293`: szerokosc szyny liczona z raila zdarzen (`ActiveShiftLeftRailWidth()` `:241`, clamp 220-330 px), `IntakeRailInset 16` / `IntakeCardSlots 3` / `IntakeCardPitch 120` / `IntakeCardHeight 108` / `IntakeActionHeight 64` / `IntakeSendHeight 96` (`:247-252`), `IntakePanelOffset 700` (`:255`), osie Y (`:257-278`: panelTop 792, wiersze 856/976/1096, akcja 1216, detal 1288, wysylka 1304, dol 1400 w projekcie 1080x1800), `IntakeCardRow` (`:280`) z id `intake-card-{i}` i payloadem `incidentId`, `IntakeActionCard` (`:290`) oraz `IntakeSendCard` (`:293`).
- `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs`: `GetOperatorIntakeAsync` (`:397`) na GET `{base}/operator-intake/{id}` (`:403`) z timeoutem 8 s (`:400`) i cichym `null` przy bledzie; `SubmitSessionActionAsync` (`:426`) na POST `sessions/{id}/actions` (`:436`) z odczytem 400 jako wyniku biznesowego (`:438`) i tym samym `CorrelationId` przy retransmisji; `SendActionAsync` (`:120`) pozostaje nienaruszony.

**Testy**
- NOWY `tests/Alarm112.Game.UI.Tests/OperatorIntakePanelModelTests.cs` (459 linii, 27 faktow i 8 wariantow `InlineData`): sort i capy raila, seed sekundnika z drutu, odliczanie i usuwanie kart po terminie, selekcje cykliczne i po identyfikatorze, odmowa identyfikatora sesji z bialymi znakami, `BuildRequest` tylko dla roli `CallOperator`, budowa `SessionActionDto` z `CorrelationId`, projektowanie wynikow serwera (`duplicate`, `already_escalated`, `already_resolved`, `incident_not_found`, `session_state`, `invalid_payload`), brak wycieku surowego tekstu serwera do HUD oraz reset panelu.
- NOWY `tests/Alarm112.Game.UI.Tests/OperatorIntakeRefreshPolicyTests.cs` (49 linii, 5 faktow): kadencja 7 s, korekta 0,5 s po envelope, clamp zapytania, brak pulli przed dolaczeniem do sesji i spojnosc tempa z pozostalymi policy.
- Rozszerzony `tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs` do 45 faktow (4 nowe `SetIntake_*`) oraz `tests/Alarm112.Game.UI.Tests/UiScreenLayoutTests.cs` do 21 faktow (2 nowe `IntakeRail_*`: rail bez luk i w granicach pionowego projektu, payloady identyfikatorow i kodow zgodne z selekcjami modelu).
- Pomiar: build Stride 0 bledow / 0 ostrzezen, UI 614/614 (baza 568 plus 46), API 544/544 bez zmian w `src/**`.

**Weryfikacja**
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj` - 0 bledow, 0 ostrzezen.
- `dotnet test tests/Alarm112.Game.UI.Tests` - 614/614; `dotnet test tests/Alarm112.Api.Tests` - 544/544.
- Dokumentacja: `docs/implementation/66_OPERATOR_INTAKE_PANEL.md`, `docs/11_POSTEP_PRAC.md` (sesja 80), `docs/FILE_INDEX.md` (V89), `docs/REQUIREMENTS_COVERAGE_MATRIX.md:120` -> DONE, `docs/PLAN-DOKONCZENIA-PROJEKTU.md` (R2.14 ZROBIONE).

**Uwagi**
- MVP: bez tagowania i filtrowania kategorii zgloszen (kolejny krok R2.15, wymaga kontraktu w `OperatorIntakeCardDto` i slownika w `data/config`), bez karty zgloszenia po dotknieciu, bez gestu przesuniecia karty w `UiHitMap` oraz bez testow SignalR i pulli panelu na fizycznym urzadzeniu - punkty integracji w `docs/implementation/66_OPERATOR_INTAKE_PANEL.md`.
- Uproszczenia projekcji serwera pozostaja zapisane: `Category` to surowa kategoria incydentu (`OperationsBoardService.cs:220`), `AssignedUnitId: null` (`:225`), `OverallState` liczony z licznikow kart (`:228-231`), a demo-sciezka `GetOperatorIntakeStateAsync` (`:79`) pozostaje poza gra.

---

## [v88] - 2026-11-12 - Panel dyspozycji w kliencie Stride: rail jednostek z cooldownem, selekcje akcji i wysylka do autorytetu serwera

**Zakres**
- NOWY, engine-free `client-stride/Alarm112.Game/Scripts/UI/DispatchPanelModel.cs` (584 linii): `DispatchActionKind` z tabelą lustrzana z serwera (`Kinds` `:29`, `AllowedActorRoles` `:38`, cooldowny 0/10/15/20 s `:40-43`, score 10/5/8/-2 `:78`, kody drutu `:46`), kandydaci `DispatchUnitCandidate` (`:91`) i `DispatchIncidentCandidate` (`:102`), capy `MaxVisibleUnits = 4` i `MaxVisibleIncidents = 3` (`:112-113`), `Apply` (`:182`) z sortem ranga statusu -> id oraz ranga wagi -> czas otwarcia malejaco, selekcje `SelectUnit` / `SelectIncident` / `SelectAction` / `CycleUnit` / `CycleIncident` (`:274-338`), lokalna rezerwa cooldownu z `Tick` (`:255`), walidacja `ValidationMessage` (`:347`), `BuildRequest` (`:382`) z `CorrelationId` dla idempotentnego retry oraz `ApplyResult` (`:424`) projektujacy kody serwera na etykiety i czyszczacy odrzucone wskazania.
- NOWY `client-stride/Alarm112.Game/Scripts/UI/DispatchRefreshPolicy.cs` (30 linii): pull `PollIntervalSeconds = 5.0` (`:15`), korekta `EnvelopeCorrectionSeconds = 0.5` (`:18`), `ShouldPoll` (`:20`), `NextIntervalSeconds` (`:24`), `ClampInterval` (`:28`). Tempo miedzy kolejka wspolnych akcji (4 s) a audytem botow (6 s).
- Autorytet zostaje na serwerze: `src/Alarm112.Application/Services/DispatchActionService.cs` (`:49` idempotencja per sesja, `:72` klucz `dispatch:cooldown:{sessionId}:{unitId}`, `:88-95` rozdzial akcji, `:97-100` zapis cooldownu, `:104-105` mutacja snapshotu), a projekcja statusu w `src/Alarm112.Application/Services/OperationsBoardService.cs:250`. Trasy: `src/Alarm112.Api/Endpoints/HudEndpoints.cs:105` (GET `/api/v1/dispatcher-status/{id}`) i `src/Alarm112.Api/Endpoints/SessionEndpoints.cs:332` (POST `/api/v1/sessions/{id}/dispatch-action`, envelope `session.dispatch-action.result` `:373`).
- FIX produkcyjny: `client-stride/Alarm112.Game/Scripts/UI/DispatchPanelModel.cs:202` liczyl strefe karty jednostki po `unit.AssignedIncidentId`, wczesniej odczyt statusu w `OperationsBoardService.cs:263` byl liczony po atrybucie incydentu zamiast `unit.UnitId`, wiec status HUD nigdy nie widzial cooldownu zapisanego przez serwis akcji. Poprawiony kod, nie test.
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs`: `_dispatch` (`:551`), kolejki `_dispatcherStatuses` i `_dispatchResults` (`:559-560`), `ApplyDispatcherStatus` (`:569`), `ApplyDispatchResult` (`:576`), `RequestDispatchAction` (`:586`), `QueueDispatchPoll` (`:623`), `TickDispatch` (`:652`) w `Execute()` (`:140`), reset w `JoinSessionAsync` (`:179-182`), skrocenie okna po envelope `session.snapshot.delta` (`:942`) i `session.dispatch-action.result` (`:986`).
- `client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:225-350`: pola panelu (`:227-260`), `DispatchVisible` (`:263`), `DispatchSummaryText` (`:265`), `DispatchDetailText` (`:276`), `SetDispatch` z clampami do raila i `DispatchRowLimit = 3` (`:294`, `:350`), rekord `ShiftDispatchSnapshot` (`:408`).
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs`: `SyncDispatchFromSession` (`:714`), `DrawDispatchRail` (`:792`) z akcentami statusu (`:863`) i wagi (`:874`), `SubmitDispatchSelection` (`:769`) z audio `SfxCueTable.DispatchConfirm` / `DispatchReject` (`:780-784`), klawisze `U I A R W H Y` (`:209-236`) i hit mapa dotyku na tej samej tablicy akcji (`:1211-1237`, `:1264-1283`). Layout `UiScreenLayout.cs:169-236`: szyna 240 px, karty 128/96/64/96 px, wszystko w minimum dotyku 96 px i w pionowym projekcie 1080x1800.
- `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs`: `GetDispatcherStatusAsync` (`:348`) i `SubmitDispatchActionAsync` (`:376`), kanon `/api/v1/*`.

**Testy**
- NOWY `tests/Alarm112.Game.UI.Tests/DispatchPanelModelTests.cs` (26 faktow): sort i capy raila, selekcje cykliczne i po identyfikatorze, odrzucenie bialych znakow w identyfikatorze, rezerwa cooldownu i `Tick`, walidacja brakow, `BuildRequest` tylko dla autoryzowanych rol, projektowanie wynikow serwera, reset.
- NOWE `tests/Alarm112.Game.UI.Tests/DispatchRefreshPolicyTests.cs` (4 fakty): pull tylko w aktywnej sesji, korekta po envelope, clamp dodatni, spojnosc tempa z pozostalymi policy.
- Rozszerzony `tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs` do 41 faktow (4 nowe `SetDispatch_*`) oraz `tests/Alarm112.Game.UI.Tests/UiScreenLayoutTests.cs` do 19 faktow (kazda karta panelu spelnia 96 px i miesci sie w projekcie).
- Rozszerzony `tests/Alarm112.Api.Tests/DispatchActionServiceTests.cs` do 7 faktow: cooldown zapisany przez serwis akcji jest widoczny w statusie sesji (status `cooldown`, `CooldownRemainingSeconds` w przedziale) oraz pozostaje odizolowany per sesja.
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj`: dwa jawne `Compile Include` (`DispatchPanelModel.cs`, `DispatchRefreshPolicy.cs`).
- Pomiar: build Stride 0 bledow / 0 ostrzezen, UI 568/568 (532 + 36), API 544/544 (542 + 2).

**Weryfikacja**
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj` - 0 bledow, 0 ostrzezen.
- `dotnet test tests/Alarm112.Game.UI.Tests` - 568/568; `dotnet test tests/Alarm112.Api.Tests` - 544/544.
- Dokumentacja: `docs/implementation/65_DISPATCH_PANEL.md`, `docs/11_POSTEP_PRAC.md` (sesja 79), `docs/FILE_INDEX.md` (V88), `docs/REQUIREMENTS_COVERAGE_MATRIX.md:121` -> DONE, `docs/PLAN-DOKONCZENIA-PROJEKTU.md` (R2.13 ZROBIONE).

**Uwagi**
- MVP: bez osobnego ekranu historii dyspozycji, bez gestu odwolania akcji i bez testow SignalR / pulli statusu na fizycznym urzadzeniu - punkty integracji w `docs/implementation/65_DISPATCH_PANEL.md`.
- Uproszczenia serwera pozostaja zapisane: `EtaSeconds` stale 120 s dla `on_route` i `AssignedIncidentId: null` (`OperationsBoardService.cs:277-278`); `/active-incidents` (`:23-33`) wciaz demo-stub poza sciezka panelu.

## [v87] - 2026-11-12 - Panel aktywnych zdarzen w kliencie Stride: rail ze snapshotu sesji, progi SLA z drutu, licznik w HUD

**Zakres**
- Nowy silnikowo-neutralny model `client-stride/Alarm112.Game/Scripts/UI/ActiveEventsModel.cs`: progi SLA `ActiveEventThresholds` (defaulty 75/150/240/300 s lustrzane z `src/Alarm112.Application/Services/IncidentSlaPolicy.cs`, clamp 15-1800 s, `AdoptFromWire` przejmuje pary serwerowych progow z snapshotu), wiersz `ActiveEventRow` (etykieta wagi, zegar SLA, status PO TERMINIE) oraz `ActiveEventsBoard` z sortem zgodnym z serwera (ranga wagi malejaco, czas otwarcia, identyfikator) i capem 3 wierszy.
- Autorytetem jest `SessionSnapshotDto.Incidents` z `GET /api/v1/sessions/{id}`, nie demo-stub `/active-incidents` w `src/Alarm112.Application/Services/OperationsBoardService.cs:23-33`.
- `client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs`: pola i liczniki panelu (`ActiveEventsOpen`, `Critical`, `Late`, `Breached`, `HasActiveEventsSnapshot`, `ActiveEventRows`, `ActiveEventsVisible`, `ActiveEventsSilent`, `SummaryText`, `DetailText`) plus `SetActiveEvents` z clampami i rekord `ShiftActiveEventsSnapshot`.
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs`: kolejka snapshotow aktywnych zdarzen obsluzona w watku gry (`TickBotFills` -> `ApplyActiveEvents`), progi z drutu (`AdoptFromWire`) oraz reset przy wejsciu/wyjsciu z sesji.
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs`: trzy sztywne karty zdarzen zastapione railem projektowanym z snapshotu (akcent koloru wedlug statusu SLA, stopka `+n DALEJ W KOLEJCE`), naglowek i stopka panelu, wyciszony rail przy braku danych, placeholder gdy sesja bez zdarzen.

**Testy**
- Nowy `tests/Alarm112.Game.UI.Tests/ActiveEventsModelTests.cs` (20 faktow): progi, clampy, przejmuje progi z drutu, sort, cap 3, statusy po terminie, liczniki, reset.
- Rozszerzony `tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs` do 37 faktow (clampy licznikow, widocznosc, cichy rail, podsumowanie).
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj`: jawny `Compile Include` dla `ActiveEventsModel.cs`.
- Pomiar: build Stride 0 bledow / 0 ostrzezen, UI 532/532 (506 + 26), API 542/542 bez regresji.

**Weryfikacja**
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj` - 0 bledow, 0 ostrzezen (build wydal martwe `ActiveEventLabels` ze starego rendera).
- `dotnet test tests/Alarm112.Game.UI.Tests` - 532/532; `dotnet test tests/Alarm112.Api.Tests` - 542/542.
- Dokumentacja: `docs/implementation/64_ACTIVE_EVENTS_PANEL.md`, `docs/11_POSTEP_PRAC.md` (sesja 78), `docs/FILE_INDEX.md` (V87), `docs/REQUIREMENTS_COVERAGE_MATRIX.md:122` -> DONE, `docs/PLAN-DOKONCZENIA-PROJEKTU.md` (R2.12 ZROBIONE).

**Uwagi**
- MVP: bez pelnej karty zdarzenia po dotknieciu, bez gestu przejecia zdarzenia z raila i bez testow na fizycznym urzadzeniu - integracje oznaczone w `docs/implementation/64_ACTIVE_EVENTS_PANEL.md`.
- `src/**` nietkniete; push NIE wykonany.

## [v86] - 2026-11-12 - AI boty w kliencie Stride: tracker przejec, pull rosteru i audytu, badge BOTY w HUD

**Zakres**
- `client-stride/Alarm112.Game/Scripts/Session/BotFillTracker.cs` - NOWY, 236 linii, engine-free. `BotFillReason` (`:14`: `EmptySlot`, `Disconnect`, `Afk`, `HighPing`, `ManualTest`), `BotFill` (`:24`), `BotAction` (`:27`), `BotFillChange` (`:33`) i klasa `BotFillTracker` (`:41`) z `HistoryCapPerRole = 50` (`:43`), `SetExpectedRoleCount` (`:55`), `ExpectedRoleCount` (`:61`), `ActiveBotRoleCount` (`:63`), `IsStabilizationIndicated` (`:70`), `ActiveFills` (`:73`), `TryGetFill` (`:77`), `FillEmptyRole` (`:84`), `OnPlayerDisconnected` (`:88`), `Upsert` (`:91`), `OnPlayerRejoined` (`:104`), `RecordBotAction` (`:111`), `BotHistory` (`:125`), `ApplyRoleSlots` (`:134`), `MergeServerHistory` (`:165`), `BotActionCount` (`:192`), `LatestBotAction` (`:204`), `NewestFill` (`:219`) i `Reset` (`:231`). Klient nie decyduje o przejeciu - projektuje decyzje serwera z rosteru.
- Prog stabilizacji jest lustrzanym odbiciem autorytetu: klient (`BotFillTracker.cs:70-71`) liczy `_expectedRoleCount > 0 && fills >= 2 && fills*2 >= expected`, serwer (`src/Alarm112.Application/Services/BotDirector.cs:121-128`) liczy `offlineRoles >= 2 && offlineRoles*2 >= totalRoles`. Wczesna wersja klienta miala `*2 >` i rozjezdzala sie z serwerem przy parzystej liczbie ról - wyrownane.
- `client-stride/Alarm112.Game/Scripts/UI/BotFillRefreshPolicy.cs` - NOWY, 32 linii: pull `PollIntervalSeconds = 6.0` (`:17`), korekta po envelope `EnvelopeCorrectionSeconds = 0.5` (`:20`), `ShouldPoll` (`:22`), `NextIntervalSeconds` (`:26`), `ClampInterval` (`:30`). Celowo wolniej niz 4 s shared actions, bo roster i audyt bota nie sa sciezka decyzji gracza.
- `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs:289` `GetSessionSnapshotAsync` (GET `{base}/sessions/{id}`, roster z `RoleSlotDto`) i `:316` `GetBotActivityAsync` (GET `{base}/bot-activity/{id}`, audyt akcji AI) plus DTO `BotActivityFeedDto` (`:634`) - jedyne wejscia HTTP tej funkcji.
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:509` - sekcja uzupeinia botsow: `OnBotFillChanged` (`:41`), `BotFill` (`:59`), kolejki watku gry `_botRosterSnapshots` i `_botActivitySnapshots` (`:515-516`), `IsBotFillBusy` (`:522`), `ApplyBotRoster` (`:525`), `ApplyBotActivity` (`:540`), `QueueBotFillPoll` (`:548`), `TickBotFills` (`:581`) wolane w `Execute()` (`:139`). Envelope `session.player.disconnected` (`:735-737`, `:743`), `session.player.joined` (`:750-754`, `:760`) i `session.snapshot.delta` (`:766`) ustawiaja natychmiastowa korekte przez `Interlocked.Exchange(ref _botFillPullNow, 1)`; `JoinSessionAsync` robi `Reset` (`:174-176`), wiec reconnect nie pokazuje botow ze starej sesji.
- `client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:102-151` - `BotControlledRoles` (`:104`), `BotReasonLabel` (`:114`), `BotFillVisible` (`:118`), `BotFillText` (`:120-121` = BOTY n/total + STABILIZACJA DYŻURU albo AI UZUPEŁNIA ZESPÓŁ), `BotDetailText` (`:123-127` = rola wiodaca, powod, AKCJE AI i OSTATNIA) i `SetBotFill` (`:129`) z clampem do zera i do `BotTotalRoles`; `ReasonLabel` (`:155`) tlumaczy powody na polski, `ShiftBotFillSnapshot` (`:201-208`).
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:278` `SyncBotFillFromSession()` (`:285`) karmi model z `session.BotFill` z guardem `if (_session is null)` oraz `controlled == 0` => badge niewidoczny; rysowanie w `DrawActiveShift()` (`:664-668`) pod `railTop + 636f` (pomaranczowy przy stabilizacji, zielony przy zwyklym uzupeinieniu) i linia detalu pod `railTop + 666f`.
- Autorytet serwera nietkniety: `src/**` bez zmian w tej turze, `SessionPresenceReaper` i `BotDirector` nadal decyduja KIEDY bot przejmuje role, klient tylko pokazuje te decyzje.

**Testy**
- `tests/Alarm112.Game.UI.Tests/BotFillTrackerTests.cs` - 15 faktow: projekcja rosteru `RoleSlotDto` na przejecia (`ApplyRoleSlots_ActivatesBotForBotOnlyRoles`, `ApplyRoleSlots_ReleasesWhenHumanHoldsRole`, `ApplyRoleSlots_KeepsExistingReasonAndReportsOnlyNewTakes`, `ApplyRoleSlots_SyncsExpectedRoleCountFromRoster`), idempotentnosc audytu (`MergeServerHistory_IsIdempotentAndKeepsTheCap`, `MergeServerHistory_BlankReasonBecomesNoSummary`), `Reset_ClearsFillsAndAuditButKeepsTheThreshold`, `LatestBotActionAndNewestFill_PickTheNewestAcrossRoles` oraz przerobione `Stabilization_WhenBotsHoldAtLeastHalfWithFloorOfTwo` i `SetExpectedRoleCount_ResetsThreshold` pod prog `>=`.
- `tests/Alarm112.Game.UI.Tests/BotFillRefreshPolicyTests.cs` - NOWY, 5 faktow: kadencja 6 s tylko w aktywnej rundzie, korekta 0,5 s po envelope, spojnosc z progiem `BotFillTracker.IsStabilizationIndicated`, clamp zadanej kadencji.
- `tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs` +4 fakty lacznie 31: badge z licznikiem, powodem i audytem; clamp wartosci ujemnych i przekroczonych; nieznany powod => etykieta neutralna; `null` => badge ukryty.
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` - jeden nowy wpis `Compile Include` dla `BotFillRefreshPolicy.cs`.

**Weryfikacja**
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj` = 0 bledow / 0 ostrzezen. Build Stride'a jest jedynym straznikiem kodu sieciowego i renderowego, bo testy UI nie kompiluja `Scripts/Network/**` ani `Alarm112.Windows/**`.
- `dotnet test tests/Alarm112.Game.UI.Tests` = 506/506 (baza 489 plus 17 faktow z v86); `dotnet test tests/Alarm112.Api.Tests` = 542/542 (regresja bez zmian).
- Dwa realne bugi wychwycone przy weryfikacji: literaly interpolacji zapisane apostrofem zamiast cudzowslowu w `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs:295` i `:322` (CS1056 i CS1012, testy UI ich nie widzialy) oraz etykieta `HighPing` w `client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:160` - poprawiona zostala produkcja, nie test.

**Uwagi**
- Brak osobnego ekranu historii bota w MVP: audyt (`BotHistory`, `LatestBotAction`, `NewestFill`) jest policzony i widoczny w linii detalu badge, pelny log pozostal po stronie serwera w `IBotActionLog`.
- Brak testu SignalR i pull rosteru na physical deviczie (to samo ograniczenie co w R4); `Afk` i `HighPing` wystawia serwer, klient tylko tlumaczy etykiety powodu.
- Push NIE wykonany; w drzewie roboczym lacznie v73-v86. Dokumentacja: `docs/implementation/63_BOT_FILL_CLIENT.md`.

## [v85] - 2026-11-12 - Wspolne akcje coop w trakcie dyzuru: projekcja kolejki, badge HUD i kadencja korekty

**Zakres**
- `client-stride/Alarm112.Game/Scripts/UI/CoopSharedActionModel.cs` - NOWY, engine-free. `CoopSharedActionView` (`:17`) z `IsSelfInitiated`, `AwaitingSelfAck`, `IsOpen`, `IsBotAssisted`, `CanAck`, `CountdownText`; `CoopSharedActionModel` (`:51`) ze stanami `pending`/`resolved`/`conflict`/`expired`, `TimeoutSeconds = 20`, lista dozwolonych typow (`shared.escalate.major-incident`, `shared.reallocate.cross-district`, `shared.lock.high-priority-lane`), licznikami `PendingCount`, `ResolvedCount`, `ConflictCount`, `ExpiredCount`, `AwaitingSelfAck`, `OpenCount`, `BotAssistedCount`, `TeamworkResolved`, `SoloResolved` oraz tekstami `StatusText` i `CooperationText`. Reguly no-go pilnuja `CanInitiate` (`:177`, jedna otwarta akcja na incydent), `CanAck` (`:183`, brak ACK wlasnej akcji i akcji obcej roli), `BuildRequest` (`:197`, canonicalizacja typu) i `BuildAck` (`:238`). Teksty bez diakrytykow, bo trafia do bitmapowego fontu HUD.
- `client-stride/Alarm112.Game/Scripts/UI/CoopSharedActionRefreshPolicy.cs` - NOWY: pull kolejki `PollIntervalSeconds = 4.0`, korekta po envelope `EnvelopeCorrectionSeconds = 0.5`, `ShouldPoll`, `NextIntervalSeconds`, `ClampInterval`. Celowo wolniej niz 2 s lobby, bo w trakcie dyzuru liczy sie kazdy milisekunda renderu.
- `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs:242` `GetSharedActionQueueAsync` i `:271` `SubmitSharedActionAsync` - jedyne wejscia HTTP tej funkcji.
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:354` - sekcja wspoldzielonych akcji: kolejka watku gry `_sharedActionSnapshots` (`:360`), `SharedActions` (`:373`), `IsSharedActionBusy` (`:376`, przez `Volatile.Read`), `OnSharedActionsChanged` (`:379`), `RequestSharedAction` (`:382`), `AckSharedAction` (`:399`), `ApplySharedActionQueue` (`:416`), `QueueSharedActionSubmit` (`:423`), `QueueSharedActionPoll` (`:450`), `TickSharedActions` (`:480`) wolane w `Execute()` po `TickCoopLobbyAsync` (`:138`). Envelope `session.shared-action.pending`/`resolved`/`rejected`/`expired` (`:686-689`) ustawia natychmiastowa korekte; stan kolejki czyszczony przy `JoinSessionAsync`, wiec reconnect nie pokazuje akcji ze starej sesji.
- `client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:83-98` - `SharedActionsPending`, `SharedActionsAwaitingAck`, `SharedActionsVisible`, `SharedActionsText` (`WSPOLNA AKCJA: DO POTWIERDZENIA N`, `WSPOLNE AKCJE W TOKU: N`) i `SetSharedActions` (`:93`) z clampem do zera oraz clampem `awaitingAck` do `pending`.
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:277` karmi licznik z `OpenCount` i `AwaitingSelfAck`; badge w `:626-628` pod `railTop + 604f`, pomaranczowy gdy gracz ma potwierdzic, cyjanowy gdy czekaja inni.
- Autorytet serwera nietkniety: `src/Alarm112.Application/Services/SharedActionCoordinator.cs:15` z kodami `:30-34` oraz trasy `src/Alarm112.Api/Endpoints/SessionEndpoints.cs:252` (POST) i `:276` (GET) zostaly bez zmian, wiec klient nie ma drugiej prawdy o stanie akcji.

**Testy**
- `tests/Alarm112.Game.UI.Tests/CoopSharedActionModelTests.cs` - NOWY, 15 faktow: projekcja kolejki i liczniki, zakaz duplikacji na ten sam incydent, zakaz ACK wlasnej akcji, ACK tylko dla roli partnera, canonicalizacja typu, teksty statusu i wspolpracy, bot assist oraz stany resolved / conflict / expired.
- `tests/Alarm112.Game.UI.Tests/CoopSharedActionRefreshPolicyTests.cs` - NOWY, 5 faktow, w tym spojnosc kadencji z `CoopLobbyRefreshPolicy.PollIntervalSeconds` i zgoda z `CoopSharedActionModel.TimeoutSeconds`.
- `tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs` +4 fakty: teksty badge, clamp wartosci ujemnych i clamp `awaitingAck` do `pending`.
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` - dwa nowe wpisy `Compile Include`.

**Weryfikacja**
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` = 0 bledow / 0 ostrzezen (po poprawce `Interlocked.Read` na `Volatile.Read`, bo `Interlocked.Read` nie ma przeciazenia dla `ref int`).
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 489/489 (baza 465 plus 24 fakty z v85); `dotnet test tests/Alarm112.Api.Tests -c Release` = 542/542 (regresja bez zmian).

**Uwagi**
- Brak kart dotyku do inicjacji i ACK: `UiHitMap` i `UiScreenLayout` nie maja jeszcze pol dla wspoldzielonych akcji, gracz widzi kolejke i licznik, inicjacja idzie przez API sesji. Zostaje w MVP swiadomie.
- Brak testu SignalR na physical deviczie (to samo ograniczenie co w R4); bot assist jest wyłącznie po stronie serwera, klient tylko pokazuje `BotAssistedCount`.
- Push NIE wykonany; w drzewie roboczym lacznie v73-v85. Dokumentacja: `docs/implementation/62_COOP_SHARED_ACTIONS.md`.

## [v84] - 2026-11-12 - Baner lobby w HUD: licznik gotowosci, wejscie dotyku i klawisze C G S L

**Zakres**
- `client-stride/Alarm112.Game/Scripts/UI/UiHitMap.cs` - nowe wartosci `UiAction`: `LobbyCreate`, `LobbyReady`, `LobbyStart`, `LobbyLeave`. Swiadomie bez `LobbyJoin`, bo menu nie ma pola tekstowego na kod dolaczenia (MVP).
- `client-stride/Alarm112.Game/Scripts/UI/UiScreenLayout.cs` - geometria banera lobby (120..960 px) oraz karty `LobbyCreateCard`, `LobbyReadyCard`, `LobbyStartCard`, `LobbyLeaveCard` i `LobbySlotPositionX(int)`. Cztery sloty po 192 px w dwurzędowej siatce, przyciski w jednym rzedzie pod slotami.
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs` - `HandleLobbyChanged` podlaczony do `OnLobbyChanged` w `BindSessionRound` (flaga `_lobbyBound`, odlaczenie w `UnloadContent`); cztery galaczie klawiatury `C`/`G`/`S`/`L` w `Update()` (jedynie poza `ActiveShift`, bo tam rzad steruje akcjami); dispatch w `Dispatch(UiAction, ...)` na `RequestCreateCoopLobby`, `RequestCoopLobbyReady`, `RequestStartCoopLobby`, `RequestLeaveCoopLobby`; `RebuildHitMap()` dostaje `case MenuFlowState.CoopSelect` (bez lobby = karta utworzenia, z lobby = gotowosc + start dla hosta + wyjscie).
- Draw pass: baner lobby rysuje panel z stalych layoutu, `JoinCodeDisplay`, badge `HOST`/`GOSC`, licznik `GOTOWI R/H` w zieleni gdy wszyscy ludzie sa gotowi i w pomaranczowym w pozostalych przypadkach, status `GOTOWY`/`CZEKA` pod slotem, CTA `GOTOWY`/`CZEKAJ`, `START` tylko dla hosta, `WYJSC`, stopkę skrótów `C UTWORZ  G GOTOWY  S START HOST  L OPUSC` oraz `SYNCHRONIZACJA`, gdy watek gry ma w kolejce request lobby.

**Testy**
- `tests/Alarm112.Game.UI.Tests/UiScreenLayoutTests.cs` +2 fakty: karty lobby mieszczą się w banerze i nie nachodza na siebie; rzad slotow jest w banerze nad przyciskami. `EveryTarget()` dostal cztery karty lobby (canvas pionowy, minimum palca, unikalne identyfikatory).

**Weryfikacja**
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` = 0 bledow / 0 ostrzezen.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 465/465 (baza 456 plus 9 faktow z v83 i v84); `dotnet test tests/Alarm112.Api.Tests -c Release` = 542/542 (regresja bez zmian).

**Uwagi**
- Dolaczenie kodem nie ma wejscia dotyku: `RequestJoinCoopLobby` czeka na pole tekstowe w menu, kod join jest tylko wyswietlany.
- Push NIE wykonany; w drzewie roboczym lacznie v73-v84. Dokumentacja: `docs/implementation/61_LOBBY_READY_PRESENCE.md`.

## [v83] - 2026-11-12 - Lobby coop w kliencie: kolejka watku gry, gotowosc, polling i serce

**Zakres**
- `client-stride/Alarm112.Game/Scripts/UI/CoopLobbyModel.cs` - rozszerzenie o gotowosc: `IsReady` w `CoopLobbySlot`, `IsReadyCheck`, `ReadyCount`, `NotReadyCount`, `AllHumansReady`, `SelfIsReady`, `CanStart` takze w stanie `ReadyCheck`; `Describe()` dolacza `Gotowi R/H.` gdy w lobby sa ludzie, `Czekamy na reconnect gracza.`, `Udostepnij kod albo wystartuj z botami.` i `Czekamy na start hosta.`
- NOWY engine-free `client-stride/Alarm112.Game/Scripts/UI/CoopLobbyRefreshPolicy.cs` - `PollIntervalSeconds = 2.0`, `HeartbeatIntervalSeconds = 15.0`, `ShouldPoll`, `ShouldHeartbeat`; serce rzadsze od pollingu i co najmniej trzy bicia w oknie reconnectu 60 s.
- `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs` - `SetLobbyReadyAsync` i `HeartbeatLobbyAsync` na sciezkach wzglednych `lobbies/{kod}/ready` oraz `lobbies/{kod}/heartbeat` wobec bazy `/api/v1` (kanal kanoniczny z v77).
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs` - requesty lobby ida do kolejki watku gry: `QueueLobbyRequest`, `ConcurrentQueue<LobbyDto?> _lobbySnapshots`, `ConcurrentQueue<CoopLobbyStartResultDto> _lobbyStarts`, `CoopLobbyId`, `CoopLobbyCode`, `IsCoopLobbyOpen`, `IsCoopLobbyBusy`, `event Action<LobbyDto?> OnLobbyChanged`; wejscia `RequestCreateCoopLobby`, `RequestJoinCoopLobby`, `RequestCoopLobbyReady(bool)`, `RequestStartCoopLobby`, `RequestLeaveCoopLobby`; `TickCoopLobbyAsync` wolany w `Execute()` po `NextFrame` rozglasza snapshoty, dolacza gracza do sesji po starcie i pilnuje pollingu 2 s oraz serca 15 s, gdy lobby jest otwarte i watek nie jest zajety innym requestem.
- USUNIANE: `CreateCoopLobbyAsync`, `JoinCoopLobbyAsync`, `RefreshCoopLobbyAsync`, `StartCoopLobbyAsync`, `LeaveCoopLobbyAsync` i wlasciwosc `CoopLobby` - blokowaly watek UI i nie byly wolane przez UI przed przepięciem na kolejke.

**Testy**
- NOWE `tests/Alarm112.Game.UI.Tests/CoopLobbyRefreshPolicyTests.cs` (4 fakty): progi pollingu i serca, brak requestow gdy lobby jest nieczynne, serce w oknie reconnectu (co najmniej trzy bicia na okno). Plik podpiety do `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj`.
- `tests/Alarm112.Game.UI.Tests/CoopLobbyModelTests.cs` +3 fakty: licznik gotowosci w `ReadyCheck` z calym rosterem i hostem mogacym wystartowac, gosc widzi pelny licznik ale nie moze wystartowac, boty nigdy nie wchodza do licznika gotowosci.

**Weryfikacja**
- Testy UI odpalone lacznie po v84 (patrz wyzej): `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 465/465.

**Uwagi**
- Start lobby nadal nie wymusza gotowosci - licznik jest informacyjny, zeby coop solo nie blokowal sie na jednym niegotowym graczu. Dokumentacja: `docs/implementation/61_LOBBY_READY_PRESENCE.md`.

## [v82] - 2026-11-12 - Lobby coop w API: gotowosc graczy i presence (ready, heartbeat, sweep)

**Zakres**
- `src/Alarm112.Contracts/LobbyStates.cs` - stan `ReadyCheck` miedzy `WaitingForPlayers` a `InMatch`.
- `src/Alarm112.Contracts/LobbyPlayerDto.cs` - DTO uroslo do siedmiu pol: `PlayerId`, `DisplayName`, `RoleId`, `IsBot`, `IsReady`, `IsConnected`, `LastSeenUtc`.
- NOWE DTO: `src/Alarm112.Contracts/LobbyReadyRequestDto.cs` i `src/Alarm112.Contracts/LobbyHeartbeatRequestDto.cs`.
- NOWY `src/Alarm112.Application/Models/LobbyPresenceOptions.cs` plus sekcja `Lobby.ReconnectWindowSeconds` w `src/Alarm112.Api/appsettings.json` (domyslnie 60 s, ograniczenie 5..600 s); rejestracja w `src/Alarm112.Api/ServiceCollectionExtensions.cs:87`.
- `src/Alarm112.Application/Interfaces/ILobbyService.cs` i `src/Alarm112.Application/Services/LobbyService.cs` - `SetReadyAsync` (gotowosc tylko dla czlowieka, boty poza licznikiem), `HeartbeatAsync` (odswieza `LastSeenUtc` i przywraca `IsConnected`), sweep presence pod tym samym `WithLobbyLockAsync` co mutacje rosteru, `RecomputeState` wchodzacy w `ReadyCheck` gdy sa ludzie i wszyscy sa gotowi; stan `InMatch` nietykalny dla operacji lobby.
- `src/Alarm112.Api/Endpoints/CoopLobbyEndpoints.cs` - `POST /api/v1/lobbies/{lobbyCode}/ready` i `POST /api/v1/lobbies/{lobbyCode}/heartbeat` pod `RequireRateLimiting("fixed")`; `Resolve(lobbyCode)` akceptuje identyfikator lobby albo kod szesciometrowy.

**Testy**
- `tests/Alarm112.Api.Tests/CoopLobbyEndpointTests.cs` +10 faktow (25 lacznie): gotowość gościa i hosta, licznik gotowych i niegotowych, presence po sercu, sweep po skroconym oknie, `404 player_not_in_lobby` dla gotowosci i serca spoza rosteru, `409 lobby_started` dla gotowosci, serca i dolaczenia po starcie, gotowosc bota odrzucana.

**Weryfikacja**
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen; `dotnet test tests/Alarm112.Api.Tests -c Release` = 542/542 (baza 532 plus 10 faktów gotowości i presence).

**Uwagi**
- Okno presence 5..600 s jest szersze niz opis reconnectu 30..90 s w `docs/network/04_LOBBY_MATCHMAKING_AND_RECONNECT.md`; domyslna 60 s miesci sie w opisie, szeroki zakres sluzy testom i stagingowi. Klient Stride byl nastepnym krokiem (v83, v84).

## [v81] - 2026-11-12 - Porzadki w dokumentacji lobby: literowka roster i sciezki dokumentow UI

**Zakres**
- Literowka `rostra` -> `roster` w `docs/11_POSTEP_PRAC.md`, `docs/CHANGELOG.md`, `docs/FILE_INDEX.md` i `docs/implementation/60_COOP_LOBBY_REAL.md`.
- Ujednolicone odwolania do dokumentu UI: `docs/ui/30` -> `docs/ui/30_ROLE_SELECTION_BOT_FILL_PREVIEW.md`.

**Weryfikacja**
- `rg -n "rostra" docs/` = zero trafien; bez zmian w kodzie i testach, bazy 532/456 bez zmian.

---

## [v80] - 2026-11-12 - Realne lobby coop w kliencie Stride (model + HUD + klient API)

**Zakres**
- NOWY engine-free model `client-stride/Alarm112.Game/Scripts/UI/CoopLobbyModel.cs` (`CoopLobbySlot`, `CoopLobbyModel`): projekcja `LobbyDto` na cztery sloty rol wg kolejnosci `RoleType.All`; stany `PlayerAssigned`/`ReconnectPending`/`BotAssigned`/`Open`; `HumanCount`, `ReconnectCount`, `AllRolesFilled`, `CanStart` (host + `WaitingForPlayers`), `JoinCodeDisplay` (kod 6 -> "ABC DEF"), statusy PL; `Apply(null)` = `Clear`, self sticky gdy brak `selfPlayerId`.
- `client-stride/Alarm112.Game/Scripts/UI/RoleConstants.cs` - `TryNormalizeRole` (lustro `VerticalSliceFactory.NormalizeRole`: aliasy `role.operator`, `role.dispatcher`, `role.coordinator`, `role.crisis_officer`) i `BotProfileFor` (`BOT-OPER`, `BOT-DYSPO`, `BOT-OPS`, `BOT-KRYZ`).
- `client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs` - `ApplyCoopLobby(lobby, self)`: roster lobby -> `_slots` jako `RoleSlot`, `BotFillActive` przy botach, `SelectedRole` = pierwszy czlowiek w kanonicznej kolejnosci rol; `ApplyCoopLobby(null)` -> fallback starter (1 czlowiek + 3 boty, docs/ui/30).
- `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs` - `CreateLobbyAsync`, `JoinLobbyAsync`, `GetLobbyAsync`, `StartLobbyAsync`, `LeaveLobbyAsync` przez wspolny `PostJsonAsync`; FIX: `ResolveApiBase` wrocilo na kanon `/api/v1` (wrocil alias `/api`, mimo migracji z v78 - straznik kanalu tego nie lapal, bo plik mial `/api/v1/` przy innych zasobach).
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs` - `CoopLobby`, `CreateCoopLobbyAsync`, `JoinCoopLobbyAsync`, `RefreshCoopLobbyAsync`, `LeaveCoopLobbyAsync`, `StartCoopLobbyAsync` (start + `JoinSessionAsync` do nowej sesji); `PlayerDisplayName` w save (DataMember 25).
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs` - baner lobby na ekranie `CoopSelect`: kod join, HOST/GOSC, cztery sloty z kolorami stanu, occupant = `WOLNE` | profil bota (+" OFF" gdy `BotFillEnabled=false`) | nick gracza.

**Testy**
- NOWE `tests/Alarm112.Game.UI.Tests/CoopLobbyModelTests.cs` (18 faktow): projekcja slotow, aliasy rol, reconnect, transfer hosta, self sticky, `JoinCodeDisplay`, statusy PL, start, integracja `ApplyCoopLobby` (kopia roster, bot-fill, fallback starter, `SelectedRole`).

**Weryfikacja**
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` = 0 bledow / 0 ostrzezen.
- `dotnet test tests/Alarm112.Api.Tests -c Release` = 532/532 (straznik kanalu `/api/v1` przechodzi); `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 456/456 (baza 438 plus 18 faktow lobby).

**Uwagi**
- Push NIE wykonany; w drzewie roboczym lacznie v73-v80, commit czeka na zgode usera.
- MVP bez odswiezania lobby na czas (reczny `RefreshCoopLobbyAsync`), bez kicka hosta i bez `IsReady` w UI; `InMemoryLobbyStore` nie przezywa restartu API. Dokumentacja: `docs/implementation/60_COOP_LOBBY_REAL.md`.

## [v79] - 2026-11-12 - Realne lobby coop: backend zycia lobby (create/join/start/leave)

**Zakres**
- NOWE `src/Alarm112.Api/Endpoints/CoopLobbyEndpoints.cs`: `POST /api/lobbies`, `POST /api/lobbies/{lobbyCode}/join`, `POST /api/lobbies/{lobbyCode}/start`, `DELETE /api/lobbies/{lobbyId}/players/{playerId}` (rate limiting `fixed`); kanon publiczny `/api/v1/lobbies/...` przez `ApiVersioningMiddleware` (v77).
- NOWE kontrakty `src/Alarm112.Contracts/`: `LobbyStates` (`WaitingForPlayers`/`InMatch`), `CreateCoopLobbyRequestDto`, `JoinCoopLobbyRequestDto`, `CoopLobbyStartResultDto`; `LobbyDto` rozszerzony o `BotFillEnabled`, `HostPlayerId`, `SessionId`.
- NOWE `src/Alarm112.Application/Models/LobbyDomainException.cs`, `src/Alarm112.Application/Interfaces/ILobbyStore.cs` i `src/Alarm112.Infrastructure/Persistence/InMemoryLobbyStore.cs`; `src/Alarm112.Application/Services/LobbyService.cs`: unikalny kod 6 znakow (`lobby_code_exhausted`), dolaczenia (zajeta role -> `role_taken`), transfer hosta po jego wyjsciu, start = boty na wolne role (`bot.<rola>`, AGENTS.md pkt 8) + sesja `coop-<guid>` z kodem 5 znakow.
- Mapa bledow HTTP: `lobby_not_found`/`player_not_in_lobby` -> 404; `role_taken`/`player_in_lobby`/`lobby_started`/`lobby_code_exhausted` -> 409; `host_required`/`lobby_empty` -> 400; `TimeoutException` -> 409 `lobby_busy`.
- Demo lobby (`LOBBY-DEMO`, kod `112ABC`) i `GET /api/lobbies/{lobbyIdOrCode}` (`QuickPlayEndpoints.cs:41`) zostaly; `tests/e2e/tests/api/lobby.spec.ts` zmigrowany na `/api/v1/lobbies`.

**Testy**
- NOWE `tests/Alarm112.Api.Tests/CoopLobbyEndpointTests.cs` (15 faktow): create/join/get/start/leave, bledy 400/404/409, transfer hosta, sklad sesji po starcie (ludzie + boty).

**Weryfikacja**
- `dotnet build Alarm112.sln -c Release` = 0 bledow; `dotnet test tests/Alarm112.Api.Tests -c Release` = 532/532 (baza 517 plus 15 faktow lobby).

**Uwagi**
- Trwalosc lobby swiadomie in-memory (MVP); reconnect i fallback w `InMatch` naleza do docs/network/03, nie do lobby.

## [v78] - 2026-11-12 - Migracja wlasnych klientow na kanon /api/v1 (R2.7)

**Zakres**
- CALY wlasny ruch HTTP przechodzi na kanon `/api/v1/<zasob>`: klient Stride (`client-stride/Alarm112.Web/AlarmApiClient.cs`, `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs`), panel `src/Alarm112.AdminWeb` (`Services/DashboardDataFetcher.cs`, `Endpoints/AdminProxyEndpoints.cs`, `Templates/Dashboard.html`, `Templates/UserDashboard.html`, `wwwroot/js/admin.js`), narzedzia (`tools/docker-verify.ps1`, `tools/verify-running.ps1`, `tools/smoke-prod.sh`, `tools/boot-local.sh`, `tools/boot-local.ps1`, `tools/k6/load-test.js`, `tools/client-contract-check.ps1`) oraz specy e2e w `tests/e2e/tests/api` i `tests/e2e/tests/admin/admin-panel.spec.ts`.
- NOWY straznik `tests/Alarm112.Api.Tests/ApiClientCanonicalChannelTests.cs` (19 faktow): zadny wlasny klient, narzedzie ani spec e2e nie moze bic w `/api/<zasob>` ani `/api/v26/<zasob>`, a kazdy migracyjny plik musi miec dowod kanonu `/api/v1/`. Bez tej strazy licznik uzycia aliasow z v77 jest samosprawczy: wlasny ruch trzymalby aliasy przy zyciu na zawsze.
- Serwer bez zmian: rejestr tras w `src/Alarm112.Api/Endpoints/*.cs` nadal nie ma prefiksu wersji, a `src/Alarm112.Api/Middleware/ApiVersioningMiddleware.cs` robia rewrite `/api/v1/<zasob>` na `/api/<zasob>`. Usuniecie aliasow wciaz jest osobna decyzja wlasciciela produktu.
- `src/Alarm112.AdminWeb/Services/DashboardDataFetcher.cs` porzuca ostatni alias linii wydawniczej: `/api/v26/bot-activity/{id}` -> `/api/v1/bot-activity/{id}`. `tools/k6/load-test.js` tez odchodzi od `v26`.

**Swiadomie niemigrowane**
- Trasy wlasne AdminWeb: `app.Map*("/api/admin/*-proxy")`, `/api/public/*`, `/api/user/dashboard`, `/api/ops/dashboard`, `/api/admin/dashboard` w `src/Alarm112.AdminWeb/Endpoints/AdminProxyEndpoints.cs`, `Endpoints/DashboardEndpoints.cs` i `src/Alarm112.AdminWeb/Program.cs`. To nie sa sciezki API, tylko endpointy panelu; ich klientami sa wlasne skrypty panelu (`wwwroot/js/user-dashboard.js`, `wwwroot/js/operations-dashboard.js`, `wwwroot/js/landing.js`) i `tests/e2e/tests/admin/login.spec.ts`.
- `src/Alarm112.Infrastructure/Relay/RelayClient.cs` - `/api/v1/*` nalezy do zewnetrznego relaya gbcom, nie do naszego API.
- `tests/Alarm112.Api.Tests` (swiadomie testuja aliasy: `ApiVersioningTests.cs`, `V26DispatchAndHubTests.cs`, `SecurityEndpointTests.cs`), archiwalne `tools/smoke-vN.*` i `tools/smoke-rbac-v26.ps1` (testy aliasow), definicje tras w `src/Alarm112.Api/Endpoints/*`, `Middleware/RedisRateLimiterMiddleware.cs` (match po sciezce po rewrite), Caddy `@api path /api/*`, `wwwroot/robots.txt`, legacy katalogi `game/ play/ bots/ server/ admin-panel/`.

**Weryfikacja**
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` = 0 bledow / 0 ostrzezen.
- `dotnet test tests/Alarm112.Api.Tests -c Release --nologo` = 517/517 (baza 498 plus 19 faktow straznika kanalu).
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release --nologo` = 438/438.
- Dwie poprawki towarzyszace, obie naprawiaja bledy ujawnione przez testy: straznik interpolowal `matches[0]` w komunikacie nawet gdy matchy bylo zero (`ArgumentOutOfRangeException`), a `StubApiHost` w `tests/Alarm112.Api.Tests/AdminDashboardEndpointTests.cs` zostal uzbrojony w rewrite `/api/v1/*` plus jawne `app.UseRouting()` - bez tego minimal hosting wstawia `UseRouting` przed rewrite i panel dostawal 404. To samo zagrozenie, co w `src/Alarm112.Api/Program.cs` z v77.

**Uwagi**
- Push NIE wykonany. W drzewie roboczym lacznie v73-v78; commit czeka na zgode usera (trzy commity warstwowe albo jeden zbiorczy), przy commicie `git mv pracakroki.md docs/archive/` i aktualizacja `.gitleaksignore:2`.
- Po v78 usuniecie aliasow `/api/<zasob>` i `/api/v26/*` nie jest blokowane wlasnym kodem: wystarczy okno obserwacji logu `Uzycie sciezek API` i ogloszenie `Sunset` (2027-06-30).

## [v77] - 2026-11-12 - Versioning API: kanon /api/v1, aliasy z Deprecation i pomiar uzycia (R2.6)

**Zakres**
- NOWY middleware `src/Alarm112.Api/Middleware/ApiVersioningMiddleware.cs`: trzy kanaly publiczne na jednej trasie wewnetrznej. `/api/v1/<zasob>` to kanon (rewrite na `/api/<zasob>`), `/api/v26/<zasob>` i `/api/<zasob>` to aliasy linii wydawniczej i historycznej, `/api/v99/<zasob>` daje 400.
- NOWE `src/Alarm112.Api/Services/ApiVersionUsageTracker.cs` i `src/Alarm112.Api/Services/ApiVersionUsageReportHostedService.cs`: licznik form `canonical` / `alias` / `unversioned` / `unsupported` i okresowy log snapshotu jako podstawa decyzji o usunieciu aliasow.
- Zero usunietych tras: rejestry w `src/Alarm112.Api/Endpoints/*.cs` pozostaja bez prefiksu wersji. `src/Alarm112.Api/Endpoints/HudEndpoints.cs` publikuje trasy kanonicznie, a pola `*HudUrl` wskazuja `/api/v1/<zasob>/{sessionId}`.
- Infra bez zmian: route Caddy `@api path /api/*` obejmuje `/api/v1/*` (`deploy/caddy-alarm112.conf:27`, `infra/Caddyfile:13`, `deploy/ovh/Caddyfile.project.caddy:8`).

**Naglowki deprecacji (RFC 9745 / 8594 / 8288)**
- Alias dostaje `Deprecation: @<unix>`, `Sunset` (HTTP-date) i `Link: </api/v1/<zasob>>; rel="successor-version"`; kanon dostaje `api-version: v1` bez deprecacji; sciezka bez wersji nie dostaje `api-version`.
- Naglowki sa dokladane lub usuwane w `context.Response.OnStarting`, bo `/api/reference-data` ma output cache 5 minut (`src/Alarm112.Api/Endpoints/ContentEndpoints.cs:12`), a odtworzony wpis niesie naglowki - bez tego deprecacja z aliasu wyciekalaby do klienta kanonicznego.
- Nieznana wersja: 400 z `application/problem+json` (reczna serializacja `ProblemDetails`, bo `WriteAsJsonAsync` w .NET 10 narzuca `application/json`) oraz naglowkami `api-supported-versions` i `api-version-latest`.

**Kolejnosc rurociagu**
- `src/Alarm112.Api/Program.cs` dostaje jawne `app.UseRouting()` zaraz po `app.UseApiVersioning()`. `WebApplicationBuilder` wstawia `UseRouting` na poczatek rurociagu, wiec rewrite sciezki zarejestrowany pozniej nie trafilby w endpointy: `/api/v1/reference-data` daloby 404. To newralgiczny punkt utrzymania.

**Konfiguracja (fail-closed)**
- `ApiVersioning:CanonicalVersion` (`v1`), `ApiVersioning:AcceptedVersions` (`v1,v26`), `ApiVersioning:SunsetUtc` (`2027-06-30T00:00:00Z`), `ApiVersioning:DeprecationDocUrl` (opcjonalny), `ApiVersioning:UsageReportIntervalMinutes` (15, `<= 0` wylacza). Bledna wartosc = `InvalidOperationException` przy starcie.

**Testy i weryfikacja**
- NOWY `tests/Alarm112.Api.Tests/ApiVersioningTests.cs` (17 faktow, w tym auth: `/api/v1|v26|bez/sessions` anonimowo = 401, czyli rewrite nie omija `RequireAuthorization("AdminOnly")`).
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen; `dotnet test tests/Alarm112.Api.Tests -c Release --nologo` = 498/498 (baza 481 plus 17); `dotnet test tests/Alarm112.Game.UI.Tests -c Release --nologo` = 438/438 (klient nietkniety).

**Dokumentacja**
- NOWY `docs/implementation/59_API_VERSIONING.md` (kanaly, naglowy, OnStarting a output cache, kolejnosc rurociagu, konfiguracja, testy, uproszczenia MVP, ryzyka); `docs/FILE_INDEX.md` sekcja `## V77 additions`; `docs/11_POSTEP_PRAC.md` Sesja 68; `docs/REQUIREMENTS_COVERAGE_MATRIX.md:62` z `PARTIAL` na `DONE`; `docs/PLAN-DOKONCZENIA-PROJEKTU.md` domyka R2.6 i aktualizuje szacunek pozostalosci.

**Swiadome uproszczenia MVP**
- `v1` i `v26` wskazuja te same DTO - versioning domyka kanaly i deprecacje, nie rownolegle kontrakty. Brak wymuszania wersji naglowkiem lub parametrem; forma sciezki to jedyny kanal. Licznik uzycia w pamieci procesu (zerowanie przy restarcie). Fizyczne usuniecie aliasow pozostaje decyzja wlasciciela produktu po oknie obserwacji logow `Uzycie sciezek API`.

---
## [v76] - 2026-11-12 - Porzadki w dokumentacji katalogu glownego: archiwizacja osmiu dokumentow audytowych (R0)

**Zakres**
- `git mv` (rename bez zmian zawartosci) przenosi osiem dokumentow audytowych z katalogu glownego do `docs/archive/`: `dokoca.md`, `agypracakroki.md`, `p.md`, `kroki.md`, `lb.md`, `ld.md`, `start.md`, `RAPORT_WYCENY.md`; wczesniej w archiwum jest juz `zakoncz.md`.
- Zmiana wylacznie dokumentacyjna - zero zmian w kodzie, buildzie i testach.

**Dlaczego `pracakroki.md` zostaje w rootie**
- To jedyne trafienie Gitleaksa wsrod przenoszonych plikow: regula `generic-api-key` na wierszu 509/511 lapie hash SHA-256 w tresci prozy (falszywy pozytyw), tlumiony wpisem `.gitleaksignore:2` powiazanym ze sciezka pliku.
- W Gitleaks 8.30.1 `gitleaks git` (ten sam tryb co CI `gitleaks-action@v3.0.0`, `fetch-depth: 0`) nie raportuje zadnego leaku w 208 commitach nawet z wytaczonym ignorowaniem, a `gitleaks dir` wskazuje wylacznie ten plik; `git mv` zmienilby sciezke w fingerprintie i wymagal ponownego wpisu dla jeszcze nieistniejacego commita.
- Przeniesienie `pracakroki.md` pozostaje przy tworzeniu commita v73+v74+v75, gdy SHA nowego commita jest znana.

**Dokumentacja**
- `docs/FILE_INDEX.md` sekcja `## V76 additions`; `docs/11_POSTEP_PRAC.md` Sesja 67; `docs/PLAN-DOKONCZENIA-PROJEKTU.md` odhacza archiwizacje w R0 (`:28`) i w sekcji "Porzadki w dokumentacji katalogu glownego".

---

## [v75] - 2026-11-12 - Hot-reload misji w runtime przez encje CMS: stan misji i scenariusz czasowy (R2.5)

**Warstwa Application i API**
- `src/Alarm112.Application/Services/ContentBundleSchemaRules.cs` - NOWE dwa bundle i ich reguly: stale `MissionRuntimeBundle` = `content/full-mission-runtime.v1.json` (`:18`) i `MissionScriptBundle` = `content/mission-script.01.full.json` (`:19`), podlaczone do dispatchu `Validate` (`:46`, `:49`). Reguly runtimeu misji w `MissionRuntime` (`:246`): wymagane `missionId`, `titleKey`, `difficulty`, `runtimeState`, `pressureState`; `cityStability` w 0..100; niepusty `activeIncidents` z unikalnymi `id`, wymaganymi `type`, `node` i `priority` ze zbioru severity `AllowedSeverities` (`:21`, OrdinalIgnoreCase) oraz opcjonalnym niepustym `assignedUnitId`; niepusty `availableUnits` z unikalnymi `id`, wymaganymi `type` i `status` oraz nieujemnymi `etaSeconds` i `cooldownSeconds`. Reguly scenariusza czasowego w `MissionScript` (`:329`): wymagany `missionId`, niepusta `timeline`, kazdy wpis z niepustym `event` oraz `atSeconds` nieujemnym i posortowanym rosnaco.
- `src/Alarm112.Application/Services/AdminContentWorkflowService.cs:31-32` - rejestr encji CMS dostaje `mission-runtime` i `mission-script` (encjo-generyczny workflow: baseline z pliku, Draft -> Validation -> Playtest -> Approved -> Released -> Archived, publish, rollback); komunikat bledu nieznanej encji (`:170`) wymienia wszystkie siedem encji.
- `src/Alarm112.Api/Endpoints/AdminContentEndpoints.cs:10` - `SchemaEntities` dostaje obie encje, wiec `/api/admin/content/{entity}/workflow`, `/drafts`, `/workflow/{id}/transition|publish|rollback` dzialaja dla nich bez nowego kodu.
- `src/Alarm112.AdminWeb/Templates/Dashboard.html:291` - selektor encji w karcie CMS zyskuje "Runtime misji" i "Scenariusz czasowy misji"; proxy AdminWeb i `wwwroot/js/admin.js` sa encjo-generyczne, dlatego nie byly zmieniane.
- Bez zmian: `src/Alarm112.Application/Services/MissionRuntimeService.cs:15,73` (wczytuje te same bundle przez `IContentBundleLoader`) i `src/Alarm112.Application/Services/JsonContentBundleLoader.cs` (release-aware z v73) - klucz encji jest identyczny z kluczem bundle, ktory loader rozwiazuje przez `ToBundleKey`, wiec wersja `Released` nadpisuje plik bez restartu.

**Testy**
- NOWY `tests/Alarm112.Api.Tests/MissionRuntimeHotReloadTests.cs` (7 faktow): `Released` wygrywa z plikiem check-in (`:40`), republish = hot-reload bez restartu (`:62`), Draft ktory nie jest `Released` nie zmienia runtimeu (`:83`), scenariusz czasowy zmienia timeline 3 -> 5 -> 2 wpisu przy kolejnych publikacjach (`:95`), baseline obu encji z `data/` wchodzi do CMS bezblednie i obie encje opisuja misje `mission.01.04` (`:121`), uszkodzony payload runtimeu nie przechodzi `Validation` ani `Publish` (`:139`), timeline niesortowana i pusta sa odrzucane (`:161`). Helpery: temp root z katalogiem `content/` (`:182`), `InMemoryAdminContentWorkflowStore` i workflow z `FindSolutionRoot()` (`:193,201`).
- `tests/Alarm112.Api.Tests/AdminContentBundleWorkflowTests.cs:69` - petla encji z baseline'em rozszerzona o `mission-runtime` i `mission-script`, czyli straznik v73 pilnuje, ze nowe encje da sie zczytac z prawdziwych plikow `data/`.

**Weryfikacja**
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen.
- `dotnet test tests/Alarm112.Api.Tests -c Release --nologo` = 481/481 (baza 474 plus 7 nowych faktow). `dotnet test tests/Alarm112.Game.UI.Tests -c Release --nologo` = 438/438 (klient v74 nietkniety).
- Poprawka po analyzerze: `xUnit2013` zastapiony przez `Assert.Single(fromRelease.AvailableUnits)` w tescie `Released` wygrywajacym z plikiem.

**Dokumentacja**
- NOWY `docs/implementation/58_MISSION_CONTENT_HOT_RELOAD.md` - zrodla prawdy i stan startu, decyzje (rozdzielnie `missions` od `mission-runtime`, dlaczego bez nowej sciezki odczytu, dlaczego bez walidacji wezlow), uproszczenia MVP i ryzyka / nastepne kroki.
- `docs/backend/04_ADMIN_CONTENT_PIPELINE.md` - sedem encji zamiast pieciu, dwa nowe mapowania encja -> plik, sprostowanie ze runtime misji nie czyta showcase master, a wersja `Released` encji runtime jest jego zrodlem; adnotacja R2.5 DONE zamiast "hot-reload misji pozostaje otwarty".
- `docs/PLAN-DOKONCZENIA-PROJEKTU.md` - dlug "hot-reload misji pozostaje otwarty" zamieniony na adnotacje `ZROBIONE 2026-11-12 (v75, sesja 66)`; szacunek pozostalosci przestawiony na decyzje o versioningu API plus wdrozenie R3.

**Uwagi**
- Push NIE wykonany (origin/master nie ruszony). W drzewie roboczym pozostaja razem v73, v74 i v75 - commit czeka na zgode usera.
- Swiadomie nietkniete: walidacja `node` incydentu wzgledem `data/content/city-map.v1.json` (hotspoty misji 01.04 to rejestr narracyjny, zobacz sesje 63 i `docs/PLAN-DOKONCZENIA-PROJEKTU.md:44`), enumy `runtimeState` / `pressureState`, oraz spojnosc `missionId` miedzy encja `missions`, `mission-runtime` i `mission-script` (pilnuje jej test, nie walidator). `data/config/roles.json` pozostaje read-only.
## [v74] - 2026-11-12 - Input dotyku w menu pionowym: hit-test, mapper wskaznika i suwak glosnosci (R1.7)

**Klient Stride i modele UI**
- NOWY `client-stride/Alarm112.Game/Scripts/UI/UiHitMap.cs` - jezyk akcji i trafienia: `enum UiAction` (`:13`) wspoldzielony przez klawiature i palec, `record UiTarget` z payloadem (`:33`), `HitTest` (`:80`) wybiera cel o najmlniejszej odleglosci od RAW prostokata, `ExpandedBounds` (`:119`) poszerza rect do minimum palca wokól srodka (nigdy nie pomniejsza), `Rebuild` (`:62`) odrzuca cele `W <= 0` lub `H <= 0`, `IsBlocked` (`:57`) wiesza trafienia w czasie przejscia, stale `DefaultMinTapSize = 96f` (`:48`) z `docs/ui/77_UI_UX_DETAILED_TASKS_AND_AUDIT.md:12`.
- NOWY `client-stride/Alarm112.Game/Scripts/UI/UiScreenLayout.cs` - JEDNA prawda o geometrii elementow tappable w design space 1080 x 1800: CTA i karty menu (`:23,26,29`), wiersze widgetow `HomeWidgetRowY = 748 + 78 * index` i `HomeTargets` (`:33,45`), karta START briefingu (`:57`), trzy karty CTA raportu (`:60,71`), chipy rol z payloadem roli (`:85,88`), wiersz redukcji animacji / chip mute / tor suwaka / karta ZAMKNIJ (`:103-112`), karty FTUE (`:116,119`). Passy `DrawHome`, `DrawBriefing`, `DrawActiveShift`, `DrawReport`, `DrawOverlay` rysuja z tych samych liczb, ktore czyta hit-test.
- NOWY `client-stride/Alarm112.Game/Scripts/UI/ViewportPointerMapper.cs` - `Configure` (`:32`) i `TryMapToDesign` (`:46`) sa dokladna odwrotnoscia formula rysujacego `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:385` `TryViewportRect`: letterbox, potem parallax / offset arkusza i skale przejscia wzgledem srodka; tap w czarnych paskach i punkt wyciety animacja sa odrzucane (`:61,66`), `transitionScale <= 0` wraca do 1 (`:39`).
- NOWY `client-stride/Alarm112.Game/Scripts/UI/TouchSliderModel.cs` - suwak glosnosci: prog przeciagania `DragThresholdPx = 8` (`:15`), uchwyt nie mniejszy niz polowa minimum palca (`:55`), `BeginDrag` nie skaczy miksu (`:59`), `DragTo` kraci do siatki `AudioSettingsModel.VolumeStep` (`:69`), `IsPointerOnHandle` / `ContainsX` (`:87,90`).
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs` - cala obsluga wejscia przechodzi przez jedna metode: NOWE `Dispatch(UiAction, payload)` (`:822`) dla klawiatury i dotyku, `RebuildHitMap` (`:895`) odbudowuje trafienia z `UiScreenLayout` w kazdej klatce i doklada overlay na koncu (`:919-930`), `HandlePointerInput` (`:971`) prowadzi `Pressed` / `Moved` / `Released` / `Canceled` przez mapper do `HitTest`, `SyncVolumeSlider` (`:1035`) i `ApplySliderVolume` (`:1043`) spina suwak z `MenuFlowController.AudioSettings` (delta przez `AdjustVolume` i `PushAudioSettings`), `ReportTargets` (`:938`) filtruje trzy karty CTA po `RoundReportModel.Ctas`, a `CtaFor` (`:958`) mapuje akcje na `MissionCta`. `UpdateLetterbox` (`:351`) jest wolany w `Update` PRZED trafieniami (`:135`), `IsBlocked = SceneRouter.IsAnimating` (`:973`), `MinTapSize = ViewportScaleModel.MinTouchTargetPx` (`:974`); `ToggleReducedMotion` przelacza `SceneRouter.ReducedMotion` (`:839-842`).

**Testy**
- NOWY `tests/Alarm112.Game.UI.Tests/UiHitMapTests.cs` (14 faktow): cele `W <= 0` / `H <= 0` sa nietrafialne, przykrywanie overlaya wygrywa kolejnoscia odbudowy, `IsBlocked` wiesza trafienia w animacji, cienki wiersz rosnie symetrycznie wokól srodka i nie pomniejsza duzego celu, krawedzie licza sie jako trafienie (brak martwych pikseli miedzy CTA), `Rebuild` / `Clear` wymieniaja ekran, payload przezywa hit-test, dwa sasiednie pasy wybierzaja najblizszy, a prostokat pod palcem wygrywa z poszerzonym pasem sasieda.
- NOWY `tests/Alarm112.Game.UI.Tests/UiScreenLayoutTests.cs` (15 faktow): kazdy element miesci sie w 1080 x 1800, nie zachodzi na inny tappable cel, ma minimum 96 px po poszerzeniu, wiersze widgetow ida bez kolizji, chipy rol mieszcza sie w pasie dolnym i nosia id roli, trzy karty CTA raportu wypelniaja dostepna szerokosc, a tor suwaka i uchwyt sa wewnatrz karty ustawien.
- NOWY `tests/Alarm112.Game.UI.Tests/ViewportPointerMapperTests.cs` (11 metod, 13 faktow): round-trip przez te sama formule co `TryViewportRect` (`InlineData` x3), letterbox i NaN/±Inf / wartosci poza 0..1 odrzucane, punkt wyciety przez skale przejscia jest nietrafialny, `transitionScale = 0` wraca do 1, a w polowie animacji trafienia zostaja w widocznym obszarze.
- NOWY `tests/Alarm112.Game.UI.Tests/TouchSliderModelTests.cs` (18 faktow): nacisniecie nie zmienia wartosci (brak skoku glosnosci), przeciaganie zaczyna sie dopiero po progu 8 px, uchwyt trzyma siatke `VolumeStep`, wartosc jest klampowana do 0..1, `EndDrag` konczy przeciaganie, `SetValue` nie otwiera draga, a uchwyt jest trafialny cala szerokoscia minimum palca.
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` - rejestracja czterech nowych plikow testowych.

**Weryfikacja**
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` = 0 bledow / 0 ostrzezen; `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 438/438 (baza 378 plus 60 nowych faktow). `dotnet test tests/Alarm112.Api.Tests -c Release` = 474/474 bez zmian w backendzie.
- API Stride: `Stride.Input` 4.3.0.2507 ma `PointerEvents`, `PointerEventType.{Pressed,Released,Moved,Canceled}`, `Position`, `IsDown`; NIE ma `PointerStats`, dlatego stan uchwytu trzyma `TouchSliderModel.IsDragging`, a nie silnik.

**Dokumentacja**
- NOWY `docs/implementation/57_TOUCH_INPUT_AND_HIT_MAP.md` - jedna prawda o jezyku akcji, geometrii i trafieniach; lista uproszczen MVP (suwak tylko palcem, `ToggleReducedMotion` nie zapisywane miedzy sesjami, trzy karty CTA raportu, `Text()` bez fontu = hit-test bierze pelny rect, w dyzurze tappable tylko chipy rol, brak wielodotyku i gestow, DPI urzadzenia niepodpiete pod `GetMinTapSize`).
- `docs/PLAN-DOKONCZENIA-PROJEKTU.md` - NOWY punkt R1.7 z adnotacja ZROBIONE (v74, sesja 65); adnotacja R1.4 o suwakach dotykowych domknieta; szacunek pozostalosci przestawiony na R1.1-R1.7.

**Uwagi**
- Push NIE wykonany (origin/master nie ruszony). R1.7 zamkniete; R4 (mobilnosc na urzadzeniach) i R5 (prawne / reklamy) pozostaja otwarte, wdrozenie R3 na gbcom2 czeka na zgode usera. Brak fontu w renderze (`docs/ui/20`) zostaje punktem integracji: potwierdzenie trafienia jest kolorowe (`DrawSelectionFocus` `:803`), nie tekstowe.
## [v73] - 2026-11-12 - CMS encji contentu w AdminWeb: events, actions, bots i missions (R2.2 + R2.3 + R2.4)

**Backend i workflow**
- NOWY `src/Alarm112.Application/Services/ContentBundleSchemaRules.cs` - jedno zrodlo regul walidacji schematu encji: severity `Low|Medium|High|Critical`, `cooldownMs` 100..60000, `riskTolerance` 0..1, styl bota `conservative|balanced|aggressive`, duplikaty id i "co najmniej jeden" dla akcji oraz botow; dla misji wymagalne `difficulty`, co najmniej jedna rola w `recommendedRoles` i timeline posortowany rosnaco po `atSeconds`.
- NOWY `src/Alarm112.Application/Models/AdminContentBundleDefinition.cs` - opis encji (Entity, BundleKey, SourceRelativePath, IsScenario).
- Przepisany `src/Alarm112.Application/Services/AdminContentWorkflowService.cs` - generyczny workflow dla encji `scenarios|events|actions|bots|missions` (baseline per encja, Draft -> Validation -> Playtest -> Approved -> Released -> Archived, publish/rollback), scenariusze deleguja na generyki.
- `src/Alarm112.Api/Endpoints/AdminContentEndpoints.cs` - petla encji (`/api/admin/content/{entity}/workflow`, `/drafts`, `/workflow/{id}/transition|publish|rollback`) plus rejestr `GET /api/admin/content/bundles`.
- `src/Alarm112.AdminWeb/Endpoints/AdminProxyEndpoints.cs` - proxy `bundle-workflow-proxy/{entity}`, `bundle-draft-proxy/{entity}` i `.../transition/{state}|publish|rollback`.
- `src/Alarm112.Application/Services/AdminOperationsCatalogService.cs` - priorytet wersji `Released` ze store nad plikiem zrodlowym; parsowanie przez `ContentBundleSchemaRules`.
- `src/Alarm112.Api/ServiceCollectionExtensions.cs` - `IAdminOperationsCatalogService` zasila sie `IAdminContentWorkflowStore`.
- Przepisany `src/Alarm112.Application/Services/JsonContentBundleLoader.cs` - release-aware: jezeli w `IAdminContentWorkflowStore` jest wersja `Released` dla bundle, runtime wczytuje payload z CMS zamiast pliku i odswieza cache przy zmianie id wersji; plik zostaje fallbackiem gdy brak `Released`; `config/roles.json` swiadomie wyjety z hot-reload (id rol twardo w kodzie).
- `src/Alarm112.Application/Interfaces/IAdminContentWorkflowStore.cs` + implikacje `InMemoryAdminContentWorkflowStore.cs`/`PostgresAdminContentWorkflowStore.cs` - lekki `GetReleasedVersionAsync(bundleKey)` (pojedynczy indeksowany odczyt wiersza `Released`), bez sciagania wszystkich wersji na sciezce wspoldzialan.
- `src/Alarm112.Application/Services/BotDirector.cs` oraz `src/Alarm112.Application/Services/SharedActionCoordinator.cs` - usuniete trwale cache profili i `riskTolerance` (`_profiles`, `_resolvedRiskTolerances`), wiec opublikowana polityka bota wchodzi w dyzuru bez restartu procesu.
- `src/Alarm112.Api/ServiceCollectionExtensions.cs` - `IContentBundleLoader` tworzone z `sp.GetService<IAdminContentWorkflowStore>()` (leniwie, bez cyklu DI), zeby loader byl release-aware w runtime.

**UI AdminWeb**
- `src/Alarm112.AdminWeb/Templates/Dashboard.html` - selektor encji (`scenarios|events|actions|bots|missions`) i etykieta aktywnej wersji w karcie CMS (nowa opcja `Misje`).
- `src/Alarm112.AdminWeb/wwwroot/js/admin.js` - logika encjo-aware (URL draft/transition/publish/rollback per encja), zachowane ID i `window.scenarioCms*`.

**Testy**
- NOWY `tests/Alarm112.Api.Tests/AdminContentBundleWorkflowTests.cs` (7 faktow): pelny cykl encji `events`, odrzucenie zlego profilu bota, baseline dla 4 encji, odrzucenie nieznanej encji i `roles` (read-only), priorytet `Released` w katalogu operacji, pelny cykl encji `missions` oraz odrzucenie brakujacego `difficulty`, pustych rol i malejacego timeline.
- NOWY `tests/Alarm112.Api.Tests/BotPolicyHotReloadTests.cs` (4 fakty): wersja `Released` wygrywa z plikiem, republish odswieza do nowej wersji (hot-reload), brak `Released` czyta plik, a `roles.json` nigdy nie jest hot-reloadowany.
- Alarm112.Api.Tests: 474/474 (baza 463 plus 7 encji CMS plus 4 hot-reload R2.4). Build Release: 0 bledow, 0 ostrzezen.
- E2E (Playwright, lokalnie, API+AdminWeb): API 82/82 PASS; AdminWeb funkcjonalnie 57/57 - dwa faily `429 Too Many Requests` (limiter `200 req/10 s` oraz `admin-login` 30/min) to flake przeciazenia lokalnego, nie regresja: `scenario-workflow-proxy` i `scenarios-proxy` zwracaja 200 z poprawnym plikiem (workflow `Released`, 5 rozdzialow); `Alarm112.Game.UI.Tests` 378/378. Readiness R3 potwierdzona lokalnie (bez zapisu na gbcom2).

**Uwagi**
- `data/config/roles.json` celowo read-only (id rol twardo w kodzie) i swiadomie wyjety z hot-reload; polityki bota (`bot_profiles.json`) sa juz hot-reloadowane w runtime (R2.4 DONE).
- Encja `missions` mapuje sie na bundle `content/mission.showcase.master.json`; runtime misji (`src/Alarm112.Application/Services/MissionRuntimeService.cs`) czyta `full-mission-runtime.v1.json` / `mission-script.01.full.json`, nie showcase master, wiec hot-reload misji to osobny krok - pozostaje otwarte poza zakresem R2.4.
- Push NIE wykonany (origin/master nie ruszony). R2.4 (hot-reload opublikowanych polityk bota w runtime) zamkniete. Nastepny krok: commit v73 / Sesja 64 albo R3 (gbcom2, wymaga zgody); M3 (pelny dyzur sieciowy) pozostaje otwarty.

---

**Content i testy**
- `data/content/playable-runtime-map.v1.json` - przepisany na kanoniczne wezly `data/content/city-map.v1.json`: strefy `zone.central` (`district.center`, `critical`), `zone.residential.north` (`residential.cluster`, `medium`), `zone.industrial.east` (`industrial.site`, `high`); incydenty `inc.med.010` (`zone.central`, `critical`), `inc.fire.011` (`zone.industrial.east`, `high`), `inc.pol.012` (`zone.central`, `medium`). Regula: `zone.risk` = najwyzszy priorytet incydentu w strefie, brak incydentu daje `medium`; `zone.type` = `typeId` wezla mapy.
- `tests/Alarm112.Api.Tests/PlayableRuntimeMapContentTests.cs:1` - NOWY plik (127 linii, 3 fakty): `RuntimeMapContent_EveryZoneResolvesInCityMapGeometry` (kazda strefa istnieje w geometrii i bierze typ z `typeId`), `RuntimeMapContent_MirrorsRuntimeDemoPayload` (plik = lustro `/api/playable-runtime-map/demo`: `zoneId` = `nodeId`, `type` = `incidentTypeId`, `priority` = `severity`, ta sama misja i `currentZoneId`), `RuntimeMapContent_ZoneRiskMatchesHighestIncidentPriorityInZone`.
- Helpery testu: `ParseContent`, `FindSolutionRoot` (marsz w gore do `Alarm112.sln`) i tabela `PriorityRank` (`low`, `medium`, `high`, `critical`).
- Weryfikacja: filtr `PlayableRuntimeMapContent` 3/3, `dotnet test tests/Alarm112.Api.Tests -c Release` 463/463 (baza 460), `dotnet build Alarm112.sln -c Release` 0 bledow / 0 ostrzezen. Testy klienta nietkniete (378/378) - plik contentu nie jest tam czytany.

**Uwagi**
- Sprostowanie wczesniejszego zalozenia o kaskadzie contentu: `tools/content-verify.sh` sprawdza istnienie plikow i `json.loads`, a duplikaty id weryfikuje tylko dla `reference-data.*`; `tools/smoke-v15.sh:19` i `tools/smoke-v15.ps1:10` robia tylko `require_file`. Zmiana id wewnatrz pliku nie psuje zadnego narzedzia, wiec wczesniejsza obawa byla nieaktualna.
- Zaden plik w `data/art`, `data/ui`, `data/audio` i `data/reference` nie uzywal `zone.center`, `zone.mall`, `zone.west_bridge` ani `mall_block` (grep = 0 trafien).
- Fixtury prompt-packow ze starymi id pozostaja swiadomie nietkniete: `data/content/route-overlay.v1.json`, `data/content/unit-cooldowns.v1.json`, `data/content/full-mission-runtime.v1.json`. Nie sa czytane przez API - `/api/sessions/{id}/active-incidents` i `/api/sessions/{id}/route-overlay` buduja payload ze storeu sesji (`src/Alarm112.Api/Endpoints/SessionEndpoints.cs:231,285`).
- Hotspoty misji 01.04 w `data/content/mission-briefing.v1.json`, `data/content/full-mission-runtime.v1.json` i `data/content/mission-script.01.full.json:26` (`west_bridge`, `mall_block`, `hospital_corridor`, `stadium_perimeter`) to rejestr narracyjny level designu, nie geometria miasta. Decyzja: nie mapowac na `city-map.v1.json`; zasada zapisana w `docs/data/01_ENUMS_KEYS_AND_IDS.md`.
- `src/Alarm112.Application/Services/ContentValidationService.cs:1-74` nadal tylko sprawdza istnienie i parsuje JSON. Brame referencji do geometrii miasta dodamy w R2.2 razem z edytorem i publikacja contentu.
- Push NIE wykonany (origin/master nie ruszony). Nastepny krok: R2.2 event catalog lifecycle w AdminWeb (Draft -> Validation -> Playtest -> Approved -> Released -> Archived).

---

## [v71] - 2026-11-12 - Paczka exact-SHA i gotowosc wdrozenia (R3, bez zapisu na gbcom2)

**Paczka deploy**
- `artifacts/ci/deploy/centrum-alarmowe-e732eae00923.tar.gz` - 23 799 710 B, sidecar `.sha256` z SHA-256 `249c5a90706518bb8955c2f127b656c25d6f185b3fac7e8d70e349a59f0abb47`; `artifacts/ci/deploy/archive-entries.txt` = 2256 wpisow.
- `artifacts/ci/release-manifest.json:3` - `sourceRevision = e732eae00923e53d05d8e94c1542370088aced11`, `worktreeClean: true`, `releaseStatus: "HOLD"`.
- Budowa: `& 'C:\Program Files\Git\bin\bash.exe' tools/create-deployment-package.sh` -> `centrum-alarmowe-e732eae00923.tar.gz: OK`. Rozmiar 23,8 MB wobec ~12 MB starszych paczek to efekt wzrostu repo (2112 blobow / 28 663 936 B z `git ls-tree -r -l HEAD`: `Assets/Generated`, `docs/implementation/screenshots`, `assets/art/generated`), nie wada archiwum.
- Paczka jest zbudowana przed commitem v71, a commit v71 zmienia tylko `docs/`; obraz serwerowy Docker buduje z `src/`, dlatego przebudowa paczki nie jest potrzebna.

**Diagnoza produkcji (potwierdzona odczytem, bez zapisu)**
- Adres produkcyjny: `https://centrumalarmowe.gbcom.pl` (`gbcom2.pl` nie resolwuje DNS).
- `/health` = 200 `{"ok":true,"service":"Alarm112.AdminWeb","version":"v26"}`; `/game/` = 200, 370 B HTML, ekran wisi na `LADOWANIE STANOWISKA`.
- `GET /game/_framework/dotnet.js` = 200 i 50 511 B, a w tresci wskazuje `icudt_CJK.tjcz0u77k5.dat`, `icudt_EFIGS.tptq2av103.dat`, `icudt_no_CJK.lfu7j35m59.dat`; te ostatnie plus `icudt_CJK` i `icudt_EFIGS` ida z `404`.
- Wniosek: hashowane nazwy w `dotnet.js` sie zgadzaja, w obrazie v26 brakuje plikow ICU. `404 /game/_framework/blazor.boot.json` jest normalne dla .NET 10 i nie jest liczone jako blad.
- Lokalny bundle ma te pliki: `artifacts/bin/Alarm112.AdminWeb/Release/net10.0/wwwroot/game/_framework/icudt_CJK.tjcz0u77k5.dat` 956 416 B, `icudt_EFIGS.tptq2av103.dat` 550 832 B, `icudt_no_CJK.lfu7j35m59.dat` 1 107 168 B (`.gz`: 359 741 / 220 093 / 347 783 B).

**Weryfikacja lokalna**
- API `tests/api/` 82/82 przez `node .\node_modules\@playwright\test\cli.js test tests/api/ --reporter=line`; AdminWeb `tests/admin/` 52/57 w pierwszym przebiegu i 5/5 w drugim (3,8 s) - piec failow to wyczerpanie limitu `admin-login` 30/min (`src/Alarm112.AdminWeb/Program.cs:116-125`), nie regresja; lacznie 57/57 osiagalne, w tym boot `/game/` w 390x844 (`tests/e2e/tests/admin/admin-panel.spec.ts:301`) i regresja CSP.
- Kontekst E2E laduje `.env` z glownego katalogu (`tests/e2e/playwright.config.ts:6`): `ADMIN_USERNAME`, `ADMIN_PASSWORD`, `ADMIN_PORT=5081`, `API_BASE_URL`. Start AdminWeb bez tych zmiennych (serwer z `ci-admin`) dal 30 failow `Nieprawidlowa nazwa uzytkownika lub haslo` - lokalny AdminWeb musi miec kredencjaly zgodne z `.env`.
- Strazniki: `tools/test-deployment-package.sh` OK, `tools/test-deploy-update.sh` 6 PASS, `tools/test-backup-verifier.sh` 7 PASS plus `SKIP` dla bitow POSIX (do potwierdzenia na Linuksie).
- Serwisy lokalne (porty 5080 i 5081) po testach zatrzymane; `dotnet build Alarm112.sln -c Release` pozostaje 0 bledow / 0 ostrzezen.

**Dokumentacja i uwagi**
- `docs/deployment/STATUS.md:145` - sekcja `Recheck produkcji i gotowa paczka exact-SHA` plus runbook `Operacje do zatwierdzenia` (backup, scp, `sha256sum -c`, `deploy/ovh/deploy-update.sh`, smoke 390x844, `rollback.sh`).
- Zaden zapis na `gbcom2` nie zostal wykonany; R3 czeka na zgode uzytkownika. Push NIE wykonany. Nastepny krok: zgoda na wdrozenie albo R2 (CMS i liveops).
## [v70] - 2026-11-12 - VFX profilowe i spojnosc scen (R1.6)

**Nowe pliki (content + cztery warstwy bez zaleznosci od silnika)**
- data/config/vfx-motion-profiles.v1.json - 28 profili ruchowych: 28 unikalnych id z prefiksem `vfx_`, kazde z `docsRef` (9x `docs/art/08`, 11x `docs/art/26`, 8x `docs/art/30`); 10 petli i 18 one-shot; warstwy 5 background / 5 map / 13 hud / 5 overlay. `budget`: maxConcurrentEffects 6, ceiling 16, sameEffectCooldownMs 480, effectLifetimeMs 900, reducedMotionAlphaScale 0.4; `tokenDurationsMs` fast 120 / base 220 / slow 380 = lustrzane odbicie `assets/ui/design-tokens.css`.
- client-stride/Alarm112.Game/Scripts/UI/VfxMotionProfile.cs:19,27,45,52 - cztery typy danych bez logiki (`VfxLayer`, `VfxMotionProfile`, `VfxMotionBudget`, `VfxMotionProfileSet`); `:74,82` `TryGet` i `MissingCueIds`; `:111` `Load`, `:119` marsz w gore od `AppContext.BaseDirectory` do `Alarm112.sln`, `:136` parser, `:174` `ParseLayer` (nieznana warstwa = `hud`, zero wyjatkow).
- client-stride/Alarm112.Game/Scripts/UI/VisualEffectModel.cs:62,101,133,150,182,216 - zegar i budzet bez silnika: `Trigger`, `EnsureAmbient`, `ReleaseAmbient`, `SetTransitionCue`, `Advance`, `Reset`; `:224` `HasRoom` (budzet twardy, bez preempcji), `:226` `RebuildSnapshot` (sort warstwa -> id, czyli stabilna kolejnosc renderu), `:261` `ProgressFor` (alfa = peak * sin(PI * progress), peak w polowie trwania), `:234,241` galaz `ReducedMotion`; `:17` `ActiveVfx` niesie `RendererOwnsMotion`.
- client-stride/Alarm112.Game/Scripts/UI/FeedVfxRouter.cs:17-20,27,50 - jeden wpis feedu -> jeden cue wizualny, tylko dla krawedzi `isCritical`: `vfx_global_alarm`, `vfx_alert_pulse`, `vfx_risk_zone_pulse`, `vfx_inbox_ping`; poza Critical zwraca null, a `sla recovery` ma dzwiek (v62) ale nie ma flasha.
- client-stride/Alarm112.Game/Scripts/UI/SceneContinuityRules.cs:17-26,32,45,62,70 - troje praw o spojnosc menu: `ContinuityCueId` dla szesciu udokumentowanych skokow (m.in. Briefing -> ActiveShift = `vfx_mission_entry_rise`, ActiveShift -> Report = `vfx_reward_shine`), `AmbientCueIdsFor` (ekrany z tym samym tlem miasta dostaja ten sam ambient; Report i stany niewymienione sa ciche), `TransitionCueIdFor` tylko dla `RouteToSessionWipe` i `QuickPlayFlash`.

**Zmieniono (klient Windows)**
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:59-63,204-209 - pola `_vfx`, `_lastVfxState`, `_mapRect`; w `Update` model lustruje `SceneRouter.ReducedMotion`, `SetTransitionCue` bierze cue tylko gdy router animuje, potem `SyncContinuityEffects()` i `_vfx.Advance(elapsed * 1000.0)`.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:745,757,774,777 - subskrypcja `OnFeedEntry`, handler `HandleSessionFeedEntry`, `FeedVfxRouter.ResolveVfxCueId` i `_vfx.Trigger`: reakcja wizualna idzie tym samym torem co audio z v62, ale liczy sie osobno.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:838-861 - `SyncContinuityEffects` przy zmianie stanu menu: `:845-847` zwalnia ambient poprzedniego stanu, `:850-853` odpala cue spojnosci, `:856-858` uruchamia ambient nowego stanu, `:861` zapamietuje stan. To spina `docs/art/41_MAIN_MENU_TO_MISSION_VISUAL_CONTINUITY.md` (przejscie menu -> dyzur nie zaczyna sie od zera).
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:329,625,870-899 - `DrawVisualEffects()` wywolane PRZED `DrawTransition()` (`:330`), wiec wipe zostaje na wierzchu; `:872` prostokat mapy tylko w `ActiveShift`, poza nim pas 30-70 % widoku (`:896`); `:875` pomija `RendererOwnsMotion` i `Alpha <= 0`; `:882-888` staly odcien warstwy; `:892` pelny ekran dla background/hud/overlay; `:625` `_mapRect` liczony przy rysowaniu mapy runtime.
- W renderze nie ma wlasnych czasow animacji ani progow reakcji: czasy, alfa, skale i offsety ida wylacznie z profilu. Pilnuja tego `VfxMotionProfileTests.Durations_ComeFromTheDesignTokenLadder` i `ConfigTokens_MirrorDesignTokensSoTheTwoFilesCannotDrift`.
- tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj:58-61 - cztery nowe pliki `Scripts/UI` wejsciem kompilacji testow; bez tego testy nie widza modelow.

**Testy**
- tests/Alarm112.Game.UI.Tests/VfxMotionProfileTests.cs:19,26,33,43,62,72,87,98,126,134,154,166,179 - 13 faktow o pliku contentu: konfiguracja znaleziona z bin folderu testow, unikalnosc id i prefiks `vfx_`, obecosc `docsRef`, invariant petla-vs-one-shot (28/28), drabinka czasow i jej lustro w `assets/ui/design-tokens.css`, slownik warstw i fallback na `hud`, brak pliku = zbior pusty, cue transitionowe niosa tylko tozsamosc, zakresy alfa/skal/offsetow, budzet wg zasady jednego punktu skupienia oraz to, ze kazdy cue routera i spojnosci ma swoj profil.
- tests/Alarm112.Game.UI.Tests/VisualEffectModelTests.cs:43,57,70,82,96,113,125,139,148,159,169,184,196,205,218,236,250,260,277,293,307,319,334,345 - 24 fakty o czasie i budzecie: peak w polowie trwania i wlasny czas zycia, fallback do lifetime budzetu, cooldown tego samego cue, twardy limit wspolbieznosci bez kradziezy slotu, petla = dokladnie jeden cykl, odmowa dla cue nalezacych do `SceneRouter`, `EnsureAmbient` idempotentny / owijany po `periodMs` / ulepszajacy pulse / odmawiajacy one-shotow, `ReleaseAmbient` zdejmujacy tylko ambienty, slot transitionowy trzymany i zwalniany, reduced motion, sort warstwa -> id, interpolacja skal i offsetow, brak cofania zegara, `Reset`, brak configu = brak efektow oraz realny config napedzajacy cue menu i alarmu.
- tests/Alarm112.Game.UI.Tests/FeedVfxRouterTests.cs:19,23,32,44,48,56,70 - 14 faktow: krawedzie krytyczne dostaja cue, niekrytyczne zostaja wizualnie ciche, `sla recovery` bez flasha (zakaz spamu alarmowego), nieznane i puste refId nic nie rysuja, determinizm bez duplikatow, kazdy wyprodukowany cue ma profil i jest najglosniejszy na swojej warstwie.
- tests/Alarm112.Game.UI.Tests/SceneContinuityRulesTests.cs:25,39,43,51,60,67,74,85,111,161,188 - 26 faktow: szesc udokumentowanych skokow ma cue, pozostale zostaja przy czystym przejsciu routera, QuickPlay to transition owned a nie continuity cue, ambience ekranowy i celowa cisza na Report, wspoldzielony ambient miedzy ekranami z tym samym tlem miasta, tylko dwa style trzymaja transition cue, `KnownCueIds` rowne temu co reguly moga wyprodukowac, kazdy cue ma ksztalt w profilu, kazdy stan menu przechodzi przez model, cala sciezka singleplayer odpala tylko udokumentowane cue.

**Weryfikacja**
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` (ten projekt poza solution) = 0 bledow / 0 ostrzezen.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 378/378 (301 + 77 nowych, w podziale 13 + 24 + 14 + 26); `dotnet test tests/Alarm112.Api.Tests -c Release --no-build` = 460/460 (bez zmian).
- `data/config/vfx-motion-profiles.v1.json` przejrzany przez `ConvertFrom-Json`: 28 id, 28 `docsRef`, 10 petli z `periodMs` i 18 one-shot bez periodu, 0 powtorzen id, warstwy 5 / 5 / 13 / 5.
- docs/implementation/56_VFX_AND_SCENE_CONTINUITY.md (71 linii) opisuje podzial trzech warstw, osmiokrokowa sciezke efektu, budzet oraz swiadome uproszczenia.
- push NIE wykonany (origin/master nie ruszony). Otwarte: 14 cue z pliku nie ma producenta w kodzie (`vfx_location_ping`, `vfx_route_line`, `vfx_siren_flare`, `vfx_dispatch_confirm`, `vfx_action_fail`, `vfx_link_failure`, `vfx_bot_takeover`, `vfx_menu_card_hover_pulse`, `vfx_reward_claim_burst`, `vfx_badge_spark`, `vfx_weather_glow`, `vfx_cloud_drift`, `vfx_rain_streak`, `vfx_profile_frame_shimmer`) - to punkty integracji; brak sprite''ow w `fx/`, wiec render rysuje prostokaty w odcieniu warstwy. Nastepny krok: R3 (gbcom2, wymaga zgody) albo R2 (CMS i liveops); M3 (pelny dyzur sieciowy) pozostaje otwarty.

---

## [v69] - 2026-11-12 - Assety audio: deterministyczne stuby WAV dla kazdego cue (R1.5)

**Nowe pliki (narzedzie + assety)**
- tools/generate-audio-stubs.ps1:24-28 - `-Verify` (audyt katalogu, `exit 1` przy luce `:194`) i `-Force` (nadpisanie); `SourceRoot` liczony od `tools/`, wiec generator dziala z kazdego CWD.
- tools/generate-audio-stubs.ps1:42-64 - ids cue parsowane z `client-stride/Alarm112.Game/Scripts/Audio/AudioCueTable.cs` (sekcja `MusicCue` plus `new AudioCue("...")` w `SfxCueTable`), dedup z zachowaniem kolejnosci: tabela C# pozostaje jedynym zrodlem prawdy, a generator nie ma wlasnej listy.
- tools/generate-audio-stubs.ps1:66-69 - hash cue id przez SHA-256 i `BitConverter.ToUInt32` (pierwsza proba FNV-1a na `UInt64` promowala `Uint64 -band Int64` do `Double` i przepebnala przy drugim znaku); `:71-87` ksztalt dzwieku (`music_*` i `*_loop` = 1.0 s, `*_sting` = 0.6 s, reszta 0.35 s; `alarm|blackout|sla|role_lost|last_minute|critical|breach` = trojdzwiek alarmowy), `:89-117` generuje sinus z envelope 0.35 i skalem 196..784 Hz.
- tools/generate-audio-stubs.ps1:119-157 - zapis RIFF/WAVE PCM mono 16-bit 16000 Hz wraz z chunkiem `LIST/INFO/ICMT = alarm112 stub cue=<id>` i parzysta padka, czyli plik jest czytelny dla kazdego dekodera i identyczny bajtowo przy powtorce; `:159-169` `Test-StubWav`, `:179-195` raport `MISSING` / `INVALID` / `ORPHAN`, `:198` tworzenie katalogu.
- client-stride/Alarm112.Windows/Assets/Audio/ - 27 stubow (11 muzyki + 16 SFX), ~0,5 MB lacznie; dwukrotne `-Force` dawalo identyczne SHA-256, wiec assety ida do repo bez szumu w diffie.

**Zmieniono (klient Windows)**
- client-stride/Alarm112.Windows/Alarm112.Windows.csproj:22 - `<Content Include="Assets\Audio\*.wav" CopyToOutputDirectory="PreserveNewest" />`; bez tego mostek patrzy w `AppContext.BaseDirectory` (`client-stride/Alarm112.Windows/StrideAudioBridge.cs:32`) i plik by nie istnial. Po buildzie w `bin/Release/net10.0-windows7.0/Assets/Audio` lezy 27 plikow `.wav`.
- client-stride/Alarm112.Windows/StrideAudioBridge.cs:123-133 - `Game.Content.Load<Sound>` w `try/catch`: plik na dysku to nadal nie asset pack Stride, wiec brak adresu jest logowany jako `audio: file present but not in content pipeline: <url> (<ExceptionType>)` (`:130`) z `MissingAssetCount++` i powrotem bez glosu (AGENTS.md rule 7); komentarz integracyjny `:6-13` mowi teraz, ze pliki istnieja jako stuby z generatora.
- docs/implementation/50_AUDIO_BRIDGE_AND_MIX_IMPLEMENTATION.md - synchronizacja stanu: 16 id SFX zamiast stalej liczby 12 (`:20`, `:76`), podwojne strzezenie `Content.Load<Sound>` (manifest plus `try/catch`), punkty integracji o assetach i pipeline Stride przerobione pod V69, mute i glosnosc master oznaczone jako wystawione w V68; dopisane sekcje `Aktualizacja V69` i `Weryfikacja V69` (plik 80 -> 112 linii).

**Testy**
- tests/Alarm112.Game.UI.Tests/AudioAssetStubTests.cs:19,25,33,47,62,73,86 - siedem faktow: katalog istnieje, `AudioAssetManifest.MissingCueIds` zwraca puste, `ResolveExisting` oddaje `.wav` dla kazdego cue, kazdy plik to POPRAWNY RIFF/WAVE PCM mono 16-bit 16000 Hz z niepustym `data`, kazdy stub ma probeke niezerowa, kazde cue ma inne bajty (distinct SHA-256), brak plikow osieroconych i liczba plikow rowna liczbie cue.
- tests/Alarm112.Game.UI.Tests/AudioAssetStubTests.cs:99-116,134-207 - helper katalogu repo (marsz w gore od `AppContext.BaseDirectory` do `Alarm112.sln`) i wlasny parser chunkow WAV (`fmt `/`data` z padem) plus `PeakAmplitude`; test nie wymaga bibliotek audio ani silnika.

**Weryfikacja**
- `pwsh -NoProfile -File tools/generate-audio-stubs.ps1` = `Cues: 27, written: 27, skipped: 0`; `-Verify` = `Cues: 27, missing: 0, invalid: 0, orphans: 0` i `exit 0`; powtorka z `-Force` nie zmienila hashy plikow (determinizm).
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Game/Alarm112.Game.csproj -c Release` i `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` (ten projekt poza solution) = 0 bledow / 0 ostrzezen.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 301/301 (294 + 7 nowych); `dotnet test tests/Alarm112.Api.Tests -c Release --no-build` = 460/460 (bez zmian).
- push NIE wykonany (origin/master nie ruszony); R1.5 zamkniete po stronie plikow na dysku. Otwarte pozostaje: rejestracja cue w pipeline Stride (`.sda` / asset pack, wzorzec `docs/art/23`) - bez tego glos w grze nie leci, mimo ze pliki sa; licencjonowany pakiet audio podstawiamy pozniej. Nastepny krok: R1.6 (VFX i spojnosc scen) albo R3 (gbcom2, wymaga zgody).

---

## [v68] - 2026-11-12 - Panel ustawien spiety z audio: mute to master gain 0, preferencje w pliku lokalnym (R1.4)

**Nowe pliki (klient UI)**
- client-stride/Alarm112.Game/Scripts/UI/AudioSettingsModel.cs:9 - kontrakt `AudioSettingsSnapshot(Volume, Muted)`; `:17,18` stale `DefaultVolume` 1.0 i `VolumeStep` 0.1; `:22,24` `Muted` i `Volume`; `:27` `EffectiveGain`, czyli mute = 0.0 bez osobnych progow w renderze; `:29` `VolumePercent`; `:31` `SetVolume` z `Math.Clamp` 0..1; `:36` `StepVolume`; `:41` `ToggleMute` niewalujacy objetosci; `:46` `Apply`; `:52` `Snapshot`; `:54,59` etykiety PL bez diakrytykow (`AUDIO: WYCISZONE`, `AUDIO: GLOSNOSC <n>%`, `MUTE: WLACZONY` / `MUTE: WYLACZONY`).
- client-stride/Alarm112.Game/Scripts/Session/ClientSettingsStore.cs:11 - preferencje miedzy sesjami: stale katalogu i pliku `:13,14` (`centrumalarmowe/client-settings.json`), `SchemaVersion` 1 `:16`, opcje JSON `:17,18`, `FilePath` `:25`, `DefaultFilePath` w `LocalApplicationData` `:66`, `SettingsFile(Version, Volume, Muted)` `:74`.
- client-stride/Alarm112.Game/Scripts/Session/ClientSettingsStore.cs:27,46,64 - `Load` fail-open (brak pliku, zla `Version`, `IOException` / `UnauthorizedAccessException` / `JsonException` = `DefaultSnapshot` `:64`), `Save` tworzy katalog i zwraca `false` zamiast rzucac; `Volume` klampowany przy odczycie i zapisie.

**Zmieniono (klient UI)**
- client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs:258-279 - `AudioSettings` `:262`, `ToggleMute` `:264`, `AdjustVolume` `:270`, `ApplyAudioPreferences` `:276`; status overlayu idzie przez `StatusText`, a gate klawiszy zostaje w renderze (`MenuOverlay.Settings`), wiec flow nie zna miksera.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:48,106-109 - `ClientSettingsStore` w renderze: `LoadContent` wczytuje preferencje, naklada je na flow i pcha `EffectiveGain` do `AudioMixController.SetMasterGain` (`client-stride/Alarm112.Game/Scripts/Audio/AudioMixController.cs:103`), czyli mute to master gain 0 zgodnie z `docs/audio/47`.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:131,136,141,767-771 - trzy nowe klauzule tylko w overlayu ustawien: `M` = mute, `LEWO` i `PRAWO` = krok objetosci; kazda wywoluje `PushAudioSettings`, ktora aktualizuje mikser i zapisuje plik; panel `:793,794` pokazuje `GLOSNOSC <n>%`, `MUTE: ...` i skrot klawiszy.

**Testy**
- tests/Alarm112.Game.UI.Tests/AudioSettingsOverlayTests.cs:15,30,44,58,75,88,104 - siedem faktow o intencji: mute daje `EffectiveGain` 0 i `MasterGain` 0 w mikserze, unmute przywraca objetosc, clamp 0..1, krok 0.1 z granicami, statusy `AUDIO: ...`, wczytana preferencja `muted=true` nie kasuje objetosci, etykiety bez diakrytykow.
- tests/Alarm112.Game.UI.Tests/AudioSettingsOverlayTests.cs:115,134,156,173,197 - piec faktow o pliku: round-trip objetosci i mute, tworzenie katalogu i nazwa pliku, brak pliku = default, uszkodzony JSON oraz nieznana `Version` = default, zapis w zla sciezke = `false` bez wyjatkow i odczyt fail-open.
- tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj:56,57 - jawne `<Compile Include>` dla `AudioSettingsModel.cs` i `ClientSettingsStore.cs`, bo projekt testowy nie globuje katalogu klienta.

**Weryfikacja**
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Game/Alarm112.Game.csproj -c Release` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` = 0 bledow / 0 ostrzezen (ten projekt nie jest w `Alarm112.sln`, budowany osobno).
- `dotnet test tests/Alarm112.Api.Tests -c Release` = 460/460 (bez zmian); `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 294/294 (282 + 12 nowych).
- Naprawione po drodze: `savedAudio.EffectiveGain` nie istnieje w kontrakcie `AudioSettingsSnapshot` (blad `CS1061`); gain jest brany z `flow.AudioSettings` po `ApplyAudioPreferences`.
- push NIE wykonany (origin/master nie ruszony); R1.4 zamkniete. Redukcja animacji i jakosc obrazu w panelu zostaja bez implementacji. Nastepny krok: R1.5 (katalog `client-stride/Alarm112.Windows/Assets/Audio` nie istnieje, `client-stride/Alarm112.Game/Scripts/Audio/AudioAssetManifest.cs:97` `MissingCueIds` raportuje wszystkie cue).

---


## [v67] - 2026-11-12 - Prezentacja mapy runtime w kliencie Stride: piny i trasy z drutu, zero drugiego ukladu wspolrzednych (R1.1 krok 2)

**Zmieniono (serwer/content)**
- src/Alarm112.Application/Services/PlayableRuntimeService.cs:29,31-33 - konstruktor przyjmuje opcjonalna zaleznosc `ICityMapService? cityMap = null`; DI w `src/Alarm112.Api/ServiceCollectionExtensions.cs:102` rejestruje `ICityMapService` przed `:116 AddSingleton<IPlayableRuntimeService, PlayableRuntimeService>()`, wiec demo kotwiczy sie na prawdziwej geometrii miasta.
- src/Alarm112.Application/Services/PlayableRuntimeService.cs:36-40 - `GetPlayableRuntimeMapAsync` najpierw prosi o kotwice, a liczba encji demo jest `Math.Min(DemoSlotCatalog.Length, anchors.Count)`, czyli trzy sloty (`:19 DemoSlotCatalog`) tylko gdy mapa je daje.
- src/Alarm112.Application/Services/PlayableRuntimeService.cs:75-111 - NOWE `ResolveAnchorsAsync`: kotwica to realne polaczenie `station.* -> zone.*` z `map.Connections` (`:86-91`, dedup stacji `:88`), MVP fallback `:99-108` paruje stacje i strefy po koleji, a brak serwisu mapy (`:77-78`) daje payload bez encji - serwer nie wymysla identyfikatorow wezlow.

**Zmieniono (klient UI)**
- client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs:184,211 - NOWE `GetCityMapAsync` (GET `/api/city-map`) i `GetRuntimeMapAsync(string? missionId)` (GET `/api/playable-runtime-map/demo?missionId=`) w tym samym wzorcu co `GetRoundStateAsync`: `_http` z timeoutem 8 s, `_pullJson`, `OperationCanceledException` idzie w gore, kazny inny blad to `Log.Warning` i `null`.
- client-stride/Alarm112.Game/Scripts/UI/RuntimeMapPresentation.cs:10,21,37 - NOWY helper engine-free: `MapMarkerView`, `MapRouteView`, `RuntimeMapPresentation`; `:39-40` stale `MarkerIncident` / `MarkerUnit`, `:48,50,53` `Markers` / `Routes` / `UnresolvedEntityIds`, `:55,57,61` `HasGeometry` / `HasRuntime` / `CurrentZoneIsResolved`, `:64` `SetGeometry` i `:77` `SetRuntime` przebudowuja oba zbiory, wiec kolejosc docierania payloadow nie ma znaczenia.
- client-stride/Alarm112.Game/Scripts/UI/RuntimeMapPresentation.cs:84,97,165,246 - `TryGetNode`, `TryProject` (wspolrzedne 0..1 razy wymiary panelu), `Rebuild` odrzuca encje wskazujace na nieznany wezel i notuje je w `UnresolvedEntityIds` (`:246`), etykiety PL bez diakrytykow `:110-163`, a nieznany key to fallback uppercase z `.` i `-` zastapionym `_`.
- client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:51,66,69,148,257-269 - pole i wlasnosc `RuntimeMap`, `RuntimeMissionId` jako punkt integracji flow misji (`null` = demo serwera), wywolanie `PullRuntimeMapAsync` w petli `Execute()` `:148`; geometria pobierana raz i ponawiana az do `HasGeometry`, encje odswiezane w kazdym oknie polla. Martwe `MapX` / `MapY` incydentu zastapione `Zone` (`:407`), ktora serwer realnie wysyla.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:387-434,425,436,588 - trzy zamaloowane prostokaty pinow zastapione `DrawRuntimeMap` (geometria, trasy, piny), `MarkerColor` (incydent critical czerwony, jednostka bot-AI niebieska) i `FillLine` (kreska z `Fill`-y, stub bez assetu VFX); brak geometrii = komunikat `CZEKAM NA GEOMETRIE MIASTA Z SERWERA`, follow-up `pelna prezentacja runtime` usuniety, `// TODO (docs/art/23)` przeniesiony za wywolanie.

**Testy**
- tests/Alarm112.Api.Tests/PlayableRuntimeMapCoherenceTests.cs:15,47 - NOWE dwa fakty: `RuntimeMapDemo_AnchorsEveryEntityToCityMapGeometry` rowna kazdy `nodeId`, `currentNodeId` i kazdy koniec trasy z wezlami `/api/city-map`; `RuntimeMapServiceWithoutCityMap_EmitsNoInventedNodes` dowodzi, ze serwis bez mapy zwraca zero encji.
- tests/Alarm112.Game.UI.Tests/RuntimeMapPresentationTests.cs:13,34,58,75,97,117,136,148,164,180,197 - jedenaście nowych fakto w: piny tylko ze znanych wezlow, trasa z nieznanym koncem odrzucona i odnotowana, brak geometrii = zero encji i same unresolvedy, `SetRuntime(null)` czysci encje i zostawia geometrie, kolejnosc setow bez znaczenia, wymiana geometrii odrzuca stare wezly, nieznany `CurrentZoneId` raportowany bez wymyslania, `TryProject` skaluje do panelu, bot-AI jako piny critical z badge `AI`, etykiety PL, fallback etykiet.
- tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj:24,55 - `ProjectReference` do `src/Alarm112.Contracts/Alarm112.Contracts.csproj` i jawny `<Compile Include>` dla `RuntimeMapPresentation.cs`, bo projekt testowy nie globuje katalogu klienta.

**Weryfikacja**
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Game/Alarm112.Game.csproj -c Release` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` = 0 bledow / 0 ostrzezen (ten projekt nie jest w `Alarm112.sln`, budowany osobno).
- `dotnet test tests/Alarm112.Api.Tests -c Release` = 460/460 (458 + 2 nowe); `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 282/282 (271 + 11 nowych).
- push NIE wykonany (origin/master nie ruszony); R1.1 zamkniete krokami 1/2 (v66) i 2/2 (v67).

---


## [v66] - 2026-11-12 - Geometria mapy miasta z content bundle: serwer bez drugiego ukladu wspolrzednych (R1.1 krok 1)

**Zmieniono (serwer/content)**
- src/Alarm112.Application/Services/CityMapService.cs:11,13-18 - NOWE stale `CityMapContentFile = "city-map.v1.json"`, opcjonalna zaleznosc `IContentBundleLoader? _contentLoader` (`CityMapService(IContentBundleLoader? contentLoader = null)`) i cache `CityMapDto? _cachedMap`; DI w `src/Alarm112.Api/ServiceCollectionExtensions.cs:24` rejestruje loader przed `:102 AddSingleton<ICityMapService, CityMapService>()`, wiec API czyta content.
- src/Alarm112.Application/Services/CityMapService.cs:21-42 - `GetCityMapAsync` jest `async`: geometry bierze z `data/content/city-map.v1.json`, a `IOException` / `InvalidOperationException` / `JsonException` (brak albo uszkodzony content) nie wylacza mapy - zostaje lustro MVP; wynik trafia do cache (`:41`).
- src/Alarm112.Application/Services/CityMapService.cs:47-87 - NOWE `ToCityMapDto`: wspolrzedne `x` / `y` ida wylacznie z pliku, wezel bez `nodeId` jest pomijany, polaczenie wskazujace na nieznany wezel jest odrzucane (`:72`), brak `connectionId` = `c<n>`, brak `typeId` polaczenia = `road.primary`, brak `labelKey` = `nodeId`, puste `cityId` / `presetId` = `city.nowogrod` / `map.v1.quickplay`.
- src/Alarm112.Application/Services/CityMapService.cs:89-118 - `FallbackCityMap` to swiadome lustro pliku (szesc wezlow, piec polaczen) dla MVP bez content bundle; prywatne rekordy `CityMapDocument` / `CityMapNodeFile` / `CityMapConnectionFile` bez publicznego DTO contentu.
- `data/content/city-map.v1.json`, `src/Alarm112.Contracts/CityMapDto.cs` i kontrakt `GET /api/city-map` w `src/Alarm112.Api/Endpoints/ContentEndpoints.cs:31` bez zmian - klient nie widzi roznicy; `GetTimelineAsync` i `DispatchAsync` bez zmian.

**Testy (tests/Alarm112.Api.Tests)**
- tests/Alarm112.Api.Tests/CityMapContentTests.cs:16,36 - NOWE dwa fakty: `CityMapEndpoint_ServesGeometryFromContentBundle` rowna odpowiedz `/api/city-map` z plikiem (cityId, presetId, liczba wezlow, `typeId` i wspolrzedne kazdego wezla, pary `fromNodeId` / `toNodeId` polaczen), `CityMapServiceWithoutLoader_MirrorsContentBundle` pilnuje, iz `FallbackCityMap` jest lustrzem pliku.
- tests/Alarm112.Api.Tests/CityMapContentTests.cs:50,63,68,80,90 - helpery `AssertWireNodesMatchFile` / `AssertWireConnectionsMatchFile` / `AssertTypedNodesMatchFile` / `AssertTypedConnectionsMatchFile` / `EndpointsOf` oraz `FindSolutionRoot` (`:107`) w wzorcu `CityPressurePolicyTests`; plik contentu czytany jawnie, bez globowania katalogu klienta.
- `tests/Alarm112.Api.Tests/Alarm112ApiFactory.cs` bez zmian: `ContentBundles:DataRoot` wskazuje na `data/` repo, wiec endpoint w tescie realnie czyta `data/content/city-map.v1.json`.

**Weryfikacja**
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen (poprawka po first patchu: stale i rekord o tej samej nazwie `CityMapContentFile` dawaly blad `CS0102`, rekord przemianowany na `CityMapDocument`).
- `dotnet test tests/Alarm112.Api.Tests -c Release` = 458/458 (456 + 2 nowe); `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 271/271 (bez zmian, klient Stride nie ruszony).
- push NIE wykonany (origin/master nie ruszony); R1.1 krok 2 (prezentacja `PlayableRuntimeMapDto` w kliencie) pozostaje do dowiezienia w v67.

---


## [v65] - 2026-11-12 - Jedno zrodlo prezentacji cisnienia miasta w kliencie: band z drutu, zero progow w renderze (R1.2)

**Zmieniono (klient UI)**
- client-stride/Alarm112.Game/Scripts/UI/CityPressurePresentation.cs:8-33 - NOWY statyczny helper prezentacji cisnienia: `:10-13` stale bandow (`pressure.stable` / `pressure.elevated` / `pressure.critical` / `pressure.collapse_risk`), `:16` `Clamp` (0..100), `:19-20` `Normalize` (pusty band = stable, nieznany band zostaje w polu), `:23-29` `Label` (`PODWYZSZONE` / `KRYTYCZNE` / `KRYSYS` / `STABILNE`) i `:32-33` `Badge` ("MIASTO: <kwalifikator> <wartosc>%"). Komentarz pliku: autorytet progow ma serwer (`src/Alarm112.Application/Services/CityPressurePolicy.cs`), a sciezka audio (`AdaptiveMusicDirector`, progi 20/45/70) pozostaje osobna.
- client-stride/Alarm112.Game/Scripts/UI/LiveRouteRenderer.cs:112 - usuniete stale `CityPressureCritical = 80` i drugi prog `>= 50` w badge; `:126` NOWE `CityPressureBand`; `:154` `CityPressureBadge` liczy kwalifikator z bandu; `:201` `SetCityPressure(int pressure, string? band = null)` (opcjonalny band = stara sygnatura wywolan integracyjnych).
- client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:31,33,35,69,70 - `CityPressureBand`, `CityPressureLabel`, `CityPressureText` i `SetCityPressure` deleguja do `CityPressurePresentation`; model HUD nie ma wlasnych mappingow ani clampa.

**Testy (tests/Alarm112.Game.UI.Tests)**
- tests/Alarm112.Game.UI.Tests/CityPressurePresentationTests.cs:7,16,26,34,47,58 - NOWE szesc fakto w: mapa band -> etykieta PL, nieobecny / nieznany band (etykieta `STABILNE`, wartosc z drutu zostaje), clamp wartosci w `Badge`, badge `LiveRouteRenderer` slucha bandu a nie wartosci (`49` + `pressure.collapse_risk` = `MIASTO: KRYSYS 49%`, `95` + `pressure.stable` = `MIASTO: STABILNE 95%`), brak bandu = stable, identyczny badge w `ShiftHudModel` i `LiveRouteRenderer`.
- tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj:49 - helper dolaczony jawnym `<Compile Include>`, bo projekt testowy globuje tylko swoj katalog.
- tests/Alarm112.Game.UI.Tests/AudioClientWiringTests.cs i tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs bez zmian: dawne wywolania `SetCityPressure(int)` nadal sie kompiluja, a muzyka adaptacyjna swiadomie liczy progi 20/45/70 osobno.

**Weryfikacja**
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Game/Alarm112.Game.csproj -c Release` = 0 bledow / 0 ostrzezen (solution nie obejmuje projektow Stride, CI buduje `client-stride/Alarm112.Windows/Alarm112.Windows.csproj`).
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 271/271 (265 + 6 nowych); `dotnet test tests/Alarm112.Api.Tests -c Release` = 456/456 (bez zmian).
- push NIE wykonany (origin/master nie ruszony); wdrozenie na gbcom2 odlozone do R3.

---

## [v64] - 2026-11-12 - Progi bandu cisnienia miasta z content bundle: stale 25/50/80 wyszly z kodu (R1.3)

**Zmieniono (application / content)**
- src/Alarm112.Application/Services/CityPressurePolicy.cs:41 - NOWY model wiersza `CityPressureBandRow(string Id, int Min, int Max)`, dokladnie format `data/content/city-pressure-runtime.v1.json`.
- src/Alarm112.Application/Services/CityPressurePolicy.cs:51-107 - NOWY `CityPressureBandThresholds(ElevatedAt = 25, CriticalAt = 50, CollapseAt = 80)`: `MaxPressure = 100`, `Sanitize()` (clamp 1..100, progi nierosnace = defaulty MVP) i `CityPressurePolicy.cs:70` `FromBands(...)` (case-insensitive `elevated` / `critical` / `collapse_risk`, brak wiersza = default dla tego bandu). Fail-safe zgodny z AGENTS.md: brak lub uszkodzony content nie zatrzymuje gry.
- src/Alarm112.Application/Services/CityPressurePolicy.cs:118 - usuniete stale `ElevatedAt = 25`, `CriticalAt = 50`, `CollapseAt = 80`; serwer nie ma juz wlasnych progow HUDa.
- src/Alarm112.Application/Services/CityPressurePolicy.cs:209 - `BandKey(int pressure, CityPressureBandThresholds? thresholds = null)`: clamp cisnienia 0..100, progi z parametru, `null` = defaulty bedace lustrzem contentu.
- src/Alarm112.Application/Services/RoundRuntimeService.cs:28,131 - pole `_resolvedBandThresholds` i wywolanie `ResolveBandThresholdsAsync` przed zlozeniem payloadu; `CityPressurePolicy.BandKey(cityPressure, bandThresholds)`.
- src/Alarm112.Application/Services/RoundRuntimeService.cs:213-238 - `ResolveBandThresholdsAsync` (cache per serwis) czyta `IContentBundleLoader.LoadContentAsync<CityPressureRuntimeFile>("city-pressure-runtime.v1.json")`; `IOException` / `InvalidOperationException` / `JsonException` = defaulty MVP. `RoundRuntimeService.cs:238` rekord `CityPressureRuntimeFile(IReadOnlyList<CityPressureBandRow>? Bands)`.
- Band w drucie (`RoundWireModel.CityPressureBand`) liczony z progow contentu; klient nadal tylko prezentuje, bez drugiej definicji progow.

**Testy (tests/Alarm112.Api.Tests)**
- tests/Alarm112.Api.Tests/CityPressurePolicyTests.cs:206 - `BandThresholds_MatchCityPressureRuntimeContent` przerobiony: sklada progi `CityPressureBandThresholds.FromBands` z pliku i dla kazdego cisnienia 0..100 porownuje band z tabela `bands` contentu.
- tests/Alarm112.Api.Tests/CityPressurePolicyTests.cs:233,252,271,293 - NOWE: `BandThresholds_CodeDefaultsMirrorContentBundle` (defaulty kodu = lustro contentu), `BandThresholds_LiveopsContentMovesBandBorders` (liveops 40/60/90 przesuwa granice bandow), `BandThresholds_PartialOrBrokenContentFallsBackToMvpDefaults` (czesciowy, nierosnacy i null content), `BandKey_ClampsPressureOutsideZeroHundred`.
- tests/Alarm112.Api.Tests/RoundRuntimeServiceTests.cs:368 - NOWY `GetRoundStateAsync_TakesBandThresholdsFromContentBundle`: temp `dataRoot` z progami 10/20/30, to samo cisnienie 25 zwraca `pressure.critical` zamiast `pressure.elevated`; sprzatanie w `finally`.

**Weryfikacja**
- `dotnet build Alarm112.sln -c Release` = 0 bledow / 0 ostrzezen.
- `dotnet test tests/Alarm112.Api.Tests -c Release` = 456/456 (451 + 5 nowych); `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 265/265.
- push NIE wykonany (origin/master nie ruszony); wdrozenie na gbcom2 odlozone do R3.


## [v63] - 2026-11-12 - Higiena repozytorium: 19 commitow warstwami, odsledzenie sekretow, gate CI testow klienta

**Zmieniono (DevOps / higiena repozytorium)**
- .gitignore:51,55,58,59 - wzorce publish/, *.tmp_* i codex-start.ps1; katalog publish/ (65 575 577 B) wyszedl z indeksu, pliki zostaly na dysku.
- git rm --cached dla Dane serwera.txt i reklamakey.txt - dokumenty przestaly byc sledzone; historia Gita NIE byla przepisywana (filter-repo/BFG/force-push nieuzYTE), rotacja sekretow = decyzja wlasciciela.
- usuniete smieci 182 i .tmp_v53_method.txt; docs/archive/zakoncz.md przeniesiony z roota do docs/archive/.
- .github/workflows/ci.yml:84 - nowy krok Run client model tests: dotnet test tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj --no-build -c Release z raportem trx do ./artifacts/ci/client-model-tests; gate CI pilnuje testow modelu klienta.
- Alarm112.sln:22 - projekt tests/Alarm112.Game.UI.Tests wlaczony do solution, dzieki czemu --no-build w CI dziala po jednym buildzie.
- 19 commitow warstwami: contracts, application, infrastructure, api, adminweb, content, assety, art, klient Session/Network, klient UI, klient Audio, assety PNG klienta, Web csproj, testy backend, solution i testy UI, e2e login, CI, dokumentacja - zgodne z AGENTS.md zasada 3 (brak mieszania warstw).
- docs/PLAN-DOKONCZENIA-PROJEKTU.md:20-28 - sekcja R0 oznaczona jako zamknieta 2026-11-12 wraz z pozostalosciami (rotacja sekretow, fizyczne usuniecie plikow, decyzja o historii, archiwizacja reszty dokumentow roota).

**Weryfikacja**
- dotnet build Alarm112.sln -c Release = 0 warningow / 0 bledow.
- dotnet test tests/Alarm112.Api.Tests -c Release = 451/451; dotnet test tests/Alarm112.Game.UI.Tests -c Release = 265/265.
- git status --porcelain pusty poza docs/archive/; push NIE wykonany (origin/master nie ruszony), wdrozenie gbcom2 odlozone do R3.

## [v62] - 2026-11-12 - Alarm SLA slyszalny: router zdarzen feedu, sciana glosowa SFX i cztery nowe cue id

**Zmieniono (klient / audio alarmow ze zdarzen dyzuru)**
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:45,638-639 - pole `_feedAudioBound` i podpianie `session.Objectives.OnFeedEntry += HandleSessionFeedEntry` w `BindSessionRound()`; sluchacz jest podpinany dokladnie raz przy kazdym powiazaniu sesji rundy.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:649-661 - `HandleSessionFeedEntry(EventFeedEntry entry)`: guard `_music is null || entry is null`, nastepnie `FeedAudioRouter.ResolveSfxKey(entry.RefId, entry.Priority == ObjectivePriority.Critical)` i `_music.Trigger(key)` gdy klucz nie jest null. Audio nie skanuje stanu incydentow - reaguje wylacznie na wpis juz wypchniety do feedu.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:178-181 - `UnloadContent()` odpina sluchacza wylacznie gdy podpienie bylo wykonane (`_feedAudioBound`), brak wycieku handlerow miedzy scenami.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:170 - `_music?.Advance(elapsed * 1000.0)` w `Update` przed `_bridge?.Advance`, wiec budzet polifonii ma aktualny zegar: cooldowny i zywotnosc glosow licza sie w czasie gry.
- client-stride/Alarm112.Game/Scripts/Audio/AudioCoordinator.cs:13-23,28,42,51-64,68 - konstruktor `(IAudioBridge bridge, SfxVoiceBudget? budget = null)`, pola `_budget` i `_clockMs`, wlasciwosci `VoiceBudget` i `DroppedCueCount`, nowe `Advance(double elapsedMs)`; `Trigger` przechodzi przez bramke `_budget.Allow(cue, _clockMs)` przed `_bridge.PlaySfx(cue)`; `StopAll()` resetuje budzet.
- client-stride/Alarm112.Game/Scripts/Audio/AudioCueTable.cs:40-43,59-62 - stale `SlaDeadlineMissed` / `SlaBreach` / `SlaRecovered` / `SharedActionRequest` i cztery wpisy tabeli: `sfx_sla_deadline_missed` i `sfx_sla_breach` jako `Alert` + `CriticalAlert` + `Vibrate: true`, `sfx_sla_recovered` jako `Sfx` + `DispatchConfirm`, `sfx_shared_action_request` jako `Alert` + `DispatchConfirm`.

**Nowe (klient / router feedu i sciana glosowa SFX)**
- client-stride/Alarm112.Game/Scripts/Audio/FeedAudioRouter.cs - NOWY: `FeedRefId` sloci feedu (`incident-sla`, `incident-sla-breach`, `city-pressure`, `shared-actions`) i czysty `ResolveSfxKey(refId, isCritical)`; `incident-sla-breach` + Critical => `incident.sla.breach`, `incident-sla` + Critical => `incident.sla.deadline_missed`, ponizej Critical => `incident.sla.recovered`, `city-pressure` + Critical => `system.load.rise`, `shared-actions` + Critical => `shared.action.request`, refId obcy lub pusty => null (brak zgadywania po tekscie komunikatu).
- client-stride/Alarm112.Game/Scripts/Audio/SfxVoiceBudget.cs - NOWY: pula 6 glosow SFX, cooldown tego samego cue 900 ms, zywotnosc glosu 700 ms, sufit 16 glosow; `Allow(AudioCue, nowMs)` puszca `MusicLoop` i cue null bez bramki, odrzuca spam tego samego cue i pelna pule; `TryPreemptWeakest` zwalnia wylacznie najslabszy cue (najwyzej wartosciowy `MixPriority`) gdy nowy jest bezwzglednie wyzszy; liczniki `ActiveVoiceCount` / `DroppedVoiceCount` / `PreemptedVoiceCount`; sanityzacja knobow (0 -> 1, powyzej 16 -> 16, ujemne -> 0).
- Backend, drut i gradacja bez zmian: autorytet naruszenia pozostaje w `src/Alarm112.Application/Services/IncidentSlaPolicy.cs` i `src/Alarm112.Application/Services/SessionReportGrader.cs`, a alarm audio jest tylko prezentacja wpisu feedu z v60.

**Testy**
- tests/Alarm112.Game.UI.Tests/SlaAlertAudioTests.cs - NOWY, 22 fakty: router (5: breach, krawedzie `incident-sla`, krawedz Critical cisnienia, request vs ACK shared actions, refId obcy/pusty), tabela cue (3: alarmy krytyczne z wibracja, `SlaRecovered` jako miekki confirm, shared action w drugim slocie stacku), sciezka end-to-end feedu do alarmu (4: deadline, breach raz na przyrost licznika, powrot w termin jako miekki cue, spokojna runda bez SFX), budzet polifonii (7), sanityzacja knobow (1), licznik odrzucec koordynatora (1), manifest assetow jako luka (1).
- tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj - dwa nowe wpisy `Compile` dla `FeedAudioRouter.cs` i `SfxVoiceBudget.cs`.
- Baza po v62: UI.Tests 243 -> 265/265, Api.Tests bez zmian 451/451 (backend nie byl ruszany).

**Weryfikacja**
- `dotnet test tests/Alarm112.Game.UI.Tests` = 265/265; `dotnet test tests/Alarm112.Api.Tests` = 451/451; `dotnet build Alarm112.sln -c Debug` i `dotnet build client-stride/Alarm112.Windows -c Release` = 0 bledow / 0 ostrzezen; kontrola mojibake (`rg`) czysta.
- Dokumentacja: NOWY `docs/implementation/55_SLA_FEED_AUDIO.md` (autorytet feedu, mapaowanie refId -> SFX, sciana glosowa, testy, follow-upy); `docs/audio/02_SFX_EVENT_MATRIX.md` (alarm naruszenia SLA w grupie Krytyczne, powrot w termin i wezwanie shared action w grupie Informacyjne); `docs/audio/03_ADAPTIVE_MUSIC_AND_MIX_STATES.md` (sekcja Alarmy i polifonia: priorytety 1 i 2, zrodlo zdarzen = feed, parametry puli).

---

## [v61] - 2026-11-12 - SLA w raporcie klienta: prog kary i gwiazdki po stronie klienta, wiersze SLA w panelu raportu

**Zmieniono (klient / progi balansu i ocena rundy)**
- client-stride/Alarm112.Game/Scripts/Session/RoundBalanceRules.cs:14 - `RoundBalanceThresholds(..., int SlaPenalty = 40, int MaxBreachesTwoStars = 2)` jako ostatnie argumenty z defaultem, wiec dotychczasowe wywolania szescioargumentowe i rownosc progow w testach nie pekaja.
- client-stride/Alarm112.Game/Scripts/Session/RoundBalanceRules.cs:26-29,76-78,136 - stale `DefaultSlaPenalty` 40, `DefaultMaxBreachesTwoStars` 2, `SlaPenaltyCeiling` 200, `MaxBreachesTwoStarsCeiling` 10; parser czyta `slaPenalty` i `slaMaxBreachesTwoStars` z `data/config/round_grading.json:14-15` przez `Clamped(..., 0, ceiling)` (ten sam plik co serwer z v60); `IsCoherent` doklada `SlaPenalty >= 0 && MaxBreachesTwoStars >= 0`.
- client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs:59 - `GradingInputs(..., int ReadinessBonus, int SlaBreaches = 0)` jako ostatnie pole, bez zmian w dotychczasowych konstruktorach.
- client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs:89,92,104,120,132-136 - `SlaBreaches` (clamp < 0 -> 0, zero w `Start`) i `SlaPenalty` jako iloczyn naruszen x prog kary; `Finish()` przejmuje licznik z wejsc, nowy `FinishWithServerGrade(grade, slaBreaches)` dla sciezki raportu serwera.
- client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs:233-235,247-248 - bramka gwiazdek zgodna z serwerem: trzy gwiazdki wymagaja zerowa liczba naruszen, dwie gwiazdki mieszcza sie w `MaxBreachesTwoStars`, powyzej progu jedna gwiazdka; `ComputeSlaPenalty` sluzy WYLACZNIE do wyswietlenia tej samej kary, ktora odejmowal serwer (client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs:247-248) - brak podwojnego odejmowania, autorytet wyniku zostaje w `src/Alarm112.Application/Services/SessionReportGrader.cs:101-108`.
- client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:46-47,266 - `RoundReportWire(..., int SlaBreaches = 0)` i `ApplyReport` -> `FinishWithServerGrade(grade, report.SlaBreaches)`, wiec licznik z raportu dociera do oceny prezentowanej w UI.
- client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:201,206,209 - `ApplyReport` buduje wire z wartoscia metryki `metric.incidents.sla_breaches`; stala `SlaBreachesMetricId` i helper `ReportMetricValue` (foreach bez LINQ) - brak metryki lub zle sparowana wartosc = 0, starszy payload nie wywola bledu.

**Zmieniono (klient / wiersze raportu i render Stride)**
- client-stride/Alarm112.Game/Scripts/UI/RoundReportModel.cs:23,50,64,99-117,119 - `MetricLines` jako `IReadOnlyList<string>` (uzupelniane w `Build`, czyszczone w `Reset`); `SlaLines` daje `SLA: 0 naruszen - pelne punkty` przy zerze, a inaczej `SLA: N <odmiana> (-X pkt)` plus wiersz limitu `Limit SLA L zachowany - max 2 gwiazdki` / `Limit SLA L przekroczony - 1 gwiazdka`; `BreachWord` odmienia liczebnik (1 naruszenie, 2-4 naruszenia, 5+ naruszen, wyjatki 12-14).
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:570-588 - panel raportu `Panel(56f, 700f, 968f, 420f, ColPanel)` renderuje `report.MetricLines` od `y = 790f` (font 34, krok 44), pozniej `Advice` w `lineY + 6f` i `FailureLines` od `lineY + 60f` z guardem `if (hintY > 1056f) break;`, zeby wiersze nie wyszly za dol panelu w rozdzielczosci 1080x1920.
- Styl tekstow UI pozostal bez diakrytykow (por. `Powtorz misje`) - swiadomie, dla renderu Stride i czytelnych diffow.

**Testy**
- tests/Alarm112.Game.UI.Tests/RoundBalanceRulesTests.cs +3 fakty: parsowanie `slaPenalty` i `slaMaxBreachesTwoStars`, klamp powyzej sufitu i ujemnej wartosci, defaulty przy braku pol w JSON.
- tests/Alarm112.Game.UI.Tests/RoundFlowModelTests.cs +4 fakty: trzy gwiazdki tylko przy zerze naruszen, dwie gwiazdki w progu tolerancji i jedna gwiazdka powyzniej, kara punktow slucha knoba (`SlaPenalty = 50` => 150 pkt, ujemny licznik => 0), licznik i jego zera w `Finish` / `Start` / `FinishWithServerGrade`.
- tests/Alarm112.Game.UI.Tests/RoundReportModelTests.cs +4 fakty: wiersz kary i wiersz limitu przy naruszeniach, jeden czysty wiersz przy zerze, odmiana `BreachWord`, reset `MetricLines` w `Reset`.
- tests/Alarm112.Game.UI.Tests/RoundWireBridgeTests.cs +1 fakt: `ApplyReport` z `SlaBreaches: 4` przenosi licznik do oceny (`SlaBreaches = 4`, `SlaPenalty = 160`).
- Baza po v61: UI.Tests 231 -> 243/243, Api.Tests bez zmian 451/451 (backend nie byl ruszany).

**Weryfikacja**
- `dotnet test tests/Alarm112.Game.UI.Tests` = 243/243; `dotnet test tests/Alarm112.Api.Tests` = 451/451; `dotnet build Alarm112.sln -c Debug` i `dotnet build client-stride/Alarm112.Windows -c Release` = 0 bledow / 0 ostrzezen; kontrola mojibake (`rg`) czysta.
- Dokumentacja: NOWY `docs/implementation/54_SLA_REPORT_LINES_CLIENT.md` (parity klient/serwer i zakaz podwojnego odejmowania kary), `docs/ui/48_REPORT_ROOM_POLISH_AND_DEMO_FINAL_FLOW.md` (wiersze SLA w scenie raportu).

---

## [v60] - 2026-11-12 - Naruszenia SLA: trwaly znak serwera, kara punktowa i gwiazdki (regula gradacji + knob liveops)

**Zmieniono (backend / autorytet domeny)**
- src/Alarm112.Contracts/IncidentDto.cs:15 - pole `SlaBreachedAtUtc` (`DateTimeOffset?`, ostatni opcjonalny argument) jako trwaly znak naruszenia SLA na zgloszeniu. Znak postawiony raz nigdy nie jest zdejmowany, nawet gdy incydent pozniej trafia do `resolved` - naruszenie jest faktem z dyzuru, nie stanem biezacym.
- src/Alarm112.Application/Services/IncidentSlaPolicy.cs:121-155 - `EvaluateMarks(snapshot, rules, nowUtc)` doklada znak tylko otwartym incydentom majacym `OpenedAtUtc`, gdy `age >= prog severity`; `CountBreaches(incidents)` liczy oznaczone zgloszenia. Autorytet pozostaje w polityce SLA, grader tylko czyta wynik.
- src/Alarm112.Application/Services/RoundRuntimeService.cs:134-137 - kazdy `GetRoundStateAsync` oznacza nowe naruszenia i liczy `slaBreaches`; `:165-176` `MarkSlaBreaches` zapisuje snapshot do store tylko gdy licznik faktycznie urosl, wiec stany bez zmian nie generuja zbednych zapisow.
- src/Alarm112.Contracts/RoundStateDto.cs:26-27 - pole `SlaBreaches` (int, default 0) na drucie jako opcjonalne, wiec starszy klient nie pada na nowym payloadzie.
- src/Alarm112.Application/Services/SessionReportGrader.cs:19-22 i :57-70 - regula gradacji SLA: `slaPenalty` default 40 (clamp 0-200) i `slaMaxBreachesTwoStars` default 2 (clamp 0-10); `:101-108` `score -= breaches * slaPenalty` w clampie 0-1000; `:111-120` trzy gwiazdki wymagaja zerowa liczba naruszen, dwie gwiazdki mieszcza sie w progu tolerancji.
- Jawne odstepstwo od doslownego `utrzymane SLA` z docs/gameplay/29_OBJECTIVES_GRADING_AND_STAR_SYSTEM.md: 2 gwiazdki dopuszczaja do `slaMaxBreachesTwoStars` naruszen, bo dokument nie podawal liczb, a kara punktowa juz obniza wynik. Knob `slaMaxBreachesTwoStars = 0` przywraca brzmienie doslowne. Uzasadnienie: docs/implementation/53_SLA_BREACH_GRADING.md.
- data/config/round_grading.json:14-15 - `slaPenalty` 40 i `slaMaxBreachesTwoStars` 2 jako dostepny knob liveops; src/Alarm112.Application/Models/ContentJsonModels.cs:171-173 przejmuje obie wartosci z contentu (brak w pliku = defaulty).
- src/Alarm112.Application/Factories/VerticalSliceFactory.cs:79 i src/Alarm112.Application/Services/QuickPlayService.cs:68 - metryka `metric.incidents.sla_breaches` (`Up`) uzupelniana wartoscia z oceny serwera, wiec raport pokazuje naruszenia jako liczbe.

**Zmieniono (klient / prezentacja + feed)**
- client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:37-38,112,136,234-238,250-251 - `SlaBreaches` w `RoundWireSnapshot` i `RoundWireBridge`; kazdy przyrost licznika doklada na feed `ObjectiveTracker` jeden wpis `Critical` z `RefId` = `incident-sla-breach`, wiec ten sam stan nie duplikuje komunikatu.
- client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:76,187 - `SlaBreaches` czytany z mostka drutu i `dto.SlaBreaches` wpiety w snapshot.
- client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:52,59,84 - `SlaBreaches` z clampem < 0 -> 0; `SlaText` dostaje przyrostek ` xN` gdy licznik jest wiekszy od zera.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:199 - `SetIncidentSla(...)` dostaje czwarty argument z liczba naruszen (badge licznika w slupku SLA).

**Testy**
- tests/Alarm112.Api.Tests/IncidentSlaPolicyTests.cs +3 fakty: znak pojawia sie dopiero po progu, otwarty incydent bez `OpenedAtUtc` nie dostaje znaku, znak nie znika po `resolved`, a `CountBreaches` liczy tylko oznaczone.
- tests/Alarm112.Api.Tests/RoundRuntimeServiceTests.cs +2 fakty (`session.live.015` / `session.live.016`): `SlaBreaches` rosnie na drucie po przekroczeniu progu i utrzymuje sie po zamknieciu incydentu.
- tests/Alarm112.Api.Tests/SessionReportGraderTests.cs +5 fakty: 1 naruszenie = kara 40 pkt i 2 gwiazdki (960 / 2), 3 naruszenia = 880 / 1 gwiazdka, przy `slaMaxBreachesTwoStars = 0` single naruszenie obniza do 1 gwiazdki, oba knoby konfigurowalne i klampowane.
- tests/Alarm112.Game.UI.Tests/RoundWireBridgeTests.cs +2 fakty (feed `Critical` raz na przyrost, `SlaBreaches` z drutu); tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs +2 fakty (przyrostek ` xN`, clamp ujemnego licznika).
- Baza po v60: Api.Tests 441 -> 451/451, UI.Tests 227 -> 231/231.

**Weryfikacja**
- `dotnet test tests/Alarm112.Api.Tests` = 451/451; `dotnet test tests/Alarm112.Game.UI.Tests` = 231/231; `dotnet build Alarm112.sln -c Debug` i `dotnet build client-stride/Alarm112.Windows -c Release` = 0 bledow / 0 ostrzezen.

---

## [v59] - 2026-11-12 - SLA incydentu na drucie: autorytet serwera (IncidentSlaPolicy) + badge HUD i feed klienta

**Zmieniono (backend / autorytet domeny)**
- src/Alarm112.Contracts/IncidentDto.cs:12 - pole `OpenedAtUtc` (`DateTimeOffset?`, ostatni opcjonalny argument) jako czas przyjecia zgloszenia; bez niego liczymy od pelnego progu SLA. Fabryki `DemoFactory`, `VerticalSliceFactory` i `ShowcaseSessionFactory` uzupelniaja to pole, wiec seedowane sesje maja realny wiek incydentow.
- src/Alarm112.Contracts/RoundStateDto.cs:21-25 - pola `SlaIncidentId`, `SlaSeverity` (string?), `SlaSeconds`, `SlaSecondsRemaining` (int?) i `SlaOverdue` (bool, default `false`) jako opcjonalne, wiec starszy klient nie pada na nowym drucie.
- src/Alarm112.Application/Services/IncidentSlaPolicy.cs - NOWA polityka: `IncidentSlaRules` (critical 75, high 150, medium 240, low 300) z `Sanitize()` (kazdy prog clamp 15-1800), `SecondsFor` (nieznane severity = prog `low`), `Evaluate(snapshot, rules, nowUtc)` i `FromRows`. Pilnosc = ranga severity, a przy rownej rangie najstarszy `OpenedAtUtc`; `age = floor(now - opened)`, `remaining = sla - age`, `overdue` gdy `remaining <= 0`. Otwarty incydent = status inny niz `resolved` / `failed` (OrdinalIgnoreCase).
- src/Alarm112.Application/Services/RoundRuntimeService.cs:129-130 - `GetRoundStateAsync` liczy SLA polityka serwera; `:145-149` dokleja piec pol do payloadu. Sciezka demo (`:18-21` stale, `:260-264` payload) zwraca `inc.medical.004` / critical / 75 / 47. `:185-208` `ResolveSlaRulesAsync` czyta progi z `data/config/incident_sla_rules.json` przez `IContentBundleLoader` (cache + fail-safe na IOException | InvalidOperationException | JsonException = defaults MVP), `:210` rekord `IncidentSlaRulesFile`.
- data/config/incident_sla_rules.json - NOWY: progi per severity jako wrapper `{"slaRules": [...]}` (`sla.critical` 75, `sla.high` 150, `sla.medium` 240, `sla.low` 300) z `min` / `max` / `default` i polem `_docs`.

**Zmieniono (klient / prezentacja + feed)**
- client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:30-36 - `RoundWireSnapshot` przejmuje piec pol SLA z drutu; `:126-133` mostek trzyma `SlaIncidentId / SlaSeverity / SlaSeconds / SlaSecondsRemaining / SlaOverdue` plus `HasSla`; `:109` i `:209-235` rising edge (false -> true) doklada na feed `ObjectiveTracker` wpis `Critical` z `RefId` = `incident-sla`, a falling edge wpis `Low`. `SlaOverdue` liczymy dopiero gdy drut realnie niesie `SlaSecondsRemaining`.
- client-stride/Alarm112.Game/Scripts/Session/CriticalIncidentClock.cs:18 i :52-60 - `AdoptServerSla(int?)` i `EffectiveSlaSeconds`: drut przejmuje autorytet (clamp < 1 = null), a lokalny zegar zostaje rezerwa offline.
- client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:68-73 - odczyt SLA z mostka drutu; `:79-84` `CriticalIncidentOverdue` bierze `SlaOverdue` gdy drut ma SLA, inaczej zegar offline; `:184-185` wpienie `dto.Sla*` w snapshot i `AdoptServerSla(dto.SlaSeconds)`.
- client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:45-55 i :75-80 - `SetIncidentSla(int?, bool, string?)` z clampem < 0 -> 0; `SlaText` = `SLA: BRAK` / `SLA: PO TERMINIE` / `SLA m:ss` (InvariantCulture).
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:199 i :456 - `SyncIncidentSla()` karmi model, badge SLA w prawym slupku obok cisnienia miasta; czerwony gdy `SlaOverdue`, pomaranczowy w terminie.

**Testy**
- NOWE tests/Alarm112.Api.Tests/IncidentSlaPolicyTests.cs - 14 faktow: progi domyslne, `Sanitize` (clamp 15-1800, nieznane severity = prog `low`), pilnosc severity, tie-break najstarszym `OpenedAtUtc`, brak otwartych incydentow = stan pusty, `OpenedAtUtc == null` = pelny prog bez przeterminowania, przekroczenie progu = `overdue`, `FromRows` i determinizm `Evaluate`.
- tests/Alarm112.Api.Tests/RoundRuntimeServiceTests.cs - +3 fakty na sesjach `session.live.012` / `session.live.013` / `session.live.014`: odliczanie SLA najpilniejszego otwartego zgloszenia, flaga `SlaOverdue` po progu oraz pusty SLA gdy brak otwartych incydentow.
- tests/Alarm112.Game.UI.Tests/CriticalIncidentClockTests.cs +3 fakty `AdoptServerSla` (8 -> 11); tests/Alarm112.Game.UI.Tests/RoundWireBridgeTests.cs +6 faktow SLA (helper `SlaSnap`: value/default/rise/fall/brak remaining/empty); tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs +5 faktow `SlaText` i clampu.
- Baza po v59: Api.Tests 424 -> 441/441, UI.Tests 213 -> 227/227.

**Weryfikacja**
- `dotnet test tests/Alarm112.Api.Tests` = 441/441; `dotnet test tests/Alarm112.Game.UI.Tests` = 227/227; `dotnet build Alarm112.sln -c Debug` i `dotnet build client-stride/Alarm112.Windows -c Release` = 0 bledow / 0 ostrzezen.

---
## [v58] - 2026-11-12 - Cisnienie miasta: polityka serwera -> drut -> HUD i audio (autorytet CityPressurePolicy)

**Zmieniono (backend / autorytet domeny)**
- src/Alarm112.Contracts/RoundStateDto.cs:15-18 - pola `CityPressure` (int) i `CityPressureBand` (string, default `pressure.stable`) jako opcjonalne, wiec starszy klient nie pada na nowym drucie. Komentarz wskazuje autorytet (`CityPressurePolicy`, docs/gameplay/37) i konsumentow (HUD + audio adaptacyjne, docs/audio/03).
- src/Alarm112.Application/Services/CityPressurePolicy.cs - NOWA polityka: `CityPressureWeights` (perOpenIncident 6, perHighIncident 4, perCriticalIncident 9, noAvailableUnits 18, perUnavailableUnit 2, perCriticalAlert 5, perHighAlert 3, alertCap 12), `Sanitize()` z clampem kazdej wagi 0-40, `Evaluate(...)` z `SessionSnapshotDto` oraz `BandKey(int)`.
- Progi bandu zostaly ZREKONCILIOWANE z content bundle: `ElevatedAt` 25, `CriticalAt` 50, `CollapseAt` 80, a `BandKey` to < 25 stable, < 50 elevated, < 80 critical, >= 80 collapse_risk. Wczesniejsza proba v58 brala progi 20/45/70 z docs/audio/03, czyli rozjezdzala sie z data/content/city-pressure-runtime.v1.json (stable 0-24, elevated 25-49, critical 50-79, collapse_risk 80-100). Naprawiony zostal tez off-by-one: `<= CollapseAt` wypychalo 80 do bandu `critical`, a content mowi ze 80 to `collapse_risk`.
- Progi muzyki 20/45/70 zostaja w `AdaptiveMusicDirector` jako osobna oś: muzyka ma narastac wczesniej niz badge HUDa. To swiadome rozdzielenie dwoch osi, nie blad.
- src/Alarm112.Application/Services/RoundRuntimeService.cs:120 i :134-135 - `GetRoundStateAsync` liczy cisnienie z pelnego snapshotu sesji i dokleja `BandKey`; sciezka demo (:215-216) zwraca `DemoCityPressure` 57 = band critical.
- data/config/city_pressure_rules.json - wagi jako wrapper `{"cityPressure": {...}}`, czytanie przez `IContentBundleLoader` z cache i fail-safe (IOException | InvalidOperationException | JsonException = defaults MVP). Pole `_docs` opisuje teraz dwie osie progow (25/50/80 HUD, 20/45/70 muzyka).

**Zmieniono (klient / prezentacja + audio)**
- client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:17,29 - `RoundWireSnapshot.CityPressure` i `CityPressureBand`; `RoundWireBridge` (line 94) trzyma wartosc i band, `PressureRank` (line 118) to elevated 1, critical 2, collapse_risk 3, rest 0.
- client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:177-191 - debounce po rangu bandu: rising edge (< 2 -> >= 2) doklada na feed `ObjectiveTracker` wpis `Critical` z `RefId` = `city-pressure`, falling edge (>= 2 -> < 2) wpis `Low` z tym samym `RefId`. Skoki w obrebie jednego pasma nie zasypuja HUDa.
- client-stride/Alarm112.Game/Scripts/Session/CriticalIncidentClock.cs - NOWY zegar przyblizenia SLA: `DefaultSlaSeconds` 75 (konstruktor klampuje < 1 do 75), `Track(id, priority, nowUtc)` liczy tylko priorytety krytyczne (OrdinalIgnoreCase, pierwszy czas otwarcia zostaje), `Close` i `Reset` kasuja, `IsOverdue(nowUtc)` true przy >= SLA.
- client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:64-69 - `CityPressure`, `CityPressureBand` i `CriticalIncidentOverdue` jako odczyt z mostka drutu; :167 wpija `dto.CityPressure` i `dto.CityPressureBand` w `RoundWireSnapshot`.
- client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:54-57 - `SetCityPressure(int, string?)` klampuje 0-100, pusty band to `pressure.stable`, `CityPressureText` = `MIASTO: <etykieta> <wartosc>%`; nieznany band dostaje etykiety `STABILNE`, ale sam band zostaje w modelu.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:165 i :187-208 - `SyncCityPressure()` + `PressureAccent(band)` (collapse_risk i critical czerwony, elevated pomaranczowy, reszta cyan); :448 badge w linii `03 JEDNOSTKI`; :168 i :217 `ApplyMusicForState()` wola `AudioCoordinator.ApplyRuntime(cityPressure, criticalIncidentOverdue, roundEnded)`. Usuniety zostal nieaktualny komentarz o punkcie integracji cisnienia (cisnienie idzie juz drutem).

**Testy**
- tests/Alarm112.Api.Tests/CityPressurePolicyTests.cs - 13 faktow: skladniki cisnienia, `Sanitize`, alert cap, fail-safe configu, `BandKey_MapsThresholdsToReferenceBands` z granicami 24/25, 49/50, 79/80 oraz NOWY `BandThresholds_MatchCityPressureRuntimeContent` (parytet: przejscie 0-100 po tabeli bandow z data/content/city-pressure-runtime.v1.json).
- NOWE tests/Alarm112.Game.UI.Tests/CriticalIncidentClockTests.cs (8 faktow: ponizej SLA false, rowno SLA true, priorytet case-insensitive i zachowanie pierwszego czasu otwarcia, niekrytyczne ignorowane, downgrade kasuje, `Close`/`Reset`, niestandardowe SLA z clampem, pusty id to no-op).
- tests/Alarm112.Game.UI.Tests/RoundWireBridgeTests.cs - +5 faktow cisnienia (helper `PressureSnap`): band i wartosc z drutu, default `0` / `pressure.stable`, pusty band = `pressure.stable`, rise do critical = jeden wpis `Critical` z `RefId` `city-pressure`, fall critical -> elevated = dwa wpisy z `Low` na drugim.
- NOWE tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs (5 faktow: default `MIASTO: STABILNE 0%`, bandy -> etykiety `STABILNE / PODWYZSZONE / KRYTYCZNE / KRYSYS`, nieznany band = etykieta `STABILNE` przy zachowanym bandzie, band null = `pressure.stable`, clamp -5 -> 0 i 140 -> 100) oraz tests/Alarm112.Game.UI.Tests/AudioClientWiringTests.cs (1 fakt: `LiveRouteRenderer.SetMission` + `SetCityPressure(10/30/80)` -> `MusicCue.IdleShift / BusyShift / Crisis`).
- tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj - +4 wpisy `Compile Include` (CriticalIncidentClock.cs, RoundWireModel.cs, ShiftHudModel.cs, LiveRouteRenderer.cs); suite UI 194 -> 213/213, Api.Tests 423 -> 424/424.

**Weryfikacja**
- `dotnet test tests/Alarm112.Api.Tests` = 424/424; `dotnet test tests/Alarm112.Game.UI.Tests` = 213/213; `dotnet build Alarm112.sln -c Debug` = 0 bledow / 0 ostrzezen; `dotnet build client-stride/Alarm112.Windows -c Release` = 0 bledow / 0 ostrzezen.

---

## [v57] - 2026-11-12 - Mostek Stride.Audio i mikser muzyki w czasie (domkniecie punktu integracji z V52)

**Zmieniono (klient / prezentacja + warstwa klienta engine-free)**
- client-stride/Alarm112.Windows/StrideAudioBridge.cs - NOWY mostek `IAudioBridge` (PlaySfx/SwitchMusic/StopAll) na `Stride.Audio`, budowany z `AudioMixController`. Bedy muzyczne trzymane jako `SoundInstance` w slowniku `_voices` per cue id: `SwitchMusic` odpala nowy bed i rampuje stary, `Advance(ms)` przepisuje gainy z miksera i wygasza skonczone bedy, `PlaySfx` ustawia duck i status (polyphony SFX to osobny krok), `StopAll` zatrzymuje wszystko. Styl repo (zero `catch`): `Content.Load<Sound>` jest strzezone przez `AudioAssetManifest.ResolveExisting`, wiec brak pliku daje cicha sciezke i log zamiast wyjatku w renderze. Klasa ma `[SupportedOSPlatform("windows7.0")]`, czyli bez CA1416.
- client-stride/Alarm112.Game/Scripts/Audio/AudioMixController.cs - mikser liczacy czas: dwa beds (biezacy + przechodzacy) i crossfade w `Advance(elapsedMs)` z ramp `AudioCue.FadeInMs`/`FadeOutMs` (docs/audio/09: fade in 250-600 ms, fade out 200-500 ms). Ducking liczony z `MixPriority` (docs/audio/03): priorytety 1-3 latchuja duck, 4-5 nie przeszkadzaja miksowi; glebokosc ma tylko `CriticalAlert` = 0.5623 liniowo = -5 dB (docs/audio/22 to jedyne zrodlo liczby), pasma 2-3 latchuja sie bez glebokosci do czasu realnych assetow mixu. `DefaultDuckHoldMs` 1200 ms i `MaxStepMs` 250 ms sa parametrami do balainsu (docs/audio nie podaje liczby), `SetMasterGain` klampuje 0-1 (mute = 0 zgodnie z docs/audio/47), `StopAll` kasuje beds, gainy i duck.
- client-stride/Alarm112.Game/Scripts/Audio/AudioAssetManifest.cs - manifest 11 id muzyki i 12 id SFX z tabel z V52, kandydaci `.wav`, `.ogg`, `.mp3` w `Assets/Audio`, `ResolveExisting`/`IsMissing`/`MissingCueIds` jako raport brakow (AGENTS.md pkt 7: stub + oznaczony punkt integracji). Inicjalizacja pety muzyki przez `new List<string>`, bo inicjator kolekcji na polu typu `IReadOnlyList<string>` to blad CS0622.
- client-stride/Alarm112.Windows/StrideHudRenderSystem.cs - wpiecie zycia audio w render: `AudioMixController` + `StrideAudioBridge` + `AudioCoordinator` tworzone w `LoadContent`; w `Update` kolejnosc to `ApplyMusicForState()`, potem `_bridge.Advance(elapsedMs)`, potem `_hud.Tick`; `UnloadContent` zatrzymuje i zeruje mostek. Menu dostaje cue z `MenuMusicDirector.Evaluate(...)` (coop lobby = stan `CoopSelect`, raport = `Report`), wejscie w aktywny dyzur grze `SfxCueTable.SystemLoadRise`, a `ApplyRuntime` jest wywolane z `cityPressure: 0` jako oznaczony punkt integracji cisnienia miasta.

**Testy**
- tests/Alarm112.Game.UI.Tests/AudioMixControllerTests.cs - NOWY, 19 faktow: dwa beds i flaga transition, gainy 0/1 w fazach rampy, crossfade po `Advance`, duck -5 dB pod krytycznym alarmem, priorytety 2-3 latchuja duck bez glebokosci (dispatch), priorytet 5 (ambience) zostawia miks nietkniety, stop marker, `StopAll`, clamp kroku czasu, `SetMasterGain` z mute, kontrakt `IAudioBridge`, `HasCriticalRoute`, manifest (11 id muzyki / 12 id SFX, `ResolveExisting`, `MissingCueIds`, fallback formatow). Asercja sciezki manifestu przez `Path.GetFullPath`, bo `Path.Combine(root, "Assets/Audio", name)` daje mieszane separatorki.
- tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj - +2 wpisy `Compile Include` (AudioMixController.cs, AudioAssetManifest.cs); suite UI 175 -> 194/194.

**Weryfikacja**
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Debug` = 0 bledow / 0 ostrzezen i to samo w `-c Release`; `dotnet build Alarm112.sln -c Debug` = 0 bledow / 0 ostrzezen; `dotnet test tests/Alarm112.Game.UI.Tests` = 194/194; `dotnet test tests/Alarm112.Api.Tests` = 405/405 bez regresji.
- Behawioralnie: render Stride ma zycie audio (muzyka menu, sting wejscia w dyzur, ducking w czasie), ale w repo nie ma assetow `client-stride/Alarm112.Windows/Assets/Audio/*.wav|.ogg|.mp3`, wiec mostek gra status zamiast dzwieku i `AudioAssetManifest.MissingCueIds` zwraca wszystkie 23 id. Punkty integracji (asset pack Stride dla audio, cisnienie miasta w `ApplyRuntime`, polyphony SFX, mute/master gain z panelu, wibracje) zebrane w `docs/implementation/50_AUDIO_BRIDGE_AND_MIX_IMPLEMENTATION.md`.

---

## [v56] - 2026-11-12 - Pacing akcji bota (cooldownMs profilu) + szybszy cykl BotTick

**Zmieniono (backend / aplikacja - engine-free, testowalne)**
- src/Alarm112.Application/Services/BotDirector.cs - `cooldownMs` z `data/config/bot_profiles.json` przestalo byc parametrem martwym. Po gate'cie okna ochronnego (`bot:protected:*`) dochodzi gate cooldownu: klucz `bot:cooldown:{sessionId}:{role}` w `IDistributedCacheService`, jezeli istnieje to rola jest pomijana w tym ticku. Klucz zapisywany jest dopiero po zaakceptowaniu akcji przez `SessionService` (po `_log.AppendAsync`), wiec pacing liczy sie od realnie wykonanej akcji. Helper `ApplyRoleCooldownAsync`: `cooldownMs = 0` oznacza brak pacingu (brak klucza), wartosci spoza zakresu panelu admina sa klampowane do 100-60000 ms (panel waliduje ten zakres, ale plik configu moze go lamac). Cooldown jest per sesja i per rola - inne role i inne sesje graja w tym samym ticku.
- src/Alarm112.Application/Services/BotTickHostedService.cs - cykl hosta zamiast 5 s tyka co 2 s, a leader-lock ma TTL 1,5 s (krotsze okno rezygnacji przy przejeciu przywodztwa). Dotychczasowe cooldowny w profilach (1100-2500 ms) przy tiku 5 s byly calkowicie niewidoczne. Minimalny odstep miedzy akcjami roli = okno hosta (2 s), realny odstep = najmniejsza wielokrotnosc okna nie mniejsza niz cooldownMs. Zgodne z `docs/01_ARCHITEKTURA_AKTUALNA.md`, ktora juz wczesniej mowila o 2 s.

**Testy**
- tests/Alarm112.Api.Tests/BotDirectorTests.cs - +5 testow: cooldown blokuje druga akcje tej samej roli; cooldown jest per rola (CallOperator i Dispatcher graja w jednym ticku); cooldown jest per sesja (druga sesja gra normalnie); `cooldownMs = 0` wylacza pacing; `cooldownMs` ponizej zakresu panelu nadal pace role (clamp do 100 ms). Helper `CreateBotDirectorWithProfileJson` wykorzystany ponownie + stale `LongCooldownProfileJson` i helper `SavePendingDispatchSession`. Test `ExecuteBotTick_SecondCallAfterDispatch_ResolvesIncident` przemianowany na `ExecuteBotTick_SecondCallAfterCooldownExpires_ResolvesIncident` (odczyt logu po odczekaniu okna cooldownu, bo druga akcja tej samej roli jest swiadomie blokowana). BotDirectorTests 25 -> 30 faktow.

**Weryfikacja**
- `dotnet build Alarm112.sln -c Debug` = 0 bledow; `dotnet test tests/Alarm112.Api.Tests` = 405/405; `dotnet test tests/Alarm112.Game.UI.Tests` = 175/175 nietkniety. Behawioralnie: przy domyslnych profilach role botowe graja rzadziej niz w V55 (conservative 4 s, balanced i aggressive 2 s), a dwie role moga grac rownolegle w tym samym ticku.

---

## [v55] - 2026-11-12 - Pasma riskTolerance w progach OpsBot i CrisisBot

**Zmieniono (backend / aplikacja - engine-free, testowalne)**
- src/Alarm112.Application/Services/BotDirector.cs - riskTolerance z data/config/bot_profiles.json przestalo byc parametrem martwym dla dwoch botow. Nowe helpery: ResolveRiskBand (pasmo Cautious ponizej 0.3 / Standard / Aggressive powyzej 0.7), BandAdjustedCrisisThreshold, OpsCriticalThreshold oraz private enum RiskBand. CrisisBot: prog aktywacji procedury kryzysowej zalezy teraz od stylu profilu i pasma (Cautious minimum 3, Aggressive 1, Standard = prog stylowy); OpsBot: progi koordynacji multi_critical 3/2/1 zamiast stalej 2. Modyfikator stabilizacji z V54 (+1) zostaje i laczy sie z pasmem. Profil bez riskTolerance = dotychczasowy prog stylowy, więc configy bez tego pola zachowuja stare decyzje.

**Testy**
- tests/Alarm112.Api.Tests/BotDirectorTests.cs - +5 testow pasm (CrisisBot niskie wysokie i brak pola, OpsBot niskie i wysokie) przez nowy helper CreateBotDirectorWithProfileJson (temp katalog z config/bot_profiles.json + JsonContentBundleLoader, sprzatanie Directory.Delete w finally). Api.Tests 395 -> 400/400; UI 175/175 nietkniety. Behawioralnie zmiana tylko dla profilow conservative (OpsBot 2->3) i aggressive (OpsBot 2->1).

---

## [v54] - 2026-11-12 - Tryb stabilizacji slabszej sesji coop w BotDirectorze

**Zmieniono (backend / aplikacja - engine-free, testowalne)**
- src/Alarm112.Application/Services/BotDirector.cs - wprowadzony tryb stabilizacji (reguly docs/ai/06 reg.5 i docs/gameplay/07 reg.4): helper IsStabilizationMode (co najmniej polowa ról bez gracza i minimum 2 role offline - dolny prog zostawia zwykly takeover przy jednym rozlaczeniu), liczony per rola przy kazdym ticku (snapshot ponownie odczytywany). Flaga stabilizing przeplywa CreateBotAction -> CreateCrisisBotAction: prog aktywacji procedury kryzysowej rosnie o 1 (aggressive 1->2, balanced 2->3, conservative 3->4), a przy >=3 rolach botowych CrisisBot zamiast eskalacyjnego crisis_activate(high_bot_backfill_alert) zapisuje koordynacyjny marker coordinate(signal=stabilization_hold) - alert informacyjny, bez zmiany statusow incydentow. Stary alarm pozostaje osiagalny dla sesji, w ktorych boty sa mniejszoscia rol.

**Testy**
- 	ests/Alarm112.Api.Tests/BotDirectorTests.cs +3: CrisisBot_ThresholdMet_WithHumanMajority_ActivatesProtocol (wiekszosc graczy -> mass_fire_protocol), CrisisBot_ThresholdMet_WithBotMajority_StabilizesInsteadOfEscalating (3/4 ról botowych -> stabilization_hold bez eskalacji i bez backfill alertu), CrisisBot_BotMajority_AboveRaisedThreshold_StillActivatesProtocol (stabilizacja nie paralyzuje: 5 criticali > conservative+1). Test CrisisBot_ThreeBotRoles_IssuesHighBotBackfillAlert przemianowany na CrisisBot_ThreeBotRoles_StabilizesInsteadOfEscalating (asercje: brak high_bot_backfill_alert, presence stabilization_hold). Api.Tests 392 -> 395/395.

**Weryfikacja**
- dotnet build Alarm112.sln = 0/0; dotnet test tests/Alarm112.Api.Tests = 395/395; dotnet test tests/Alarm112.Game.UI.Tests = 175/175 (bez regresji).

**Dokumentacja**
- docs/PLAN-DOKONCZENIA-PROJEKTU.md (sekcja v54), docs/FILE_INDEX.md (V54 additions), docs/11_POSTEP_PRAC.md (Sesja 43), docs/ai/06_OFFLINE_AND_MISSING_PLAYER_FILL.md (implementacja reg.5), docs/ai/BOT_POLICIES.md (progi CrisisBot + marker stabilizacji), docs/ai/BOT_TUNING.md (stabilizacja niekonfigurowalna), docs/gameplay/07_INCIDENT_CHAINS_AND_DIRECTOR_RULES.md (implementacja reg.4).
---

## [v53] - 2026-11-12 - Wspoldzielone zrodlo riskTolerance dla risk gate'a shared actions

**Zmieniono (backend / aplikacja - engine-free, testowalne)**
- `src/Alarm112.Application/Services/SharedActionCoordinator.cs` - risk gate shared actions pobiera tolerancje ryzyka z tego samego zrodla co `BotDirector` (`data/config/bot_profiles.json` przez `IContentBundleLoader`), zamiast stale zahardkodowanej listy. Konstruktor dostaje opcjonalny `IContentBundleLoader configLoader` (ostatni parametr). `ResolveRiskTolerancesAsync`: jawna `botRiskTolerances` (testy/multi-node) ma primat, nastepnie cache `_resolvedRiskTolerances`, nastepnie load z configu (filtr `0 < riskTolerance <= 1`), na koncu fallback `DefaultRiskTolerances` 0.25/0.5/0.8 przy braku/uszkodzeniu pliku (`IOException`/`InvalidOperationException`/`JsonException`). Odczyt konfigu poza lockiem sesji.
- DI: `IContentBundleLoader` jest singletonem (`src/Alarm112.Api/ServiceCollectionExtensions.cs:24`), kontener wstrzykuje loader do singletonu `SharedActionCoordinator` (`src/Alarm112.Api/ServiceCollectionExtensions.cs:108`) - sciezka config dziala w produkcji.

**Testy**
- `tests/Alarm112.Api.Tests/SharedActionCoordinatorTests.cs` +3: `Submit_BotAssistAllowed_WhenConfigRiskToleranceAboveActionRisk` (config 0.95 -> cross-district 0.9 dozwolony; dyskryminator: zaden default 0.25/0.5/0.8 by nie dolcil), `Submit_BotAssistBlocked_WhenConfigRiskToleranceBelowActionRisk` (config 0.1 -> blokada), `Submit_FallsBackToDefaultRisk_WhenConfigFileMissing` (brak pliku -> fallback default + blokada bez crasha). Helpery `CreateWithConfigLoader`, `CreateTempConfigRoot`. Api.Tests 389 -> 392/392.

**Weryfikacja**
- `dotnet build Alarm112.sln` = 0/0; `dotnet test tests/Alarm112.Api.Tests` = 392/392; `dotnet test tests/Alarm112.Game.UI.Tests` = 175/175 (bez regresji).

**Dokumentacja**
- `docs/PLAN-DOKONCZENIA-PROJEKTU.md` (FIX stale w Audycie + sekcja v53), `docs/FILE_INDEX.md` (V53 additions), `docs/11_POSTEP_PRAC.md` (Sesja 42), `docs/gameplay/16_SHARED_COOP_ACTIONS_AND_CONFIRMATIONS.md` (config-back riskTolerance).
## [v52] - 2026-11-12 - Warstwa audio klienta Stride (adaptive music + SFX, engine-free, stuby)

**Dodano (klient / UI / gameplay - engine-free, testowalne headless)**
- client-stride/Alarm112.Game/Scripts/Audio/AudioCue.cs - model cue (AudioKind, MixPriority 1..5 wg docs/audio/03, record AudioCue z fade'ami + pomocnicze Loop/Sting/StopMarker).
- client-stride/Alarm112.Game/Scripts/Audio/AudioCueTable.cs - idy petak muzycznych (MusicCue wg docs/audio/01 + docs/audio/09) oraz tabela SFX (SfxCueTable: critical 3-tonowy alarm + wibracja, role.lost, blackout, timer.last_minute, bot.takeover/reconnect, medium/arrival/closed/load_rise) wg docs/audio/02.
- client-stride/Alarm112.Game/Scripts/Audio/AudioBridge.cs - IAudioBridge (PlaySfx/SwitchMusic/StopAll) + AudioStub kolejkujacy AudioRequest (AGENTS.md pkt 7: stub gdy brak assetow; punkt integracji = StrideHudRenderSystem.cs).
- client-stride/Alarm112.Game/Scripts/Audio/AdaptiveMusicDirector.cs - stan runtime wg docs/audio/03 (calm<20, rising 20-45, overload 45-70, crisis>70 LUB critical overdue, end_report).
- client-stride/Alarm112.Game/Scripts/Audio/MenuMusicDirector.cs - stan menu wg docs/audio/07 + docs/audio/09 (coop lobby tylko przy 2+ realnych graczach; reward reveal + crisis preview jako stingi).
- client-stride/Alarm112.Game/Scripts/Audio/AudioCoordinator.cs - fasada UI/Stride: dedup pety muzycznej, Trigger SFX (false dla nieznanego klucza), StopAll resetujacy biezacy bed.

**Zmieniono (klient / prezentacja - punkt integracji)**
- client-stride/Alarm112.Game/Scripts/UI/LiveRouteRenderer.cs - HasCriticalRoute (prowizja "critical incident overdue"), AudioMusicCueId() (muzyka adaptacyjna z CityPressure + Outcome), AudioSfxCueId() (sygnal ostatniej minuty timera); adnotacja "AudioStub pending" zrealizowana logika cue.
- client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs - MusicCueId() (petla menu/lobbii/debriefingu wg stanu flow).
- Render Stride (client-stride/Alarm112.Windows/StrideHudRenderSystem.cs) swiadomie NIE podlaczony w tym kroku - interfejs gotowy, podlaczenie mostka Stride.Audio to osobny krok.

**Testy**
- tests/Alarm112.Game.UI.Tests: AdaptiveMusicDirectorTests (11) + MenuMusicDirectorTests (8) + AudioRoutingTests (6) + AudioClientWiringTests (3) = 28 nowych; suite UI 175/175 (147 baseline + 28).

**Weryfikacja**
- dotnet build Alarm112.sln = 0 bledow / 0 ostrzezen (Game SDK globuje Scripts/Audio).
- dotnet test Alarm112.Game.UI.Tests = 175/175.
- dotnet test Alarm112.Api.Tests (Release) = 389/389 - brak regresji (audio nie rusza backendu).

## [v51c] - 2026-11-12 - Risk gate bota z riskTolerance profilu + host tla emitujacy shared-action.expired

**Dodano (backend / siec)**
- src/Alarm112.Api/Services/ExpiredActionSweepHostedService.cs - BackgroundService (tick 3 s) pod leader-lockiem (klucz sharedactionexpired:leader, TTL 2 s): co tick pobiera kolejke (GetQueueAsync wymiata i zapisuje expired) i oglosza jednorazowo envelope session.shared-action.expired (kanał session.envelope, senderRole=system, schemaVersion 1.0) do grupy SignalR sesji Active. Dedup per sesja (zestaw ogloszonych sharedActionId, przycinany gdy wpis znika z kolejki lub sesji). Bez stuzby locka (single-node/testy) dziala zawsze; lock zajety => tick pominiecy; blad akwizycji/sklepu/sesji => log + kontynuacja bez wylotu petli. Publiczne AnnounceExpiredAsync(sendAsync, ct) + AnnounceAsync/WithLeaderLockAsync testowalne poza SignalR.

**Zmieniono (backend / gameplay)**
- src/Alarm112.Application/Services/SharedActionCoordinator.cs - risk gate bota zamiast stalej whitelist typow akcji: statyczna mapa ryzyka ActionTypeRisk (lock.high-priority-lane 0.2, escalate.major-incident 0.5, reallocate.cross-district 0.9; typ poza mapa = double.MaxValue = zawsze zablokowany). Profil sesji wybierany stabilnie identycznie jak w BotDirector (StableBotProfileSelector.GetIndex(sessionId, N)); asysta dozwolona gdy ryzyko <= riskTolerance profilu. Konstruktor przyjmuje opcjonalny botRiskTolerances (kolejnosc jak data/config/bot_profiles.json: conservative 0.25, balanced 0.5, aggressive 0.8); DI uzycie domyslnych. Reason kod: bot-assist.blocked.risk-profile.
- src/Alarm112.Api/ServiceCollectionExtensions.cs:166 - rejestracja ExpiredActionSweepHostedService obok RoundStateBroadcastHostedService.

**Testy**
- tests/Alarm112.Api.Tests/SharedActionCoordinatorTests.cs - helper CreateWithTolerances + 3 testy progu: low-risk (lock 0.2) dozwolony przy conservative 0.25; escalate 0.5 zablokowany przy conservative 0.25; reallocate.cross-district 0.9 zablokowany nawet przy aggressive 0.8 (docs/gameplay/17). Test Submit_BotAssistBlocked_WhenRoleOnline przerobiony na typ lock.high-priority-lane (przechodzi risk gate, dochodzi do role-online).
- tests/Alarm112.Api.Tests/ExpiredActionSweepHostedServiceTests.cs - 4 testy: expired ogloszony raz + dedup w kolejnych tickach; sesja nie-Active pominiecia; nie-lider pominiecia; lider oglosza.

**Weryfikacja**
- dotnet build Alarm112.sln = 0 bledow / 0 ostrzezen.
- dotnet test Alarm112.Api.Tests = 389/389 (382 baseline + 3 progu ryzyka + 4 expired host).

## [v51] - 2026-11-12 - Multi-node: bezstanowy koordynator kolejki shared actions (Redis state + lock per sesja)

**Dodano (backend / siec)**
- src/Alarm112.Application/Interfaces/ISharedActionStateStore.cs - kontrakt magazynu kolejki shared actions per sesja (LoadSessionAsync / SaveSessionAsync z TTL-retencja).
- src/Alarm112.Infrastructure/Cache/InMemorySharedActionStateStore.cs - implementacja dev/test/single-node (ConcurrentDictionary, ExpiresAt = UtcNow + ttl, pusta kolejka usuwa klucz).
- src/Alarm112.Infrastructure/Cache/RedisSharedActionStateStore.cs - implementacja multi-node przez StackExchange.Redis (IDatabase), klucz sharedactions:state:{sessionId}, snapshot JSON, TTL = najdalszy termin wpisu.

**Zmieniono (backend / siec)**
- src/Alarm112.Application/Interfaces/ISharedActionCoordinator.cs i src/Alarm112.Application/Services/SharedActionCoordinator.cs - koordynator bezstanowy: SubmitAsync/GetQueueAsync/CountAwaitingAckAsync (wczesniej synchroniczne Submit/GetQueue/CountAwaitingAck). Stan kolejki nie mieszka w słowniku singletona, lecz w ISharedActionStateStore; kazda mutacja per sesja serializowana semaforem lokalnym plus opcjonalnym IDistributedLockService (klucz sharedactions:{sessionId}, TTL 10 s, czas czekania 5 s). Sweep leniwy zachowany; semantyka timeline/timeout/bot-assist 1:1 z v49.
- src/Alarm112.Application/Services/OperationsBoardService.cs:69,74 - wywolania SubmitAsync/GetQueueAsync (Task.FromResult usuniete).
- src/Alarm112.Application/Services/RoundRuntimeService.cs:81 - GetRoundStateAsync jako async; licznik SharedActionsAwaitingAck przez await CountAwaitingAckAsync (fallback 0 gdy brak koordynatora).
- src/Alarm112.Api/ServiceCollectionExtensions.cs:104-108 - rejestracja ISharedActionStateStore (Redis gdy Redis:Url/REDIS_URL, w przeciwnym razie InMemory).

**Testy**
- tests/Alarm112.Api.Tests/SharedActionCoordinatorTests.cs - przepisane na async, ctor z InMemorySharedActionStateStore (10 testow).
- tests/Alarm112.Api.Tests/RoundRuntimeServiceTests.cs - test AwaitAck uzupelniony o ISharedActionStateStore i SubmitAsync.

**Weryfikacja**
- dotnet build Alarm112.sln = 0 bledow / 0 ostrzezen.
- dotnet test Alarm112.Api.Tests = 382/382 (378 baseline + 4 nowe dwuwezlowe jednostkowe). Projekt Alarm112.Api.IntegrationTests kompiluje sie 0/0; testy Postgres i Redis odpala wytacznie CI (brama srodowiskowa).
- tests/Alarm112.Api.Tests/SharedActionCoordinatorMultiNodeTests.cs - 4 testy dwuwezlowe (dwa SharedActionCoordinator na wspoldzielonym InMemorySharedActionStateStore + InMemoryDistributedLockService): widocznosc submit A->B, resolve z acka na B widziany przez A, idempotentny retry z B, konflikt z B widziany przez A.
- tests/Alarm112.Api.IntegrationTests/RedisSharedActionMultiNodeIntegrationTests.cs - 4 testy dwuwezlowe na prawdziwym Rediszie; brama srodowiskowa ALARM112_TEST_REDIS (wzor ALARM112_TEST_POSTGRES), uruchamia sie tylko w CI.
- .github/workflows/ci.yml - job postgres-integration (id bez zmian, potrzebny w needs) dostal serwis redis:7-alpine (healthcheck redis-cli ping) + env ALARM112_TEST_REDIS; ten sam job odpala cala suite IntegrationTests (Postgres + Redis).

**Pozostaje (v51c, swiadomie poza biezacym zakresem)**
- V51c: host tla emitujacy jawny envelope shared-action.expired (sweep leniwy juz utrzymuje AwaitingAck) oraz risk gate bota liczony z riskTolerance profilu (data/config/bot_profiles.json) zamiast stalej whitelist.

---

## [v50] - 2026-11-12 - Multi-node: leader-lock broadcastu stanu rund + rewokacja biletow AdminWeb w Rediszie

**Dodano (backend / siec)**
- src/Alarm112.Api/Services/RoundStateBroadcastHostedService.cs - opcjonalna zaleznosc IDistributedLockService (ostatni parametr primary konstruktora, dotychczasowe wywolania 4-arg pozostaja kompaktowalne) oraz publiczny helper WithLeaderLockAsync(workAsync, ct). Klucz locka roundstate:leader, TTL 2 s (krotszy niz interval 3 s). Brak zarejestrowanej stuzby locka (single-node, testy) => praca zawsze; lock zajęty przez inny wezel => tick pominiecy; blad akwizycji => log blad + pominiecie ticka bez wylotu watka tla; OperationCanceledException przy shutdown => rzucana dalej.
- src/Alarm112.AdminWeb/Services/AdminSessionRevocationStores.cs - kontrakt IAdminSessionRevocationStore (Revoke / IsRevoked) i factory AdminSessionRevocationStores.Create(IConfiguration, ILogger): Redis gdy Redis:Url albo REDIS_URL (AbortOnConnectFail=false, ConnectTimeout i SyncTimeout 3000 ms), w przeciwnym razie i przy bladach store lokalny. CompositeAdminSessionRevocationStore zapisuje lokalnie oraz do store udostepnionego (blad Redisa nie blokuje logoutu), IsRevoked najpierw lokalnie potem udostepnie. RedisAdminSessionRevocationStore: klucz adminweb:revoked:<sha256 biletu>, TTL = czas do naturalnego wygasniecia biletu.
- tests/Alarm112.Api.Tests/RoundStateBroadcastHostedServiceTests.cs - 3 nowe testy: inny wezel trzyma leader-lock (tick pominiecy, brak nadanego stanu), leader nadaje i uwalnia lock, blad locka nie wywala tla. Razem 6 testow w klasie (fake IDistributedLockService + FakeReleaser).

**Zmieniono (backend / AdminWeb)**
- src/Alarm112.AdminWeb/Services/AdminSessionTicket.cs:44 - publiczny statyczny TryReadFutureExpiry(ticket, out DateTimeOffset) jako wspolne parsowanie formatu <unix expiry>.<signature>.
- src/Alarm112.AdminWeb/Services/AdminSessionRevocationTracker.cs - implementuje IAdminSessionRevocationStore, parsowanie biletu przez AdminSessionTicket.TryReadFutureExpiry (wlasna prywatna metoda usunieta).
- src/Alarm112.AdminWeb/Endpoints/LoginEndpoints.cs:29 - zaleznosc IAdminSessionRevocationStore zamiast konkretnej klasy trackera.
- src/Alarm112.AdminWeb/Program.cs - store tworzony przez AdminSessionRevocationStores.Create po builder.Build() (konfiguracja Redis:Url w appsettings albo REDIS_URL); wczesniejsza bezposrednia deklaracja AdminSessionRevocationTracker usunieta.
- src/Alarm112.AdminWeb/Alarm112.AdminWeb.csproj - StackExchange.Redis 2.9.32 (dokladnie ta sama wersja co Alarm112.Api).

**Weryfikacja**
- dotnet build Alarm112.sln -c Release = 0 bledow / 0 ostrzezen; src/Alarm112.AdminWeb 0/0; client-stride/Alarm112.Windows 0/0.
- dotnet test: Alarm112.Api.Tests 378/378 (375 + 3 nowe), Alarm112.Game.UI.Tests 147/147.
- E2E Playwright lokalnie: tests/api/ 82/82 i tests/admin/ 57/57 = 139/139 na Chromium; login.spec.ts (12 testow logowania, biletu i rewokacji) przeszedl przeciw AdminWeb z composite store bez skonfigurowanego Redisa.

**Pozostaje (swiadomie poza zakresem v50)**
- Lock kolejki shared actions pozostaje in-memory (src/Alarm112.Application/Services/SharedActionCoordinator.cs, calkowicie synchroniczny gate + Dictionary). docs/network/08 wprost dopuszcza to jako uproszczenie MVP; przejscie na Redis zmieniloby sygnatury na async i wymagaloby lockow per incydent, co rusza endpointy i okolo 12 testow.
- Risk gate bota: risk tolerance z profilu (data/config/bot_profiles.json) zamiast whitelist typow akcji.
- Envelope expired emitowany przez hosta tla zamiast sweepa leniwego.

## [v49] - 2026-11-11 - Kolejka potwierdzen shared actions (coop locks/acks) + odczyt kolejki z API

**Dodano (backend / siec)**
- src/Alarm112.Contracts/SharedActionQueueDto.cs - kontrakt kolejki potwierdzen: SharedActionQueueItemDto (sharedActionId, incidentId, requiredRole, state, requestedByRole, accepted, isBot, duplicate, requestedAtUnixSeconds, expiresAtUnixSeconds, secondsRemaining, reasons, timeline) oraz SharedActionQueueDto (sessionId, awaitingAck, resolved, conflict, expired, items, timeline).
- src/Alarm112.Application/Interfaces/ISharedActionCoordinator.cs - Submit / GetQueue / CountAwaitingAck.
- src/Alarm112.Application/Services/SharedActionCoordinator.cs - kolejka potwierdzen zgodna z docs/network/08: lock in-memory per sharedActionId, stany pending/resolved/conflict/expired, timeout domyslny 20 s (cap 45 s), retencja zaktualizowanych 120 s, sweep leniwy (bez hosta tla), konflikt = inny pending na tym samym incidentId, retry idempotentny oznaczany Duplicate=true, timeline per sharedActionId.
- Risk gate bota w wariancie MVP (whitelist typow akcji): kody bot-assist.blocked.risk-profile, bot-assist.blocked.role-online, bot-assist.role-offline, bot-assist.role-empty. Przy okazji naprawiony martwy warunek HasClaimedHuman (nigdzie nieustawiany) zastapiony przez HasHumanClaimed liczone z IConnectionRegistry.
- src/Alarm112.Api/Endpoints/SessionEndpoints.cs - GET /api/sessions/{sessionId}/shared-actions (odczyt kolejki, autoryzacja odczytu sesji jak pozostale GET-y).
- tests/Alarm112.Api.Tests/SharedActionCoordinatorTests.cs - 10 testow (pending, resolved, konflikt na tym samym incydencie, wygaśniecie po timeout, retencja, retry idempotentny, gate bota role-online/role-empty/whitelist, licznik awaiting-ack, timeline).
- tests/Alarm112.Api.Tests/SharedActionEndpointTests.cs - 2 testy HTTP: POST zwraca envelope per stan, GET zwraca kolejke.

**Zmieniono (backend / siec)**
- src/Alarm112.Api/Endpoints/SessionEndpoints.cs - POST /api/sessions/{sessionId}/shared-actions zwraca envelope dobrany do ResultCode: session.shared-action.resolved | rejected (konflikt i role-not-required) | expired | pending; payload rozszerzony o Duplicate.
- src/Alarm112.Contracts/SharedActionAckDto.cs - nowe pole Duplicate (idempotentny retry nie tworzy drugiego locka).
- src/Alarm112.Contracts/RoundStateDto.cs - nowe pole SharedActionsAwaitingAck (licznik akcji coop oczekujacych na potwierdzenie), obok istniejacego SharedActionsPending.
- src/Alarm112.Application/Interfaces/IOperationsBoardService.cs oraz Services/OperationsBoardService.cs - delegacja GetSharedActionQueueAsync do koordynatora.
- src/Alarm112.Application/Services/RoundRuntimeService.cs - opcjonalna zaleznosc ISharedActionCoordinator; SharedActionsAwaitingAck = CountAwaitingAck(sessionId). SharedActionsPending zostawiony bez zmian (licznik otwartych incydentow krytycznych, v43) - oba pola sa teraz osobne, bo to dwa rozne sygnaly UI.
- src/Alarm112.Api/ServiceCollectionExtensions.cs - rejestracja ISharedActionCoordinator jako singleton przed IRoundRuntimeService.

**Zmieniono (klient Stride)**
- client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs - RoundWireSnapshot + SharedActionsAwaitingAck; sygnal wspolnych akcji dla feedu rise/fall = SharedActionsPending + SharedActionsAwaitingAck, tak aby push i pull dawaly ten sam przebieg.
- client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs - mapowanie DTO -> snapshot przenosi SharedActionsAwaitingAck.

**Zweryfikowano**
- dotnet build Alarm112.sln: 0 bledow / 0 ostrzezen (TreatWarningsAsErrors).
- Alarm112.Api.Tests: 375/375 (baseline 362 + 10 koordynator + 2 endpointy).
- Alarm112.Game.UI.Tests: 147/147 (baseline 146 + 1 test SharedActionsAwaitingAck_RaisesAndClearsCombinedSignal).
- client-stride/Alarm112.Windows build Release: 0 bledow / 0 ostrzezen.
- E2E bez zmian w flow; baseline 139/139 (82 api + 57 admin) utrzymany jako referencja.

**Pozostaje (follow-up)**
- Leader-lock / Redis dla locka shared actions przy wielu wezlach sesji (docs/PLAN-DOKONCZENIA-PROJEKTU.md pkt 3).
- Risk gate bota liczony z risk tolerance profilu (data/config/bot_profiles.json) zamiast whitelist typow akcji.
- Wygaszanie timeoutow przez hosta tla albo broadcast envelope expired, zamiast tylko sweepa leniwego przy odczycie.

## [v48] - 2026-11-11 - Assety scen miasta: szesc presetow SVG 1080x1920, usuniete stuby *_STUB

**Dodano (content)**
- assets/art/placeholders/scene_city_evening.svg, scene_city_rain.svg, scene_city_winter.svg - zrodla SVG dla trzech brakujacych presetow z docs/art/27 (evening amber, heavy rain, winter fog), viewBox 0 0 1080 1920.
- tools/generate-scene-placeholder-svgs.cjs - proceduralny generator szesciu scen miasta: niebo z gradientem, daleki i bliski skyline, okna, budynki SHR/FIRE/POLICE, drogi, swiatla uprzywilejowane, warstwa pogody (deszcz, mgla, burza), winieta. Seed liczony z nazwy presetu, bez elementu <filter> (resvg go nie wspiera).

**Poprawiono (content)**
- assets/art/placeholders/scene_city_day.svg, scene_city_night.svg, scene_blackout.svg - viewBox 1024x1024 zastapiony przez 1080x1920. Wczesniej assety o nazwie 1080x1920 renderowaly sie jako 1080x1080, wiec nazwa byla niezgodna z docs/art/ASSET_NAMING.md i z pionem mobile (AGENTS.md: UI czytelne w pionie).
- tools/generate-placeholder-assets.ps1 - trzy nowe wpisy w $named (evening/rain/winter) oraz usuniecie bloku kopiujacego nearest-preset jako kopie *_STUB; .DESCRIPTION zaktualizowany.
- tools/render-svg.mjs - usuniecie BOM przed JSON.parse. PowerShell 5 Set-Content -Encoding UTF8 dodaje BOM, przez co render-svg.mjs wywolywal SyntaxError i caly pipeline padal pod ps5 (pwsh 7 dzialal).

**Usunieto (content)**
- Szesc martwych plikow art_scene_city_evening_1080x1920_amber_STUB.png, art_scene_city_rain_1080x1920_heavy_STUB.png, art_scene_city_winter_1080x1920_fog_STUB.png z assets/art/generated/ oraz z client-stride/Alarm112.Windows/Assets/Generated/.

**Zweryfikowano**
- assets/art/generated/assets.manifest.json: 99 wpisow, zero rekordow stub=true; wszystkie szesc scen 1080x1920 w stanach clear/amber/calm/heavy/fog/storm.
- Kopie w client-stride/Alarm112.Windows/Assets/Generated/ identyczne binarnie z assets/art/generated/.
- Podglad wizualny renderow (evening, rain, blackout, winter): kompozycja w pionie, warstwy i kolory zgodne z docs/art/27.
- Kod klienta, API i testy nie byly dotykalne: baseline Alarm112.Api.Tests 362/362 i Alarm112.Game.UI.Tests 146/146 bez regresji, build Windows 0 bledow / 0 ostrzezen.

---

## [v47] - 2026-11-11 - Formularz logowania AdminWeb (signed session cookie) + 12 testow e2e

**Dodano (kod)**
- src/Alarm112.AdminWeb/Endpoints/LoginEndpoints.cs - GET/POST /login i POST /logout. POST porownuje kredensy admina w sposob staly czasowo (SHA-256 + FixedTimeEquals), a next przechodzi przez SafeTarget (odrzuca //, odwrotny ukosnik i /login), więc brak open redirect.
- src/Alarm112.AdminWeb/Services/AdminSessionTicket.cs - bilet sesji w cookie: <unix expiry>.<hmac-sha256 base64url>, waznosc 8 h. AdminAuth:SessionSigningKey (min 32 znaki) nadaje waznosc biletom miedzy restartami i replikami; gdy nieustawiony, klucz jest wyprowadzany z kredensow admina.
- src/Alarm112.AdminWeb/Services/AdminSessionRevocationTracker.cs - lista rewindu biletow po logout (limit 4096 wpisow, auto-pruning przy zapisie i odczycie). Bilet pozostaje poprawny kryptograficznie do wygaśnięcia, dlatego logout zapamietuje go i odrzuca; bez tego podmieniony/stary cookie dalej logowal.
- src/Alarm112.AdminWeb/Templates/Login.html - formularz self-contained (karta do 420 px, inputy min 48 px i font 16 px pod telefony), meta robots noindex, ukryte next, blok bledu .login-error.
- src/Alarm112.AdminWeb/Program.cs - polityka limitera admin-login (30 POST / minute per IP) tylko dla POST /login; middleware akceptuje cookie biletu ORAZ Basic-Auth; IsBrowserHtmlRequest kieruje przegladarke na /login?next=, a sciezki /api/* zawsze dostaja 401 + WWW-Authenticate.
- src/Alarm112.AdminWeb/Templates/Dashboard.html - kontrolka logout w naglowku (form POST /logout); klucz i18n admin.nav.logout w siedmiu jezykach (wwwroot/js/i18n.js).

**Dodano (testy)**
- tests/e2e/tests/admin/login.spec.ts - 12 testow: formularz publiczny bez challenge, next tylko same-site, 302 na /login dla /admin (Accept: text/html), 401 + Basic dla /api/admin/*, bledne kredensy daja 401 bez cookie i z blokiem bledu, poprawne daja 302 + cookie httponly/samesite=lax, off-site next ignorowany, cookie uprawnia dashboard, logout rewinduje bilet (stary valor odrzucony), bilet podmieniony odrzucony, flow przegladarki oraz kontrolka logout.

**Zweryfikowano**
- dotnet build src/Alarm112.AdminWeb -c Release: 0 bledow / 0 ostrzezen (TreatWarningsAsErrors=true).
- E2E lokalnie na zywo: tests/api/ 82/82 PASS oraz tests/admin/ 57/57 PASS = 139/139 (Chromium, API 5080 + AdminWeb 5081).
- Smoke curl: /login 200; /admin (Accept: text/html) 302 => /login?next=%2Fadmin; /api/admin/sessions 401 + WWW-Authenticate niezaleznie od Accept.
- Brak zmian w API i kodzie dzielonym: baseline Api.Tests 362/362 i UI.Tests 146/146 bez regresji.

---

## [v46] - 2026-11-11 - Lokalny przebieg suite e2e (127/127) i instrukcja odpalenia stosu (docs)

**Zweryfikowano lokalnie (zywy stos)**
- tests/api/ = 82/82 PASS oraz tests/admin/ = 45/45 PASS, lacznie 127/127 na Chromium (Windows); API na http://localhost:5080 i AdminWeb na http://localhost:5081 odpalone przez dotnet run --no-launch-profile.
- Dwie wczesniejsze wpadki lokalne okazaly sie rozjazdem konfiguracji, nie regresja produktu: (a) test rostera dostawal HTTP 403 przy POST /api/sessions/{id}/invites, bo mintowal JWT domyslnym kluczem gdy serwer uzywal ApiAuth:Jwt:SigningKey; (b) start dyzuru na /game/ dawal TypeError: Failed to fetch, bo API stal na 127.0.0.1 a CSP AdminWeb dopuszcza connect-src tylko dla http://localhost:5080 i ws://localhost:5080.
- Znane ograniczenie: wspolny rownolegly przebieg projektow api i admin przeciw jednemu API przekracza global limiter 200 pozadan / 10 s per IP (src/Alarm112.Api/Program.cs:176-193) => HTTP 429; w CI problem nie wystepuje, bo joby e2e-api i e2e-admin maja osobne procesy API.

**Zmieniono (dokumentacja)**
- tests/e2e/README.md - nowa sekcja Uruchomienie stacku lokalnie (pelne srodowisko, --no-launch-profile, kolejnosc odpalenia) oraz Znane ograniczenia lokalne; tabela zmiennych o ADMIN_USERNAME, ADMIN_PASSWORD i JWT_SIGNING_KEY; struktura testow o admin/auth.spec.ts; stan przebiegu 124/124 -> 82+45 = 127/127.
- docs/PLAN-DOKONCZENIA-PROJEKTU.md - usunieto zaleglosc lokalnego odpalenia e2e; roadmapa pkt 4 zamknieta bez pozostalych zadan.

**Weryfikacja**
- playwright tests/admin/ = 45/45 (5.6 s); playwright tests/api/ = 82/82 (1.8 s); health API i AdminWeb = HTTP 200.
- Brak zmian kodu produkcyjnego: baseline Api.Tests 362/362 i UI.Tests 146/146 pozostaje bez regresji.

---

## [v45] - 2026-11-11 - Audyt roadmapy: weryfikacja stanu jakosci i trwalosci (docs)

**Zweryfikowano (stan faktyczny, korekta nieaktualnych notatek)**
- E2E Playwright: 9 specow (tests/e2e/tests/api/*, tests/e2e/tests/admin/*), 127 testow wykrytych przez playwright test --list; zintegrowane z CI (jobs e2e-api + e2e-admin w .github/workflows/ci.yml, npx playwright test tests/api|admin).
- Migracja na stabilny .NET 10: global.json sdk.version 10.0.302 (rollForward latestFeature, allowPrerelease false).
- Refaktor Program.cs: 534 linie (endpointy wydzielone do src/Alarm112.Api/Endpoints/*).
- CORS: default policy z Origins z config + walidacja originow produkcyjnych (HTTPS absolute); app.UseCors() w pipeline.
- PostgresSessionStore i pozostale store'y przez DI (src/Alarm112.Api/ServiceCollectionExtensions.cs:30); auth Redis; pagination w API (PaginatedListDto).

**Zmieniono (dokumentacja)**
- docs/PLAN-DOKONCZENIA-PROJEKTU.md - sekcja zaleglosci i roadmapa pkt 3/4 wyrownane ze stanem faktycznym (e2e nie jest pusty; .NET 10; refaktor; CORS; DI).

**Weryfikacja**
- playwright test --list = 127 tests in 9 files (kompilacja + wykrywalnosc specow); brak zmian kodu produkcyjnego (Api.Tests 362/362 i UI.Tests 146/146 bez regresji).

---

## [v44] - 2026-11-11 - Walidacja tresci odporna na nieczytelne pliki (precyzyjny catch)

**Dodano**
- `tests/Alarm112.Api.Tests/ContentValidationServiceTests.cs` - test `ValidateAsync_UnreadableFile_IsReportedInsteadOfThrowing` (plik trzymany z `FileShare.None` => IOException raportowany jako issue, brak wyjatkowania).

**Zmieniono**
- `src/Alarm112.Application/Services/ContentValidationService.cs` - `catch (JsonException)` rozszerzony o `catch (IOException)` i `catch (UnauthorizedAccessException)`; jeden zablokowany/nieczytelny plik-kandydat nie przerywa calego skanu `/api/content/validate` (wczesniej moglo dac HTTP 500).

**Weryfikacja**
- Api.Tests 361 -> 362/362 (nowy test); build `Alarm112.Windows` Release 0/0; Application layer, UI.Tests bez regresji.

**Pkt integracji**
- `/api/content/validate` zwraca pelna liste issues zamiast padac przy bledzie IO.

---

## [v43] - 2026-11-11 - SharedActionsPending liczony z otwartych incydentow krytycznych

**Dodano**
- `tests/Alarm112.Api.Tests/RoundRuntimeServiceTests.cs` - nowy test `GetRoundStateAsync_CountsPendingSharedActions_FromOpenCriticalIncidents` (otwarte krytyczne liczone, resolved wykluczone).

**Zmieniono**
- `src/Alarm112.Application/Services/RoundRuntimeService.cs` - `GetRoundStateAsync` liczy `sharedActionsPending = Count(Incidents: IsOpenIncident && IsCritical)`; `RoundStateDto.SharedActionsPending` zamiast stale 0; regula zgodna z `OperationsBoardService.RequiresSharedAction` (Severity==critical) i docs gameplay (shared action dla krytycznego incydentu).
- `tests/Alarm112.Api.Tests/RoundRuntimeServiceTests.cs` - LIVE-01: asercja `SharedActionsPending` 0 -> 1 (realna telemetria zamiast stuba MVP).

**Weryfikacja**
- Api.Tests 360 -> 361/361; UI.Tests 146/146; build Alarm112.Windows Release 0/0.

**Pkt integracji**
- Klient podlaczony bez zmian: `GameSessionManager` mapuje `dto.SharedActionsPending`, `RoundWireBridge.SharedActionsRiseAndFall` reaguje na rise/fall; osobna kolejka potwierdzen coop (`SharedActionAck`) jako pending = przyszly krok (MVP = sygnal cisnienia z krytycznych otwartych incydentow).

---

## [v42] - 2026-11-11 - Klient subskrybuje push round.state (PULL jako fallback)

**Dodano**
- `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs` - event `OnRoundState` + handler SignalR `_connection.On<RoundStateDto>("round.state", ...)` marshallowany na `Script.Scheduler` (ten sam wzorzec co pozostale eventy); typ `round.state` = dokladnie to, co nadaje RoundStateBroadcastHostedService (v41).
- `client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs` - `RoundPullPlanner.ShouldPullRoundState(lastRoundStateAt, now, fallbackSeconds)` - czysta, testowalna decyzja fallbacku PULL (bootstrap = MinValue => pull; inaczej pull gdy stan starszy niz okno); const `RoundStateFallbackSeconds = 6.0`.

**Zmieniono**
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs` - push round.state jako PRIMARY: subskrypcja `OnRoundState += HandleRoundStatePush` -> `ApplyRoundState`; `ApplyRoundState` odswieza `_lastRoundStateAt`; petla poll zamiast bezwarunkowego PULL co ~2 s robi PULL tylko gdy brak swiezego pusha (`ShouldPullRoundState`); nowy inspektor `RoundStateFallbackSeconds` (wartosc domyslna 6 s); reset `_lastRoundStateAt` przy JoinSession.

**Weryfikacja**
- UI.Tests 144 -> 146/146 (RoundWireBridgeTests: PullPlanner_RoundStateBootstrapPullsWithoutPriorState, PullPlanner_RoundStateFallbackOnlyWhenPushStale); Api.Tests 360/360; build Alarm112.Windows Release 0/0.

**Pkt integracji**
- Push + PULL fallback razem = odporne na reconnect i utrate grupy; brak leader-locka (wzorzec BotTick) w rozgloszaniu = pkt dla multi-node; SharedActionsPending nadal 0 (roadmapa pkt 2).

---

## [v41] - 2026-11-11 - Push SignalR round.state (cykliczne rozglaszanie stanu rundy)

**Dodano**
- `src/Alarm112.Api/Services/RoundStateBroadcastHostedService.cs` - BackgroundService co 3 s (RoundTickSeconds) rozsyla RoundStateDto do grupy SignalR o id sesji (event `round.state`); filtruje sesje po `State == Active` (oba store nie filtruja stanu), try/catch per sesja (blad nie zabija petli), blad store => pominiety tick; reuse IRoundRuntimeService.GetRoundStateAsync (logika v40); publiczny `BroadcastAsync(sendAsync, ct)` rozdziela logike od wysylki SignalR (testowalnosc bez mockowania IHubContext).
- `tests/Alarm112.Api.Tests/RoundStateBroadcastHostedServiceTests.cs` - 3 testy (tylko Active rozglaszany; blad sesji izolowany, petla dziala dalej; store niedostepny => 0 bez wyjatkowania).

**Zmieniono**
- `src/Alarm112.Api/ServiceCollectionExtensions.cs:160` - rejestracja `AddHostedService<RoundStateBroadcastHostedService>()` obok istniejacych hostow; DI gotowe (IRoundRuntimeService + ISessionStore + IHubContext<SessionHub> + ILogger - wszystkie juz zarejestrowane).

**Weryfikacja**
- Api.Tests 357 -> 360/360 (nowe x3); UI.Tests 144/144; build src/Alarm112.Api 0/0; build Alarm112.Windows Release 0/0. Rejestracja hosta objeta bootem pelnego hosta (Alarm112ApiFactory / SignalRHubTests).

**Pkt integracji**
- Klient `SessionNetworkClient` / `GameSessionManager` nadal robi PULL /round-state co ~2 s (fallback). Nastepny krok: subskrypcja `round.state` w kliencie i rezygnacja z pull-only; opcjonalnie leader-lock (wzorzec BotTick) dla rozgloszania w multi-node (obecnie snapshot idempotentny, duplikat nie szkodzi).

---

## [v40] - 2026-11-11 - Stan rundy (GET /round-state) liczony z ISessionStore (koniec mocka)

**Dodano**
- `tests/Alarm112.Api.Tests/RoundRuntimeServiceTests.cs` - 4 testy (faza i liczniki z aktywnego snapshotu; alert loaded gdy brak otwartych; Recovery->resolve-window; fallback demo gdy brak sesji).

**Zmieniono**
- `src/Alarm112.Application/Services/RoundRuntimeService.cs` - GetRoundStateAsync liczy faze, elapsed/tick, graczy human/bot, otwarte incydenty, stan alertu i panele rol z ISessionStore.TryGet; fallback BuildDemoRoundState gdy brak snapshotu; nowy ctor ISessionStore (DI singleton, bez zmian rejestracji); helpery PhaseFor/LayoutKeyFor/IsOpenIncident/IsCritical.

**Weryfikacja**
- RoundRuntimeServiceTests (4): faza dispatch/resolve, liczniki otwartych, alert critical/loaded, fallback demo; Api.Tests 353 -> 357/357. UI.Tests 144/144; build Alarm112.Windows Release 0/0.

**Pkt integracji**
- SharedActionsPending zostaje 0 (brak telemetrii wspolnych akcji w HudAlertDto). Fazy serwera zgodne ze skladnia klienta RoundWireModel.PhaseFromKey. SignalR push session.phase.changed (v41) reuse te sama logike.

---

## [v39] — 2026-11-11 — Ocena raportu liczona po stronie serwera (telemetria snapshotu + progi configu)

**Dodano**
- `src/Alarm112.Application/Services/SessionReportGrader.cs` — serwer liczy litere, gwiazdki i wynik z telemetrii snapshotu (incydenty + jednostki) przy uzyciu progow z `round_grading.json`. Fail-safe: brak lub niespoójny config => defaults MVP (900/800/700/600, gwiazdki 900/700).
- `src/Alarm112.Application/Models/ContentJsonModels.cs` — `RoundGradingConfigJson` / `RoundGradeThresholdsJson` / `RoundStarThresholdsJson` (deserializacja progow ocen i gwiazdek).
- `tests/Alarm112.Api.Tests/SessionReportGraderTests.cs` — 9 testow (progi fallback/custom, gradacja S/A/F/otwarte/utraaty jednostek, config repo = defaults).

**Zmieniono**
- `src/Alarm112.Application/Services/QuickPlayService.cs` — `GetReportAsync` liczy ocene z `ISessionStore.TryGet` + `SessionReportGrader`, nadpisuje metryki incydentow wartościami telemetrii; fallback `VerticalSliceFactory.CreateReport` gdy brak snapshotu.
- `src/Alarm112.Api/Alarm112.Api.csproj` — `Microsoft.AspNetCore.SignalR.StackExchangeRedis` 10.0.13 -> 10.0.15 (fix NU1903).

**Weryfikacja**
- `SessionReportGraderTests` (9): progi fallback/custom, gradacja S/A/F/otwarte/utraaty jednostek; Api.Tests 344 -> 353/353 (bez flagi NuGetAudit; NU1903 usuniety). UI.Tests 144/144; build Alarm112.Windows Release 0/0.

**Pkt integracji**
- Narracja i cisnienie raportu zostaja z vertical-slice (brak telemetrii czasowej rundy). Serwer nie pcha jeszcze realnego `RoundGrade` (gwiazdki) do klienta — `SessionReportDto` niesie tylko litere.

---

## [v38] — 2026-11-11 — Progi balansu raportu jako content (data/config/round_grading.json) + loader

**Dodano**
- `data/config/round_grading.json` — progi ocen S/A/B/C i prog gwiazdek 3/2 jako content (docs/gameplay/31, liveops).
- `client-stride/Alarm112.Game/Scripts/Session/RoundBalanceRules.cs` — `RoundBalanceThresholds` + `RoundBalanceRules` (Parse/LoadOrDefault/LocateConfigPath). Fail-safe: brak pliku lub blad => defaults MVP (900/800/700/600, gwiazdki 900/700).

**Zmieniono**
- `client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs` — ctor przyjmuje `RoundBalanceThresholds`; progi liter i gwiazdek liczone z `_balance`; stare przeciazenie `ComputeGrade` deleguje do defaults.

- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs` — `_round = new(RoundBalanceRules.LoadOrDefault())` (progi klienta zgodne z configiem).
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` — Compile Include `RoundBalanceRules.cs`.

**Weryfikacja**
- Testy `RoundBalanceRulesTests` (7): config repo = defaults MVP, parse custom, fail-safe (malformed/niesopadne/brak gwiazdek), progi liter i gwiazdek w Rundzie. UI.Tests 137 -> 144/144.
- build Alarm112.Windows Release 0/0; Api.Tests 344/344 (walidacja contentu przechodzi dla nowego JSON).

**Pkt integracji**
- Serwer pozostaje autorytetem wyniku (`VerticalSliceFactory` zwraca stale ocene); config ujednolica progi fallbacku klienta. Docelowo grading backendowy (Application service + `IContentBundleLoader.LoadConfigAsync`) porzuci hardcoded "A".

---

## [v37] — 2026-11-11 — Raport w renderze Stride (bind z GameSessionManager.Round + klawisze CTA)

**Dodano**
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs`: `BindSessionRound()` leniwie rozwiazuje obiekt sesji w scenie (`GetService<SceneSystem>` + `SceneInstance.RootScene.Entities`) i binduje `GameSessionManager.Round` do `MenuFlowController`; helper `ReportAccent(outcomeLabel)` (kolor wyniku bez nowych literalow Color4).
- `client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs`: `RefreshReport()` — odswieza raport, gdy runda zakonczyla sie pozniej niz otwarcie ekranu raportu; poza stanem Report i bez zbindowanej rundy to no-op.
- Klawisze ekranu raportu w renderze Stride: `R` menu (fallback `GoHome()`), `P` powtorz (`MissionCta.Retry`), `N` nastepna misja (`MissionCta.NextMission`).
- Testy `RefreshReport_PicksUpLateServerResolution` i `RefreshReport_OutsideReportState_IsNoOp` (MenuFlowControllerTests).

**Zmieniono**
- `DrawReport()` renderuje prawdziwe dane `ReportView`, gdy `IsReady` (ocena + gwiazdki + wynik, porada, linie przyczyn porazki, etykiety CTA, hint klawiszy); placeholder `KPI 03 • ETA 02` pozostaje fallbackiem bez rundy.

**Weryfikacja**
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` → 137/137 (135 + 2 nowe).
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` → 0 bledow / 0 ostrzezen.
- Naprawa API Stride 4.3: `IServiceRegistry` udostepnia `GetService<T>()` (null gdy brak), nie `TryGet`/`GetSafe`; `SceneInstance` nie ma `Entities` — encje sa w `RootScene.Entities`.

**Pkt integracji**
- Fazy rundy z serwera pozostaja w modelu PULL (`GET /api/sessions/{id}/round-state`, `/report`); push `session.phase.changed` (docs/server/00_SIGNALR_EVENT_CATALOG.md) do zrealizowania.
- `StrideHudRenderSystem.Text(...)` to nadal stub (docs/ui/20) — prawdziwy font/atlas do podpiecia.

## [v36] — 2026-11-11 — Raport z dyżuru spięty z flow menu (prezentacja + CTA)

**Dodano**
- `client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs` — `ReportView` (typ: `RoundReportModel`), `BindRound(RoundFlowModel)` jako punkt integracji prezentacji, `ChooseReportCta(MissionCta)` realizujący CTA raportu oraz helpery `BuildReportFromRound()` i `ResetReport()`.
- `tests/Alarm112.Game.UI.Tests/MenuFlowControllerTests.cs` — helpery `FinishedRound`/`ReportFlow` plus 6 testów: raport z prawdziwej oceny i wyniku, fallback placeholder, retry po porażce, odrzucenie `Retry` przy sukcesie, `ChangeRole`, odrzucenie CTA poza stanem raportu.

**Zmieniono**
- `FinishShift()` buduje raport z `RoundFlowModel` jeżeli petla rundy jest zbindowana i model jest gotowy; placeholder `KPI 03 • ETA 02 - SUKCES.` pozostaje wyłącznie jako fallback (brak rundy albo runda poza `Summary`).
- `BeginShift()` i `GoHome()` resetują `ReportView`, dzięki czemu stare oceny i CTA nie przeżywają przejść menu.
- `MenuFlowController` zaczął korzystać z `Alarm112.Game.Scripts.Session` (jedno `using`, bez zależności silnikowych).

**Weryfikacja**
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` — 135/135 przechodzi (129 z v35 plus 6 nowych).
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` — 0 błędów, 0 ostrzeżeń.

**Pkt integracji**
- Warstwa Stride (`GameSessionManager` i HUD) nadal nie woła `BindRound(GameSessionManager.Round)` ani `ChooseReportCta`; dopóki tego nie nastąpi, raport w grze pozostaje placeholderem fallbacku.
- Render wierszy `RoundReportModel` (ocena, gwiazdki, `FailureLines`, przyciski CTA) nie jest jeszcze rysowany w żadnym kontrolerze Stride.

## [v35] — 2026-11-11 — G3 raport: RoundReportModel (mapuje RoundFlowModel na wiersze ekranu raportu) + testy 129/129

**Dodano**
- client-stride/Alarm112.Game/Scripts/UI/RoundReportModel.cs — engine-free view model raportu: ocena, gwiazdki, etykieta wyniku, CTA wg wyniku, top 3 galazie porazki, porada; Build gotowy tylko w fazie Summary.
- tests/Alarm112.Game.UI.Tests/RoundReportModelTests.cs — 5 testow (sukces/czesciowy/porazka/poza-Summary/format gwiazdek i etykiet CTA).

**Zmieniono**
- tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj — Compile Include RoundReportModel.cs.

**Weryfikacja**
- dotnet test tests/Alarm112.Game.UI.Tests -c Release -> 129/129.
- dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release -> 0/0.

**Pkt integracji**
- Render raportu (Stride UI / SceneRouter) wywoluje RoundReportModel.Build; CTA z Ctas podpiac do MenuFlowController/SceneRouter.
- Progi balansu (GradeS/A/B/C) nadal jako stale w RoundFlowModel — do przeniesienia do data/config (liveops-TODO).

## [v34] — 2026-11-11 — G3 most klient<->serwer: RoundWireBridge + pull /round-state i /report (lifecycle rundy) + testy 124/124

**Dodano**
- `client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs` — silnikowo niezalezny most wire (bez zaleznosci od Alarm112.Contracts): `RoundWireSnapshot`/`RoundReportWire` (odpowiedniki `RoundStateDto`/`SessionReportDto`), `RoundWireMap` (kanoniczne klucze `round.phase.*` -> `RoundPhase`; litera oceny -> `RoundGrade` z gwiazdkami/outcome jako polityka prezentacji klienta — te pola nie ida drutem), `RoundWireBridge` (stanowy, idempotentny: `ApplyRoundState` forward-only + sygnal wspolnych akcji jako feed Critical; `ApplyReport` zamyka runde tylko z Active/Recovery; `report` z round-state trzyma Recovery), `RoundPullPlanner` (raport pullujemy w Recovery/Summary, jednorazowo).
- `tests/Alarm112.Game.UI.Tests/RoundWireBridgeTests.cs` (11 testow: kolejnosc faz z probe, dedup feedu, trzymanie Recovery bez oceny, warianty liter/gwiazdek, planner raportu) + jawny `Compile Include` `RoundWireModel.cs` w csproj testow.
- Pull HTTP w kliencie: `SessionNetworkClient.GetRoundStateAsync`/`GetSessionReportAsync` (GET `/api/sessions/{id}/round-state` i `/report`; `ResolveApiBase` z `HubUrl` `.../hubs/session` -> `.../api`; timeout 8s; null na blad HTTP/wyjmek).

**Zmieniono**
- `GameSessionManager.cs` — inicjalizuje `RoundWireBridge(_round,_objectives)`; publiczne `ApplyRoundState(RoundStateDto)`/`ApplyReport(SessionReportDto)`; petla `Execute` pulluje co `RoundPollSeconds` (domyslne 2s) stan rundy + raport i karmi most; `PullRoundSnapshotAsync`/`PullRoundReportAsync`; reset `_reportPulled` przy `JoinSession`.
- FIX wire: handler `session.state.changed` czyta `toState` (serwer wysyla `fromState/toState`, nie `state`) + `MapSessionState` mapuje `Draft/Lobby/Countdown/Active/Recovery/Summary/Archived` -> `ClientSessionState` (wczesniej `Lobby`/`Draft` nie mapowaly sie).

**Weryfikacja**
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` = 0 bledow / 0 ostrzezen.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 124/124 (113 z v33 + 11 nowych).
- HTTP/GUI smoke pominiety (brak zywego backendu w srodowisku). Autoryzacja odczytu `SessionReadAuthorizationFailureAsync` przepuszcza anonow (vertical slice), pull bez tokenu OK.

**Pkt integracji**
- HUD/raport (`StrideHudRenderSystem`/`RoleHudController`) nadal nie czyta `Round.Grade/AllowedCtas()/TopFailures()` ani `Objectives.VisibleFeed()`; `RoundWireBridge` jest gotowym zrodlem.
- Progi balansu `RoundFlowModel` (GradeS/A/B/C, Star3/Star2) + polityka gwiazdek `RoundWireMap` do przeniesienia do `data/config` (liveops, reg.5 AGENTS.md).
- Lifecycle rundy nie ma envelope w `docs/server/00_SIGNALR_EVENT_CATALOG.md` — klient pcha sie przez PULL GET; docelowo emisja `session.phase.changed`/`session.kpi.updated` po stronie serwera.

---
## [v33] — 2026-11-11 — G3 petla „1 pełny dyżur" (RoundFlowModel: fazy + grading + gate fail/retry/next) + testy 113/113

### Dodano
- `client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs` — silnikowo niezależna orkiestracja pełnego dyżuru wg `docs/gameplay/18,31` i `docs/ui/47,51,54,31`: `RoundPhase` (Idle/Countdown/Active/Recovery/Summary) z wymuszoną kolejnością, `RoundOutcome` (Success/Partial/Fail), `FailReason` (6 gałęzi porażki z `docs/ui/47`), `MissionCta` (retry/retry z botami/zmiana roli/następna/briefing/home), `GradingInputs`/`RoundGrade` (ocena literowa S–F + gwiazdki 0–3 + porada retry wg `docs/gameplay/31`), `AllowedCtas()` zależne od wyniku, `Retry(seed, variant)` (ten sam seed lub wariant), `TopFailures`/`RetryHints`, `FinishWithServerGrade` (pkt integracji dla wyniku z serwera). MVP progi balansu jako stałe do przeniesienia do `data/config`.
- `tests/Alarm112.Game.UI.Tests/RoundFlowModelTests.cs` (11) — kolejność faz, Success/Partial/Fail, litery i gwiazdki, CTA wg wyniku, dedup+TopFailures, Retry z seedem/wariantem, ocena z serwera, wyjątek przy zamknięciu za wcześnie.

### Zmieniono
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs` — udostępnia `public RoundFlowModel Round` (hak dla HUD/ekranów raportu; wzorzec jak `BotFill`/`Objectives`). Przejścia fazy napędzane `session.state.changed`; gate z raportu = jawny punkt integracji.
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` — dołącza `RoundFlowModel.cs` do kompilacji testów UI.

### Weryfikacja
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` — 0 błędów / 0 ostrzeżeń.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` — 113/113 (102 z v32 + 11 nowych). Brak regresji.
- Pkt integracji: `RoleHudController`/`StrideHudRenderSystem` + ekrany raportu (`docs/ui/35,38,42`) mają czytać `Round.AllowedCtas()/Grade/TopFailures()`; wynik/ocena z serwera przez `FinishWithServerGrade` lub liczone lokalnie `Finish(GradingInputs)`.

---

## [v32] — 2026-11-11 — G3 cele misji + strumień zdarzeń (ObjectiveTracker) + testy 102/102

### Dodano
- `client-stride/Alarm112.Game/Scripts/Session/ObjectiveTracker.cs` — silnikowo niezależny autorytet logiki celów + feedu wg `docs/ui/39` i `docs/ui/44`: `ObjectiveStatus` (Locked/Active/AtRisk/Completed/Failed), `ObjectivePriority`, `ObjectiveEntry`/`ObjectiveSnapshot`, `ObjectiveTracker` (Unlock/Advance/SetProgress/MarkAtRisk/Complete/Fail, bramka misji `IsMissionComplete`/`HasFailure`, `OnMissionGate`), `EventFeedEntry` + `FeedKind` (dispatch/success/delayed/route blocked/objective advanced/failed/team warning/mission gate), `VisibleFeed` (max 8, krytyczne przypięte 2 s), grupowanie niskiego priorytetu. Brak zależności od Stride.
- `tests/Alarm112.Game.UI.Tests/ObjectiveTrackerTests.cs` (10) — dodań/duplikat/pusta nazwa, Unlock→Advance→Completed, AtRisk→Advance, Fail (critical feed + `HasFailure`), bramka misji, grupowanie Low, limit feedu 8, przypięcie krytycznego, reset.

### Zmieniono
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs` — udostępnia `public ObjectiveTracker Objectives` (hak dla HUD, wzorzec jak `BotFill`). Napełnianie feedu/objektów z wire'a pozostaje jawnym punktem integracji (brak wymyślania kształtu zdarzeń — reg.5/7 AGENTS.md).
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` — dołącza `ObjectiveTracker.cs` do kompilacji testów UI.

### Weryfikacja
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` — 0 błędów / 0 ostrzeżeń.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` — 102/102 (92 z v31 + 10 nowych). Brak regresji.
- Pkt integracji: `RoleHudController`/`StrideHudRenderSystem` mają czytać `Objectives.Snapshot()`/`VisibleFeed()`; przejścia celów napędzane zdarzeniami z serwera (`session.state.changed`, `incident.*`).

---

## [v31] — 2026-11-11 — G3 fallback AI bota po stronie klienta (BotFillTracker) + testy 92/92

### Dodano
- `client-stride/Alarm112.Game/Scripts/Session/BotFillTracker.cs` — silnikowo niezależny model fallbacku bota wg `docs/ai/06`: `BotFillReason` (EmptySlot/Disconnect/Afk/HighPing/ManualTest), `BotFill`, `BotAction`, klasa `BotFillTracker` (przejęcia, odzyski roli, licznik aktywnych botów, wskazanie stabilizacji, historia akcji z limitem 50/role). Brak zależności od Stride.
- `tests/Alarm112.Game.UI.Tests/BotFillTrackerTests.cs` (7) — pusty slot, rozłączenie zachowuje najwcześniejszy `SinceUtc`, odzysk roli zwalnia slot i zachowuje audyt, limit historii, progi stabilizacji 2/4 vs 3/4, `SetExpectedRoleCount`, walidacja pustej roli.

### Zmieniono
- `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs` — spinanie `BotFillTracker`: zdarzenie `OnBotFillChanged`, obsługa `session.player.disconnected` (badge/audyt przejęcia roli przez bota, `botTakeover`) i `session.player.joined` (odzysk roli przez gracza). Reconnect/heartbeat pozostaje w `SessionNetworkClient` (bez zmian).
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` — dołącza `BotFillTracker.cs` do kompilacji testów UI.

### Weryfikacja
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` — 0 błędów / 0 ostrzeżeń.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` — 92/92 (85 z v30 + 7 nowych). Brak regresji.
- Pkt integracji (jawny, niezrealizowany): `BotFillTracker.RecordBotAction` nie jest jeszcze zasilany z wire'a (niepotwierdzony kształt envelope akcji bota); badge BOT w HUD czeka na podpięcie do `RoleHudController`/`StrideHudRenderSystem`.

---

## [v30] — 2026-11-11 — G1 grafika: pipeline assetów + design tokens + testy 85/85

### Dodano
- `client-stride/Alarm112.Game/Scripts/UI/DesignTokens.cs` — lustrzane odbicie `assets/ui/design-tokens.css` (tła, akcent alarmowy `#ff4b1f`, stany, tekst, bordy, typografia, motion, touch) oraz mapa `Roles` kluczowana stałymi `RoleType`; punkt integracji warstwy renderującej HUD. Bez zależności od silnika.
- `tools/render-svg.mjs` — rasterizer SVG→PNG przez `@resvg/resvg-js`; wycina komentarze XML, zwraca rzeczywiste wymiary PNG.
- `tools/generate-placeholder-assets.ps1` — pipeline G1: rasteryzuje ~95 SVG z `assets/` do nazw wg `docs/art/ASSET_NAMING.md`, kopiuje do `client-stride/Alarm112.Windows/Assets/Generated/` (zachowując 2 legacy kebab PNG), dokłada stuby presetów pogody (`docs/art/27`) i pisze `assets/art/generated/assets.manifest.json`.
- `assets/art/generated/*` — 98 PNG + 1 JPG + manifest (99 wpisów).
- `tests/Alarm112.Game.UI.Tests/DesignTokensTests.cs` (6) — pokrycie ról, format hex/rgba, kanoniczne akcenty.

### Zmieniono
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj` — dołącza `DesignTokens.cs` do kompilacji testów UI.

### Weryfikacja
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` — 0 błędów / 0 ostrzeżeń.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` — 85/85 (79 + 6 nowych).
- `pwsh tools/generate-placeholder-assets.ps1` — manifest 99 wpisów; legacy PNG zachowane; status kamienia M1.

## [v29] — 2026-11-09 — G2 dokończenie: modele HUD + testy 79/79

### Dodano
- `client-stride/Alarm112.Game/Scripts/UI/ViewportScaleModel.cs` — skalowanie przestrzeni projektowej 1080x1800 do backbuffera (letterbox i offsety), przeliczanie minimalnego celu dotyku z DPI
- `client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs` — stan HUD aktywnego dyżuru (statusy ról, licznik zdarzeń, toast 3000 ms, tekst połączenia), tick czasowy bez zależności od silnika
- `client-stride/Alarm112.Game/Scripts/UI/BottomSheetModel.cs` — placementy `Collapsed`/`Expanded`/`Full` (wysokości 120/480/850 px) i cykl stanów
- `client-stride/Alarm112.Game/Scripts/UI/FtueStepSequence.cs` — sekwencja 5 kroków FTUE oraz `FtueProgress` z `Start`/`Advance`/`Complete`
- `tests/Alarm112.Game.UI.Tests/ShiftHudModelTests.cs` (11), `tests/Alarm112.Game.UI.Tests/ViewportScaleModelTests.cs` (8), `tests/Alarm112.Game.UI.Tests/BottomSheetModelTests.cs` (7), `tests/Alarm112.Game.UI.Tests/FtueStepSequenceTests.cs` (9) — łącznie 79 testów UI bez zależności od silnika

### Zmieniono
- `client-stride/Alarm112.Game/Scripts/UI/UIScaleManager.cs` — deleguje skalowanie do `ViewportScaleModel` (bez duplikacji matematyki)
- `client-stride/Alarm112.Game/Scripts/UI/RoleHudController.cs` — HUD oparty na `ShiftHudModel`; wysokość projektowa 1920 → 1800 px; `HudTickMs` = 16 ms
- `client-stride/Alarm112.Game/Scripts/UI/BottomSheetController.cs` — geometria z `BottomSheetModel` (placementy zamiast własnych stałych)
- `client-stride/Alarm112.Game/Scripts/UI/FtueOnboardingController.cs` — kroki i postęp z `FtueStepSequence`/`FtueProgress`
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs` — prezentacja code-native bez assetów `.scen`/`.ui`/`.sdf`; skróty `Enter`/`Esc`/`O`/`Down`/`Up`/`D`/`R` oraz `S` (bottom sheet)
- Prezentacja tekstu w rendererze to stub prostokąta (punkt integracji atlasu fontu: `docs/ui/20`); `GetScreenDpi` to stub warunkowy (320 dpi mobilny / 96 dpi desktop)

### Weryfikacja
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release`: 0 błędów, 0 ostrzeżeń
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release`: 79/79
- `dotnet build Alarm112.sln`: 0 błędów, 0 ostrzeżeń
- `pwsh tools/client-contract-check.ps1`: passed
- `dotnet test tests/Alarm112.Api.Tests`: 344/344
- `dotnet build client-stride/Alarm112.Stride.sln -c Release`: `error MSB6006: java.exe exited with code 1` przy pakowaniu APK — ograniczenie środowiska (brak Android SDK/Java), nie regresja kodu

### Architektura
- Encje świata i `UIComponent` w `StrideLocalGame.cs` pozostają jako G3/M3; prezentacja HUD idzie przez `StrideHudRenderSystem` (AGENTS.md zasada 3: podział warstw)

## [v28] — 2026-11-09 — G2: flow menu → runtime (logika + testy)

### Dodano
- `tests/Alarm112.Game.UI.Tests/` — projekt testów UI (44 testy: 23 `MenuFlowControllerTests`, 21 `SceneRouterTests`), zarejestrowany w `Alarm112.sln`
- `client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs` — stany `Home` → `CampaignSelect`/`QuickPlay`/`CoopSelect` → `RoleSelection` → `Briefing` → `ActiveShift` → `Report`, nakładki (settings, FTUE), sloty ról, widgety home
- `client-stride/Alarm112.Game/Scripts/UI/SceneRouter.cs` — rejestr scen i przejścia (`None`, `OverlayFade`, `CardExpand`, `BottomSheetSlide`, `ParallaxShift`, `RouteToSessionWipe`, `QuickPlayFlash`), limit 0,25 s i tryb ograniczonego ruchu
- `client-stride/Alarm112.Game/Scripts/UI/RoleConstants.cs` — wspólne identyfikatory czterech ról dla kontrolerów UI

### Zmieniono
- `MenuFlowController` i `SceneRouter` podłączone do warstwy HUD w `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs`: `Enter`/`Space` → `Advance`, `Esc` → `GoHome`, `O` → `ToggleSettings`, `Down`/`Up` → `MoveSelection`, `D` w `ActiveShift`, `R` w `Report`
- `StrideHudRenderSystem.cs` renderuje przestrzeń projektową 1080x1800 skalowaną do backbuffera z letterboxem i clipem, więc flow pozostaje czytelny przy dowolnych proporcjach okna

### Architektura
- Flow Home → Briefing → Aktywny dyżur → Raport jest pokryty testami bez zależności od silnika: projekt testowy kompiluje źródła Stride przez `Compile Include` bez referencji do `Alarm112.Game.csproj`
- Flow `Home` → `Briefing` → `Aktywny dyżur` → `Raport` jest uruchamialny native w Stride przez `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs`; `--fallback` WinForms pozostaje certyfikowaną ścieżką awaryjną PC. Pozostałość G3/M3 to encje i `UIComponent` (`FtueOnboardingController`, `BottomSheetController`, `RoleHudController`, `UIScaleManager`) w `client-stride/Alarm112.Windows/StrideLocalGame.cs`

### Weryfikacja
- `dotnet test tests/Alarm112.Game.UI.Tests`: 44/44; `dotnet test Alarm112.sln`: UI 44/44 i API 344/344
- `dotnet build client-stride/Alarm112.Stride.sln -c Release`: bez błędów, 19 ostrzeżeń platformowych
- Brak zmian w kodzie produkcyjnym backendu; żadne wdrożenie na serwer `gbcom2`

---

## [v27] — 2026-11-07 — Plan: grafika, petla gry, menu

### Dodano
- `docs/PLAN-DOKONCZENIA-GRAFIKA-PETLA-MENU.md` — plan G1–G4 (grafika menu/keyart, flow menu→runtime w Stride, petla rozgrywki + HUD, audio/polish/continuity) z kryteriami akceptacji, ryzykami i kamieniami milowymi
- Aktualizacja `docs/deployment/STATUS.md` — retest lokalnych buildów i testów
- `tools/smoke-pc-client.ps1` — smoke launchu klienta PC (wariant Stride i wariant `--fallback` WinForms)

### Architektura
- Wskazany brak routeru scen w Stride (`client-stride/Alarm112.Windows/StrideLocalGame.cs`) jako główny blocker UI-flow; flow istnieje dziś tylko w trybie `--fallback` (WinForms)

### Poprawki
- `src/Alarm112.Infrastructure/Persistence/PostgresSessionStore.cs` — `reader.Close()` przed `transaction.Commit()`, bez konfliktu odczytu z finalizacją transakcji
- `tests/Alarm112.Api.IntegrationTests/PostgresSessionMembershipStoreIntegrationTests.cs` — asercja przez ponowny odczyt `GetMember`, bo `timestamptz` w PostgreSQL zaokrągla do 1 mikrosekundy
- `client-stride/Alarm112.Web/Alarm112.Web.csproj` — jawne `PublishTrimmed=false` (trimer przerywał publish WASM)
- `.github/workflows/ci.yml` — healthcheck i E2E przez `http://127.0.0.1:5080` zamiast `localhost`

### Weryfikacja
- Testy jednostkowe API: 344/344; integracyjne z PostgreSQL: 3/3
- Smoke launchu PC: `stride` PASS (okno `Stride Game`, 134,5 MB, 9,1 s) oraz `winforms-fallback` PASS (okno `112: Centrum Alarmowe`, 85 MB, 6,5 s), oba z czystym zamknięciem procesu
- `Alarm112.sln`: build bez błędów i ostrzeżeń; `client-stride/Alarm112.Stride.sln`: bez błędów, 24 ostrzeżenia platformowe

---

## [v26] — 2026-03-29 — Real Android Build + Bugfix Freeze

### Dodano
- `RealAndroidBuildService` z endpointem `/api/real-android-build`
- `OperatorDispatcherShowcaseDto` — showcase przepływu operator/dispatcher
- Dokumentacja `48_V26_REAL_ANDROID_BUILD_AND_BUGFIX_FREEZE_SCOPE.md`
- E2E Playwright tests project (`tests/e2e/`)
- `DEMO_SCRIPT.md`, `DEMO_REPORT.md`, `CHANGELOG.md`
- `DEPLOY.md`, `ADMIN_GUIDE.md`, `USER_GUIDE.md`
- Artefakty katalogów (`artifacts/e2e/`, `artifacts/demo/`)

### Naprawiono
- Health endpoint pokazuje v26 (był v25)
- `verify.ps1` — pełny skrypt build+test+smoke (był placeholder)
- `docker-verify.ps1` — smoke po `docker compose up`
- Dockerfile kopiuje `data/` do `/app/data`
- Healthchecks i named volumes w docker-compose

### Architektura
- CORS, rate limiting i error handling (ProblemDetails) aktywowane w `Program.cs`
- `find-free-port.ps1` i `find-free-port.sh` dodane do `tools/`

---

## [v25] — 2026-03-15 — Final Handoff Android Build

### Dodano
- `FinalHandoffService` z `FinalHandoffPackDto`
- `ReleaseReadinessV25Dto`, `ReleaseNotesDraftDto`
- Dokumentacja `46_V25_FINAL_HANDOFF_ANDROID_BUILD_SCOPE.md`

---

## [v24] — 2026-03-01 — Internal Test + Liveops

### Dodano
- `InternalTestService` z `InternalTestPackDto`, `InternalTestBuildStepDto`
- `LiveopsReviewPanelDto`, `LiveopsReviewWidgetDto`
- `PlaytestReleaseLiveopsLoopDto`, `PlaytestFeedbackFormDto`
- Dokumentacja `44_V24_INTERNAL_TEST_AND_LIVEOPS_SCOPE.md`

---

## [v23] — 2026-02-15 — Android Preview + Release Readiness

### Dodano
- `AndroidPreviewService`, `AndroidRcPipelineDto`, `GooglePlayInternalTestingDto`
- `StoreComplianceDto`, `StoreShotMockDto`
- Dokumentacja `42_V23_ANDROID_PREVIEW_AND_RELEASE_READINESS_SCOPE.md`

---

## [v22] — 2026-02-01 — Release Candidate Showcase

### Dodano
- `ReleaseCandidateService`, `ReleaseCandidatePackageDto`
- `BugfixFreezeDto`, `BugBashChecklistItemDto`
- `ReviewFeedbackDashboardDto`, `ReviewFeedbackSummaryDto`
- Dokumentacja `40_V22_RELEASE_CANDIDATE_SHOWCASE_SCOPE.md`

---

## [v21] — 2026-01-15 — Quasi-Final Showcase Build

### Dodano
- `ReviewBuildService`, `ReviewBuildPackageDto`
- `FinalPromoMediaDto`, `FinalTrailerStoreDemoDto`
- Dokumentacja `38_V21_QUASI_FINAL_SHOWCASE_BUILD_SCOPE.md`

---

## [v20] — 2026-01-01 — Showcase Demo Package

### Dodano
- `ShowcaseDemoService`, `ShowcaseMissionDto`, `ShowcaseMissionStepDto`
- `OnboardingFlowDto`, `OnboardingHintDto`
- `DemoPresentationFlowDto`, `DemoCapturePlanDto`
- Dokumentacja `36_V20_SHOWCASE_DEMO_PACKAGE_SCOPE.md`

---

## [v19] — 2025-12-15 — Scoreboard + Rewards + Retry Prep

### Dodano
- `NearFinalSliceService`, `NearFinalSliceFlowDto`
- `MetaProgressionDto`, `ProfileCosmeticDto`
- `RetryPreparationDto`, `FailRetryNextFlowDto`
- Dokumentacja `34_V19_SCOREBOARD_REWARDS_RETRYPREP_SCOPE.md`

---

## [v18] — 2025-12-01 — Runtime UI Recovery

### Dodano
- `RuntimeUiFlowService`, `RecoveryHudTriggerDto`, `RecoveryDecisionCardDto`
- `ReportRoomPolishDto`, `ReportRoomVariantDto`
- Dokumentacja `32_V18_RUNTIME_UI_RECOVERY_SCOPE.md`

---

## [v17] — 2025-11-15 — Quasi-Production Demo

### Dodano
- `QuasiProductionDemoService`, `QuasiProductionDemoFlowDto`
- `RuntimeScoreboardDto`, `PostRoundReportDto`
- `MissionCompleteFlowDto`, `SessionReportDto`
- Dokumentacja `30_V17_QUASI_PRODUCTION_DEMO_SCOPE.md`

---

## [v16] — 2025-11-01 — Live Route + Objective Timer

### Dodano
- `RuntimePolishService`, `LiveRouteRuntimeDto`, `LiveRouteSegmentStateDto`
- `ObjectiveTrackerDto`, `ObjectiveStateTransitionDto`
- Dokumentacja `28_V16_LIVE_ROUTE_OBJECTIVE_TIMER_SCOPE.md`

---

## [v15] — 2025-10-15 — Playable Runtime Map

### Dodano
- `PlayableRuntimeService`, `PlayableRuntimeMapDto`
- `DispatcherLoopDto`, `RuntimeDispatchOutcomeDto`
- `VisualRuntimeRouteLayerDto`
- Dokumentacja `26_V15_PLAYABLE_RUNTIME_MAP_SCOPE.md`

---

## [Vertical Slice] — 2025-06-01 — Pierwsze grywalne

### Dodano
- `SessionService`, `BotDirector`, `BotTickHostedService`
- `InMemorySessionStore`
- `DemoFactory`, `VerticalSliceFactory`
- `SessionHub` (SignalR)
- Podstawowe endpointy: `/health`, `/api/sessions/demo`, `/api/reference-data`
- Domain enums: `RoleType`, `SessionState`, `IncidentCategory`, `IncidentSeverity`
