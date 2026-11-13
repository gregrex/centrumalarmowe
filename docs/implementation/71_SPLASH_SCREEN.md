# 71. Ekran splasza startowego (v96, K2: splash `docs/REQUIREMENTS_COVERAGE_MATRIX.md:114`)

> Autorytet: splash to prezentacja klienta (branding + tozsamosc builda + status boota). Nie ma autorytetu rozgrywki ani sesji. Model `client-stride/Alarm112.Game/Scripts/UI/SplashScreenModel.cs` jest jedynym zrodlem tresci; render tylko projektuje. Status backendu to wskazowka klienta ze zaznaczonym punktem integracji, nie obietnica serwera.

## Podzial prawdy
- Prezentacja (klient): `SplashScreenModel.cs` = branding (`Title`/`Subtitle`/`Tagline`), tozsamosc builda (`VersionLabel`/`BuildLabel`), etykieta CTA (`CtaLabel`), linie statusu (`Cues()`), etykieta backendu (`BackendModeLabel` + `NoteBackendReachable`).
- Flow (klient): `MenuFlowController.cs` = `MenuOverlay.Splash` + `StartSplash()` + dismiss w `Advance()`; `SplashView` utrzymuje model; Home pozostaje autorytetem ekranu pod splashem.
- Render (klient): `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs` = `DrawSplash()` + branch w `DrawOverlay` + hit `UiScreenLayout.SplashDismissTarget()` (pelny ekran, `UiAction.Advance`).
- Serwer: brak. Splash nie laczy sie z serwerem; `src/**` nietkniety.

## Model splasza (engine-free)
- record `SplashCue(string Label, string Value)`.
- `SplashScreenModel`: stale `Title="112"`, `Subtitle="CENTRUM ALARMOWE"`, `Tagline`, `VersionLabel="0.1.0"`, `BuildLabel="vertical-slice"`, `CtaLabel="DALEJ"`; `BackendModeLabel` domylnie `BACKEND: TRYB LOKALNY`; `NoteBackendReachable(bool)`; `Cues()` = cztery wiersze (WERSJA, BUILD, STATUS, WEJSCIE).
- `VersionLabel` = pojedynczy numer builda klienta. Punkt integracji: zsynchronizowac z `Alarm112.Android/Ads/RewardedAdCoordinator.clientAppVersion`, aby jeden numer byl prawda w calym buildzie.

## Projekcja renderu
- `DrawSplash()`: pelnoekranowe tlo `ColNavy`, akcent `ColRed`, `Title` (`ColRed`) + `Subtitle` (`ColWhite`) + `Tagline` (`ColMuted`); petla po `Cues()` (etykieta `ColMuted` + wartosc `ColCyan`); karta CTA `DALEJ` (`ColPanel` + akcent `ColRed`); footer `BUILD <BuildLabel>` (`ColMuted`).
- `DrawOverlay` wchodzi w `DrawSplash()` i returnuje przy `MenuOverlay.Splash`; overlay FTUE/Settings bez zmian.
- `LoadContent` wywoluje `_flow.StartSplash()` raz po `_router.RequestNavigate(Home)`; nie zmienia domylnego `Overlay = None`, wiec testy flow pozostaja zielone.

## Wejscia i sterowanie
- Klawiatura: Enter/Space = `UiAction.Advance` -> dismiss (branch w `Advance()`); Escape = `UiAction.GoHome` -> `GoHome()` czysci overlay (tez dismiss).
- Dotyk: `SplashDismissTarget()` = pelny ekran -> kazdy tap = `Advance` -> dismiss; cel dodawany OSTATNI (nad Home), wiec tap nie trafia w widgety pod spodem (`UiHitMap`, docs/ui/51).
- WinForms fallback (`client-stride/Alarm112.Windows/Program.cs`) ma wlasny `DemoScreen` i nie rysuje overlay - splasza tam nie ma; punkt integracji, jesli fallback ma go pokazywac.

## Zgodnosc z autorytetem
- Splash nie wymysla danych serwera; status domylnie szczery (`TRYB LOKALNY`). `NoteBackendReachable` to hook pod polaczenie `SessionNetworkClient`, swiadomie niepodlaczony w MVP.
- Home pozostaje autorytetem menu: splash tylko zakrywa, nie zmienia `State`; dismiss = `Overlay = None`.
- Decyzje, gracz i sesja sa calkowicie poza splashem.

## Strażnicy i pomiar
- Strażnicy: `VersionLabel = "0.1.0"`, `BuildLabel = "vertical-slice"`, branding niepusty, domylny status = LOKALNY + toggle POLACZONY, `Cues()` = 4 wiersze z niepustymi Label/Value, wiersz STATUS sledzi toggle.
- Pomiar: `tests/Alarm112.Game.UI.Tests` = 712/712 (baza 705 + siedem faktow `SplashScreenModelTests`); build Windows = 0 bledow / 0 ostrzezen; `src` nietkniety => API 544/544.

## Ograniczenia MVP / punkty integracji
- Brak live-statusu backendu: `NoteBackendReachable` niepodlaczony do `SessionNetworkClient` (punkt integracji).
- Brak autorskiej sceny splasza (logo/VFX/animacja) - code-native fill; art jako punkt integracji (docs/art/23).
- Numer builda nie zsynchronizowany automatycznie z warstwa reklam/telemetrii (punkt integracji `RewardedAdCoordinator`).
- WinForms fallback nie pokazuje splasza (osobny `DemoScreen`).
- Brak testu na fizycznym urzadzeniu (K4).
