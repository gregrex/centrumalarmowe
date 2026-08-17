# Reguły biznesowe

Poniżej reguły przygotowane do odwzorowania w: walidatorach DTO, metodach domenowych, serwisach aplikacyjnych i testach.

Mapowanie reguła -> kod -> testy: `docs/business-rules-traceability.md`.

---

## BR-SESSION-001 — Spójność `sessionId` route/body
- **Cel biznesowy:** eliminacja błędnych mutacji na nieprawidłowej sesji.
- **Warunki wejściowe:** request mutujący sesję (`/api/sessions/{sessionId}/...`) z body zawierającym `SessionId`.
- **Warunki poprawności:** `body.SessionId == route.sessionId` (dokładne dopasowanie).
- **Przypadki brzegowe:** różnica wielkości liter, puste body, brak pola `SessionId`.
- **Wyjątki:** brak.
- **Wpływ na dane:** brak mutacji przy niespójności.
- **Scenariusz poprawny:** route `abc`, body `abc` -> akcja przetwarzana.
- **Scenariusz błędny:** route `abc`, body `xyz` -> błąd walidacji 400/422.

## BR-SESSION-002 — Idempotencja akcji sesji
- **Cel biznesowy:** bezpieczne retry klienta mobilnego bez duplikacji skutku.
- **Warunki wejściowe:** akcja z `CorrelationId`.
- **Warunki poprawności:** ponowne żądanie z tym samym `CorrelationId` i `sessionId` zwraca wynik `Duplicate=true`.
- **Przypadki brzegowe:** szybkie retry równoległe, wielowęzłowość.
- **Wyjątki:** brak.
- **Wpływ na dane:** snapshot mutowany najwyżej raz.
- **Scenariusz poprawny:** 1. call sukces, 2. call replay bez dodatkowej mutacji.
- **Scenariusz błędny:** drugi call tworzy nową mutację.

## BR-DISPATCH-001 — Akcje dyspozytora dozwolone tylko z katalogu
- **Cel biznesowy:** spójny protokół działań HUD.
- **Warunki wejściowe:** `DispatchActionDto.ActionType`.
- **Warunki poprawności:** `assign|reroute|reinforce|hold`.
- **Przypadki brzegowe:** null/empty/nieznana wartość.
- **Wyjątki:** brak.
- **Wpływ na dane:** brak mutacji dla nieznanej akcji.
- **Scenariusz poprawny:** `assign` -> 200 z wynikiem.
- **Scenariusz błędny:** `fly` -> 422.

## BR-DISPATCH-002 — Cooldown jednostki izolowany per sesja
- **Cel biznesowy:** niezależność równoległych rozgrywek.
- **Warunki wejściowe:** akcja z `UnitId` i `sessionId`.
- **Warunki poprawności:** cooldown liczony kluczem `{sessionId}:{unitId}`.
- **Przypadki brzegowe:** ten sam `unitId` użyty równolegle w dwóch sesjach.
- **Wyjątki:** brak.
- **Wpływ na dane:** blokada tylko w bieżącej sesji.
- **Scenariusz poprawny:** sesja A i B mogą użyć tego samego `UnitId` niezależnie.
- **Scenariusz błędny:** akcja w sesji B zablokowana cooldownem z sesji A.

## BR-DISPATCH-003 — Idempotencja dyspozytora izolowana per sesja
- **Cel biznesowy:** brak kolizji między sesjami przy tym samym `CorrelationId`.
- **Warunki wejściowe:** `DispatchActionDto.CorrelationId`.
- **Warunki poprawności:** replay deduplikowany kluczem `{sessionId}:{correlationId}`.
- **Przypadki brzegowe:** ten sam `CorrelationId` w różnych sesjach.
- **Wyjątki:** brak.
- **Wpływ na dane:** niezależny stan deduplikacji.
- **Scenariusz poprawny:** identyczny `CorrelationId` w dwóch sesjach -> obie akcje akceptowane.
- **Scenariusz błędny:** druga sesja dostaje `Duplicate=true` mimo pierwszego wywołania lokalnego.

## BR-BOT-001 — Bot fallback po disconnect
- **Cel biznesowy:** ciągłość rozgrywki 4-rolowej bez blokady rundy.
- **Warunki wejściowe:** disconnect gracza z rolą.
- **Warunki poprawności:** `HasHuman=false`, `HasBot=true` dla odłączonej roli.
- **Przypadki brzegowe:** sesja nie istnieje, rola nieznana.
- **Wyjątki:** brak.
- **Wpływ na dane:** mutacja slotu roli i log zdarzenia.
- **Scenariusz poprawny:** disconnect Dispatcher -> bot takeover.
- **Scenariusz błędny:** disconnect nie powoduje takeover, rola zostaje pusta.

## BR-BOT-002 — Ochronne okno po reconnect
- **Cel biznesowy:** zapobieganie natychmiastowemu „nadpisaniu” działań gracza przez bota.
- **Warunki wejściowe:** reconnect roli z `occupantId`.
- **Warunki poprawności:** ustawienie protection-window (cache TTL 10s).
- **Przypadki brzegowe:** wielokrotne reconnecty pod rząd.
- **Wyjątki:** brak.
- **Wpływ na dane:** mutacja roli + klucz ochronny.
- **Scenariusz poprawny:** po reconnect bot przez 10s nie ingeruje.
- **Scenariusz błędny:** bot wykonuje akcję natychmiast po reconnect.

## BR-CONTENT-001 — Content-driven zamiast hardcodingu
- **Cel biznesowy:** szybkie liveops i aktualizacja scenariuszy bez rekompilacji klienta.
- **Warunki wejściowe:** ładowanie konfiguracji/ról/botów/misji.
- **Warunki poprawności:** dane pochodzą z `data/**/*.json` przez serwisy loadera.
- **Przypadki brzegowe:** brak pliku, niezgodny schemat JSON.
- **Wyjątki:** błąd walidacji contentu raportowany diagnostycznie.
- **Wpływ na dane:** brak mutacji runtime przy błędzie; zwracany raport walidacji.
- **Scenariusz poprawny:** valid bundle -> endpoint zwraca payload.
- **Scenariusz błędny:** uszkodzony bundle -> endpoint walidacji zwraca issue listę.

## BR-AUDIT-001 — Brak cichego połykania wyjątków
- **Cel biznesowy:** pełna ścieżka diagnostyczna incydentów produkcyjnych.
- **Warunki wejściowe:** wyjątek w middleware/serwisie/store.
- **Warunki poprawności:** wyjątek ma kontrolowaną reakcję: log + czytelny błąd API albo fallback jawnie opisany.
- **Przypadki brzegowe:** niedostępny PostgreSQL/Redis.
- **Wyjątki:** fallback dev/test dopuszczony tylko gdy udokumentowany ADR i log.
- **Wpływ na dane:** brak utraty kontekstu błędu.
- **Scenariusz poprawny:** błąd DB -> log + przewidywalna odpowiedź API.
- **Scenariusz błędny:** pusty catch i „udawane powodzenie”.
