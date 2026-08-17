# ADR-0011 - Lokalizacja reguł biznesowych

## Status

Accepted

## Kontekst

Reguły biznesowe pojawiały się częściowo w endpointach i częściowo w serwisach, co utrudniało mapowanie na testy i dokumentację.

## Decyzja

Reguły biznesowe utrzymujemy w serwisach Application, a endpointy wykonują:
- walidację transportową,
- mapowanie wyniku na HTTP/SignalR.

Dokument źródłowy reguł: `docs/business-rules.md`, mapowany bezpośrednio na testy jednostkowe.

## Alternatywy

1. Logika w endpointach.
2. Logika w DTO.
3. Rozproszona logika bez dokumentu źródłowego.

## Konsekwencje

**Plusy:** lepsza testowalność i jednoznaczna odpowiedzialność warstw.  
**Minusy:** więcej adapterów endpoint <-> service.  
**Ryzyka:** rozjazd dokumentacji, jeśli reguły zmienią się bez aktualizacji `business-rules.md`.
