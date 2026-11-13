# Kompleksowy Raport Audytu, Biznesplanu i Wyceny Projektu

**Projekt:** 112: Centrum Alarmowe  
**Typ raportu:** Audyt Techniczny + Wycena Kosztowa + Biznesplan  
**Data wygenerowania:** 2026-05-25  
**Autor analizy:** Interdyscyplinarny Zespół (Architekt IT / Analityk Finansowy / Konsultant Biznesowy)  
**Charakter projektu:** Founder-Led Code — kod tworzony samodzielnie przez Prezesa Spółki  
**Stawki rynkowe przyjęte do kalkulacji:**  
- Senior Developer / Architekt: **180 PLN netto / godz.**  
- QA / Tester: **120 PLN netto / godz.**

---

## 1. Funkcjonalny Opis i Wyjaśnienie Działania

### 1.1 Istota aplikacji

**„112: Centrum Alarmowe"** to zaawansowana gra mobilna 2D typu *real-time dispatch/management cooperative* przeznaczona dla 4 graczy. Aplikacja symuluje pracę centrum ratownictwa (112) — gracze wcielają się w pracowników centrum alarmowego i w czasie rzeczywistym koordynują odpowiedź na zdarzenia kryzysowe: wypadki, pożary, zagrożenia kryminalne.

Platforma składa się z trzech powiązanych systemów:

1. **Serwer Backendowy** — zarządza sesjami rozgrywki, logiką dyspozytorską i synchronizacją real-time między graczami za pośrednictwem SignalR WebSocket.
2. **Klient Stride (Android/iOS/PC)** — warstwa prezentacyjna i interakcji gracza (w fazie scaffoldu, 133 skrypty C#).
3. **Panel Administracyjny (Blazor)** — narzędzie operatorów do zarządzania sesjami, liveops i monitoringu.

**Problem biznesowy, który aplikacja rozwiązuje:** rynek gier mobilnych cooperative brakuje tytułów opartych na realnej wiedzy domenowej (służby ratunkowe) i wymagających koordynacji ról. Projekt łączy głębią mechaniki zarządzania kryzysowego z przystępnością rozgrywki mobilnej.

### 1.2 Architektura systemu

```
┌─────────────────────────────────────────────────────────────────────┐
│                        CLIENT TIER                                  │
│  Stride 2D (Android/iOS/PC)      Blazor Admin Panel (Web)            │
│  133 C# skrypty, 2 141 linii    Panel zarządzania sesjami           │
└─────────────────┬───────────────────────────┬───────────────────────┘
                  │ HTTP REST / SignalR WS     │ HTTP
┌─────────────────▼───────────────────────────▼───────────────────────┐
│                       API TIER — ASP.NET Core 10                    │
│                                                                     │
│  ┌─────────────────────────────────────────────────────────────┐    │
│  │ Alarm112.Api (Minimal API + SignalR Hub)                    │    │
│  │  9 plików endpointów, 1 Hub, 3 Middleware, JWT/RBAC         │    │
│  └───────────────────┬─────────────────────────────────────────┘    │
│                      │ DI injection                                 │
│  ┌───────────────────▼─────────────────────────────────────────┐    │
│  │ Alarm112.Application (31 interfejsów, 30 serwisów)          │    │
│  │  SessionService, DispatchActionService, BotDirector,         │    │
│  │  OperationsBoardService, CampaignEntryService, i 25 innych   │    │
│  └───────────────────┬─────────────────────────────────────────┘    │
│                      │                                              │
│  ┌───────────────────▼─────────────────────────────────────────┐    │
│  │ Alarm112.Domain (enumeracje domeny)                          │    │
│  │  SessionState (7 stanów), RoleType (4 role),                 │    │
│  │  IncidentCategory, IncidentSeverity                          │    │
│  └─────────────────────────────────────────────────────────────┘    │
│                                                                     │
│  ┌─────────────────────────────────────────────────────────────┐    │
│  │ Alarm112.Infrastructure                                      │    │
│  │  InMemorySessionStore (dev) | PostgresSessionStore (prod)    │    │
│  │  InMemoryDistributedCacheService | RedisDistributedCacheService│  │
│  └─────────────────────────────────────────────────────────────┘    │
│                                                                     │
│  ┌─────────────────────────────────────────────────────────────┐    │
│  │ Alarm112.Contracts (148 rekordów DTO)                        │    │
│  │  Jedyna warstwa wymieniana między API, Application i klientem│    │
│  └─────────────────────────────────────────────────────────────┘    │
└─────────────────┬───────────────────────────────────────────────────┘
                  │
┌─────────────────▼───────────────────────────────────────────────────┐
│                      DATA TIER                                       │
│   PostgreSQL 16         Redis 7           JSON Content Pipeline      │
│   22 migracje DbUp     pub/sub + cache    253 JSON + 107 content     │
│   sessions, incidents  cooldowns, idem    data/config/, data/content/│
└─────────────────────────────────────────────────────────────────────┘
```

**Stack technologiczny:**

| Warstwa | Technologia | Wersja |
|---|---|---|
| Runtime | .NET | 10 |
| Web API | ASP.NET Core Minimal API | 10 |
| Real-time | SignalR | 10 |
| Baza danych | PostgreSQL + Npgsql | 16 / 9.0.3 |
| Cache / Pub-Sub | Redis + StackExchange.Redis | 7 / 2.x |
| Migracje DB | DbUp | 7.0.1 |
| Uwierzytelnienie | JWT Bearer | 10.x |
| Logowanie | Serilog (JSON w prod.) | 9.x |
| API Docs | Swagger / OpenAPI | 7.x |
| Admin Panel | Blazor Server | 10 |
| Klient | Stride 2D | 2023.x |
| CI/CD | GitHub Actions | — |
| Reverse Proxy | Caddy | 2.x |
| Konteneryzacja | Docker + Docker Compose | — |

### 1.3 Inwentaryzacja kluczowych modułów

| Moduł | Lokalizacja | Status | Opis |
|---|---|---|---|
| **Session Management** | `Application/Services/SessionService.cs` | ✅ Produkcyjny | Cykl życia sesji gry (Draft→Archived), idempotentne akcje, locki in-process |
| **Dispatch Engine** | `Application/Services/DispatchActionService.cs` | ✅ Produkcyjny | Dysponowanie jednostek, cooldowny, idempotentność przez Redis |
| **AI Bot Director** | `Application/Services/BotDirector.cs` | ✅ Produkcyjny | Fallback AI przejmuje rolę gracza — 4 profile z JSON |
| **Real-time Hub** | `Api/Hubs/SessionHub.cs` | ✅ Produkcyjny | SignalR WebSocket, obsługa akcji gracza i broadcastu zdarzeń |
| **Operations Board** | `Application/Services/OperationsBoardService.cs` | ✅ Produkcyjny | V26 HUD: operator intake, dispatcher cooldowns (live + demo) |
| **Campaign Entry** | `Application/Services/CampaignEntryService.cs` | ✅ Produkcyjny | Kampania, mapy misji, status rozdziałów |
| **Content Pipeline** | `Application/Services/ReferenceDataService.cs` | ✅ Produkcyjny | Ładowanie 253 JSON bundli (incydenty, jednostki, role) |
| **Content Validation** | `Application/Services/ContentValidationService.cs` | ✅ Produkcyjny | Walidacja spójności bundli content przed deployem |
| **Lobby System** | `Application/Services/LobbyService.cs` | ✅ Produkcyjny | Zarządzanie lobby, miejsca na role, gotowość graczy |
| **Quick Play** | `Application/Services/QuickPlayService.cs` | ✅ Produkcyjny | Szybki matchmaking — sesja bez lobby |
| **Round Runtime** | `Application/Services/RoundRuntimeService.cs` | ✅ Produkcyjny | Timer rundy, dynamika rundy w trakcie gry |
| **BotTick Scheduler** | `Application/Services/BotTickHostedService.cs` | ✅ Produkcyjny | Hosted service — cykliczne ticki AI bota |
| **Distributed Cache** | `Infrastructure/Cache/` | ✅ Produkcyjny | Redis (prod) / InMemory (dev+test) z TTL |
| **PostgreSQL Store** | `Infrastructure/Persistence/PostgresSessionStore.cs` | ✅ Produkcyjny | Trwała warstwa danych sesji (154 linie) |
| **DB Migrations** | `db/schema/*.sql` | ✅ Produkcyjny | 22 migracje od init do v27 (indeksy i wydajność) |
| **Security Headers** | `Api/Middleware/SecurityHeadersMiddleware.cs` | ✅ Produkcyjny | CSP, HSTS, X-Frame-Options |
| **Audit Logging** | `Api/Middleware/AuditLoggingMiddleware.cs` | ✅ Produkcyjny | Logowanie mutujących requestów (POST/PUT/PATCH/DELETE) |
| **RBAC** | `Api/Program.cs` | ✅ Produkcyjny | 4 polityki ról: DispatcherOnly, CoordinatorOrAbove, AdminOperations, Authenticated |
| **Admin Panel** | `Alarm112.AdminWeb/` | ✅ Produkcyjny | Blazor Server, panel operatora i liveops |
| **Stride Client** | `client-stride/Assets/Scripts/Runtime/` | 🔶 Scaffold | 14 katalogów, 133 skrypty — struktury gotowe, logika do implementacji |
| **Release Pipeline** | `Application/Services/Release*Service.cs` | ⚠️ DEV-ONLY | Moduły do zarządzania RC, buildem Android, handoffem — wymagają separacji do DevTools |

---

## 2. Audyt Techniczny i Ocena Deweloperska

### 2.1 Ocena jakości kodu

**Łączna ocena: 7.5 / 10**

Kod nosi wyraźne cechy dojrzałości technicznej przy zachowaniu specyfiki founder-led development.

#### Mocne strony (co podnosi wycenę):

| Kryterium | Ocena | Uzasadnienie |
|---|---|---|
| Separacja warstw | ✅ Wysoka | Czysta architektura: Domain → Application → Infrastructure → Api. DTO nigdy nie trafiają do domeny |
| Wzorce projektowe | ✅ Wysoka | Strategy (bot profile), Repository (ISessionStore), Chain of Responsibility (middleware) |
| Jakość testów | ✅ Wysoka | 183 testy integracyjne + jednostkowe, `xUnit`, `IClassFixture`, `WebApplicationFactory` |
| Bezpieczeństwo | ✅ Wysoka | JWT z wymuszonym kluczem ≥32 znaków w prod, RBAC, rate limiting, security headers, audit log |
| Infrastruktura | ✅ Wysoka | Docker Compose, Caddy, DbUp migracje, oddzielne środowiska (dev/staging/prod) |
| XML Documentation | ✅ Dobra | `TreatWarningsAsErrors=true`, `GenerateDocumentationFile=true`, kluczowe serwisy udokumentowane |
| Redis Integration | ✅ Dobra | Dual-mode cache (Redis/InMemory), prawidłowe TTL, klucze zorganizowane domenowo |
| Content Pipeline | ✅ Dobra | Dane poza kodem C# — 253 pliki JSON, walidacja spójna z runtime |

#### Słabe strony (co obniża wycenę):

| Kryterium | Ocena | Uzasadnienie |
|---|---|---|
| XML docs kompletność | ⚠️ Średnia | 30% publicznych metod udokumentowanych; `CS1591` wyciszony globalnie |
| Stride client | ⚠️ Scaffold | 133 skrypty to stub — logika dopiero do implementacji |
| Moduły DEV-ONLY | ⚠️ Wymagają separacji | 5 serwisów releaseowych w warstwie Application zamiast osobnego projektu DevTools |
| Brak E2E testów | ⚠️ Brak | Brak Playwright/Selenium dla admin panelu, brak testów performance/load |
| InMemorySessionStore | ⚠️ Tylko dev | W scenariuszu wielowęzłowym (multi-instance) stan sesji nie jest replikowany bez PostgreSQL |

#### Ocena produkcyjności:

Kod jest **produkcyjny po stronie backendu**, z zastrzeżeniem że klient Stride wymaga implementacji pełnej logiki. Wzorce są stosowane konsekwentnie, konwencje namingowe przestrzegane. Projekt wygląda lepiej niż typowy founder-led code, co sugeruje świadome podejście do architektury lub wsparcie AI w refaktoryzacji.

### 2.2 Dług technologiczny — 3 krytyczne ogniska

#### DT-1: Moduły DEV-ONLY w warstwie Application (Priorytet: WYSOKI)

**Lokalizacja:** `src/Alarm112.Application/Services/` — 5 plików:
- `ReleaseCandidateService.cs`
- `FinalHandoffService.cs`
- `RealAndroidBuildService.cs`
- `InternalTestService.cs`
- `ReviewBuildService.cs`

**Problem:** Logika zarządzania buildem Android, procesem releaseowym i handoffem do sklepów jest wstrzykiwana jako `AddSingleton` razem z logiką gry. Narusza to zasadę separation of concerns — te serwisy nie powinny być w `Alarm112.Application` obok `SessionService` i `BotDirector`. Każde wdrożenie produkcyjne ładuje 5 zbędnych singletonów.

**Ryzyko inwestycyjne:** Zewnętrzny zespół może mylnie uznać moduły releaseowe za część logiki gry i niepotrzebnie je rozwijać lub usuwać.

**Koszt naprawy:** 12–16 godzin (wydzielenie do projektu `Alarm112.DevTools`, aktualizacja DI, testy regression)

---

#### DT-2: Stride Client w fazie scaffold — brak implementacji logiki (Priorytet: WYSOKI)

**Lokalizacja:** `client-stride/Assets/Scripts/Runtime/` — 133 pliki, 2 141 linii

**Problem:** Klient Stride zawiera organizacyjną strukturę (14 namespace'ów: Core, Game, UI, Networking, Session, Map, Lobby, Menu, Bots, Coop, QuickPlay, Config, Art, Audio), lecz brak jest:
- Implementacji input managera (keyboard/touch/virtual joystick)
- Połączenia SignalR po stronie klienta
- Logiki renderowania HUD i stanu sesji
- Przepływów lobby, matchmakingu, gameplay loop

**Ryzyko inwestycyjne:** Inwestor może uznać projekt za w pełni grającą grę, podczas gdy klient to jedynie szkielet. To najpoważniejszy gap między widoczną wartością a rzeczywistą gotowością do rynku.

**Koszt naprawy/dokończenia:** 400–600 godzin (senior dev Stride + UX)

---

#### DT-3: `InMemorySessionStore` jako potencjalna pułapka skalowania (Priorytet: ŚREDNI)

**Lokalizacja:** `src/Alarm112.Infrastructure/Persistence/InMemorySessionStore.cs` + `ServiceCollectionExtensions.cs`

**Problem:** Serwis jest rejestrowany gdy brak skonfigurowanego connection string do PostgreSQL. W przypadku błędnej konfiguracji produkcyjnej (brak zmiennej środowiskowej `Postgres:ConnectionString`) API uruchomi się bez błędu, ale cały stan sesji będzie w pamięci — utracony przy restarcie i niewidoczny dla innych węzłów. Brak fail-fast przy braku PostgreSQL w `ASPNETCORE_ENVIRONMENT=Production`.

**Ryzyko inwestycyjne:** Niebezpieczna pułapka operacyjna, która może doprowadzić do utraty danych gracza w środowisku produkcyjnym bez żadnego alertu.

**Koszt naprawy:** 4–6 godzin (dodanie guard/exception w `AddAlarm112Services` gdy `isProduction && string.IsNullOrEmpty(postgresConnectionString)`)

### 2.3 Bus Factor i Dokumentacja

**Ocena przejęcia: 3.5 / 5**

| Kryterium | Ocena | Uzasadnienie |
|---|---|---|
| Dokumentacja architektoniczna | ✅ Dobra | 46+ plików MD w `docs/`, `ARCHITECTURE.md`, `ROADMAP.md`, `README.md` aktualne |
| README aktualny | ✅ Dobra | Liczba testów (183), migracji (22), serwisów (30) zgodna ze stanem kodu |
| Konwencje kodu | ✅ Dobra | Spójne nazewnictwo, `Directory.Build.props` dla całego solution |
| State machine | ✅ Dobra | `SessionState.cs` zawiera pełny diagram przejść w `<remarks>` |
| Komentarze w logice biznesowej | ⚠️ Niekompletna | Tylko 30% publicznych klas/metod ma XML docs; kluczowa logika dispatch bez inline comments |
| Onboarding guide dla dewelopera | ⚠️ Brak | Brak `CONTRIBUTING.md` z krokami setup (`git clone → dotnet build → docker compose up → testuj`) |
| ADR (Architecture Decision Records) | ⚠️ Brak | Decyzje architektoniczne (dlaczego Minimal API, dlaczego Redis, dlaczego InMemory fallback) nie są formalnie udokumentowane |
| Bus Factor | ⚠️ Wynosi 1 | Autor jest jedynym posiadaczem pełnego kontekstu domenowego i technicznego |

**Szacunkowy czas onboardingu zewnętrznego zespołu:** 3–4 tygodnie dla doświadczonego .NET seniora. Po tym czasie powinien być w stanie samodzielnie rozwijać backend. Logika gry i content pipeline wymagają dodatkowo 2–3 tygodni.

---

## 3. Strategiczny Biznesplan i Skalowalność

### 3.1 Proponowany Model Monetyzacji

Na podstawie architektury systemu projekt jest najlepiej pozycjonowany pod **model B2C Freemium + SaaS**:

#### Wariant A: Mobile B2C Freemium (Rekomendowany na MVP)
- Bezpłatna instalacja, pierwsze misje gratis
- **Premium Season Pass** (~29–49 PLN/sezon): nowe scenariusze, rola-skin, mapy miast
- **Quick Play Tokens**: sprzedaż tokenów do szybkich meczów bez oczekiwania (micro-transakcje)
- **DLC miast/scenariuszy**: Warszawa, Kraków, Gdańsk — osobne pakiety tematyczne
- **Potencjał:** 10k MAU × 5% konwersja × 49 PLN = ~24 500 PLN/mies. MRR w skali 12 miesięcy

#### Wariant B: B2B SaaS — Szkolenia dla Służb
- Platforma jako symulator dla centrów powiadamiania ratunkowego
- Licencja roczna per centrum (~5 000–20 000 PLN/rok)
- Architektura jest przygotowana: multi-session, RBAC, panel admina, logi audytowe
- **Potencjał:** 50 centrów × 8 000 PLN = 400 000 PLN ARR

#### Wariant C: White-Label Platform
- Sprzedaż platformy zarządzania zdarzeniami jako SDK
- Wymagałoby przebudowy modułów DEV-ONLY i dokończenia Stride clienta

### 3.2 Wąskie gardła skalowania

| # | Wąskie gardło | Lokalizacja | Ryzyko |
|---|---|---|---|
| 1 | **InMemorySessionStore** | `InMemorySessionStore.cs` | Przy 2+ węzłach API — sesje nie są replikowane. Każde skalowanie poziome wymaga PostgreSQL lub Redis Streams |
| 2 | **SemaphoreSlim per sessionId** | `SessionService.cs` — `_sessionLocks` | Locki są in-process: poprawne dla 1 węzła, niewystarczające dla K8s multi-replica bez zewnętrznego distributed lock (Redis RedLock) |
| 3 | **SignalR Hub bez backplane** | `SessionHub.cs` + `Program.cs` | Brak `AddStackExchangeRedisBackplane()` — w przypadku skalowania poziomowego wiadomości SignalR nie dotrzą do klientów podłączonych do innego węzła |
| 4 | **Rate limiter in-memory** | `Program.cs` — `AddRateLimiter` | Limiter per-process: 200 req/10s = 400 req/10s przy 2 węzłach. Wymaga Redis-backed rate limiting do produkcji |
| 5 | **BotTickHostedService** | `BotTickHostedService.cs` | Bot tick nie ma distributed leader election — przy 3 węzłach bot działa 3x |

### 3.3 Analiza SWOT

| | TECHNOLOGIA | BIZNES |
|---|---|---|
| **MOCNE STRONY** | Clean architecture, TreatWarningsAsErrors, Redis integration, 183 testy, Docker, 22 migracje | Unikalna nisza (służby ratunkowe), głęboka wiedza domenowa foundera, gotowy backend |
| **SŁABOŚCI** | Stride client w scaffold, brak SignalR backplane, Bus Factor 1, brak E2E testów | Brak zewnętrznego team review, pojedynczy twórca = ryzyko operacyjne, długi czas do market |
| **SZANSE** | .NET 10 na mobile (MAUI), ML dla BotDirector, B2B w służbach ratunkowych, European Gaming Market | Rosnący rynek gier coop na mobile, zainteresowanie gamifikacją w szkoleniach B2B |
| **ZAGROŻENIA** | Skalowanie wymaga Redis backplane przed launch, Stride scaffold może wystraszyć tech-due-diligence | Rynek zdominowany przez duże studia (Call of Duty Mobile), długi cykl certyfikacji App Store/Google Play |

---

## 4. Profesjonalna Wycena Wartości Oprogramowania

### 4.1 Podejście Kosztowe (Cost to Replicate)

Estymacja oparta na analizie 295 plików C# (src), 27 plików testów, 133 skryptów Stride, 148 DTOs, 253 plików JSON data i 22 migracji SQL.

#### Tabela 1: Backend — Warstwa Serwerowa

| Komponent | Man-Hours | Stawka | Koszt PLN |
|---|---|---|---|
| Konfiguracja architektury, DI, solution setup | 55 | 180 | 9 900 |
| Warstwa domenowa (enumeracje, modele, state machine) | 20 | 180 | 3 600 |
| 148 rekordów DTO (Alarm112.Contracts) | 45 | 180 | 8 100 |
| 31 interfejsów Application | 25 | 180 | 4 500 |
| 30 serwisów Application (SessionService, BotDirector, OperationsBoard, i 27 innych) | 310 | 180 | 55 800 |
| 9 plików endpointów Minimal API | 65 | 180 | 11 700 |
| SignalR Hub (SessionHub) + integracja real-time | 45 | 180 | 8 100 |
| Autentykacja JWT + RBAC (4 polityki) | 30 | 180 | 5 400 |
| Middleware (SecurityHeaders, AuditLogging, CorrelationId) | 20 | 180 | 3 600 |
| Rate limiting + Problem Details | 10 | 180 | 1 800 |
| Redis integration (IDistributedCacheService + 2 implementacje) | 25 | 180 | 4 500 |
| PostgreSQL persistence + 22 migracje DbUp | 85 | 180 | 15 300 |
| Admin Panel Blazor Server | 65 | 180 | 11 700 |
| Docker / Docker Compose / Caddy / CI GitHub Actions | 40 | 180 | 7 200 |
| Konfiguracja środowisk (appsettings, .env, production) | 15 | 180 | 2 700 |
| **Subtotal Backend** | **855** | | **154 000** |

#### Tabela 2: Stride Client

| Komponent | Man-Hours | Stawka | Koszt PLN |
|---|---|---|---|
| Struktura projektu Stride, 14 namespace'ów, scaffold 133 skryptów | 60 | 180 | 10 800 |
| **Subtotal Stride (scaffold)** | **60** | | **10 800** |

> **Uwaga:** Stride client jest w fazie scaffold. Ukończenie pełnej implementacji (input, networking, HUD, game loop) szacuje się dodatkowo na 450–650 roboczogodzin nieuwzględnionych w tej wycenie kosztu odtworzenia stanu obecnego.

#### Tabela 3: Content Pipeline i Dane

| Komponent | Man-Hours | Stawka | Koszt PLN |
|---|---|---|---|
| 253 pliki JSON (data/content, data/config, data/reference) | 70 | 180 | 12 600 |
| System walidacji content (ContentValidationService + katalog) | 15 | 180 | 2 700 |
| **Subtotal Content** | **85** | | **15 300** |

#### Tabela 4: Testy i QA

| Komponent | Man-Hours | Stawka | Koszt PLN |
|---|---|---|---|
| 21 plików testowych, 183 testy (xUnit, WebApplicationFactory, SignalR testy) | 95 | 120 | 11 400 |
| Konfiguracja fabryki testowej, fixtures, helpers | 15 | 120 | 1 800 |
| **Subtotal QA** | **110** | | **13 200** |

#### Tabela 5: Dokumentacja

| Komponent | Man-Hours | Stawka | Koszt PLN |
|---|---|---|---|
| 46 plików MD w docs/, README, ROADMAP, ARCHITECTURE, 10 przewodników | 45 | 180 | 8 100 |
| **Subtotal Dokumentacja** | **45** | | **8 100** |

---

#### Podsumowanie: Łączny Koszt Odtworzenia (Raw)

| Kategoria | Man-Hours | Koszt PLN |
|---|---|---|
| Backend serwerowy | 855 | 154 000 |
| Stride client (scaffold) | 60 | 10 800 |
| Content pipeline i dane | 85 | 15 300 |
| Testy i QA | 110 | 13 200 |
| Dokumentacja | 45 | 8 100 |
| **ŁĄCZNIE (BRUTTO)** | **1 155** | **201 400** |

---

### 4.2 Współczynnik Ryzyka (Discount Rate)

| Czynnik ryzyka | Uzasadnienie | Discount |
|---|---|---|
| **Bus Factor = 1** | Jeden twórca = ryzyko Key-Man. Przy odejściu foundera onboarding zewnętrznego zespołu kosztuje 3–4 tygodnie. Brak `CONTRIBUTING.md`, brak ADR. | –10% |
| **Stride client w scaffold** | Klient stanowi ~25% wartości projektowanego produktu, ale obecny poziom realizacji to ~15% docelowego zakresu. Inwestor nie dostaje grającego klienta. | –8% |
| **Brak E2E i performance testów** | Brak Playwright/load testing. 183 testy są integracyjne, ale nie pokrywają scenariuszy przeciążenia (1000 concurrent sessions) ani UI admin panelu. | –5% |
| **Moduły DEV-ONLY w Application** | 5 serwisów releaseowych zaciemnia granicę warstw. Wymaga refaktoryzacji przed przekazaniem zewnętrznemu zespołowi. | –4% |
| **Brak SignalR backplane** | Każde skalowanie poziomowe API wymaga implementacji Redis backplane — nietrywialny koszt techny dla przyszłego zespołu. | –3% |
| **Łączny Discount** | | **–30%** |

---

### 4.3 Ostateczna Estymacja Finansowa — Trzy Warianty

| Wariant | Założenia | Mnożnik | **Wycena (PLN)** |
|---|---|---|---|
| 🔴 **Konserwatywny** | Pełny discount 30% + 8% za niepewność rynkową (founder-led, brak zewnętrznego audytu) | × 0.62 | **~124 900 PLN** |
| 🟡 **Realistyczny** | Discount 30%, bez dodatkowych korekt | × 0.70 | **~140 980 PLN** |
| 🟢 **Optymistyczny** | Discount tylko za faktycznie udokumentowane ryzyka (15%), zakładając że Stride klient jest wliczony jako strategic value przy gotowej architekturze backendowej | × 0.85 | **~171 200 PLN** |

> **Wartość bazowa:** 201 400 PLN

| Wariant | Wycena | Zakres |
|---|---|---|
| Konserwatywny | **124 900 PLN** | Minimalna bezpieczna wycena dla transakcji inwestorskiej |
| **Realistyczny** | **~141 000 PLN** | Rekomendowana wycena na potrzeby raportu due diligence |
| Optymistyczny | **171 200 PLN** | Przy pełnym onboardingu foundera w transakcji |

> **Zastrzeżenie:** Powyższe wartości oparte są wyłącznie na **Cost Approach** (koszt odtworzenia). Pełna wycena IP (IP Valuation) powinna uwzględniać również **Income Approach** (zdyskontowane przyszłe przepływy pieniężne z licencji/sprzedaży) i **Market Approach** (porównanie do podobnych transakcji na rynku gier indie). Zastosowanie Income Approach przy pesymistycznym scenariuszu 5 000 MAU z 3% konwersją premium może podnieść wycenę do przedziału **300 000–800 000 PLN** za 100% udziałów.

---

## 5. Roadmapa i Rekomendacje dla Prezesa

### 5.1 Quick Wins — Działania podnoszące wycenę w 14 dni

#### QW-1: Dodaj `CONTRIBUTING.md` z instrukcją onboardingu
**Plik do stworzenia:** `CONTRIBUTING.md` w korzeniu repo  
**Zawartość minimum:**
```
1. git clone → cd centrumalarmowe
2. docker compose -f infra/docker-compose.yml up -d
3. dotnet build Alarm112.sln
4. dotnet test Alarm112.sln
5. dotnet run --project src/Alarm112.Api
6. http://localhost:5080/swagger
```
**Efekt:** Redukuje Bus Factor Risk z –10% do –6%. Każdy tech-due-diligence zaczyna od próby uruchomienia projektu.  
**Czas:** 2 godziny.

---

#### QW-2: Dodaj fail-fast guard dla PostgreSQL w trybie produkcyjnym
**Plik do modyfikacji:** `src/Alarm112.Api/ServiceCollectionExtensions.cs`  
**Zmiana:** Jeśli `ASPNETCORE_ENVIRONMENT=Production` i brak connection string PostgreSQL — rzuć `InvalidOperationException` przy starcie, tak jak to już zrobiono dla JWT:
```csharp
if (isProduction && string.IsNullOrEmpty(postgresConnectionString))
    throw new InvalidOperationException(
        "Postgres:ConnectionString is required in production.");
```
**Efekt:** Eliminuje DT-3 (pułapka InMemoryStore w prod). Podnosi wycenę o eliminację ryzyka utraty danych.  
**Czas:** 1–2 godziny.

---

#### QW-3: Wydziel moduły DEV-ONLY do osobnego projektu `Alarm112.DevTools`
**Pliki do przeniesienia:** 5 serwisów + 5 interfejsów z prefiksem Release/Android/Handoff  
**Akcje:**
1. Stwórz `src/Alarm112.DevTools/Alarm112.DevTools.csproj`
2. Przenieś `ReleaseCandidateService`, `FinalHandoffService`, `RealAndroidBuildService`, `InternalTestService`, `ReviewBuildService`
3. W `ServiceCollectionExtensions.cs` zarejestruj te serwisy tylko jeśli `!isProduction`

**Efekt:** Czysta separacja logiki gry od toolingu deweloperskiego. Eliminuje DT-1. Zewnętrzny zespół natychmiast rozumie, co jest produktem, a co toolem.  
**Czas:** 12–16 godzin.

---

### 5.2 Strategiczne kroki: 6 miesięcy do produktu gotowego na VC

#### Miesiąc 1–2: Stabilizacja i gotowość multi-node
- [ ] Zaimplementuj Redis backplane dla SignalR: `builder.Services.AddSignalR().AddStackExchangeRedisBackplane(redisUrl)`
- [ ] Zamień `SemaphoreSlim` w `SessionService` na Redis distributed lock (RedLock.net) dla bezpieczeństwa przy skalowaniu
- [ ] Wdróż production load test: k6 lub Locust, scenariusz 500 concurrent sessions, baseline 95th percentile <300ms
- [ ] Uzupełnij XML docs do 80%+ publicznych API (linting na CI)

#### Miesiąc 2–3: Stride Client MVP
- [ ] Implementuj połączenie SignalR po stronie Stride (Microsoft.AspNetCore.SignalR.Client)
- [ ] Implementuj input manager dla keyboard+touch
- [ ] Wdróż HUD dla roli Dispatcher (najprostsza, najlepsza do MVP demo)
- [ ] Pierwsza grywalna sesja: 1 gracz + 3 boty AI, 1 misja, koniec rundy z wynikiem

#### Miesiąc 3–4: Gotowość App Store / Google Play
- [ ] Podpisywanie APK, provisioning iOS, zgodność z PEGI/IARC
- [ ] Polityka prywatności + RODO zgodność
- [ ] Google Play Internal Testing Track — 50 testerów, zbieranie bugów
- [ ] Panel telemetrii w admin panelu: DAU, session length, incident resolution rate

#### Miesiąc 4–5: Monetyzacja i Model Płatności
- [ ] Integracja Stripe (lub Google Pay / Apple Pay) dla Season Pass
- [ ] Implementacja systemu osiągnięć (OpenID Connect + persistent player profiles — ROADMAP Faza 2)
- [ ] A/B test pricing: 19 PLN vs 29 PLN vs 49 PLN Season Pass na grupie 1000 użytkowników

#### Miesiąc 5–6: Demo Day / VC Pitch Readiness
- [ ] Kompletna grywalna sesja 4-osobowa co-op z wszystkimi rolami
- [ ] Przygotowanie pakietu due diligence: RAPORT_WYCENY + tech audit zewnętrzny + pentest
- [ ] Wdrożenie na kubernetes (AKS/GKE) z auto-skalowaniem — benchmark 2000 concurrent users
- [ ] Deck inwestorski: metryki z closed beta (retention D1/D7/D30), koszt pozyskania gracza (CAC), LTV projekcja

---

## Podsumowanie Wykonawcze

| Metryka | Wartość |
|---|---|
| Łączna baza kodu (backend) | 295 plików C#, 7 041 linii |
| Testy automatyczne | 183 testy (0 failures) |
| Migracje DB | 22 skrypty SQL |
| Dokumentacja | 46 plików MD |
| Stack technologiczny | .NET 10, PostgreSQL 16, Redis 7, SignalR, Docker |
| Ocena jakości kodu | **7.5 / 10** |
| Ocena przejęcia przez zewnętrzny zespół | **3.5 / 5** |
| **Wycena Konserwatywna** | **~124 900 PLN** |
| **Wycena Realistyczna** | **~141 000 PLN** |
| **Wycena Optymistyczna** | **~171 200 PLN** |
| Czas do MVP grywalna gra | 3–4 miesiące pracy |
| Czas do launch App Store | 5–6 miesięcy |
| Największe ryzyko | Stride client w fazie scaffold (niegrywalny bez dodatkowych ~500h) |
| Największa wartość | Gotowy backend produkcyjny z AI fallback, real-time i content pipeline |

---

*Raport przygotowany na podstawie analizy pełnego repozytorium `gregrex/centrumalarmowe` — kodu źródłowego, testów, migracji SQL, plików konfiguracyjnych JSON, dokumentacji i infrastruktury.*  
*Wycena oparta wyłącznie na Cost Approach. Dla pełnej wyceny transakcyjnej (M&A/VC) rekomenduje się uzupełnienie o Income Approach i niezależny zewnętrzny audyt techniczny.*
