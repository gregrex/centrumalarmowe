# Enums, keys and ids

## Reguły nazewnictwa
- małe litery,
- separator `.` dla domeny,
- brak spacji,
- brak polskich znaków w kluczach,
- nazwy użytkowe tylko przez lokalizację.

## Przykłady
- `hud.alert.critical`
- `mission.tutorial.01`
- `zone.center.market`
- `bot.profile.safe_dispatch`
- `weather.heavy_rain`

## Zakazy
- nie używaj surowych stringów w Stride UI,
- nie duplikuj tych samych statusów w kilku plikach,
- nie mieszaj enumów technicznych i contentowych.

## Geometria miasta versus hotspoty misji (v72)
- Jedynym zrodlem wezlow, wspolrzednych i polaczen jest `data/content/city-map.v1.json` (`cityId = city.nowogrod`, `presetId = map.v1.quickplay`). Kazdy `zoneId` w content runtime musi byc `nodeId` z tego pliku, a `type` strefy bierze sie z `typeId` wezla.
- `data/content/playable-runtime-map.v1.json` jest lustrem `/api/playable-runtime-map/demo`; straznik `tests/Alarm112.Api.Tests/PlayableRuntimeMapContentTests.cs` odrzuca strefe spoza geometrii i rozjazd z payloadem dema.
- `zone.risk` to najwyzszy priorytet incydentu w strefie; brak incydentu w strefie daje `medium`. Priorytety: `low`, `medium`, `high`, `critical`.
- Hotspoty fabularne misji (np. `west_bridge`, `mall_block`, `hospital_corridor`, `stadium_perimeter` w `data/content/mission-briefing.v1.json`, `data/content/full-mission-runtime.v1.json` i `data/content/mission-script.01.full.json:26`) to rejestr narracyjny level designu. Nie wolno ich traktowac jak wezlow geometrii ani mapowac na `city-map.v1.json`.
- Nazwy techniczne (`station.medical.1`, `c1`) ida tylko z geometrii; nazwy uzykowe pokazuje lokalizacja, a nie klucz techniczny.
- Id w plikach nieczytanych przez API (`data/content/route-overlay.v1.json`, `data/content/unit-cooldowns.v1.json`) moga roznic sie od geometrii, dopoki plik jest oznaczony jako fixtura prompt-packu. Runtime sesji bierze incydenty i trasy ze storeu (`src/Alarm112.Api/Endpoints/SessionEndpoints.cs:231,285`).
