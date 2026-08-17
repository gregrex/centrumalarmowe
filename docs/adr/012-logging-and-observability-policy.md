# ADR-0012 - Polityka logowania i obserwowalności

## Status

Accepted

## Kontekst

Projekt działa w modelu real-time (API + SignalR + bot fallback), gdzie incydenty produkcyjne często są trudne do odtworzenia bez spójnych logów i korelacji.

## Decyzja

Przyjmujemy politykę:
- logi strukturalne na granicach API/Application/Infrastructure,
- obowiązkowe logowanie kontrolowanych wyjątków (brak pustych `catch`),
- zachowanie kontekstu: `sessionId`, `role`, `actionType`, `correlationId` gdy dostępne,
- krytyczne punkty (dispatch, bot takeover, storage connectivity) mają logi ostrzegawcze/błędów.

## Alternatywy

1. Logowanie jedynie na poziomie middleware.
2. Logowanie ad-hoc bez standardu pól kontekstowych.
3. Ograniczenie logów tylko do błędów fatalnych.

## Konsekwencje

**Plusy:** szybsza diagnoza, mniej „niewidzialnych” awarii, lepsza analiza regresji.  
**Minusy:** większy wolumen logów.  
**Ryzyka:** nadmiar logów bez retencji/filtracji może zwiększać koszty i utrudniać analizę.
