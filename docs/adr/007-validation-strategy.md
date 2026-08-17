# ADR-0007 - Strategia walidacji wejścia

## Status

Accepted

## Kontekst

Różne endpointy korzystają z DataAnnotations, ale część reguł biznesowych wymaga dodatkowej walidacji kontekstowej (np. zgodność `sessionId` route/body, zależność pól od `ActionType`).

## Decyzja

Stosujemy walidację dwuwarstwową:
1. **DTO-level** (DataAnnotations) dla formatu, wymaganych pól i dopuszczalnych wartości.
2. **Application-level** dla reguł kontekstowych i stanu sesji.

Błędy walidacji zwracamy jako `ValidationProblem`/`422` lub kontrolowany `BadRequest` z kodem domenowym.

## Alternatywy

1. Walidacja wyłącznie w endpointach.
2. Walidacja wyłącznie w serwisach.
3. Walidacja przez zewnętrzny framework bez DataAnnotations.

## Konsekwencje

**Plusy:** szybki fail-fast + pełna kontrola nad regułami biznesowymi.  
**Minusy:** ryzyko duplikacji, jeśli walidacje nie będą współdzielone helperami.  
**Ryzyka:** niespójne kody statusów przy podobnych błędach.
