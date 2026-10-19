<!-- generated-by: ops/New-ProjectCompletionPlans.ps1 -->

# Krok 2 — Dokończenie produktu i jakość

## Priorytet projektowy

Najpierw zgodny z AGENTS.md vertical slice (4 role, dyżur, coop i bot), potem auth/reconnect/liveops, bramki platform i staging.

## Prompt wykonawczy

1. Zamknij najpierw blocker: Ponad 200 zmian/pliki nieśledzone, niekompletny klient Stride, otwarte sekrety, auth, TLS i konfiguracja produkcyjna; API na VPS unhealthy.
2. Usuń atrapy i fikcyjne sukcesy z produkcyjnych flow. Niedostępna integracja ma jawny błąd/fallback bez fałszywego wyniku.
3. Dokończ krytyczne ścieżki: onboarding, auth, główna funkcja, zapis/odczyt, błędy, offline/retry, eksport/usunięcie konta, admin i logout.
4. Zweryfikuj UX na mobile/desktop, dostępność WCAG, klawiaturę, focus, kontrast, błędy formularzy, puste/loading states i lokalizacje.
5. Utrzymaj jeden kontrakt API i produkcyjny Base URL; klient nie może ufać danym premium/ownership wyłącznie lokalnie.
6. Dodaj testy regresji dla każdej naprawy, integracyjne z realnymi zależnościami w kontenerach oraz E2E kluczowych flow.
7. Uruchom właściwe bramki i zachowaj pełny log:

- dotnet restore <kanoniczna-solution>
- dotnet build <kanoniczna-solution> --configuration Release --no-restore
- dotnet test <kanoniczna-solution> --configuration Release --no-build
- npm ci
- npm test
- npm run build
- npm audit --audit-level=high
- docker compose -f <compose-produkcyjny> config
- docker compose -f <compose-produkcyjny> build

8. Ponów audit zależności, secret scan, lint, diff-check i build od czystego checkoutu. Skipped test krytyczny jest brakiem dowodu.

## Definition of done

- zero błędów build/lint/diff-check;
- wszystkie testy krytyczne wykonane, bez nieuzasadnionych skipów;
- aktualny README/runbook i brak rozbieżności z zachowaniem runtime;
- commit/tag release candidate, CI dla dokładnego SHA i przechowane artefakty.
