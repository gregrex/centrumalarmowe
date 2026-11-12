# Plan dokończenia projektu

Dokument jest roboczą checklistą wynikającą z instrukcji z katalogu `D:\projekty_start\Prompty`.
Zakres dotyczy `112: Centrum Alarmowe`; repozytorium nie zawiera projektu AI Relay ani jego
endpointów `/api/v1/jobs`, dlatego integracja jest wyłącznie backendowym adapterem klienta
do zewnętrznej usługi i pozostaje nieaktywna bez sekretu.

## Plan dokończenia — aktualizacja 2026-11-12 (stan po v62)

Poniższa sekcja jest bieżącą kolejnością prac wynikającą ze stanu faktycznego po sesjach v48–v62.
Nie zastępuje checklisty poniżej, tylko domyka to, co audyt potwierdził na dysku i w historii Git.

### Baza zweryfikowana 2026-11-12
- `dotnet build Alarm112.sln -c Release` — 0 błędów, 0 ostrzeżeń.
- `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` — 0 błędów, 0 ostrzeżeń.
- `dotnet test tests/Alarm112.Api.Tests -c Release` — 451/451.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` — 265/265.
- HEAD `9315f94`, `docs/CHANGELOG.md` ma `[v62]`; w `docs/11_POSTEP_PRAC.md` brakowało wpisu Sesji 52 — domknięte.

### R0 — higiena repozytorium i bezpieczeństwo (P0, 0,5–1 dnia) — zamknięte 2026-11-12
- 234 wpisy `git status` (63 zmienione, 171 nieśledzone) rozłożone na 19 commitów warstwami w zakresie `9315f94..151dbd1`: kontrakty, application, infrastructure, api, adminweb, content, narzędzia assetów, art, klient gameplay, klient UI, klient audio, assety klienta, build Web, testy backend, testy modeli klienta, e2e, CI, dokumentacja.
- `tests/Alarm112.Game.UI.Tests/` jest w Git i w `Alarm112.sln:22`; świeży clone buduje rozwiązanie i uruchamia 265 testów modeli klienta.
- Jawny gate CI: `.github/workflows/ci.yml:84` uruchamia `dotnet test tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj --no-build -c Release` obok `dotnet test Alarm112.sln`, więc liczba testów klienta jest widoczna w logu.
- Sekrety odśledzone: `git rm --cached` dla `Dane serwera.txt` i `reklamakey.txt`, wpisy w `.gitignore:58` i `.gitignore:59`. Oba pliki nadal leżą w katalogu głównym — fizyczne usunięcie i rotacja to decyzja właściciela.
- Historia Git bez zmian: `git filter-repo`, BFG i wymuszony push nie były wykonywane. Do czasu rotacji `Dane serwera.txt` i `reklamakey.txt` trzeba traktować jako ujawnione, bo są w `5fa7f8d projekty`.
- `.gitignore:51` `publish/`, `.gitignore:55` `codex-start.ps1` i `*.tmp_*`; pliki `182` oraz `.tmp_v53_method.txt` usunięte z dysku.
- Po każdej komicie: `dotnet build Alarm112.sln -c Release` 0 błędów i 0 ostrzeżeń, `dotnet test tests/Alarm112.Api.Tests -c Release` 451/451, `dotnet test tests/Alarm112.Game.UI.Tests -c Release` 265/265.
- Zostało w R0: usunąć albo wynieść poświadczenia z katalogu głównego i zrotować klucze; decyzja o czyszczeniu historii; przeniesienie pozostałych dokumentów audytowych z roota do `docs/archive/` — na razie przeniesiono `docs/archive/zakoncz.md`, a reszta wymaga korekty `.gitleaksignore:2`, bo fingerprint Gitleaks zawiera ścieżkę pliku.

### R1 — domknięcie pętli klienta Stride (3–5 dni)
- R1.1 Mapa runtime: kontrakt `src/Alarm112.Contracts/PlayableRuntimeMapDto.cs` istnieje, a klient ma tylko follow-up w `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:225`. Dowieźć prezentację jednostek i incydentów z drutu bez drugiego źródła pozycji.
- R1.2 Scalenie ciśnienia miasta: `client-stride/Alarm112.Game/Scripts/UI/LiveRouteRenderer.cs:112` i `client-stride/Alarm112.Game/Scripts/UI/LiveRouteRenderer.cs:159` mają własne progi 50 i 80, natomiast `client-stride/Alarm112.Game/Scripts/UI/ShiftHudModel.cs:73` bierze band z drutu. Zostaje jedno źródło: band z payloadu, zero progów w renderze.
- R1.3 Progi bandu z contentu: `src/Alarm112.Application/Services/CityPressurePolicy.cs:48` to stałe 25, 50 i 80 użyte w `src/Alarm112.Application/Services/CityPressurePolicy.cs:139`. Przenieść na `data/content/city-pressure-runtime.v1.json` i utrzymać test `CityPressurePolicyTests.BandThresholds_MatchCityPressureRuntimeContent`. **ZROBIONE 2026-11-12 (v64, sesja 55):** `CityPressurePolicy.BandKey(int, CityPressureBandThresholds?)` oraz `RoundRuntimeService.ResolveBandThresholdsAsync` pobieraja progi z `data/content/city-pressure-runtime.v1.json`, stale 25/50/80 wyszly z kodu, a `CityPressurePolicyTests.BandThresholds_MatchCityPressureRuntimeContent` porownuje band 0..100 z tabela contentu.
- R1.4 Panel ustawień: overlay istnieje w `client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs:252`, ale nie steruje audio. Spiąć z `client-stride/Alarm112.Game/Scripts/Audio/AudioMixController.cs:103` (`SetMasterGain`, mute to gain 0) i zapisać preferencję między sesjami.
- R1.5 Assety audio: katalog `client-stride/Alarm112.Windows/Assets/Audio` nie istnieje, a `client-stride/Alarm112.Game/Scripts/Audio/AudioAssetManifest.cs:97` (`MissingCueIds`) raportuje brak wszystkich cue. Stubby WAV albo OGG plus manifest, potem podmiana na pakiet z licencją.
- R1.6 VFX i spójność scen: plan G2–G4 oraz M2–M4 z `docs/art/`; dalej bez własnych progów po stronie rendera.

### R2 — CMS i liveops w AdminWeb (4–6 dni)
- Event catalog jest `PARTIAL` (`docs/REQUIREMENTS_COVERAGE_MATRIX.md:100`): odczyt i walidacja są, brakuje edytora oraz cyklu Draft → Validation → Playtest → Approved → Released → Archived.
- Zarządzanie rolami i botami jest `PARTIAL` (`docs/REQUIREMENTS_COVERAGE_MATRIX.md:101`): brak edycji polityk bota, czyli AI fallback pozostaje konfigurowany wyłącznie przez pliki.
- Versioning API jest `PARTIAL` (`docs/REQUIREMENTS_COVERAGE_MATRIX.md:62`): stare `/api/` współistnieją ze ścieżkami wersjonowanymi, więc potrzebna decyzja o deprecacji i okno migracji.
- Kolejność: edytor JSON z walidacją kontraktów, publikacja i rollback w PostgreSQL z audytem operacji, a dopiero potem edytor misji z `docs/implementation/steps/PHASE_20.md`.

### R3 — wdrożenie aktualnego builda na gbcom2 (2–3 dni plus zgoda)
`docs/deployment/STATUS.md` raportuje paczkę v28 z 2026-08-31, a publiczny `/game/` wisi na `ŁADOWANIE STANOWISKA…`, bo brakuje `icudt_no_CJK.lfu7j35m59.dat` (`404`) i CSP odcina Google Fonts. Lokalny bundle Release ma oba poprawki, więc rozjazd to produkcja v26 przeciwko źródłu v62.
- Warunek wjazdu: skończone R0, bo dopóki praca nie jest w Git, paczka nie jest odtwarzalna z repozytorium.
- Procedura bez zmian: backup źródeł, `.env` i dump bazy; paczka bez `.env`; `deploy/ovh/deploy-update.sh`; checksum SHA-256; smoke w przeglądarce przy 390x844 po wdrożeniu; obrazy z `org.opencontainers.image.revision`.

### R4 — mobilność
- Android: CI buduje APK w `.github/workflows/ci.yml:445`, ale nie ma testu na fizycznym urządzeniu; potrzebny telefon z Androidem oraz przejście `tools/smoke-pc-client.ps1` na adb.
- iOS: brak macOS i Xcode — to blocker sprzętowy, nie kodowy.
- E2E Appium pozostaje `MISSING` (`docs/REQUIREMENTS_COVERAGE_MATRIX.md:164`).

### R5 — zgodność i komercjalizacja
- Reklamy zostają wyłączone fail-closed do czasu Google CMP/UMP, identyfikatorów produkcyjnych i sekretu SSV; atrapa bannera jest zabroniona.
- Dokumentacja prawna wymaga danych kontaktowych i decyzji operatora, więc bez tego nie ma publikacji sklepowej.

### R6 — rozwój po MVP
`docs/ROADMAP.md` fazy 2–5: OAuth2 i OIDC, profile, klany, pogoda, edytor misji, OTel, BI, K8s, i18n oraz sklepy. Ranking i sezony to `docs/implementation/steps/PHASE_20.md:984`. Szczegółowa kolejka: `docs/implementation/1000_STEPS_MASTER_INDEX.md` plus `docs/implementation/steps/PHASE_01..20.md`.

### Porządki w dokumentacji katalogu głównego
- Do archiwum `docs/archive/`: `zakoncz.md` (audyt PRJ-20 z oceną 60 %, częściowo nieaktualny), `dokoca.md`, `pracakroki.md`, `agypracakroki.md`, `p.md`, `kroki.md`, `lb.md`, `ld.md`, `start.md`, `RAPORT_WYCENY.md`.
- Jedno źródło prawdy zostaje: `README.md`, `docs/*`, `data/config/*`, `db/*`, `infra/*`.
- Katalogi legacy bez dalszego rozwoju: `game/`, `play/`, `bots/`, `server/`, `admin-panel/`, `koniec/`.

### Blokery wymagające decyzji człowieka
- Zgoda na operacje zapisu na `gbcom2`; dziś działa tylko odczyt.
- Dane kontaktowe operatora i decyzja prawna o publikacji treści.
- Konfiguracja Google CMP/UMP, identyfikatory AdMob i sekret SSV.
- Fizyczne urządzenia Android oraz macOS z Xcode dla iOS.
- Pakiet assetów audio i keyart z licencją.
- Decyzja: czyszczenie historii Git po usunięciu sekretów, czy tylko rotacja kluczy.

### Kolejność i szacunek
- R0 → R1 → R3 → R2 → R4 → R5 → R6. R3 wyprzedza R2, bo publiczny `/game/` jest zepsuty, a panel CMS tego nie naprawi.
- Do wydawniczego RC (PC plus web plus CI Android, bez blokerów): około 13–20 dni roboczych, w tym 0,5–1 dnia na R0.
- R0, R1, R2 oraz porządki są wykonalne lokalnie i nie wymagają żadnej zgody.
- Historyczne podsumowania v48–v62 i mierniki zostają w sekcjach poniżej. Niniejsza sekcja jest jedyną bieżącą kolejnością prac; sekcja `Co pozostało (zaległości)` pozostaje spisem faktów, nie planem.

## Stan i kolejność prac

1. **Audyt** — rozpoznano .NET 10 / ASP.NET Core / AdminWeb / Stride / Blazor WASM,
   API sesji i SignalR, Docker Compose, Caddy, testy xUnit oraz istniejące mechanizmy
   fail-closed reklam i dokumentacji prawnej.
2. **Produkt i UX** — utrzymać one-page landing, poprawić komunikację korzyści,
   mobile-first, dostępność, SEO, instrukcję oraz stany błędów. Webowy runtime ma teraz
   wybór konkretnego incydentu przed wysłaniem jednostki, pokazuje wynik akcji z backendu
   i odświeża autorytatywny snapshot przez SignalR z reconnectem oraz pollingiem awaryjnym.
3. **Platformy** — utrzymać web `/game/`, natywny Stride Windows, Android i iOS;
   testy fizycznych urządzeń pozostają osobnym etapem wydawniczym.
4. **Reklamy i zgody** — reklamy pozostają wyłączone do czasu konfiguracji Google CMP/UMP,
   produkcyjnych identyfikatorów i serwerowej weryfikacji SSV. Nie dodawać pozornego bannera.
5. **Prawo i prywatność** — publikować wyłącznie treści zgodne z rzeczywistym zakresem demo;
   brakujące dane kontaktowe i decyzje operatora są blockerami produkcji.
6. **DevOps** — używać prefiksowanych usług Compose, wspólnego Caddy, backupu,
   rollbacku i smoke testów; nie wykonywać zmian na VPS bez potwierdzonego dostępu i backupu.
7. **CMS contentu** — scenariusze mają trwały workflow Draft → Validation → Playtest → Approved
   → Released → Archived, edytor JSON w AdminWeb, publikację, rollback i audyt PostgreSQL.
8. **Telemetria i LiveOps** — trwały event store PostgreSQL, zgoda użytkownika, agregaty
   dashboardu AdminWeb oraz kolejka feedbacku z priorytetem, właścicielem i statusem są gotowe
   dla MVP; zewnętrzne BI/tracing i harmonogram release pozostają etapem produkcyjnym.
9. **Weryfikacja** — buildy, testy, lokalny stack, endpointy publiczne, mobile artifacts,
   accessibility/SEO i końcowy raport.

Po ostatnim kroku lokalnie działa także domenowa state machine sesji: przejścia są walidowane,
disconnect/reconnect obsługuje `Recovery`, a akcje gameplayu są blokowane po zakończeniu rundy.

## Rzeczywiste blokery zewnętrzne

- odczytowy dostęp SSH działa, a na `gbcom2` istnieje działająca starsza instancja pod
  `/opt/apps/centrum-alarmowe`; domena i wspólny Caddy odpowiadają, ale katalog nie jest
  repozytorium Git i wymaga kontrolowanego dostarczenia aktualnego checkoutu/paczki oraz backupu;
- brak produkcyjnych adresów kontaktowych wymaganych przez dokumentację prawną;
- brak zatwierdzonej konfiguracji Google Privacy & Messaging / UMP i iOS AdMob;
- brak fizycznych urządzeń i macOS/Xcode do testu iOS;
- prompt `promptvideo.txt` opisuje osobne repozytorium (`AI Relay`) i nie tworzy lokalnego
  silnika wideo; `integracjaPrompt.md` jest realizowany przez `IRelayClient`.

Blokery nie uzasadniają udawania gotowości produkcyjnej. Wszystkie możliwe lokalnie elementy
mają być wdrażane i testowane niezależnie.

## Warstwy i kolejność wdrożenia
Zależności jednokierunkowe: domena -> gameplay -> UI -> backend -> sieć -> content -> liveops.
Każdy krok weryfikowany osobno (build + testy) przed przejściem do warstwy wyższej. Nie mieszać warstw w jednym commicie.

## Definition of Done
### Vertical slice
- 1 miasto, 4 role, 20-30 typów zdarzeń, 1 pełny dyżur, 1 tryb coop, 1 AI bot fallback, podstawowy backend sesji.
### MVP
- kampania podstawowa, 4 role, AI fallback dla każdej roli, panel admina, telemetry, podstawowy liveops.
### Production
- pełna kampania, scenariusze specjalne, rozbudowany balans, pełne audio/GFX/VFX, ranking/sezony/challenge.

## Ryzyka
- Środowisko CI/CD: brak pełnego toolchainu Android (błąd java.exe/MSB6006) i brak macOS/Xcode -> weryfikacja mobile ograniczona lokalnie.
- Brak fizycznych urządzeń docelowych; certyfikowana ścieżka PC = --fallback WinForms.
- Program.cs (~962 linie) - ryzyko przy refactorze DI.

## Mapa źródeł docs
Źródła prawdy: README.md, docs/{scenario,product,gameplay,ui,network,backend,ai,art,audio,implementation}, data/config, db, infra.
Uwaga: brak katalogu docs/liveops - odpowiada mu docs/monetization.
Katalogi dodatkowe (poza AGENTS.md): build,data,flows,instrukcja,legal,monetization,prompts,scenarios,server,tests.

## Co pozostało (zaległości)
- Content/asset: stuby *_STUB.png usuniete (v48) - szesc presetow scen miasta renderuje sie z zrodlowych SVG w 1080x1920. Mostek Stride.Audio i mikser liczacy czas ZROBIONE (v57). Pozostaje: assety dzwiekowe (wav/ogg/mp3 + pakiet assetow Stride), VFX i finalne assety produkcyjne (docs/PLAN-DOKONCZENIA-GRAFIKA-PETLA-MENU.md, fazy G2-G4, kamienie M2-M4).
- Ograniczenie lokalne (nie regresja): wspolny rownolegly przebieg projektow api i admin przeciw jednemu API wywoluja HTTP 429 z global limitera 200 pozadan/10s per IP; lokalnie odpalac test:api i test:admin sekwencyjnie (instrukcja w tests/e2e/README.md).
 - Siec/backend (follow-up po v49, stan po v51c): leader-lock broadcastu round.state (v50), wspoldzielona rewokacja biletow AdminWeb przez Redis (v50), rozproszony lock i Redisowy stan kolejki shared actions (v51), dwuwezlowy test kolejki + kontener Redis w CI (V51d) oraz risk gate bota z riskTolerance profilu + host tla emitujacy envelope expired (V51c) sa gotowe. Pozostaje (poza kodem, blokery zewnetrzne): deploy na VPS, Google CMP/UMP + AdMob, adresy prawne, testy urzadzen iOS/Android, ranking/sezony. Cisnienie miasta w runtime wire ZROBIONE (v58): autorytet `CityPressurePolicy` (wagi z `data/config/city_pressure_rules.json`, bandy 25/50/80 z contentu, fix off-by-one progu collapse) + drut `RoundStateDto` -> `RoundWireBridge` -> HUD i audio. SLA incydentu na drucie ZROBIONE (v59): autorytet `IncidentSlaPolicy` (progi z `data/config/incident_sla_rules.json`, pilnosc = severity + `OpenedAtUtc`) -> `RoundStateDto.sla*` -> badge HUD i feed `incident-sla`; `CriticalIncidentClock` pozostaje rezerwa offline. Follow-upy tej warstwy: kara punktowa za naruszenie SLA ZROBIONE (v60: `SessionReportGrader` + knoby `slaPenalty` / `slaMaxBreachesTwoStars` w `data/config/round_grading.json`), wiersze SLA w raporcie klienta ZROBIONE (v61: `RoundReportModel.MetricLines` + parity progow `RoundBalanceRules` i bramek gwiazdek, licznik z metryki `metric.incidents.sla_breaches` przez `RoundWireBridge.ApplyReport`, bez podwojnego odejmowania kary, `docs/implementation/54_SLA_REPORT_LINES_CLIENT.md`), audio alarmu SLA spiete z feedem `incident-sla-breach` ZROBIONE (v62: `client-stride/Alarm112.Game/Scripts/Audio/FeedAudioRouter.cs`, `client-stride/Alarm112.Game/Scripts/Audio/SfxVoiceBudget.cs`, cztery nowe cue id), pozostaje `PlayableRuntimeMapDto` w kliencie, scalenie `client-stride/Alarm112.Game/Scripts/UI/LiveRouteRenderer.cs:211` (`SetCityPressure`) ze sciezka badge HUD, progi bandu cisnienia z content bundle zamiast stalych `src/Alarm112.Application/Services/CityPressurePolicy.cs:48-50`. Korekta faktograficzna (v60): dynamiczny spawn incydentow NIE ISTNIEJE, `IncidentDto` tworza wytacznie fabryki sesji (`src/Alarm112.Application/Factories/DemoFactory.cs:24-25`, `src/Alarm112.Application/Factories/VerticalSliceFactory.cs:48-50`, `src/Alarm112.Application/Factories/ShowcaseSessionFactory.cs:27-30`), wiec slot `OpenedAtUtc` przy spawnie jest nieaktywny.
- Blokery zewnetrzne etapu produkcyjnego: deploy VPS, CMP/UMP + iOS AdMob, adresy prawne, testy na urzadzeniach iOS/Android. Ranking/sezony wymagaja decyzji produktowej (docs/implementation/steps/PHASE_20.md, punkt 984 "jesli zostanie wybrany"); challenge dziala juz jako demo (lista w `src/Alarm112.Application/Services/HomeFlowService.cs:40-46`, endpoint `src/Alarm112.Api/Endpoints/CampaignEndpoints.cs:17-19`, widget w kliencie) - brak tylko rankingu i sezonow.

## Status i mierniki (stan po v61)
- Backend xUnit (jednostkowe): Alarm112.Api.Tests 451/451 zielone (najnowsze: V60 `IncidentSlaPolicyTests` +3 (znak `SlaBreachedAtUtc` dopiero po progu, brak znaku bez `OpenedAtUtc`, znak nie znika po `resolved`, `CountBreaches`), `RoundRuntimeServiceTests` +2 (`session.live.015` / `session.live.016`: przyrost `SlaBreaches` na drucie i utrzymanie po zamknieciu) oraz `SessionReportGraderTests` +5 (kara 40 pkt za naruszenie, progi gwiazdek, knoby `slaPenalty` / `slaMaxBreachesTwoStars` konfigurowalne i klampowane); V59 `IncidentSlaPolicyTests` x14 - progi severity, sanitize 15-1800, pilnosc i tie-break `OpenedAtUtc`, przekroczenie = `overdue`, `FromRows`; `RoundRuntimeServiceTests` x9 w V59 +3 odliczanie/overdue/brak otwartych; `CityPressurePolicyTests` x13 w V58 - parytet progow bandu z `data/content/city-pressure-runtime.v1.json`, sanitize wag i determinizm polityki; BotDirectorTests 30 faktow - pasma riskTolerance w V55 i pacing cooldown w V56; ExpiredActionSweepHostedServiceTests x4 w V51c + 3 testy progu ryzyka w SharedActionCoordinatorTests; SharedActionCoordinatorMultiNodeTests x6 dwuwezlowe jednostkowe w V51; RoundStateBroadcastHostedServiceTests x6 w v50; SharedActionEndpointTests x2 w v49; RoundRuntimeServiceTests x6; ContentValidationServiceTests x4).
- UI (Stride): tests/Alarm112.Game.UI.Tests 243/243 zielone (najnowsze: V61 `RoundBalanceRulesTests` +3 (parsowanie knobow `slaPenalty` / `slaMaxBreachesTwoStars`, klampy 0-200 i 0-10, defaulty), `RoundFlowModelTests` +4 (bramki gwiazdek 3/2/1 wg naruszen, kara z knoba 50 pkt => 150, licznik w `Finish` / `Start` / `FinishWithServerGrade`), `RoundReportModelTests` +4 (wiersz kary i limitu, czysty wiersz przy zerze, odmiana `BreachWord`, reset `MetricLines`) i `RoundWireBridgeTests` +1 (`ApplyReport` z `SlaBreaches: 4` => kara 160)); V60 `RoundWireBridgeTests` +2 (feed `Critical` z `RefId` `incident-sla-breach` raz na przyrost licznika, `SlaBreaches` z drutu) i `ShiftHudModelTests` +2 (przyrostek ` xN` w `SlaText`, clamp ujemnego licznika); V59 `CriticalIncidentClockTests` x11 (+3 `AdoptServerSla`), `RoundWireBridgeTests` +6 krawedzi SLA (helper `SlaSnap`) i `ShiftHudModelTests` +5 `SlaText`/clampu; V58 `CriticalIncidentClockTests` x8, `ShiftHudModelTests` x5, `RoundWireBridgeTests` +5 krawedzi cisnienia miasta (helper `PressureSnap`) i `AudioClientWiringTests` x1; `AudioMixControllerTests` x19 w V57 - mikser liczacy czas, ducking per priorytet, manifest assetow; suite audio klienta x28 w V52).
- Build Release: client-stride/Alarm112.Windows 0 bledow / 0 ostrzezen (powtorzone po V60); Alarm112.sln 0/0 (Debug, powtorzone po V60); src/Alarm112.Api 0/0; src/Alarm112.AdminWeb 0/0 (v50).
- E2E Playwright: 10 specow, 139 testow wykrytych przez playwright test --list; integracja CI jobs e2e-api + e2e-admin (.github/workflows/ci.yml).
- E2E lokalnie (v47, powtorzone po v50): tests/api/ 82/82 PASS i tests/admin/ 57/57 PASS = 139/139 na Chromium; API i AdminWeb przez dotnet run --no-launch-profile na http://localhost:5080 i http://localhost:5081.
- Najnowszy wpis historii zmian: docs/CHANGELOG.md v61 (SLA w raporcie klienta: progi `slaPenalty` 40 i `slaMaxBreachesTwoStars` 2 z `data/config/round_grading.json:14-15` czytane rowniez przez `RoundBalanceRules`, licznik z metryki `metric.incidents.sla_breaches` przenoszony przez `RoundWireBridge.ApplyReport` do `RoundFlowModel` (`FinishWithServerGrade`), bramka gwiazdek 3 = zero naruszen / 2 = w progu tolerancji po obu stronach, wiersze `RoundReportModel.MetricLines` renderowane w panelu `PODSUMOWANIE DYZURU` (Stride, `StrideHudRenderSystem.cs:570-588`); kara w punktach pozostaje wylacznie po stronie serwera, UI.Tests 243/243, Api.Tests 451/451). Poprzedni: v60 (naruszenia SLA w gradacji: trwaly znak serwera `IncidentDto.SlaBreachedAtUtc` stawiany przez `IncidentSlaPolicy.EvaluateMarks`, licznik `RoundStateDto.SlaBreaches` -> badge `ShiftHudModel.SlaText` ` xN` + feed `incident-sla-breach`, kara `score -= breaches * slaPenalty` (default 40) i progi gwiazdek 3 = zero naruszen / 2 = do `slaMaxBreachesTwoStars` (default 2) z `data/config/round_grading.json`; Api.Tests 451/451, UI.Tests 231/231). Poprzedni: v59 (SLA incydentu na drucie: autorytet serwera `IncidentSlaPolicy` (progi critical 75 / high 150 / medium 240 / low 300 s z `data/config/incident_sla_rules.json`), czas otwarcia `IncidentDto.OpenedAtUtc`, piec pol `sla*` w `RoundStateDto` -> badge `ShiftHudModel.SlaText` + rise/fall feedu `incident-sla`, `CriticalIncidentClock` zostaje rezerwa offline przez `AdoptServerSla`; Api.Tests 441/441, UI.Tests 227/227). Poprzedni: v58 cisnienie miasta (polityka serwera -> drut -> HUD i audio, fix off-by-one progu collapse `CityPressurePolicy.BandKey`). Drut (fix progu collapse: 80 = collapse_risk) `RoundStateDto.CityPressure`/`CityPressureBand` przez `RoundWireBridge` do `ShiftHudModel`/`StrideHudRenderSystem` (badge + akcent koloru) i `ApplyMusicForState` (progi muzyki 20/45/70 jako osobna oś); Api.Tests 424/424, UI.Tests 213/213. Poprzednie: v57 mostek Stride.Audio i mikser muzyki liczacy czas, v56 pacing akcji bota (cooldownMs + cykl BotTick 2 s), v55 pasma riskTolerance w progach botow, v54 tryb stabilizacji slabszej sesji coop, v53 wspoldzielone zrodlo riskTolerance, v52 warstwa audio klienta, v51 bezstanowy koordynator kolejki shared actions.
 - Testy integracyjne (Postgres i Redis) odpalane tylko przy dostepnym serwisie (bramy ALARM112_TEST_POSTGRES / ALARM112_TEST_REDIS); poza tym FAIL srodowiskowo w CI z serwisami, lokalnie pomijane.
- Build Android APK: MSB6006 java.exe = ograniczenie srodowiska (baseline ostrzezenia XA0141/XA4301/CA1416), NIE regresja.

## Plan dokonczenia - roadmapa (priorytet z AGENTS.md)
Zaleznosci jednokierunkowe: domena -> gameplay -> UI -> backend -> siec -> content -> liveops. Kazdy krok build + testy przed przejsciem wyzej; nie mieszac warstw.
1. v41 + v42 - ZROBIONE - push SignalR (round.state) z RoundStateBroadcastHostedService co 3 s dla sesji Active ORAZ klient subskrybuje round.state (SessionNetworkClient.OnRoundState; GameSessionManager: push jako primary, PULL /round-state jako fallback przez ShouldPullRoundState). Leader-lock ZROBIONE (v50): broadcast round.state idzie pod lockiem IDistributedLockService (klucz roundstate:leader, TTL 2 s krotszy niz interval 3 s), wiec wiele wezlow nie duplikuje sygnaly. Cisnienie miasta (v58) leci tym samym broadcastem round.state jako pola `cityPressure`/`cityPressureBand`; klient renderuje badge i progi muzyki, autorytet pozostaje po stronie serwera.
2. Shared actions coop - ZROBIONE (v43 telemetria + v49 kolejka potwierdzen). v43: SharedActionsPending = liczba otwartych incydentow krytycznych w RoundRuntimeService.GetRoundStateAsync (regula Severity==critical jak OperationsBoardService.RequiresSharedAction); klient reaguje na rise/fall. v49: ISharedActionCoordinator (src/Alarm112.Application/Services/SharedActionCoordinator.cs) = lock in-memory per sharedActionId, stany pending/resolved/conflict/expired, timeout 20 s / cap 45 s / retencja 120 s, konflikt per incidentId, retry idempotentny (duplicate), risk gate bota jako whitelist MVP; POST /shared-actions z envelope per stan + GET /shared-actions (kolejka i timeline); RoundStateDto.sharedActionsAwaitingAck jako osobny licznik. v51: koordynator bezstanowy (ISharedActionStateStore InMemory/Redis) + rozproszony lock sharedactions:{sessionId}, mutacje serializowane per sesja. Pozostaje: risk gate liczony z risk tolerance profilu (data/config/bot_profiles.json), jawny envelope expired przez hosta tla, integracyjny test dwoch wezlow + Redis w CI.
3. Trwalosc i auth - w wiekszosci ZROBIONE. PostgresSessionStore i store'y przez DI (src/Alarm112.Api/ServiceCollectionExtensions.cs:30), auth Redis (Redis:Url), pagination w API (PaginatedListDto), zywe dane AdminWeb (DashboardDataFetcher). Autoryzacja AdminWeb = formularz logowania (signed session cookie + rewokacja biletu, v47) ORAZ Basic-Auth dla toolingu i e2e (tests/e2e/tests/admin/auth.spec.ts). Rewokacja biletow miedzy replikami ZROBIONE (v50): src/Alarm112.AdminWeb/Services/AdminSessionRevocationStores.cs (Redis gdy Redis:Url albo REDIS_URL, fallback lokalny). Rozproszony lock i Redisowy stan kolejki shared actions ZROBIONE (v51, pkt 2).
4. Jakosc - ZROBIONE (bez pozostalych zadan). E2E Playwright: 10 specow / 139 testow (tests/e2e/tests/api/* + tests/e2e/tests/admin/*), CI jobs e2e-api + e2e-admin (.github/workflows/ci.yml). Refaktor Program.cs: 534 linie (endpointy w src/Alarm112.Api/Endpoints/*). Migracja na stabilny .NET 10: global.json 10.0.302 (rollForward latestFeature). CORS: Origins z config + walidacja prod HTTPS. Precyzyjny catch w ContentValidationService (v44). E2E odpalone lokalnie (v46, v47): 82/82 api + 57/57 admin = 139/139; instrukcja odpalenia w tests/e2e/README.md.
5. Content/asset: stuby *_STUB.png ZROBIONE (v48) - szesc scen miasta ma zrodla SVG 1080x1920 (assets/art/placeholders/scene_city_day|evening|night|rain|winter.svg, scene_blackout.svg), manifest bez stub=true. Logika audio klienta ZROBIONA (v52): adaptive music + SFX + stuby (client-stride/Alarm112.Game/Scripts/Audio). Mostek Stride.Audio i mikser liczacy czas ZROBIONE (v57): `client-stride/Alarm112.Windows/StrideAudioBridge.cs` + wpiecie w `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs`, testy UI 194/194. Pozostaje: assety dzwiekowe (wav/ogg/mp3 w pakiecie assetow Stride), VFX i finalne assety produkcyjne (docs/PLAN-DOKONCZENIA-GRAFIKA-PETLA-MENU.md, fazy G2-G4 / M2-M4); punkty integracji w `docs/implementation/50_AUDIO_BRIDGE_AND_MIX_IMPLEMENTATION.md`.
6. Etap produkcyjny (blokery zewnetrzne): kontrolowany deploy na VPS z backupem i rollbackiem, Google CMP/UMP + iOS AdMob, brakujace adresy kontaktowe prawne, testy na fizycznych urzadzeniach iOS/Android; ranking/sezony jako decyzja produktowa (PHASE_20.md, punkt 984) - challenge demo już istnieje (`HomeFlowService.cs:40-46`, `CampaignEndpoints.cs:17-19`).
7. v51 (kandydaci, brak blockerow zewnetrznych): rozproszony lock kolejki shared actions w Rediszie (wymaga przeniesienia SharedActionCoordinator na I/O oraz lockow per incydent), risk gate bota liczony z risk tolerance profilu (data/config/bot_profiles.json), envelope expired emitowany przez hosta tla, testy Redis w CI (kontener serwisu).

## Audyt 2026-11-12 (stan zweryfikowany lokalnie)
- Build Alarm112.sln (Debug): 0 bledow / 0 ostrzezen - potwierdza zielona baze po v51 (koordynator async + Redis/InMemory state store).
- SharedActionCoordinator (src/Alarm112.Application/Services/SharedActionCoordinator.cs) od v51 jest bezstanowy: stan kolejki w ISharedActionStateStore (RedisSharedActionStateStore gdy Redis:Url/REDIS_URL, InMemorySharedActionStateStore w pozostałych przypadkach), mutacje per sesja pod IDistributedLockService (sharedactions:{sessionId}). To realizuje glowny cel v51.
- Operacje koordynatora sa async (SubmitAsync/GetQueueAsync/CountAwaitingAckAsync); OperationsBoardService i RoundRuntimeService czekaja na nie przez await (OperationsBoardService.cs:69,74; RoundRuntimeService.cs:81). Przejscie na async I/O ZROBIONE w V51a.
- Wzorzec leader-lock jest gotowy do ponownego uzycia: RoundStateBroadcastHostedService.WithLeaderLockAsync + IDistributedLockService (SET NX PX, Redis z tokenem i Lua-unlock). Single-node = InMemoryDistributedLockService (fallback).
- Risk gate bota liczy ryzyko z mapy `SharedActionCoordinator.ActionTypeRisk` i porownuje z `riskTolerance` profilu sesji z `data/config/bot_profiles.json` - ZROBIONE (v51c); v53 uzupelnia o wspoldzielone zrodlo configu: koordynator czyta `bot_profiles.json` przez `IContentBundleLoader`, jawna lista tylko nadpisanie w testach/multi-node, fallback default przy braku pliku.

## v51 - kolejka shared actions multi-node (podkroki)
Rekomendowany wariant: Redis-backed kolejka + lock per (session|sharedActionId), a NIE leader-proxy (submit HTTP trafia na dowolny wezel, wiec stan musi byc wspoldzielony, nie przekazywany). Fallback in-memory gdy brak Redis:Url / REDIS_URL (wzor: AdminSessionRevocationStores).
- V51a (async I/O): ZROBIONE. ISharedActionCoordinator.SubmitAsync/GetQueueAsync/CountAwaitingAckAsync; OperationsBoardService + RoundRuntimeService + SessionEndpoints zaadaptowane. Zweryfikowane: build 0/0, SharedActionCoordinatorTests (10) + SharedActionEndpointTests (2) + RoundRuntimeServiceTests przechodza po async.
- V51b (Redis state): ZROBIONE (rdzen). Stan Entry serializowany do magazynu ISharedActionStateStore (Redis klucz sharedactions:state:{sessionId}, TTL = najdalszy termin; InMemory fallback), mutacje pod AcquireAsync("sharedactions:{sessionId}", TTL 10 s, czekanie 5 s); konflikt per incidentId czytany wspoldzielnie. DoD czesciowo: testy jednostkowe na InMemory store przechodza; wlasciwy dwuwezlowy test na Redis zrealizowany w V51d.
- V51c (expired sweep + risk gate): ZROBIONE. ExpiredActionSweepHostedService (BackgroundService, tick 3 s, leader-lock sharedactionexpired:leader) emituje envelope session.shared-action.expired pod kanal session.envelope (dedup per sesja) dla sesji Active; risk gate liczy ryzyko z mapy ActionTypeRisk (lock 0.2 / escalate 0.5 / cross-district 0.9; poza mapa = MaxValue) i porownuje z riskTolerance profilu sesji (StableBotProfileSelector; conservative 0.25 / balanced 0.5 / aggressive 0.8). DoD spelniony: 3 testy progu ryzyka (SharedActionCoordinatorTests) + 4 testy expired przez hosta (ExpiredActionSweepHostedServiceTests).
- V51d (CI Redis): ZROBIONE. Dwuwezlowy integracyjny test kolejki na prawdziwym Rediszie (tests/Alarm112.Api.IntegrationTests/RedisSharedActionMultiNodeIntegrationTests.cs, brama ALARM112_TEST_REDIS) + serwis redis:7-alpine w jobie CI (postgres-integration, id bez zmian). Dwuwezlowe testy jednostkowe na InMemory store (SharedActionCoordinatorMultiNodeTests) dowodza bezstanowosci takze poza CI.
- Kolejnosc warstw: domena -> backend -> siec; kazde podkroko osobny commit z build+testy.


## v52 - warstwa audio klienta Stride (engine-free)
- V52 (audio klient): ZROBIONE (logika + stuby). Nowy katalog client-stride/Alarm112.Game/Scripts/Audio: AudioCue (mix priority 1..5, fade 250-600 in / 200-500 out wg docs/audio/03), AudioCueTable (bedy muzyczne docs/audio/01 + SFX matrix docs/audio/02 + idy docs/audio/09), AudioBridge/AudioStub (stub kolejkujacy AudioRequest; punkt integracji StrideHudRenderSystem.cs wg AGENTS.md pkt 7), AdaptiveMusicDirector (progi CityPressure docs/audio/03), MenuMusicDirector (stany menu docs/audio/07 + coop lobby przy 2+ realnych graczach docs/audio/09), AudioCoordinator (dedup pety, Trigger SFX, StopAll).
- Spięcie prezentacji: LiveRouteRenderer.AudioMusicCueId/AudioSfxCueId + HasCriticalRoute (zastapienie adnotacji "AudioStub pending" logika cue) i MenuFlowController.MusicCueId.
- Render Stride (StrideHudRenderSystem.cs) swiadomie nie podlaczony; podlaczenie mostka Stride.Audio + finalne assety dźwiękowe (wav/mp3/ogg) to osobny krok produkcyjny.
- Weryfikacja: build 0/0; Alarm112.Game.UI.Tests 175/175 (28 nowych testów audio); Alarm112.Api.Tests 389/389 bez regresji.
- Kolejnosc warstw: klient (UI/gameplay) jako osobny krok; audio = UI/gameplay, bez ruszania backendu/sieci.
## v53 - wspoldzielone zrodlo riskTolerance dla shared actions
- `SharedActionCoordinator` czyta tolerancje ryzyka z `data/config/bot_profiles.json` przez `IContentBundleLoader` (to samo zrodlo co `BotDirector`), a nie ze stalej listy; jawna `botRiskTolerances` tylko nadpisanie w testach/multi-node; fallback default przy braku/uszkodzeniu pliku. Cel: risk gate nie rozjezdza sie z profilami bota przy edycji configu.
- Testy: `SharedActionCoordinatorTests` +3 (config 0.95 dozwala cross-district; config 0.1 blokuje; brak pliku -> fallback default). Api.Tests 392/392; UI 175/175.
## v54 - tryb stabilizacji slabszej sesji coop (BotDirector)
- `BotDirector.IsStabilizationMode`: sesja w stabilizacji, gdy bez gracza jest co najmniej polowa ról i minimum 2 role offline (reg.5 `docs/ai/06` + reg.4 `docs/gameplay/07`); CrisisBot podnosi wowczas prog procedur o 1 i przy `>=3` rolach botowych emituje marker `coordinate(signal=stabilization_hold)` zamiast eskalacyjnego `high_bot_backfill_alert`; inne boty pracuja normalnie. Cel: slaba sesja dostaje stabilizacje, nie kare.
- Testy: BotDirectorTests +3 (ludzka wiekszosc aktywuje; bot-majority stabilizuje bez eskalacji; podwyzszony prog nadal aktywuje) + przemianowany test backfill. Api.Tests 395/395; UI 175/175.
## v55 - pasma riskTolerance w progach botow
- `BotDirector`: `riskTolerance` z `data/config/bot_profiles.json` wkoncu wplywa na decyzje. Helpery `ResolveRiskBand` (Cautious ponizej 0.3 / Standard / Aggressive powyzej 0.7), `BandAdjustedCrisisThreshold`, `OpsCriticalThreshold`. CrisisBot: prog procedury zalezy od stylu i pasma (Cautious min 3, Aggressive 1); OpsBot: progi `multi_critical` 3/2/1 zamiast stalej 2. Flaga stabilizacji z V54 (+1) laczy sie z pasmem, wiec slaba sesja agresywnego bota nadal dostaje slabsza eskalacje.
- Testy: `BotDirectorTests` +5 (niskie / wysokie / brak wartosci dla CrisisBot i OpsBot). Api.Tests 395 -> 400/400; UI 175/175 nietkniety.
## v56 - pacing akcji bota (cooldownMs) + szybszy cykl BotTick
- `BotDirector`: `cooldownMs` z `data/config/bot_profiles.json` wkoncu dziala. Po gate'cie okna ochronnego sprawdzany jest klucz `bot:cooldown:{sessionId}:{role}` w `IDistributedCacheService`; jezeli istnieje, rola jest pomijana w tym ticku. Klucz jest zapisywany dopiero po zaakceptowaniu akcji przez `SessionService`, czyli pacing liczy sie od realnie wykonanej akcji. `cooldownMs = 0` = brak pacingu, wartosci spoza zakresu panelu admina klampowane do 100-60000 ms.
- `BotTickHostedService`: okno hosta 5 s -> 2 s, TTL leader-locka 4 s -> 1,5 s. Minimalny odstep akcji roli = okno hosta, realny odstep = najmniejsza wielokrotnosc okna >= cooldownMs (conservative 4 s, balanced i aggressive 2 s). Rozroznienie stylow wymaga okna < 1100 ms albo cooldownMs ponad kolejna wielokrotnosc - swiadome uproszczenie MVP.
- Testy: `BotDirectorTests` +5 (blokada drugiej akcji tej samej roli, per rola, per sesja, `cooldownMs = 0`, clamp ponizej zakresu panelu) + przemianowany test drugiej akcji po cooldownie. Api.Tests 400 -> 405/405; UI 175/175 nietkniety.
- Zaleznosci wieluwezlowe: przy InMemory cache (brak Redis) cooldown nie jest wspoldzielony miedzy wezlami; podwojna akcje i tak odcina `dispatch:cooldown:{sessionId}:{unitId}` oraz `SharedActionCoordinator`. Udokumentowane w `docs/ai/BOT_POLICIES.md` i `docs/adr/003-redis-distributed-cache.md`.

## v57 - mostek Stride.Audio i mikser muzyki liczacy czas
- Mostek `client-stride/Alarm112.Windows/StrideAudioBridge.cs` (nowy) implementuje `IAudioBridge` z V52 na `Stride.Audio`: bedy jako `SoundInstance`, gainy brane z miksera w `Advance(ms)`, `Content.Load<Sound>` strzezone przez `AudioAssetManifest.ResolveExisting` (brak pliku = cicha sciezka + log, bez wyjatku w renderze). Wpite w `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs`: `LoadContent` tworzy `AudioMixController` + mostek + `AudioCoordinator`, `Update` liczy `ApplyMusicForState()` -> `Advance(ms)` -> `Tick` HUD, `UnloadContent` zatrzymuje i zeruje.
- Mikser `client-stride/Alarm112.Game/Scripts/Audio/AudioMixController.cs` (nowy): dwa beds i crossfade w czasie (docs/audio/09), ducking per `MixPriority` (docs/audio/03), glebokosc tylko dla krytycznego alarmu = -5 dB = 0.5623 (docs/audio/22 jako jedyne zrodlo liczby), pasma 2-3 latchuja duck bez glebokosci, `SetMasterGain` klampuje 0-1 (mute, docs/audio/47).
- Manifest `client-stride/Alarm112.Game/Scripts/Audio/AudioAssetManifest.cs` (nowy): 11 id muzyki + 12 id SFX, kandydaci `.wav`/`.ogg`/`.mp3` w `Assets/Audio` oraz raport brakow `MissingCueIds` (teraz wszystkie 23 id, bo assetow nie ma - AGENTS.md pkt 7).
- Testy: `tests/Alarm112.Game.UI.Tests/AudioMixControllerTests.cs` = 19 faktow; suite UI 175 -> 194/194. Build client-stride/Alarm112.Windows Debug i Release 0 bledow / 0 ostrzezen; sln Debug 0/0; Api.Tests 405/405 bez regresji.
- Pozostale punkty integracji (bez blockerow zewnetrznych): cisnienie miasta w `ApplyRuntime` ZROBIONE (v58): drut `RoundStateDto` -> `RoundWireBridge` -> `ShiftHudModel`, polyphony SFX, mute i glosnosc master w panelu ustawien, pakiet assetow Stride dla audio. Szczegoly: `docs/implementation/50_AUDIO_BRIDGE_AND_MIX_IMPLEMENTATION.md`.

## v58 - cisnienie miasta w runtime wire (podkroki)
- a) Autorytet domeny: `CityPressurePolicy` (`src/Alarm112.Application/Services/CityPressurePolicy.cs`) liczy cisnienie z wag `data/config/city_pressure_rules.json` (sanitize kazdej wagi 0-40, fail-safe na domyslne) i przypisuje band; naprawiony off-by-one `BandKey` (`< CollapseAt` = critical, wiec 80 = collapse_risk zgodnie z `data/content/city-pressure-runtime.v1.json`).
- b) Drut: `RoundStateDto.CityPressure` i `CityPressureBand` (pola opcjonalne, default `pressure.stable`) wypelniane w `RoundRuntimeService.Evaluate` (+ wartosc demo 57); klient `RoundWireModel`/`RoundWireBridge` liczy krawedzie rise/fall (RefId `city-pressure`, rise = objective Critical, fall = Low) i przekazuje do `GameSessionManager.CityPressure`/`CityPressureBand`.
- c) Prezentacja: `ShiftHudModel.SetCityPressure` + badge `MIASTO: <band> <value>%` i akcent koloru `PressureAccent` w `StrideHudRenderSystem` (SyncCityPressure/ApplyRuntime); `ApplyMusicForState` używa progow muzyki 20/45/70 w `AdaptiveMusicDirector` jako osobnej osi (nie ujednolicać z progami bandu 25/50/80).
- Testy: Api `CityPressurePolicyTests` x13 (parytet progow z contentem + sanitize); UI `CriticalIncidentClockTests` x8, `ShiftHudModelTests` x5, `RoundWireBridgeTests` +5 (helper `PressureSnap`), `AudioClientWiringTests` x1; csproj +4 `Compile Include`. Baza po v58: Api.Tests 424/424, UI.Tests 213/213, build sln Debug i klient Release 0 bledow / 0 ostrzezen.
- Follow-upy (bez blockerow zewnetrznych): `PlayableRuntimeMapDto` w kliencie, jawny SLA incydentu na drucie ZROBIONE w v59 (patrz sekcja v59 ponizej), ujednolicenie dwoch sciezek badge'a (`LiveRouteRenderer.SetCityPressure` niepolaczony ze sciezka Stride), progi bandu czytane z content bundle zamiast stalych w polityce. Szczegoly: `docs/implementation/51_CITY_PRESSURE_RUNTIME_WIRE.md`, `docs/gameplay/37_INCIDENT_ESCALATION_AND_CITY_PRESSURE_RUNTIME.md`.

## v59 - SLA incydentu na drucie (podkroki)
- a) Autorytet domeny: `IncidentSlaPolicy` (`src/Alarm112.Application/Services/IncidentSlaPolicy.cs`) liczy pozostaly czas najpilniejszego otwartego zgloszenia - progi `IncidentSlaRules` critical 75 / high 150 / medium 240 / low 300 s z `Sanitize()` (clamp 15-1800), pilnosc = ranga severity, tie-break najstarszym `OpenedAtUtc`, status otwarty = inny niz resolved/failed (OrdinalIgnoreCase), `overdue` gdy `sla - age <= 0`.
- b) Zrodlo danych: `IncidentDto.OpenedAtUtc` (`src/Alarm112.Contracts/IncidentDto.cs:12`) jako czas przyjecia zgloszenia; uzupelniane w fabrykach `DemoFactory`, `VerticalSliceFactory`, `ShowcaseSessionFactory`. Bez tego pola liczymy od pelnego progu (brak przeterminowania) - swiadomy MVP fallback.
- c) Konfiguracja liveops: `data/config/incident_sla_rules.json` (wrapper `{"slaRules": [...]}`, `min` / `max` / `default`) czytany w `RoundRuntimeService.ResolveSlaRulesAsync` przez `IContentBundleLoader` z cache i fail-safe na defaults.
- d) Drut: `src/Alarm112.Contracts/RoundStateDto.cs:21-25` (`slaIncidentId`, `slaSeverity`, `slaSeconds`, `slaSecondsRemaining`, `slaOverdue`) jako pola opcjonalne, starszy klient nie pada.
- e) Klient: `RoundWireModel.cs:30-36,126-133,209-235` (pola + `HasSla` + rise/fall feedu `incident-sla`), `CriticalIncidentClock.cs:18,52-60` (`AdoptServerSla`, zegar jako rezerwa offline), `GameSessionManager.cs:68-73,79-84,184-185`, `ShiftHudModel.cs:45-55,75-80` (`SlaText`), `StrideHudRenderSystem.cs:199,216,456` (badge czerwony / pomaranczowy).
- f) Dwie sciezki badge'a: primary = drut serwerowy; fallback = `CriticalIncidentClock` (offline / brak drutu). `CriticalIncidentOverdue` wybiera drut gdy `HasSla`, inaczej zegar - bez dwoch licznikow walczacych o HUD.
- g) Testy: Api `IncidentSlaPolicyTests` x14 i `RoundRuntimeServiceTests` +3 (`session.live.012` / `013` / `014`); UI `CriticalIncidentClockTests` +3 (`AdoptServerSla`), `RoundWireBridgeTests` +6 (helper `SlaSnap`), `ShiftHudModelTests` +5. Baza po v59: Api.Tests 441/441, UI.Tests 227/227, build sln Debug i klient Release 0 bledow / 0 ostrzezen.
- h) Follow-upy (bez blockerow zewnetrznych): kara punktowa i gwiazdki za SLA (`docs/gameplay/29`, zrealizowane w v60 - patrz sekcja v60 nizej), audio alarmu przeterminowania (`docs/audio/03`) spiete z feedem `incident-sla`, progi bandu cisnienia z content bundle zamiast stalych `CityPressurePolicy.cs:48-50`. Szczegoly: `docs/implementation/52_INCIDENT_SLA_ON_WIRE.md`.
- i) Korekta faktograficzna (v60): w kodzie NIE MA dynamicznego spawnu incydentow. Obiekty `IncidentDto` tworza wytacznie fabryki sesji (`src/Alarm112.Application/Factories/DemoFactory.cs:24-25`, `src/Alarm112.Application/Factories/VerticalSliceFactory.cs:48-50`, `src/Alarm112.Application/Factories/ShowcaseSessionFactory.cs:27-30`), zas `src/Alarm112.Application/Services/SessionService.cs` i `src/Alarm112.Application/Services/DispatchActionService.cs` tylko zmieniaja statusy istniejacych zgloszen. Dlatego fallback `OpenedAtUtc == null` (pelny prog bez przeterminowania) jest w praktyce nieaktywny, a notka o nim w pkt h byla bledna.

## v60 - Naruszenia SLA: trwaly znak, kara punktowa i gwiazdki (podkroki)
- a) Autorytet naruszenia: `IncidentSlaPolicy.EvaluateMarks` (`src/Alarm112.Application/Services/IncidentSlaPolicy.cs:121-155`) stawia trwaly znak `IncidentDto.SlaBreachedAtUtc` (`src/Alarm112.Contracts/IncidentDto.cs:15`) otwartemu incydentowi z `OpenedAtUtc`, gdy `age >= prog severity`; `CountBreaches` liczy oznaczone. Znak postawiony raz nie jest zdejmowany, nawet po `resolved` - naruszenie jest faktem z dyzuru.
- b) Drut i naklad na store: `RoundRuntimeService.cs:134-137` oznacza naruszenia w kazdym `GetRoundStateAsync`, `:165-176` `MarkSlaBreaches` zapisuje snapshot tylko przy przyroscie licznika; `RoundStateDto.cs:26-27` niesie `SlaBreaches` (int, default 0) jako pole opcjonalne.
- c) Regula gradacji (luka w dokumentach): `docs/gameplay/29_OBJECTIVES_GRADING_AND_STAR_SYSTEM.md` mowi `2 stars: utrzymane SLA`, `docs/gameplay/31_ROUND_END_GRADING_REWARDS_AND_PROGRESS.md` wylicza wejscia (final score, stany celow, kary, metryki czasu, straty jednostek, bonus gotowosci), `docs/data/02_CONTENT_BALANCE_TABLES.md` ma sloty `score multipliers` / `failure thresholds` - zadne nie podaje liczb. Przyjete MVP: `score -= breaches * slaPenalty` (default 40, clamp 0-200) w clampie 0-1000; 3 gwiazdki = zero naruszen; 2 gwiazdki = miescic sie w `slaMaxBreachesTwoStars` (default 2, clamp 0-10).
- d) Jawne odstepstwo od dok 29: 2 gwiazdki dopuszczaja do dwoch naruszen, bo kara punktowa juz obniza wynik, a doslowne `utrzymane SLA` daloby skok 3 -> 1 gwiazdka przy jednym spoznieniu. Knob `slaMaxBreachesTwoStars = 0` przywraca brzmienie doslowne. Uzasadnienie i konsekwencje: `docs/implementation/53_SLA_BREACH_GRADING.md`.
- e) Klient: `RoundWireModel.cs:37-38,112,136,234-238,250-251` (licznik w snapse i mostku, wpis `Critical` z `RefId` = `incident-sla-breach` tylko przy przyroscie - inaczej niz rising edge badge'a z v59), `GameSessionManager.cs:76,187`, `ShiftHudModel.cs:52,59,84` (`SlaText` z ` xN`, clamp < 0 -> 0), `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:199` (czwarty argument `SetIncidentSla`).
- f) Liveops: `data/config/round_grading.json:14-15` (`slaPenalty` 40, `slaMaxBreachesTwoStars` 2) czytany w `SessionReportGrader.ResolveThresholds` (`src/Alarm112.Application/Services/SessionReportGrader.cs:57-70`) przez `IContentBundleLoader`; `ContentJsonModels.cs:171-173` przyjmuje obie wartosci jako `int?` (brak = defaulty). Metryka `metric.incidents.sla_breaches` (`VerticalSliceFactory.cs:79`, `QuickPlayService.cs:68`) pokazuje liczbe w raporcie.
- g) Testy: `IncidentSlaPolicyTests` +3, `RoundRuntimeServiceTests` +2 (`session.live.015` / `session.live.016`), `SessionReportGraderTests` +5; UI `RoundWireBridgeTests` +2 i `ShiftHudModelTests` +2. Baza po v60: Api.Tests 451/451, UI.Tests 231/231, build sln Debug i klient Release 0 bledow / 0 ostrzezen.
- h) Follow-upy (bez blockerow zewnetrznych): kara w wierszach raportu klienta ZROBIONE (v61, `docs/implementation/54_SLA_REPORT_LINES_CLIENT.md`); pozostaje audio alarmu naruszenia (`docs/audio/03`) spiete z feedem `incident-sla-breach`, `PlayableRuntimeMapDto` w kliencie, scalenie `client-stride/Alarm112.Game/Scripts/UI/LiveRouteRenderer.cs:211` ze sciezka badge'a, progi bandu cisnienia z content bundle zamiast stalych `CityPressurePolicy.cs:48-50`. Szczegoly: `docs/implementation/53_SLA_BREACH_GRADING.md`.

## v61 - Wiersze SLA w raporcie klienta + parity progow gwiazdek (podkroki)
- a) Autorytet kary zostaje w serwerze: `src/Alarm112.Application/Services/SessionReportGrader.cs:101-108` liczy `score = clamp(base - unitLosses * unitPenalty - slaBreaches * slaPenalty, 0, 1000)`. Klient NIE odejmuje kary ponownie - `RoundFlowModel.ComputeSlaPenalty` (`client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs:247-248`) istnieje tylko po to, by wiersz raportu pokazal te same punkty, ktore odjal serwer.
- b) Zrodlo licznika na raporcie: metryka `metric.incidents.sla_breaches` (uzupelniana wartoscia z oceny serwera w `src/Alarm112.Application/Factories/VerticalSliceFactory.cs:79` i `src/Alarm112.Application/Services/QuickPlayService.cs:68`). Klient czyta ja helperem `ReportMetricValue` (`client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs:209`, foreach bez LINQ) i stala `SlaBreachesMetricId` (`:206`); brak metryki lub zle sparowana wartosc = 0, wiec starszy payload nie wywola bledu.
- c) Sciezka raportu: `RoundReportWire(..., int SlaBreaches = 0)` (`client-stride/Alarm112.Game/Scripts/Session/RoundWireModel.cs:46-47`) i `ApplyReport` -> `RoundFlowModel.FinishWithServerGrade(grade, report.SlaBreaches)` (`:266`). Litera oceny jest brana z litery serwera (`RoundWireMap.GradeFromReport`), bo `src/Alarm112.Contracts/SessionReportDto.cs` nie niesie `Score` ani `Stars`.
- d) Model oceny: `GradingInputs(..., int ReadinessBonus, int SlaBreaches = 0)` (`client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs:59`), `SlaBreaches` z clampem < 0 -> 0 i zerem w `Start` (`:89,104,120`), `SlaPenalty` jako iloczyn naruszen x prog (`:92`), `FinishWithServerGrade` (`:132-136`).
- e) Bramka gwiazdek po stronie klienta: `client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs:233-235` - trzy gwiazdki wymagaja `breaches == 0`, dwie gwiazdki `breaches <= MaxBreachesTwoStars`, powyzej progu jedna gwiazdka. To lustrzane odbicie `src/Alarm112.Application/Services/SessionReportGrader.cs:111-120`.
- f) Parity progow (jeden knob liveops dla dwojga): `data/config/round_grading.json:14-15` czytany rowniez przez `client-stride/Alarm112.Game/Scripts/Session/RoundBalanceRules.cs:76-78` przez `Clamped`; stale `DefaultSlaPenalty` 40 / `DefaultMaxBreachesTwoStars` 2 / `SlaPenaltyCeiling` 200 / `MaxBreachesTwoStarsCeiling` 10 (`:26-29`) sa identyczne z clampami `src/Alarm112.Application/Services/SessionReportGrader.cs:19-22`; `IsCoherent` (`:136`) odrzuca content z ujemna kara lub ujemnym progiem. `RoundBalanceThresholds` dostal trailing defaults (`:14`), wiec stare wywolania i rownosc progow w testach nie pekaja.
- g) UI i render: `client-stride/Alarm112.Game/Scripts/UI/RoundReportModel.cs:23,50,64,99-117,119` (`MetricLines` + `SlaLines` + `BreachWord`) daje `SLA: 0 naruszen - pelne punkty` albo `SLA: N <odmiana> (-X pkt)` oraz wiersz limitu `Limit SLA L zachowany - max 2 gwiazdki` / `Limit SLA L przekroczony - 1 gwiazdka`; `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:570-588` renderuje wiersze w panelu `Panel(56f, 700f, 968f, 420f, ColPanel)` od `y = 790f` (font 34, krok 44), `Advice` w `lineY + 6f`, `FailureLines` od `lineY + 60f` z guardem `hintY > 1056f`. Teksty UI zostaja bez diakrytykow (por. `Powtorz misje`).
- h) Testy: UI.Tests 231 -> 243/243 (`RoundBalanceRulesTests` +3, `RoundFlowModelTests` +4, `RoundReportModelTests` +4, `RoundWireBridgeTests` +1); Api.Tests 451/451 bez zmian (backend nie byl ruszany); build sln Debug i klient Release 0 bledow / 0 ostrzezen.
- i) Zrodlo prawdy i luka: `docs/gameplay/29_OBJECTIVES_GRADING_AND_STAR_SYSTEM.md` nie podaje liczb (`2 stars: utrzymane SLA`), `docs/gameplay/31_ROUND_END_GRADING_REWARDS_AND_PROGRESS.md` wylicza wejscia gradacji, `docs/data/02_CONTENT_BALANCE_TABLES.md` ma sloty `score multipliers` / `failure thresholds`, `docs/ui/48_REPORT_ROOM_POLISH_AND_DEMO_FINAL_FLOW.md` opisuje scene raportu bez wczesniejszej wierszy SLA. Uzasadnienie przyjetego MVP i braku dwoch autorytetow kary: NOWY `docs/implementation/54_SLA_REPORT_LINES_CLIENT.md`.
- j) Follow-upy (bez blockerow zewnetrznych): audio alarmu naruszenia spiete z feedem `incident-sla-breach` (`docs/audio/03`), `PlayableRuntimeMapDto` w kliencie, scalenie `client-stride/Alarm112.Game/Scripts/UI/LiveRouteRenderer.cs:211` (`SetCityPressure`) ze sciezka badge HUD, progi bandu cisnienia z content bundle zamiast stalych `src/Alarm112.Application/Services/CityPressurePolicy.cs:48-50`, polyphony SFX + panel mute / master gain i assety `Assets/Audio/*.wav|.ogg|.mp3`.
- k) Demo pokaze `SLA: 0 naruszen - pelne punkty`: `src/Alarm112.Application/Services/RoundRuntimeService.cs:15-21` (cisnienie 57, `inc.medical.004` critical o progu 75 s w wieku 47 s) nie przekracza progu, wiec naruszenia widza tylko sesje live z dluzszym dyzurem. Rezerwa offline `CriticalIncidentClock` swiadomie nie liczy naruszen.
