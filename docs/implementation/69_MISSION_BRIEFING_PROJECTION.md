# 69. Briefing scenariusza jako projekcja autorytetu serwera (v94, K2: briefing)

> Autorytet faktow briefu niesie serwer: `src/Alarm112.Application/Services/MissionFlowService.cs` (`GetMissionBriefingAsync`)
> czyta `data/content/mission-briefing.v1.json` i serwuje `GET /api/mission-briefing/localized/demo` jako
> `MissionBriefingDto`/`LocalizedMissionBriefingDto` (`src/Alarm112.Api/Endpoints/LocalizedContentEndpoints.cs`). Klient Stride
> tylko projektuje pionowy ekran briefu (`docs/ui/33_MISSION_BRIEFING_SCREEN.md`); nie wymysla faktow ani nie tworzy wlasnego
> kanonu briefu. Zamyka to wiersz `docs/REQUIREMENTS_COVERAGE_MATRIX.md:118` (briefing scenariusza), wczesniej `PARTIAL`.

## Podzial prawdy
- Autorytet briefu to serwer: `MissionFlowService.GetMissionBriefingAsync` (content `mission-briefing.v1.json`)
  przez `GET /api/mission-briefing/localized/demo`. Klient nie nadpisuje ani nie wymysla faktow briefu.
- Klient NIE ma jeszcze transportu briefu: `client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs`
  ciagnie tylko round-state i lobby. Do czasu wejscia `GET /api/mission-briefing/localized` klient odswieza brief
  lustrzaniem contentu - to swiadomie zaznaczony punkt integracji (AGENTS.md 7).
- Lustro contentu: `MissionBriefSource.VerticalSlice()` odwzorowuje fakty `mission-briefing.v1.json` (misja
  `mission.01.03`, `high`, `storm_night`/`night`, 14 min, cele, ryzyka, role, jednostki, hotspoty, prelegent).
- Warstwy klienta: model `ScenarioBriefModel.cs`; geometria `client-stride/Alarm112.Game/Scripts/UI/UiScreenLayout.cs`
  (CTA `BriefingStartCard()` `:57`); render `client-stride/Alarm112.Windows/StrideHudRenderSystem.cs`. `src/**` nietkniety.

## Model projekcji (engine-free)
- `client-stride/Alarm112.Game/Scripts/UI/ScenarioBriefModel.cs:23` - record `MissionBriefSource` (mirror `MissionBriefingDto`:
  `MissionId`, `TitleKey`, `Difficulty`, `EstimatedMinutes`, `WeatherPreset`, `TimeOfDay`, `PrimaryObjectives`,
  `SecondaryObjectives`, `RiskTags`, `RecommendedRoles`, `SuggestedUnits`, `SpeakerPortraitId`, `SpeakerLineKey`, `Hotspots`).
- `client-stride/Alarm112.Game/Scripts/UI/ScenarioBriefModel.cs:40` - `VerticalSlice()` = wierny mirror contentu `mission-briefing.v1.json`.
- `client-stride/Alarm112.Game/Scripts/UI/ScenarioBriefModel.cs:62` - `ScenarioBriefModel` z wlasciwosciami sekcji briefu,
  `Load(source)` (`:70`, null zachowuje obecne lustr) i statycznymi mapperami `TitleFor/MapDifficulty/MapWeather/MapTime/MapEstimated/
  ObjectiveLabel/RiskLabel/UnitLabel/HotspotLabel/MapSpeakerLine/RoleChip`.
- Nieznany klucz -> surowy klucz (upper), nigdy pusty; `RoleChip` (`:188`) przez `RoleHudLayout.For(role).Title`
  (aliasy `dispatcher`/`operator` z contentu, normalizacja rol z v92).
- Mapery statyczne mialy prefiks `Map*`, bo nazwy bez prefiksu kolizowaly z wlasciwosciami modelu (CS0102).

## Sekcje ekranu briefu (docs/ui/33)
`DrawBriefing` (`client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:647`) rysuje z `_flow.BriefView`:
- Naglowek: `Title` + `MISJA <MissionId>` + chip `TRUDNOSC` (barwa `ColOrange`, gdy `DifficultyIsHard`).
- Hero: `HeroSummary` (pogoda • czas • szacowany czas).
- CELE GLOWNE (`PrimaryObjectiveLines`) i CELE UBOCZNE (`SecondaryObjectiveLines`, tylko gdy `HasSecondaryObjectives`).
- RYZYKA (`RiskLines` jako chips z wrapem).
- ZESPOL I JEDNOSTKI: chipy `RecommendedRoleChips` + `UnitChips`.
- MAPA: HOTSPOTY (`HotspotLines`, gdy `HotspotsPresent`).
- Rail prelegenta (`HasSpeaker`, tekst `SpeakerLine`; portret = TODO art).
- CTA „START DYZURU" na `BriefingStartCard()` (`client-stride/Alarm112.Game/Scripts/UI/UiScreenLayout.cs:57`); hit-mapa
  `case MenuFlowState.Briefing:` (`:1611`) pozostaje nietknieta. Art tla briefu = TODO (stub).

## Wejscia i sterowanie
- `client-stride/Alarm112.Game/Scripts/UI/MenuFlowController.cs:97` - pole `BriefView` (`ScenarioBriefModel`).
- `OpenBriefing()` laduje `BriefView.Load(MissionBriefSource.VerticalSlice())` (`:345`) i buduje `StatusMessage` z
  `Title`/`DifficultyLabel`/`HeroSummary` (`:346`) zamiast wczesniejszego hardcode.
- `Draw` `case MenuFlowState.Briefing:` (`:425`) wywoluje `DrawBriefing()`.

## Zgodnosc z autorytetem
- `VerticalSlice()` oddaje fakty `mission-briefing.v1.json` (misja `mission.01.03`, `high`, `storm_night`/`night`, 14 min),
  wiec brief nie jest rozjechany z serwerem. Wczesniejszy hardcode („WIECZOR, DWA ZGLOSZENIA") zostal usuniety.

## Strażnicy i pomiar
- `tests/Alarm112.Game.UI.Tests/ScenarioBriefModelTests.cs` (10 faktow): mirror contentu, mapy PL celow/ryzyk/hotspotow/
  jednostek, chipy roli przez `RoleHudLayout`, `HeroSummary`, `MapEstimated(0)` = „CZAS NIEZNANY", `Load(null)` zachowuje
  lustr, `Load(alt)` przeprojekowuje wszystkie sekcje, nieznane klucze -> raw key.
- `tests/Alarm112.Game.UI.Tests/Alarm112.Game.UI.Tests.csproj:78` - wpis `Compile` dla `ScenarioBriefModel.cs`.
- Pomiar: `dotnet test tests/Alarm112.Game.UI.Tests` = 689/689 (baza 679 + 10 faktow), build Windows 0 bledow i 0 ostrzezen;
  `src` nietkniety, baza API 544/544 bez zmian.

## Ograniczenia MVP / punkty integracji
- Brak transportu briefu w drucie: docelowo `GET /api/mission-briefing/localized` i podanie
  `LocalizedMissionBriefingDto` do `ScenarioBriefModel.Load(...)` - punkt integracji (AGENTS.md 7).
- Brak arta tla briefu i portretu prelegenta (`SpeakerPortraitId` = `portrait.commander.helena`, tylko id, bez assetu).
- Brak lokalizacji etykiet briefu (mapery staly jezyk PL) i bez testu na fizycznym urzadzeniu.
- Brief to projekcja autorytetu serwera, nie osobny kanon; `src/**` nietkniety.

