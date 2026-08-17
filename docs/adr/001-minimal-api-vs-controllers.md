# ADR-001: Minimal API zamiast Controllers

**Status:** Zaakceptowany  
**Data:** 2025-Q1  
**Autor:** Prezes / Główny Architekt

---

## Kontekst

Projekt wymaga API backendowego obsługującego:
- Sesje gry real-time (SignalR WebSocket)
- REST endpointy dla klienta Stride i panelu admina
- Lekką warstwę routingu bez nadmiarowego kodu

Dostępne opcje w ASP.NET Core 10:
1. **MVC Controllers** — tradycyjne, duże, refleksja, atrybuty
2. **Minimal API** — funkcje lambda, niski overhead, kompilowalne route handlers
3. **REPR Pattern** (Request-Endpoint-Response) — hybrydowy

---

## Decyzja

Wybraliśmy **Minimal API** z podziałem na pliki `*Endpoints.cs` jako klasy statyczne z metodą rozszerzającą `Map*Endpoints(this WebApplication app)`.

---

## Uzasadnienie

- **Wydajność:** Minimal API generuje zoptymalizowany kod routingu, niższy overhead niż reflection-based MVC.
- **Czytelność:** Każda grupa endpointów w osobnym pliku → łatwa nawigacja.
- **Testability:** `WebApplicationFactory<ProgramMarker>` działa identycznie dla Minimal API i MVC.
- **Rozmiar projektu:** Projekt jest backendowy bez złożonych widoków — MVC byłby przerostem formy nad treścią.
- **.NET 10 kierunek:** Microsoft rekomenduje Minimal API dla nowych projektów API.

---

## Konsekwencje

**Pozytywne:**
- Mniejszy startup time (~30% szybszy cold start vs MVC na benchmarkach .NET)
- Mniejsza liczba plików — jeden plik = jedna odpowiedzialność

**Negatywne:**
- Brak auto-discovery routów przez atrybuty — każdy endpoint musi być jawnie zarejestrowany w `MapXxxEndpoints()`
- Nowi deweloperzy znający głównie MVC muszą zapoznać się z wzorcem

---

## Alternatywy odrzucone

- **MVC Controllers** — odrzucony ze względu na nadmiarową abstrakcję dla projektu bez widoków Razor
- **gRPC** — odrzucony ze względu na brak wsparcia w Stride bez dodatkowych bibliotek
