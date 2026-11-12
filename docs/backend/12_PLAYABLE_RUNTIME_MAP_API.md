# Playable Runtime Map API

## Endpointy demo
- GET /api/playable-runtime-map/demo
- GET /api/objective-state-machine/demo
- GET /api/dispatcher-loop/demo
- GET /api/city-pressure-runtime/demo
- GET /api/report-progression/demo

## Cel
API ma zwracać komplet demo payloadów potrzebnych do lokalnego prototypu misji w kliencie Stride.

## Zrodlo contentu i straznik (v72)
- `data/content/playable-runtime-map.v1.json` nie jest zrodlem tego endpointu: `/api/playable-runtime-map/demo` buduje payload na geometrii z `data/content/city-map.v1.json` (`src/Alarm112.Application/Services/PlayableRuntimeService.cs:75-111`). Plik contentu jest lustrem dema, uzywanym przez prompt packi i jako dokument przykladowej odpowiedzi.
- Kotwice w pliku musza istniec w geometrii: `zoneId` to `nodeId` z mapy, `type` strefy to `typeId` wezla, a `zone.risk` to najwyzszy priorytet incydentu w strefie.
- Straznik: `tests/Alarm112.Api.Tests/PlayableRuntimeMapContentTests.cs` porownuje plik z geometria i z payloadem endpointu. Zmiana wart_demo w serwisie albo wezla w mapie wymaga aktualizacji pliku contentu, inaczej test failuje.
