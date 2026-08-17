# ADR-002: InMemory fallback dla SessionStore w dev/test

**Status:** Zaakceptowany  
**Data:** 2025-Q1  
**Autor:** Prezes / Główny Architekt

---

## Kontekst

Projekt wymaga persystencji sesji gry. W środowisku produkcyjnym jedyną akceptowalną opcją jest PostgreSQL. Jednak:
- Uruchomienie PostgreSQL wymaga Dockera lub zewnętrznej bazy
- Testy integracyjne powinny działać bez zewnętrznych zależności (CI/CD, lokalne `dotnet test`)
- Dev loop powinien być jak najszybszy

---

## Decyzja

Zaimplementowano dual-mode store przez interfejs `ISessionStore`:
- `InMemorySessionStore` — `ConcurrentDictionary`, bez zależności zewnętrznych, dla dev i testów
- `PostgresSessionStore` — Npgsql, dla staging i produkcji

Selekcja przez konfigurację: jeśli `ConnectionStrings:Main` jest niepusty → PostgreSQL, w przeciwnym razie InMemory.

**Guard produkcyjny (DT-3 fix):** jeśli `ASPNETCORE_ENVIRONMENT=Production` i brak connection string → startup throw `InvalidOperationException`. InMemoryStore w produkcji jest zabronione.

---

## Uzasadnienie

- **DX (Developer Experience):** `dotnet run` bez Dockera działa od razu
- **Test isolation:** Każdy test factory dostaje czysty in-memory store
- **Bezpieczeństwo danych:** Guard w `Program.cs` zapobiega przypadkowemu uruchomieniu InMemory w prod

---

## Konsekwencje

**Pozytywne:**
- Testy integracyjne nie wymagają PostgreSQL — działają w CI bez bazy danych
- Szybki feedback loop dla developera

**Negatywne:**
- `InMemorySessionStore` nie replikuje stanu między węzłami → nie nadaje się do multi-instance bez PostgreSQL
- Ryzyko: developer może nie zauważyć że używa InMemory jeśli zapomni sprawdzić logi startowe (mitigacja: log przy starcie: `"Session store: {StoreType}"`)

---

## Alternatywy odrzucone

- **Tylko PostgreSQL** — odrzucony: zbyt duże friction dla developerów, CI wymaga kontenera
- **SQLite jako dev store** — odrzucony: niezgodny dialekt SQL z PostgreSQL, ryzyko fałszywie pozytywnych testów
