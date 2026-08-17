# ADR-0006 - Architektura warstwowa i granice modeli

## Status

Accepted

## Kontekst

Projekt łączy backend real-time, panel webowy i content pipeline. Wraz ze wzrostem liczby DTO i serwisów wzrasta ryzyko mieszania modeli domenowych, kontraktów API i modeli storage.

## Decyzja

Utrzymujemy architekturę warstwową:
- `Api` -> `Application` -> `Domain`,
- `Infrastructure` jako adapter persystencji/cache,
- `Contracts` jako jedyny transport danych między warstwami i klientami.

Nie eksportujemy obiektów domenowych poza warstwę Application.

## Alternatywy

1. Feature folders bez wyraźnych warstw.
2. „Anemic domain” z logiką głównie w endpointach.
3. Bezpośrednie mapowanie modeli DB do API.

## Konsekwencje

**Plusy:** mniejsza podatność na regresje kontraktu, łatwiejsze testowanie, lepsza separacja odpowiedzialności.  
**Minusy:** więcej mapowań i plików pośrednich.  
**Ryzyka:** jeśli DTO zaczną przejmować logikę domenową, granice się zatrą.
