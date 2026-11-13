# 70. Zaznaczanie pinezek mapy miasta (v95, K2: mapa miasta)

> Autorytet mapy niesie drut: `client-stride/Alarm112.Game/Scripts/Session/GameSessionManager.cs` (`PullRuntimeMapAsync`) laczy
> geometrie `GET /city-map` (`CityMapDto`, wezly i trasy, pobierana raz + retry) z encjami
> `GET /api/v1/playable-runtime-map/demo` (`PlayableRuntimeMapDto`: `Incidents`/`Units`/`Routes`/`CurrentZoneId`). Render nie wymysla
> pozycji ani liczb — piny sklada wylacznie `client-stride/Alarm112.Game/Scripts/UI/RuntimeMapPresentation.cs` (autorytet prezentacji,
> 22 straznikow). Decyzje, cooldowny i wysylke zastepow realizuje serwer (`DispatchActionService`). Zamyka to wiersz
> `docs/REQUIREMENTS_COVERAGE_MATRIX.md:119` (mapa miasta), wczesniej `PARTIAL`.

## Podzial prawdy
- Geometria + encje mapy = drut: `GameSessionManager.PullRuntimeMapAsync` (`GET /city-map` + `GET /api/v1/playable-runtime-map/demo`).
- Prezentacja = klient: `RuntimeMapPresentation` sklada `MapMarkerView` z pinow; render `StrideHudRenderSystem.DrawRuntimeMap` tylko rysuje.
- Zaznaczenie = wskazanie lokalne (podswietlenie + karta + pasek), NIE akcja gry. Autorytet selekcji, cooldownow i wysylki = serwer
  (`DispatchActionService`); `src/**` i `RuntimeMapPresentation` (22 straznikow) pozostaja nietkniete.

## Model MapMarkerSelection (engine-free)
- `client-stride/Alarm112.Game/Scripts/UI/MapMarkerSelection.cs:8` - record `MapSelectionCard(Kind,EntityId,Title,StateLine,BadgeLine,HintLine)`
  (pola zgodne z `docs/ui/12` i `docs/ui/41`).
- `client-stride/Alarm112.Game/Scripts/UI/MapMarkerSelection.cs:21` - `static class MapMarkerSelection` + stale `DefaultTolerance` = 0.06
  (promien trafienia w przestrzeni znormalizowanej 0..1; palec ~300 px).
- `ResolveNearestMarker` (`:27`) - indeks najblizszego pinu w zasiegu tolerancji, -1 gdy zadny; tie-break `distanceSq < best` strict
  (dolny indeks wygrywa przy rownym dystansie); `tolerance < 0` clamp do 0 (tylko exact hit); null/empty -> -1.
- `ResolveMarkerAt` (`:57`) - pin pod dotknieciem lub null; `IsPresent` (`:65`) - czy encja wciaz ma pin (autoczyszczenie).
- `BuildCard` (`:80`) / `BuildCardFor` (`:97`) - etykiety `BadgeLine`/`HintLine` zaleza od `IsCritical` w znaczeniu zaleznym od typu
  (zdarzenie = severity, jednostka = bot-backfill) — dokladnie tak, jak ustawia to `RuntimeMapPresentation.Rebuild` i czyta `MarkerColor`.
- `StatusStrip` (`:112`) - liczy TYLKO istniejace piny, nigdy nie wymysla wartosci; format (dwa spacje):
  `ZGLOSZENIA n  KRYTYCZNE c  ZESPOLY u  BOTY b`.

## Projekcja renderu (DrawRuntimeMap)
- `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:72` - pole `private string? _selectedMapEntity;`.
- `HandlePointerInput` (`:1778`) dostal blok (`:1824`): gdy `_flow.State == ActiveShift`, punkt lezy w `_mapRect` i `_session.RuntimeMap`
  jest dostepny -> normalizuje nx/ny i ustawia `_selectedMapEntity = ResolveMarkerAt(tapMap.Markers, nx, ny)?.EntityId` (`:1829`).
  Blok jest disjoint z hit-ramami — tap wewnatrz mapy nie przejmuj paneli, panel nie traci interakcji.
- `DrawRuntimeMap` (`:545`): w petli pinow highlight zaznaczonego (`:578`, `Fill`okolowy `0.85/0.9/0.95/0.22`); po petli pasek
  `StatusStrip` u gory mapy (`Text` `ColCyan`), autoczyszczenie (`:593`, gdy `!IsPresent` -> null) i karta z `BuildCardFor` (`:598`)
  (Panel `ColPanel` + akcent `ColCyan` + 3 linie: `Title`+`BadgeLine` `ColWhite` / `StateLine` `ColMuted` / `HintLine` `ColOrange`).
- Autoczyszczenie stalego zaznaczenia = edge case `docs/ui/12`; self-healing przy nowej rundzie (encja znika z drutu -> kart znika).

## Wejscia i sterowanie
- Wejscie `docs/ui/12`: „tap marker -> open card" — tap w region mapy rozwiazuje najblizszy pin i otwiera karte zdarzenia/jednostki.
- Wejscie `docs/ui/41`: pasek statusu miasta (`StatusStrip`) stale u gory mapy; liczy wartosci z pinow, nie z osobnego kanonu.
- Region `draw` mapy = `_mapRect` (ustawiana w `DrawRuntimeMap`); decyzje/wysylka pozostaja przez serwer, nie przez karte.

## Zgodnosc z autorytetem
- Model operuje wylacznie na `MapMarkerView` z `RuntimeMapPresentation`; nie zmienia `SetGeometry`/`SetRuntime` ani `PullRuntimeMapAsync`.
- Render podswietla tylko piny istniejace w drucie (autoczyszczenie gdy encja znika); nie tworzy wlasnych encji ani pozycji.

## Strażnicy i pomiar
- `tests/Alarm112.Game.UI.Tests/MapMarkerSelectionTests.cs` (16 faktow): `ResolveNearestMarker` (tie-break dolny indeks, tolerancja,
  tol<0 = exact hit, null/empty -> -1), `ResolveMarkerAt` (pudlo -> null), `IsPresent`, `BuildCard`/`BuildCardFor` dla zdarzenia i
  jednostki (Badge/Hint wg typu i `IsCritical`), `StatusStrip` (liczy tylko piny).
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj:58` - wpis `Compile` dla `MapMarkerSelection.cs` (obok `RuntimeMapPresentation.cs` `:57`).
- Pomiar: `dotnet test tests/Alarm112.Game.UI.Tests` = 705/705 (baza 689 + 16 faktow), build Windows 0 bledow i 0 ostrzezen;
  `src` nietkniety, baza API 544/544 bez zmian; `RuntimeMapPresentationTests` (22) nietkniete.

## Ograniczenia MVP / punkty integracji
- Brak akcji „wybierz jednostke i wyslij” z karty = punkt integracji: karta podpowiada CTA, ale decyzja/wysylka ida do
  `DispatchActionService` (serwer), nie z lokalnej karty (AGENTS.md 7).
- Brak gestu przecigania pinezki (select-only), brak warstw/filtru mapy (pin = incidents + units, bez przelaczania kategorii).
- Brak paska media-tension i pojemnosci zasobow: brak zrodla tych wartosci w drucie `playable-runtime-map` (osobne DTO).
- Brak testu na fizycznym urzadzeniu (projekcja w `_mapRect` nie byla weryfikowana dotykowo na telefonie).
- Zaznaczenie = wskazanie lokalne; `src/**`, `RuntimeMapPresentation` i drut pozostaja autorytetem, nietkniete.

