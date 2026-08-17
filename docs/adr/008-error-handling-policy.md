# ADR-0008 - Polityka obsługi wyjątków i błędów API

## Status

Accepted

## Kontekst

System działa w trybie real-time i multi-node. Ciche połknięcie wyjątku grozi trudnymi do odtworzenia błędami sesji i utratą diagnostyki.

## Decyzja

Przyjmujemy zasadę:
- brak pustych `catch`,
- każdy `catch` musi mieć uzasadnienie: log + kontrolowana reakcja,
- błędy API mapujemy do `ProblemDetails`/`ValidationProblem`/spójnych DTO wynikowych,
- fallbacki infrastrukturalne (np. cache/store dev) są jawnie logowane.

## Alternatywy

1. Rozproszone ad-hoc `try/catch` bez wspólnej polityki.
2. Rzucanie wyjątków aż do klienta bez mapowania.
3. Agresywny fail-fast bez fallbacków dev/test.

## Konsekwencje

**Plusy:** lepsza obserwowalność i przewidywalny kontrakt błędów.  
**Minusy:** większa dyscyplina implementacyjna i review.  
**Ryzyka:** nadmierna szczegółowość logów bez korelacji.
