# Admin Content Pipeline

## Edytowalne byty
- scenariusze,
- pule zdarzeń,
- role AI,
- jednostki i ich dostępność,
- parametry director,
- profile audio,
- layouty HUD,
- feature flags.

## Pipeline publikacji
Draft -> Validation -> Playtest -> Approved -> Released -> Archived

## Implementacja vertical slice

Workflow scenariuszy jest dostępny przez chronione endpointy API:

- `GET /api/admin/content/scenarios/workflow` — aktywna wersja, wersja robocza, historia i problemy walidacji,
- `POST /api/admin/content/scenarios/drafts` — zapisuje syntaktycznie poprawny JSON jako `Draft` i zwraca wynik walidacji,
- `POST /api/admin/content/scenarios/workflow/{versionId}/transition/{targetState}` — przejścia `Draft -> Validation -> Playtest -> Approved`,
- `POST /api/admin/content/scenarios/workflow/{versionId}/publish` — publikuje wyłącznie poprawną wersję `Approved`,
- `POST /api/admin/content/scenarios/workflow/{versionId}/rollback` — przywraca poprawną wersję `Archived`.

Wersje i audyt są trwałe w PostgreSQL (`content_bundle_versions`, `content_bundle_audit`), a testy używają równoważnego store in-memory. Pierwszy odczyt tworzy wersję bazową z pliku `data/config/scenarios.catalog.json`, jeśli nie istnieje jeszcze `Released`. Aktywny katalog gry zawsze czyta wersję `Released`; niepoprawny Draft nie może zostać opublikowany.

AdminWeb udostępnia edytor JSON w panelu `/admin` oraz proxy tych operacji. Produkcyjny rollout wymaga osobnego backupu i kontroli uprawnień administratora.
