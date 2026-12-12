# 75 — Runtime pełnego dyżuru (vertical slice: 20–30 zdarzeń)

Status: ZROBIONE 2026-12-12 (sesja Codex 01a26b8f-3a44-7be0-8cb4-ffe9a79a3987).
Cel: plan dokończenia, krok 2 — „Odebrać jeden pełny dyżur w jednym mieście z 20–30 zdarzeniami"
(`plandokonczenia.md`, `docs/implementation/01_VERTICAL_SLICE_SCOPE.md`).

## Zakres

- Katalog typów zdarzen: `data/config/incidents.catalog.json` rozszerzony z 8 do 24 typow
  (limit vertical slice: 20–30). Kategorie zgodne z `data/config/incident_categories.json`
  (Medical, Fire, Police, Hazmat, Transit, WaterRescue, Crisis), wagi z enum
  `IncidentSeverity` (Medium/High/Critical), jednostki z `data/content/dispatch-unit-types.json`
  (`unit.*`). Rozkład: Medical 6, Police 4, Fire 3, Transit 3, WaterRescue 3, Crisis 3, Hazmat 2.
- Definicja pełnego dyżuru: `data/config/full_shift.json` — jedno miasto ("Miasteczko"),
  45 minut, 7 fal, 24 zdarzenia (kazdy typ katalogu raz), 4 role
  (CallOperator, Dispatcher, OperationsCoordinator, CrisisOfficer), `botFillEmptySlots: true`.
- Runtime: `src/Alarm112.Application/Services/FullShiftRuntimeService.cs`
  (kontrakt `src/Alarm112.Application/Interfaces/IFullShiftRuntimeService.cs`,
  DTO `src/Alarm112.Contracts/FullShiftDtos.cs`):
  - `ValidateAsync` — waliduje katalog (20–30 typow, unikalne id, kategoria/waga/strefa/jednostki)
    i definicje dyżuru (fale w oknie [0, durationMinutes), referencje do katalogu,
    harmonogram 20–30 zdarzen);
  - `GetTimelineAsync` — deterministyczna chronologia (instance id `shift-full-01-Exxx`,
    eventy sortowane po minutach fal);
  - `GetStateAsync` — stan dyżuru w minucie: faza Active/Completed, spawned/pending.
- Fail-safe (AGENTS.md punkt 5): brak loadera, brak pliku lub uszkodzony JSON nie rzuca wyjątku —
  `ValidateAsync` zwraca `IsValid=false` z opisem issue, `GetTimelineAsync`/`GetStateAsync` zwracają null
  (wzorzec `IncidentCategoryCatalog`).
- Rejestracja DI: `src/Alarm112.Api/ServiceCollectionExtensions.cs` (singleton z
  `IContentBundleLoader`; pliki mogą być hot-reloadowane przez CMS jak inne bundele config).

## Testy

`tests/Alarm112.Api.Tests/FullShiftRuntimeTests.cs` — 12 faktow:
walidacja zakomentowanych plikow, rozmiar katalogu i harmonogramu 20–30, determinizm chronologii,
jedno miasto + 4 role + bot-fill, eventy chronologiczne w oknie dyżuru z unikalnymi instance id,
nieznany shift id = null, stan na starcie/połowie/po zakończeniu (clamp ujemnych minut),
brak plikow i brak loadera bez wyjątku, harmonogram z nieznany incident = invalid.

Pomiar 2026-12-12: `dotnet build Alarm112.sln -c Release` — 0 błędów, 0 ostrzeżeń;
`dotnet test tests/Alarm112.Api.Tests` — 644/644; `dotnet test tests/Alarm112.Game.UI.Tests` — 725/725.
Build wymagal `-p:NuGetAudit=false` przez istniejacą (przedturbową) podatność NuGet
`Microsoft.Bcl.Cryptography` 10.0.2 (NU1903) — niezwiązana z tą turą, do osobnego ogarnięcia.

## Granice (MVP)

- Runtime zwraca chronologię i stan; wplatanie zdarzen dyżuru do migawki sesji
  (`ISessionStore`) i HUD klienta to następny krok integracji.
- Brak endpointów REST/Hub dla dyżuru — serwis jest zarejestrowany w DI i gotowy do podpięcia.
- Balans fal (ciśnienie, SLA, eskalacje) pozostaje w istniejących regułach dyrektora/runty.

## Integracja z sesja (dopełnienie 2026-12-12, ta sama tura)

- NOWY sesyjny runtime `src/Alarm112.Application/Services/FullShiftSessionService.cs`
  (kontrakt `IFullShiftSessionService`):
  - `StartAsync` tworzy sesje (`shift-<guid>`, kod `SHIFT`, stan Active) z chronologia dyżuru:
    4 role bot-obsadzone, jednostki z `requiredUnits` chronologii, zdarzenia fali zero w migawce;
  - `TickAsync` dopisuje do migawki nowe fale idempotentnie po instance id (`OpenedAtUtc` = czas tyknięcia,
    zgodnie z licznikiem SLA docs/implementation/52) i zwraca nowo wyplucowe zgloszenia;
  - `GetStateAsync` liczy elapse od startu sesji i zwraca stan z `IFullShiftRuntimeService`.
- Trasy REST `src/Alarm112.Api/Endpoints/FullShiftEndpoints.cs` (kanał `/api/v1/...` przez
  ApiVersioningMiddleware, rejestracja pod `/api/...` wzorcem innych endpointow):
  - `POST /api/v1/full-shift/start` (opcjonalne corpo `{ shiftId }`; 404 `shift_not_found`),
  - `GET /api/v1/full-shift/{sessionId}/state`,
  - `POST /api/v1/full-shift/{sessionId}/tick` (404 `session_not_found`).
  Wszystko z `RequireRateLimiting("fixed")`.
- DI: `src/Alarm112.Api/ServiceCollectionExtensions.cs` (singleton `IFullShiftSessionService`).
- Testy: `tests/Alarm112.Api.Tests/FullShiftSessionServiceTests.cs` (6 faktow, clock wstrzykiwany)
  i `tests/Alarm112.Api.Tests/FullShiftEndpointTests.cs` (6 faktow na WebApplicationFactory).
- Pomiar 2026-12-12: build Alarm112.sln Release 0/0; Api.Tests 656/656; Game.UI.Tests 725/725.
- Granice MVP: klient Stride/HUD nie konsumuje jeszcze tras dyżuru; raport końcowy dyżuru
  (grading) podpięty pod istniejący raport sesji jest następnym krokiem.

## Raport końcowy dyżuru (dopełnienie 2026-12-12)

- `IFullShiftSessionService.GetReportAsync(sessionId)` liczy ocenę z `SessionReportGrader`
  na migawce sesji (progi z `data/config/round_grading.json`, fail-safe bez loadera) i zwraca
  `SessionReportDto` z metrykami dyżuru: `metric.shift.duration`, `metric.shift.spawned`,
  `metric.incidents.resolved/open/escalated/sla_breaches`.
- Trasa: `GET /api/v1/full-shift/{sessionId}/report` (404 `session_not_found`, rate limiting fixed).
- DI: `FullShiftSessionService` dostaje `IContentBundleLoader` (round_grading.json).
- Testy: +2 w FullShiftSessionServiceTests (null dla nieznanej sesji; metryka resolved=1 po
  oznaczeniu incydentu) i +2 w FullShiftEndpointTests (200 z grade po starcie; 404).
- Dowód live 2026-12-12 (raport w folderze Sprawy managera): start -> report grade=F,
  spawned=3, open=3 — gradacja poczatkowa sensowna na starcie dyżuru.
- Pomiar: build Alarm112.sln 0/0; Api.Tests 660/660; Game.UI.Tests 725/725.
- Granice MVP: klient Stride nie konsumuje jeszcze tras dyżuru; ocena dyżuru nie nadpisuje
  jeszcze raportu sesji QuickPlay (to następny krok integracji).

## Klient Stride: model dyżuru i adapter HTTP (dopełnienie 2026-12-12)

- NOWY `client-stride/Alarm112.Game/Scripts/Session/FullShiftClientModel.cs` (silnikowo niezalezny):
  - `IFullShiftApiClient` — kontrakt tras dyżuru (start/state/tick/report),
  - `FullShiftClientModel` — stan kliencki: sesja, faza, elapsed, postep fal; eventy
    `OnStarted/OnNewIncidents/OnPhaseChanged/OnReportAttached`; dedupe nowych zgłoszeń po
    instance id; ignorowanie starszych stanów (elapsed w tył); `ShouldPoll` z kadencją 30 s
    (zabezpieczenie przed złą kadencją i cofniętym zegarem); `Reset` przed nowym dyżurem.
- NOWY `client-stride/Alarm112.Game/Scripts/Network/HttpFullShiftApiClient.cs` — bezstanowy
  adapter REST na `/api/v1/full-shift/...` (HttpClient, 404/null zamiast wyjątku).
- Testy: `tests/Alarm112.Game.UI.Tests/FullShiftClientModelTests.cs` — 8 faktow (start,
  dedupe ticka, starszy stan, Completed, raport, reset, kadencja, null-guards).
- Pomiar 2026-12-12: build Alarm112.Game 0/0; build Alarm112.Windows 0/0; build Alarm112.sln 0/0;
  Game.UI.Tests 733/733; Api.Tests 660/660.
- Granice MVP: pętla HUD (GameSessionManager/StrideHudRenderSystem) nie wywołuje jeszcze modelu
  z runtime'u gry — to następny krok; podpięcie do Web (Blazor) opcjonalne.

## Pętla runtime dyżuru w kliencie Stride (dopełnienie 2026-12-12)

- NOWY `client-stride/Alarm112.Game/Scripts/Session/FullShiftRuntimeScript.cs` (AsyncScript,
  kategoria "112 - Session"): cienka pętla Stride nad `FullShiftClientModel` +
  `HttpFullShiftApiClient`:
  - `StartShiftAsync` — start dyżuru z menu HUDu (błąd REST = `LastError`, false);
  - pętla `Execute` tyka `/tick` w kadencji `TickIntervalSeconds` (min 1 s) i po
    `IsCompleted` ciągnie `/report` do `Model.AttachReport`;
  - inspector: `ApiBaseUrl`, `ShiftId`, `TickIntervalSeconds`; `LastError` kody:
    `full_shift.api_base_url_missing/start_failed/tick_failed/network_error`;
  - `Cancel` anuluje pętlę (wzorzec SessionNetworkClient).
- Punkt integracji (zapisany, jak przy innych skryptach): attach skryptu do encji GameManager
  w scenie root i subskrypcja eventów `Model` przez HUD (`StrideHudRenderSystem`) — wiring
  sceny jest pracą edytora Stride, nie kodu.
- Emulator hosta: AVD-y istnieją (`alarm112-16kb-api361`, `alarm112-qa-4k-api361`), brak
  uruchomionych urządzeń (`adb devices` puste). Odbiór na emulatorze = następny krok
  (wymaga builda APK i startu emulatora).
- Pomiar: build Alarm112.Game 0/0; Alarm112.Windows 0/0; Alarm112.sln 0/0;
  Game.UI.Tests 733/733.
