# ADR-0010 - Polityka mapowania DTO i statusów domenowych

## Status

Accepted

## Kontekst

Snapshoty zawierają statusy tekstowe (`pending`, `dispatched`, itp.) pochodzące z różnych źródeł i aliasów. Brak normalizacji prowadzi do niestabilnych reguł i testów.

## Decyzja

Normalizujemy statusy i role w Application (`Normalize*`) przed zastosowaniem reguł biznesowych.  
Endpointy i klient widzą kanoniczne wartości, niezależnie od aliasów wejściowych.

## Alternatywy

1. Brak normalizacji i pełna swoboda stringów.
2. Twarde odrzucanie aliasów bez mapowania.
3. Przeniesienie mapowania do UI.

## Konsekwencje

**Plusy:** stabilny kontrakt runtime i mniej regresji.  
**Minusy:** utrzymanie map aliasów wymaga dyscypliny.  
**Ryzyka:** nowe aliasy bez aktualizacji mapowania będą trafiały do gałęzi domyślnej.
