# Założenia robocze i wynik analizy (v26)

## Zakres analizy
- Solution: `Alarm112.sln` (API, Application, Domain, Infrastructure, Contracts, AdminWeb, tests).
- Warstwy zidentyfikowane:
  - **API**: `src/Alarm112.Api` (Minimal API, middleware, SignalR).
  - **Application**: `src/Alarm112.Application` (serwisy i interfejsy use-case).
  - **Domain**: `src/Alarm112.Domain` (enumy domenowe + dokumentowane stany cyklu sesji).
  - **Infrastructure**: `src/Alarm112.Infrastructure` (store/caching/connection registry).
  - **UI/Web**: `src/Alarm112.AdminWeb` (landing, dashboard gracza, panel admina).
  - **Tests**: `tests/Alarm112.Api.Tests` + `tests/e2e` (xUnit + Playwright).

## Założenia biznesowo-techniczne
1. `Contracts` pozostaje jedyną warstwą DTO między API/Application/UI.
2. Serwisy aplikacyjne pozostają `AddSingleton` i muszą być thread-safe.
3. Reguła idempotencji akcji obowiązuje w granicach sesji, nie globalnie między sesjami.
4. Cooldown jednostki dyspozytora obowiązuje per sesja, nie globalnie.
5. `InMemorySessionStore` i `InMemoryDistributedCacheService` są tylko fallbackiem dev/test.
6. Priorytetem funkcjonalnym jest flow real-time: create session -> action -> SignalR update.

## Luki zidentyfikowane
- Brak jednego centralnego dokumentu reguł biznesowych mapowanych 1:1 na walidacje/testy.
- Brak katalogu modeli z rozróżnieniem: Entity/DTO/Request/Response/ViewModel/Enum/ValueObject.
- Brak kompletu ADR dla: walidacji, wyjątków, strategii testów, mapowania DTO i lokalizacji reguł biznesowych.
- Brak dedykowanych testów jednostkowych dla `DispatchActionService` (był tylko test przez endpointy).

## UI / użyteczność / grywalność — obserwacje
- `AdminWeb` ma czytelny kontrast i segmentację kart (`site.css`, `user-dashboard.css`), ale jest to dashboard operatorski, nie finalny mobilny klient runtime.
- E2E pokrywa podstawy dostępności funkcjonalnej (status API, karty, endpointy), ale nie pokrywa ergonomii mobilnej (np. overflow, touch targets, scenariusze dłuższych tekstów).
- Brak automatycznych testów regresji stricte dla UX grywalności (tempo decyzji, obciążenie poznawcze per rola, czytelność alertów podczas eskalacji).
- `client-stride` ma już warstwę wejścia (`InputManager`), realtime (`SessionHubClient`) i flow showcase (`ShowcaseMissionFlowController`), ale jest to nadal scaffolding wokół API, nie pełny produkcyjny client loop.
- `DispatcherHudController` miesza stare i nowe statusy (`dispatched`, `on_route`) i trzyma część stanu jako surowe stringi — to wymaga później ValueObject/enumizacji.
- `ShowcaseMissionFlowController` działa w trybie pollingu z offline fallback; błędy pobierania HUD nie przerywają sesji, ale są zapisywane jako LastError.
- Z perspektywy grywalności trzeba pilnować krótkich decyzji i jednoznacznych komunikatów HUD; obecny układ sprzyja czytelności, ale nie ma jeszcze twardych automatycznych pomiarów „czas do akcji”.

## Założenia przy brakach danych
- Gdy dokumentacja nie określa precyzyjnego limitu UX, stosujemy zasadę: mobile portrait readability > gęstość informacji.
- Gdy reguła nie określa zasięgu, przyjmujemy zakres `sessionId` (izolacja stanu na sesję) i dokumentujemy to w ADR.
