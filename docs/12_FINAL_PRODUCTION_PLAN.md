# Final Production Plan

## 1. Audyt Startowy (Podsumowanie)
Projekt posiada solidne podstawy (Clean Architecture, xUnit, Minimal API + SignalR), jednak zawiera braki na warstwie infrastruktury, proxy, bezpieczeństwa produkcyjnego i UX. Brakuje:
- Wymuszania autoryzacji w trybie dev/local,
- Automatycznych migracji bazy z poziomu C# (obecnie polegamy na skrypcie shellowym w kontenerze db),
- Kompletnego UI (Dashboard admina/usera to placeholder-heavy HTML),
- Panelu demo użytkownika,
- Odpowiedniego SEO/Landing Page z tekstami,
- Proxy z TLS w `docker-compose.proxy.yml` (brakuje Caddy configa albo jest niekompletny),
- Dodatkowych zabezpieczeń przed atakami (np. XSS, mocniejszy rate limiting, HSTS).

## 2. Plan Realizacji

### Etap 1: Architektura i Backend (Blocker/High)
- Wdrożenie automatycznych migracji SQL w C# przy starcie API (jeśli skonfigurowany PostgreSQL).
- Wzmocnienie Health Checks (DB, Redis) w `OperationalHealth.cs`.
- Uspójnienie autoryzacji dla ról i upewnienie się, że nie ma "wycieków" demo.

### Etap 2: Baza Danych i Dane (Medium)
- Przegląd `db/schema/` oraz `db/seeds/` – seedowanie przy starcie, gdy baza jest pusta.
- Konta demo dla Admina i Usery w systemie (lub poprzez istniejący wstrzyknięty JWT).

### Etap 3: Bezpieczeństwo i DevOps (High)
- Utwardzenie API (dodatkowe nagłówki w `AdminWeb` i `Api`).
- Poprawa `infra/docker-compose.yml` i konfiguracja Caddy (`infra/docker-compose.proxy.yml`) z `Caddyfile`.
- Przygotowanie `infra/.env.production.example`.

### Etap 4: Frontend, UX, Landing Page (Medium)
- Przepisanie `Landing.html` (teksty, sekcje korzyści, CTA).
- Dopracowanie `Dashboard.html` i `UserDashboard.html` z obsługą API, stanami ładowania i spójnym wyglądem.

### Etap 5: Dokumentacja i Jakość (Low ale wymagane)
- Ukończenie instrukcji uruchomienia i wdrożenia w `README.md`.
- Uzupełnienie testów e2e/unit (jeśli dodano nową logikę migracji).

## 3. Priorytety
1. **Blocker**: Migracje i Bootstrap DB w C#.
2. **High**: Proxy HTTPS (Caddy) i utwardzenie security.
3. **Medium**: Landing Page, Dashboard UI, poprawa UX.
4. **Low**: Aktualizacja docsów.
