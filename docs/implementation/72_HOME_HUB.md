# 72. Home hub (v97, K2: home hub `docs/REQUIREMENTS_COVERAGE_MATRIX.md:115`)

> Autorytet: home hub to projekcja klienta — uklad ekranu glownego (top-bar, hero, siatka kart, status). Liczby mety (poziom, XP, waluty, sygnaly) naleza do serwera meta/progression (`docs/ui/20`); klient nie tworzy drugiej prawdy, tylko projektuje lustrzane wartosci. `SessionNetworkClient` nie ma transportu mety, wiec w vertical slice wartosci sa wiernym mirror MVP (`HomeMetaSnapshot.VerticalSlice()`), a podlaczenie to punkt integracji.

## Podzial prawdy
- Projekcja (klient): `client-stride/Alarm112.Game/Scripts/UI/HomeHubModel.cs` = `HomeMetaSnapshot` (record mety) + `HomeHubModel` (top-bar `TopBar()`, hero `ContinueCard()`/`QuickPlayCard()`, siatka `CardGrid()`, status `StatusLabel()`/`StatusIsWarning()`/`TransportLabel()`).
- Flow (klient): `MenuFlowController.cs` = `HomeView` (`HomeHubModel`) jako widok home; router i autorytet ekranu `Home` pozostaja nienaruszone.
- Render (klient): `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs` = `DrawHome()` (top-bar + meta `TopBar()`, hero continue/quick, siatka `CardGrid()`, status + `TransportLabel()`).
- Wejscia (klient): hit-ramy `UiScreenLayout.HomeWidgetRow(i)` pozostaja jedyna sciezka sterowania; hero i siatka to prezentacja, NIE podwojony input.
- Serwer: autorytet liczb mety (`docs/ui/20`); `SessionNetworkClient` bez transportu meta = punkt integracji; `src/**` nietkniety.

## Model home hub (engine-free)
- enum `HomeTransport { Offline, Reconnecting, Online }` — szczery stan lacznosci (Offline domyslny w vertical slice).
- record `HomeMetaSnapshot(...)` z fabryka `VerticalSlice()` = lustro MVP (poziom 1, XP/waluty/sygnaly 0, brak aktywnej zmiany, kampania 0/1 odblokowana, coop gotowy, brak nagrody, daily "DYZUR BEZ BLEDOW").
- `HomeHubModel`: `Load(source)` przyjmuje migawke mety (`null` zatrzymuje mirror), `SetTransport(transport)`, `VersionBuildLabel`; `TopBar()` (POZIOM/XP/WALUTY/SYGNALY), `ContinueCard()`/`QuickPlayCard()`, `CardGrid()` (KAMPANIA/COOP/WYZWANIE DNIA/NAGRODY), `StatusLabel()` z priorytetem transport → reward → locked → coop → active → first launch → gotow.

## Projekcja renderu
- `DrawHome()` rysuje top-bar (branding `112` + `CENTRUM ALARMOWE` + cztery meta `TopBar()` w `ColCyan`), intro (`Tagline`, `DYZUR TESTOWY`, podtytul `QuickPlayCard().Subtitle`), status (`StatusLabel()` w `ColOrange` dla ostrzezenia / `ColGreen` dla OK) i `TransportLabel()`.
- Hero: dwie karty (continue akcent `ColGreen`/`ColPanelDim` wg `Available`, quick akcent `ColRed`) z tytul/podtytul/linia dostepnosci.
- Siatka `CardGrid()` 2x2 (`CENTRUM GOTOWOSCI`) z akcentem `ColOrange` dla `Warning` i `ColCyan` dla OK; nizej zachowana lista `WIDZETY` (`HomeWidgetRow`) i stopka `VersionBuildLabel` + hint wejsc.

## Wejscia i sterowanie
- Wejscia pozostaja w hit-ramach `UiScreenLayout.HomeWidgetRow(i)` (continue/quick to widgety menu); render home nie dodaje nowego inputu — hero i siatka sa prezentacja (wzorzec v95/v96: prezentacja vs input disjoint).
- Stan `HomeTransport` ustawia `SetTransport`; w vertical slice zostaje `Offline`, a reconnect/online to punkt integracji.

## Zgodnosc z autorytetem
- Liczby mety nie sa wymyslone przez klienta — `VerticalSlice()` to wierny mirror MVP; wlasciwe wartosci przyjdzie z serwera meta, gdy pojawi sie transport. `Load(null)` nie zeruje mirror (brak drugiej prawdy).
- Decyzja statusu (offline/reconnect jako ostrzezenie) odzwierciedla szczery stan lacznosci, nie optymistyczna deklaracje.
- Autorytet `MenuFlowController`/`Home` i router nietkniety; hero nie podwoja akcji.

## Strażnicy i pomiar
- `tests/Alarm112.Game.UI.Tests/HomeHubModelTests.cs` — 13 faktow: mirror offline+warning, `TopBar()` cztery wiersze, `ContinueCard()` (brak/dostepna z etykieta), `QuickPlayCard()`, `CardGrid()` campaign 0/1 vs locked (warn), coop unavailable (warn), reward pending, priorytet `StatusLabel()` (transport/reward/locked/coop/active), first launch vs returning, `TransportLabel()` trzy stany, `Load(null)` + `VersionBuildLabel`.
- Pomiar: `dotnet test tests/Alarm112.Game.UI.Tests` = 725/725 (baza 712 + 13); `dotnet build client-stride/Alarm112.Windows/Alarm112.Windows.csproj -c Debug` = 0 bledow, 0 ostrzezen; `src/**` nietkniety => API 544/544 bez zmian.

## Ograniczenia MVP / punkty integracji
- Brak zywego stanu party/XP/walut/nagrod — `SessionNetworkClient` nie ma transportu mety; `Load()`/`SetTransport()` = punkt integracji z serwera meta/progression (`docs/ui/20`).
- Brak animacji i arta kart; brak projekcji na `WinForms DemoScreen` (home hub tylko w Stride); `VersionLabel` pozostaje pojedynczym numerem builda (punkt integracji z manifestem/`RewardedAdCoordinator`).
- Brak testu na fizycznym urzadzeniu; MVP to vertical slice (mirror wartosci, nie zywy serwer).
