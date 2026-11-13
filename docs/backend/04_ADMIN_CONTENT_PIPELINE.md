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

## Implementacja workflow CMS

Workflow treści jest udostępniany dla siedmiu encji: `scenarios`, `events`, `actions`, `bots`, `missions`, `mission-runtime` i `mission-script`. Każda encja mapuje się na własny bundle treści:

- `scenarios` -> `data/config/scenarios.catalog.json`,
- `events` -> `data/content/incident-type-catalog.v2.json`,
- `actions` -> `data/content/incident-actions.v1.json`,
- `bots` -> `data/config/bot_profiles.json`,
- `missions` -> `data/content/mission.showcase.master.json`,
- `mission-runtime` -> `data/content/full-mission-runtime.v1.json`,
- `mission-script` -> `data/content/mission-script.01.full.json`.

Rejestr encji wraz z ich bundle'ami zwraca `GET /api/admin/content/bundles`.

Workflow jest dostępny przez chronione endpointy API. Dla scenariuszy ścieżki mają postać `.../scenarios/...`, dla pozostałych encji `.../{entity}/...`:

- `GET /api/admin/content/{entity}/workflow` — aktywna wersja `Released`, wersja robocza, historia i problemy walidacji,
- `POST /api/admin/content/{entity}/drafts` — zapisuje syntaktycznie poprawny JSON jako `Draft` i zwraca wynik walidacji,
- `POST /api/admin/content/{entity}/workflow/{versionId}/transition/{targetState}` — przejścia `Draft -> Validation -> Playtest -> Approved`,
- `POST /api/admin/content/{entity}/workflow/{versionId}/publish` — publikuje wyłącznie poprawną wersję `Approved`,
- `POST /api/admin/content/{entity}/workflow/{versionId}/rollback` — przywraca poprawną wersję `Archived`.

Walidacja payloadu encji opiera się na regułach ze `ContentBundleSchemaRules` (enumy, zakresy, unikalność identyfikatorów), dzięki czemu bramki workflow i widok odczytu katalogu operacji są spójne. Wersje i audyt są trwałe w PostgreSQL (`content_bundle_versions`, `content_bundle_audit`), a testy używają równoważnego store in-memory. Pierwszy odczyt tworzy wersję bazową z pliku źródłowego encji, jeśli nie istnieje jeszcze `Released`. `AdminOperationsCatalogService` zawsze preferuje wersję `Released` nad plikiem z repozytorium; niepoprawny Draft nie może zostać opublikowany. Encja `missions` ma własne reguły (wymagane `difficulty`, co najmniej jedna rola i timeline posortowany rosnąco po `atSeconds`); misje nie wchodzą do katalogu operacji, więc ich wersja `Released` wpływa na odczyt CMS i planowanie w showcase master, ale nie na żywy stan misji. Encje `mission-runtime` i `mission-script` są źródłem runtime misji i mają własne reguły strukturalne: wymagane pola tożsamości i stanu misji, `cityStability` w zakresie 0..100, niepusty zbiór aktywnych incydentów z unikalnymi identyfikatorami, typem, węzłem i priorytetem ze słownika severity, niepusty zbiór dostępnych jednostek z unikalnymi identyfikatorami oraz nieujemnymi czasami dojazdu i gotowości, a także posortowana rosnąco oś czasu z nieujemnymi sekundami. Ich wersja `Released` nadpisuje plik źródłowy w bieżącej sesji.

AdminWeb udostępnia edytor JSON z selektorem encji w panelu `/admin` oraz proxy tych operacji (`/api/admin/bundle-workflow-proxy/{entity}` i `/api/admin/bundle-draft-proxy/{entity}`). Edycja profili botów encji `bots` zmienia wyłącznie odczyt w CMS oraz w katalogu operacji, a edycja misji encji `missions` zmienia wyłącznie odczyt CMS; przeładowanie polityk bota w runtime jest zrobione (R2.4 DONE): `JsonContentBundleLoader` odczytuje wersję `Released` z workflow store zamiast pliku i odświeża cache przy zmianie wersji, a `BotDirector`/`SharedActionCoordinator` nie trzymają już trwałego cache profili; hot-reload misji jest zrobiony (R2.5 DONE): encje `mission-runtime` i `mission-script` są odczytywane przez ten sam release-aware loader, więc publikacja wersji `Released` zmienia stan misji i oś czasu w bieżącej sesji bez restartu hosta, a plik źródłowy pozostaje fallbackiem i źródłem wersji bazowej. Produkcyjny rollout wymaga osobnego backupu i kontroli uprawnień administratora.
