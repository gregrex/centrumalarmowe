# Plan budowy i porządkowania projektu

## Etap 1 — Analiza projektu
- **Cel:** pełna inwentaryzacja warstw i braków.
- **Pliki do zmiany:** `docs/00_assumptions.md`.
- **Zadania:** przegląd solution, mapa warstw, identyfikacja luk technicznych i testowych.
- **Kryteria ukończenia:** spis warstw + luki + założenia zapisane.
- **Ryzyka:** błędne założenia co do zakresu produkcyjnego klienta UI.
- **Testy do wykonania:** baseline `dotnet build`, `dotnet test`.

## Etap 2 — Spis reguł biznesowych
- **Cel:** ustalić reguły 1:1 do implementacji i testów.
- **Pliki do zmiany:** `docs/business-rules.md`.
- **Zadania:** opisać wejścia, poprawność, edge-case, wyjątki, wpływ danych.
- **Kryteria ukończenia:** komplet reguł dla sesji, dispatch, bot fallback, content, errors.
- **Ryzyka:** reguły opisane zbyt ogólnie bez mapowania na kod.
- **Testy do wykonania:** przegląd pokrycia testami na poziomie reguł.

## Etap 3 — Uporządkowanie modeli
- **Cel:** rozdzielić i opisać typy modeli.
- **Pliki do zmiany:** `docs/models-catalog.md`.
- **Zadania:** katalog Entity/DTO/Request/Response/ViewModel/Enum/ValueObject.
- **Kryteria ukończenia:** każde kluczowe DTO i enum ma opis i ograniczenia.
- **Ryzyka:** mieszanie runtime aggregate z ORM entity.
- **Testy do wykonania:** walidacje DataAnnotations + serializacja DTO.

## Etap 4 — Walidacje i wyjątki
- **Cel:** spójna obsługa błędów i walidacji.
- **Pliki do zmiany:** `src/Alarm112.Api/**`, `src/Alarm112.Application/**`, ADR.
- **Zadania:** ujednolicić błędy walidacji, domenowe i API; usunąć ciche fallbacki.
- **Kryteria ukończenia:** błąd ma przewidywalny kod/komunikat i ślad logowy.
- **Ryzyka:** regresja kontraktu API.
- **Testy do wykonania:** negatywne scenariusze endpointów + testy wyjątków.

## Etap 5 — Testy jednostkowe
- **Cel:** pokryć reguły biznesowe testami unit.
- **Pliki do zmiany:** `tests/Alarm112.Api.Tests/*.cs`.
- **Zadania:** pozytywne/negatywne/edge/regresja dla kluczowych serwisów.
- **Kryteria ukończenia:** każda reguła krytyczna ma co najmniej 1 test.
- **Ryzyka:** niestabilność testów przy singletonach/cache.
- **Testy do wykonania:** `dotnet test tests\Alarm112.Api.Tests\Alarm112.Api.Tests.csproj`.

## Etap 6 — Testy integracyjne
- **Cel:** potwierdzić przepływy end-to-end API + SignalR + storage.
- **Pliki do zmiany:** `tests/Alarm112.Api.Tests/*EndpointTests.cs`, `tests/e2e/tests/api/*.spec.ts`.
- **Zadania:** scenariusze full-flow oraz błędy transportu.
- **Kryteria ukończenia:** kluczowe flow sesji i dispatch przechodzą.
- **Ryzyka:** flaky testy asynchroniczne.
- **Testy do wykonania:** `dotnet test`, Playwright API suite.

## Etap 7 — ADR-y
- **Cel:** utrwalić decyzje techniczne i kompromisy.
- **Pliki do zmiany:** `docs/adr/*.md`, `docs/adr/README.md`.
- **Zadania:** decyzje: warstwy, walidacja, wyjątki, testy, mapowanie DTO, reguły.
- **Kryteria ukończenia:** ADR-y mają status, kontekst, decyzję, alternatywy, konsekwencje.
- **Ryzyka:** rozjazd ADR vs stan faktyczny kodu.
- **Testy do wykonania:** review zgodności ADR z implementacją.

## Etap 8 — Komentarze przy kodzie
- **Cel:** opisać pułapki i wyjątki tam, gdzie kod bywa mylący.
- **Pliki do zmiany:** tylko miejsca o podwyższonym ryzyku błędu.
- **Zadania:** krótkie komentarze business-rule / technical workaround.
- **Kryteria ukończenia:** brak komentarzy oczywistych, tylko istotne pułapki.
- **Ryzyka:** prze-komentowanie lub komentarze nieaktualne.
- **Testy do wykonania:** code review pod kątem czytelności.

## Etap 9 — Refaktoryzacja
- **Cel:** uproszczenie bez zmiany zachowania.
- **Pliki do zmiany:** serwisy i endpointy o duplikacji logiki.
- **Zadania:** ekstrakcja helperów walidacji i mapowania błędów.
- **Kryteria ukończenia:** mniej duplikacji, niezmieniony kontrakt API.
- **Ryzyka:** regresje kontraktowe.
- **Testy do wykonania:** pełna regresja unit+integration.

## Etap 10 — Weryfikacja końcowa
- **Cel:** potwierdzić Definition of Done.
- **Pliki do zmiany:** dokumentacja release/QA jeśli potrzebne.
- **Zadania:** build, testy, smoke, finalna kontrola dokumentów.
- **Kryteria ukończenia:** build green, testy green, dokumentacja i ADR spójne.
- **Ryzyka:** ukryte zależności środowiskowe.
- **Testy do wykonania:** `dotnet build Alarm112.sln`, `dotnet test Alarm112.sln`, skrypty smoke.

## Definition of Done (checklista końcowa)
- [x] Reguły biznesowe są opisane i zmapowane na implementację.
- [x] Modele są uporządkowane i rozdzielone warstwowo.
- [x] Testy obejmują scenariusze pozytywne, negatywne, edge-case i regresję dla kluczowych reguł.
- [x] ADR-y opisują kluczowe decyzje projektowe.
- [x] Obsługa wyjątków jest jawna (bez pustych catch), z logowaniem albo kontrolowaną reakcją.
- [x] Komentarze przy kodzie opisują tylko realne pułapki/wyjątki.
- [x] `dotnet build Alarm112.sln` przechodzi.
- [x] `dotnet test Alarm112.sln --no-build` przechodzi.
