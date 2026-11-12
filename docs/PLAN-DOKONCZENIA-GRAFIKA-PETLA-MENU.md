# Plan dokończenia: grafika, pętla gry, menu

> Wersja: v27 · Data: 2026-11-07 · Obszar: klient `client-stride` + pipeline content/grafiki
> Źródła prawdy: `docs/art/*`, `docs/ui/*`, `docs/13_GRAPHICS_AND_SCENARIOS.md`, `docs/ROADMAP.md`, `AGENTS.md`

## 1. Cel i zakres

Plan domyka trzy niedokończone obszary klienta: (a) grafikę menu, HUD i runtime'u,
(b) pełny flow menu → gra → raport, (c) pętlę rozgrywki z HUDem i rozliczeniem misji.
Efekt docelowy: na PC (Windows) da się uruchomić grę, przejść menu, zagrać jeden pełny
dyżur w jednej roli z AI-botami jako uzupełnieniem i zobaczyć raport — z poprawną,
czytelną grafiką w pionie 9:16.

Poza zakresem: Liveops, store/Google Play assets, telemetria produkcyjna, pełna kampania,
sezon/rankingi, iOS (brak macOS w środowisku developerskim).

## 2. Stan wyjściowy (potwierdzony)

- Backend/session API, AI boty, RBAC, telemetry i integracje są zbudowane i przechodzą
  testy: 344/344 unit, 3/3 integracyjne z PostgreSQL.
- `Alarm112.sln` (backend + testy) buduje się bez błędów i ostrzeżeń w `Release`.
- `client-stride/Alarm112.Stride.sln` buduje się bez błędów (24 ostrzeżenia platformowe:
  `XA0141`, `XA4301` dla Androida; `CA1416` w `Alarm112.iOS/AppDelegate.cs`).
- Klient Windows: `client-stride/Alarm112.Windows/bin/Release/net10.0-windows7.0/Alarm112.Windows.dll`.
- Flow demonstralny istnieje wyłącznie w trybie awaryjnym WinForms
  (`--fallback`) w `client-stride/Alarm112.Windows/Program.cs`:
  `DemoScreen` = `Home` → `Briefing` → `ActiveShift` → `Report`, skalowanie letterbox
  do okna 540×960, skróty klawiszowe `Esc`, `Enter`, `Space`, `D`, `R`, `O`, `F11`.
- Warstwa Stride jest „pusta”: `client-stride/Alarm112.Windows/StrideLocalGame.cs`
  rejestruje tylko `StrideHudRenderSystem` i nie zawiera żadnego routeru scen.
- Assety w `client-stride/Alarm112.Windows/Assets/Generated/` to tylko 2 PNG
  (`operations-center-background`, `city-map-background`). Źródła SVG/JPG leżą poza
  projektem: 79 plików `assets/ui/icons/placeholders/`, 6 `assets/art/placeholders/`,
  4 `assets/ui/menu/`, 6 `assets/ui/` (w tym `tactical_city_map.jpg`,
  `hud_background_template.svg`, `incident_card_template.svg`, `design-tokens.css`).
- `tools/` ma boot/run/verify/smoke (do `smoke-v27.ps1`), ale nie ma generatora assetów.

## 3. Zidentyfikowane luki

### Grafika
- Brak importu placeholderów do pakietu zasobów klienta — menu i HUD renderują się bez
  sprite'ów, ikon i keyartu.
- Brak rendererów scen menu i tła dzień/noc/pogoda (`docs/art/23`, `docs/art/27`,
  `docs/art/30`, `docs/art/34`).
- Brak keyartu, kapsułek i shotów (`docs/art/22`, `docs/art/61`, `docs/art/64`).
- Brak continuity menu → runtime (`docs/art/41`, `docs/art/47`, `docs/art/65`).

### UI-flow
- Brak `SceneRouter` i kontrolki flow w Stride; flow żyje tylko w WinForms `--fallback`.
- Nie podłączone ekrany: home hub, campaign/quickplay/coop, wybór roli z bot-fill,
  briefing, chapter map, onboarding FTUE.
- Istniejące kontrolki (`FtueOnboardingController`, `BottomSheetController`,
  `RoleHudController`, `UIScaleManager`) nie są używane w żadnym flow.

### Pętla rozgrywki
- Brak live route renderera i timera rundy (`docs/ui/43`).
- Brak obiektywu celów i strumienia zdarzeń (`docs/ui/39`).
- Brak HUD v2 (`docs/ui/49`) i kart decyzyjnych/recovery (`docs/ui/50`).
- Mapa rozgrywki nie jest interaktywna: brak stref i klikalnych incydentów (`docs/ui/40`, `docs/ui/42`).
- Brak gałęzi fail → retry → next (`docs/ui/51`, `docs/ui/53`, `docs/ui/54`, `docs/ui/56`)
  oraz bramki ukończenia misji i room raportu (`docs/ui/38`, `docs/ui/44`, `docs/ui/48`).
- Brak rozliczenia misji w UI (pointacja, gwiazdki, nagrody — `docs/art/37`, `docs/art/44`).

## 4. Fazy realizacji

### G1 — Grafika menu i keyart (content) ✅ UKOŃCZONE 2026-11-11
Cel: pełny zestaw zasobów 2D w pakiecie klienta, zgodny z językiem Dark Operations v26.

Praca:
1. Nowy `tools/generate-placeholder-assets.ps1`: konwertuje/importuje SVG→PNG
   (1080×1920 i warianty @1x/@2x), generuje manifest `assets.manifest.json` z nazwami
   wg `docs/art/ASSET_NAMING.md` i kopiuje wynik do
   `client-stride/Alarm112.Windows/Assets/Generated/`.
2. Import istniejących źródeł: `assets/ui/menu/*.svg` (4), `assets/ui/*.svg|jpg` (6),
   `assets/ui/icons/placeholders/*.svg` (79), `assets/art/placeholders/*.svg` (6).
3. Keyart i tła wg `docs/art/19`, `docs/art/22`, `docs/art/23`, `docs/art/27`,
   `docs/art/30`, `docs/art/34`; tymczasowe stuby AI oznaczone `*_STUB` w manifeście.
   v48 (2026-11-11): stuby `*_STUB` usuniete - komplet szesciu presetow scen z `docs/art/27`
   ma zrodla SVG 1080x1920; wczesniej assety 1080x1920 wychodzily jako 1080x1080 (zly viewBox
   1024x1024), co zostalo naprawione wraz z generatorem `tools/generate-scene-placeholder-svgs.cjs`.
4. Tokeny wizualne przeniesione z `assets/ui/design-tokens.css` do
   `client-stride/Alarm112.Game/Scripts/UI/DesignTokens.cs` (granat `#080c12`, alarmowy
   pomarańcz `#ff4b1f`; role: operator niebieski, dispatcher bursztyn, coordinator
   zielony, oficer kryzysowy czerwony).

Pliki: `tools/generate-placeholder-assets.ps1` (nowy), `tools/render-svg.mjs` (nowy, raster SVG→PNG `@resvg/resvg-js`), `assets/art/generated/*` (kanon PNG + `assets.manifest.json`),
`client-stride/Alarm112.Game/Scripts/UI/DesignTokens.cs` (nowy),
`client-stride/Alarm112.Windows/Assets/Generated/*` (generowane: 2 legacy PNG + 99), `tests/Alarm112.Game.UI.Tests/DesignTokensTests.cs` (nowy, 6 testów),
`docs/art/ASSET_NAMING.md` (aktualizacja, jeśli dodane prefiksy).

Kryteria akceptacji: 0 brakujących sprite'ów przy starcie menu; menu czytelne w pionie;
każdy zasób ma wpis w manifeście i nazwę zgodną z konwencją.

Weryfikacja: `pwsh tools/generate-placeholder-assets.ps1`, `pwsh tools/content-verify.ps1`.
Zweryfikowano 2026-11-11: build `Alarm112.Windows.csproj` 0 błędów/0 ostrzeżeń; `Alarm112.Game.UI.Tests` 85/85; manifest 99 wpisów; `Assets/Generated/` 101 plików (2 legacy + 99).
Szacunek: 3–5 dni roboczych.

### G2 — Flow menu → runtime w Stride
Cel: przeniesienie flow z WinForms `--fallback` do Stride bez utraty skróty klawiszowych.

Status (2026-11-09): pkt 1–2, bot-fill z pkt 4 oraz pkt 5 (podłączenie runtime `MenuFlowController`/`SceneRouter` w `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs`) zrealizowane i otestowane (79 testów engine-free, build bez błędów); pkt 3 w zakresie modeli engine-free (`ViewportScaleModel`, `ShiftHudModel`, `BottomSheetModel`, `FtueStepSequence` + kontrolery delegujące do modeli) również zrealizowany i otestowany; encje i `UIComponent` w `StrideLocalGame.cs` pozostają jako G3/M3.

Praca:
1. `client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs` (nowy): stany
   `Home` → `CampaignSelect`/`QuickPlay`/`CoopSelect` → `RoleSelection` → `Briefing` →
   `ActiveShift` → `Report`; mapowanie wejść (mysz/dotyk/klawiatura).
2. `client-stride/Alarm112.Game/Scripts/UI/SceneRouter.cs` (nowy): rejestr scen,
   animacje przejść wg `docs/art/26`.
3. Podłączenie istniejących kontrolek: `FtueOnboardingController.cs` (FTUE,
   `docs/ui/56`), `BottomSheetController.cs`, `RoleHudController.cs`, `UIScaleManager.cs`.
   Modele engine-free (`ViewportScaleModel`, `ShiftHudModel`, `BottomSheetModel`, `FtueStepSequence`) są
   gotowe i otestowane; encje i `UIComponent` przechodzą do G3/M3.
4. Wybór roli z bot-fill wg `docs/ui/30`: przy braku gracza w coop AI przejmuje rolę
   (AGENTS.md, zasada 8).
5. `StrideLocalGame.cs`: podłączenie `MenuFlowController` + `SceneRouter` zamiast samej
   sceny testowej; `Program.cs` zachowuje `--fallback` jako ścieżkę awaryjną.

Dokumentacja sterująca: `docs/ui/00`, `docs/ui/20`, `docs/ui/21`, `docs/ui/23`,
`docs/ui/24`, `docs/ui/26`, `docs/ui/27`, `docs/ui/29`, `docs/ui/30`, `docs/ui/31`,
`docs/ui/32`, `docs/ui/33`, `docs/ui/34`, `docs/ui/55`, `docs/ui/56`.

Kryteria akceptacji: pełne przejście Home → Briefing → Aktywna zmiana → Raport bez
`--fallback`; powrót do menu w każdym stanie; bot-fill uruchamia się dla brakującego gracza.

Weryfikacja: `dotnet build client-stride/Alarm112.Stride.sln -c Release`,
`pwsh tools/client-contract-check.ps1`, `pwsh tools/smoke-v27.ps1`.
Uwaga (2026-11-09): `tools/smoke-v27.ps1` nie istnieje w repo — wskaźnik nieaktualny. Pełny
`client-stride/Alarm112.Stride.sln` na tej maszynie kończy się `error MSB6006: java.exe` przy
pakowaniu APK (ograniczenie środowiska, nie regresja kodu). Miernikiem PC jest
`dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` (0 błędów,
0 ostrzeżeń) oraz `dotnet test tests/Alarm112.Game.UI.Tests -c Release` (79/79).
Szacunek: 5–8 dni roboczych.

### G3 — Pętla rozgrywki + HUD
Cel: grywalny pełny dyżur z czytelnym HUDem i rozliczeniem.

Praca:
1. `client-stride/Alarm112.Game/Scripts/UI/LiveRouteRenderer.cs` (nowy) + timer rundy
   (`docs/ui/43`, `docs/art/40`, `docs/art/45`, `docs/art/48`).
2. `client-stride/Alarm112.Game/Scripts/UI/ObjectiveTrackerController.cs` (nowy):
   cele + strumień zdarzeń (`docs/ui/39`, `docs/ui/44`).
3. HUD v2 w `client-stride/Alarm112.Game/Scripts/UI/RoleHudController.cs` i
   `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs` (`docs/ui/49`, `docs/art/52`).
4. Karty decyzyjne/recovery (`docs/ui/50`, `docs/art/49`).
5. Interaktywna mapa: strefy i klikalne incydenty (`docs/ui/40`, `docs/ui/42`, `docs/art/42`).
6. Gałęzie fail/retry/next (`docs/ui/47`, `docs/ui/51`, `docs/ui/53`, `docs/ui/54`,
   `docs/ui/56`; `docs/art/49`, `docs/art/53`, `docs/art/56`).
7. Bramka ukończenia misji, room raportu i punktacja (`docs/ui/35`, `docs/ui/38`,
   `docs/ui/42`, `docs/ui/48`; `docs/art/37`, `docs/art/44`, `docs/art/50`).
8. Rozdział-mapy w runtime (`docs/ui/29`) jako wejście do kolejnej misji.
9. Sesja: `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs` i
   `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs` — spinanie
   rundy, reconnect, AI fallback dla każdej roli.

Kryteria akceptacji: jeden pełny dyżur (start → zdarzenia → decyzje → raport) przechodzi
solo z botami; reconnect w trakcie rundy nie zrywa sesji; porażka prowadzi do retry;
wynik raportu jest spójny z telemetrią serwera.

Weryfikacja: `dotnet test tests/Alarm112.Api.Tests -c Release`,
`pwsh tools/run-local.ps1`, `pwsh tools/boot-local.ps1`, `pwsh tools/verify-running.ps1`.
Szacunek: 8–12 dni roboczych.

### G4 — Audio, polish, continuity
Cel: spójność wizualna i audio-punkty integracji.

Praca:
1. Synchronizacja audio-wizualna menu (`docs/art/34`, `docs/ui/45`, `docs/ui/48`).
2. Continuity menu → runtime → raport (`docs/art/41`, `docs/art/47`, `docs/art/65`).
3. Stuby audio z jawnymi punktami integracji (AGENTS.md, zasada 7):
   `client-stride/Alarm112.Game/Scripts/Audio/AudioStub.cs` + tabela punków w
   `docs/audio/*`.

Kryteria akceptacji: brak „skoków” stylu między menu a runtime'em; każdy stub audio ma
nazwany punkt integracji w dokumentacji.
Szacunek: 3–5 dni roboczych.

## 5. Kamienie milowe

1. M1 (koniec G1): manifest assetów + komplet sprite'ów w `Assets/Generated/` ✅ 2026-11-11 (99 assetów; dest 101 plików = 2 legacy + 99 generowane).
2. M2 (koniec G2): pełny flow menu w Stride na PC ✅ 2026-11-09 — logika + testy (79/79, w tym modele HUD),
   podłączenie runtime w `StrideHudRenderSystem.cs` wraz z letterboxem backbuffera; encje i
   `UIComponent` w `StrideLocalGame.cs` przechodzą do M3
3. M3 (koniec G3): jeden pełny dyżur + raport + retry.
4. M4 (koniec G4): polish/continuity i stuby audio; aktualizacja `docs/ROADMAP.md`
   (Faza 3 „Pełny klient Stride 3D” → status ukończony dla zakresu PC). **ZROBIONE 2026-11-12 (v70, sesja 61):** stuby audio v69 oraz VFX i spojnosc scen v70; `docs/ROADMAP.md:17` NIE odhaczony - zostaje asset pack Stride (`.sda`) i M3 (pelny dyzur sieciowy).

## 6. Ryzyka

- Ryzyko. Renderery Stride nie mają gotowego pipeline'u 2D sprite'ów.
  Mitygacja: warstwa `StrideHudRenderSystem` jako pojedynczy punkt renderowania HUDu;
  w razie blokady zostaje `--fallback` jako certyfikowana ścieżka PC.
- Ryzyko. Konwersja SVG→PNG bywa zależna od braku narzędzi w sandboxie.
  Mitygacja: generator ma tryb `-CopyOnly` kopiujący źródła bez rasteryzacji; assety
  źródłowe trafiają do pakietu bezpośrednio.
- Ryzyko. Duży zakres G3 (mapa + karty + raport) łatwo rozmywa vertical slice.
  Mitygacja: kolejność podzadań 1→9, kryteria akceptacji mierzone jednym przejściem misji.
- Ryzyko. Zmiany UI mogą rozjechać testy kontraktowe klienta.
  Mitygacja: `tools/client-contract-check.ps1` w każdym kroku.
- Ryzyko. 24 ostrzeżenia platformowe w solution Stride utrudniają obserwację regresji.
  Mitygacja: baseline liczby ostrzeżeń w `docs/deployment/STATUS.md`; alarm przy zmianie.

## 7. Testy i kryteria PC

- `dotnet build Alarm112.sln -c Release` — 0 błędów, 0 ostrzeżeń.
- `dotnet build client-stride/Alarm112.Stride.sln -c Release` — na tej maszynie kończy się `error MSB6006: java.exe` przy pakowaniu APK (ograniczenie środowiska, nie regresja kodu).
  Miernikiem PC jest `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Release` (0 błędów, 0 ostrzeżeń).
- `dotnet test tests/Alarm112.Api.Tests -c Release` — 344/344.
- `dotnet test tests/Alarm112.Game.UI.Tests -c Release` — 79/79 (flow menu + modele HUD).
- `dotnet test tests/Alarm112.Api.IntegrationTests -c Release` — 3/3 (kontener PostgreSQL
  `alarm112-it-pg`, port 5433→5432, `ALARM112_TEST_POSTGRES`).
- `pwsh tools/verify.ps1`, `pwsh tools/docker-verify.ps1`, `pwsh tools/content-verify.ps1`,
  `pwsh tools/client-contract-check.ps1`, `pwsh tools/smoke-v27.ps1`.
  Uwaga (2026-11-09): `tools/smoke-v27.ps1` nie istnieje w repo; pozostaje jako punkt do dodania.
- Ręczny test PC: `client-stride/Alarm112.Windows/bin/Release/net10.0-windows7.0/Alarm112.Windows.exe`
  (ścieżka product) oraz `--fallback` jako wariant awaryjny.
- Kryterium UI: wszystkie ekrany mieszczą się w pionie 9:16, cele dotyku ≥ standardu
  z `docs/ui/07`, czcionka skalowana przez `UIScaleManager`.

## 8. Powiązania z dokumentacją

- Nowe dokumenty/rejestracje: ten plan, `docs/CHANGELOG.md` (`[v27]`),
  `docs/deployment/STATUS.md`.
- Do aktualizacji po realizacjach: `docs/ROADMAP.md` (Faza 3), `docs/11_POSTEP_PRAC.md`,
  `docs/FILE_INDEX.md` (nowe pliki klienta), `docs/audio/*` (punkty integracji stubów).
- Reguły pracy (AGENTS.md): dokumentacja przed implementacją; rozdzielone warstwy
  domena/gameplay/UI/backend/sieć/content/liveops; uproszczenia tylko tam, gdzie są
  zapisane jako MVP; brak assetu = stub z oznaczonym punktem integracji; brak gracza
  w coop = AI bot.
- Katalogi `game/`, `play/`, `bots/`, `server/`, `admin-panel/`, `koniec/` są legacy —
  nie są miejscem realizacji tego planu. Klientem właściwym jest `client-stride`;
  `Alarm112.Web` to panel operatora, nie gra.
