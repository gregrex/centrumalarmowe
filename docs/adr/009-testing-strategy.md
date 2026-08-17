# ADR-0009 - Strategia testowania reguł biznesowych

## Status

Accepted

## Kontekst

Projekt ma reguły zależne od stanu sesji, cache i realtime. Same testy endpointów nie wykrywają wszystkich regresji serwisów singletonowych.

## Decyzja

Utrzymujemy trzy poziomy testów:
1. **Unit tests** dla serwisów aplikacyjnych (pozytywne/negatywne/edge/regresja).
2. **Integration tests** dla endpointów i store.
3. **E2E Playwright** dla krytycznych flow API/AdminWeb.

Każda nowa reguła biznesowa wymaga co najmniej jednego testu negatywnego i jednego regresyjnego.

## Alternatywy

1. Tylko integracyjne.
2. Tylko E2E.
3. Tylko unit.

## Konsekwencje

**Plusy:** szybkie wykrywanie regresji i większa odporność zmian.  
**Minusy:** większy koszt utrzymania testów.  
**Ryzyka:** flaky testy asynchroniczne bez izolacji stanu.
