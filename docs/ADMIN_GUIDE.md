# ADMIN_GUIDE.md — Przewodnik Administratora

## 1. Wstęp
Panel Administratora (**AdminWeb**) służy do monitorowania stanu technicznego systemu, zarządzania danymi referencyjnymi (content pipeline) oraz wglądu w aktywne sesje rozgrywki.

## 2. Dostęp i Bezpieczeństwo
Panel dostępny jest pod adresem: `http://localhost:5081/admin`
- **Uwierzytelnienie:** Basic Auth (login/hasło).
- **Konfiguracja:** Wartości `ADMIN_USERNAME` i `ADMIN_PASSWORD` w pliku `.env`.
- **Zalecenie:** W środowisku produkcyjnym wymagane jest hasło o długości minimum 12 znaków.

## 3. Dashboard Operacyjny
Główny widok dostarcza kluczowych metryk w czasie rzeczywistym:
- **Status API:** Informacja o dostępności backendu i wersji oprogramowania.
- **Sesje aktywne:** Liczba aktualnie trwających rozgrywek w systemie.
- **Walidacja Contentu:** Status poprawności plików JSON z danymi gry.
- **Incydenty & Jednostki:** Agregowane dane o obciążeniu operacyjnym systemu.
- **Statystyki systemowe:** Obciążenie CPU, RAM oraz opóźnienia (p95).

## 4. Zarządzanie Contentem (Data Pipeline)
System bazuje na plikach JSON znajdujących się w folderze `data/`.
1. **Walidacja:** Użyj przycisku "Waliduj" w panelu, aby sprawdzić, czy wszystkie pliki są zgodne ze schematem.
2. **Aktualizacja:** Po zmianie plików JSON nie jest wymagany restart API (system używa output cache, który wygasa po max 5 minutach).
3. **Reference Data:** Podgląd surowych danych przesyłanych do klientów mobilnych.
4. **CMS scenariuszy:** karta „CMS scenariuszy” pozwala wczytać aktywny JSON, zapisać Draft,
   przeprowadzić wersję przez `Validation`, `Playtest`, `Approved`, opublikować ją jako
   `Released` albo wykonać rollback po ID wersji archiwalnej. Backend odrzuca niepoprawny
   JSON na bramkach i zapisuje historię wersji oraz audyt w PostgreSQL.
   Podgląd katalogu pozostaje dostępny przez `GET /api/admin/scenarios-proxy`, a stan workflow
   przez `GET /api/admin/scenario-workflow-proxy`.
5. **Katalog operacyjny:** `GET /api/admin/operations-catalog-proxy` pokazuje zweryfikowane
   typy zdarzeń, akcje, role i profile botów. Edycja polityk i publikacja bundle pozostają poza zakresem.
6. **Telemetry runtime:** `GET /api/admin/telemetry-runtime-proxy` pokazuje bieżące agregaty
   snapshotów sesji. Dane są ograniczone do próby maksymalnie 200 sesji; nie jest to historyczne BI.
7. **Telemetria historyczna:** karta „Telemetria i LiveOps” oraz
   `GET /api/admin/telemetry-dashboard-proxy` pokazują trwałe zdarzenia z ostatnich 24 godzin,
   agregaty sukcesów/błędów, ekrany i ostatnie wpisy. Zdarzenia bez zgody użytkownika są odrzucane.
8. **Feedback LiveOps:** w tej samej karcie można zapisać wpis dla builda. API
   `GET/POST /api/admin/liveops-feedback-proxy` oraz `PUT /api/admin/liveops-feedback-proxy/{id}`
   obsługuje kolejkę z priorytetem `P0–P3`, właścicielem, rekomendacją i statusem review.

Operacje CMS proxy wymagają Basic Auth i przekazują token serwerowy do API. Nie edytują pliku
źródłowego w `data/`; publikowana wersja jest przechowywana jako bundle w bazie.

## 5. Operacje sesji i botów

Proxy `GET /api/admin/sessions-proxy?page=1&pageSize=50&state=Active` pokazuje stronicowaną
listę aktywnych sesji i pozwala filtrować ją po stanie. Proxy
`POST /api/admin/session-end-proxy/{sessionId}` kończy sesję przejściem do `Summary` oraz
wysyła zmianę stanu do klientów SignalR.

Przycisk „Roster” przy sesji rozwija aktywnych członków z rolą i oznaczeniem właściciela.
Proxy `GET /api/admin/session-roster-proxy/{sessionId}` wymaga Basic Auth panelu; AdminWeb
używa wewnętrznego JWT z rolą `Admin`, a API nie udostępnia odwołanych członków ani zaproszeń.

Proxy `POST /api/admin/bot-takeover-proxy?role=Dispatcher&sessionId=<id>` przekazuje wybraną
rolę botowi przez backend, przełącza sesję do `Recovery` i zapisuje zdarzenie w aktywności bota.
Wszystkie operacje wymagają Basic Auth. Administracyjne wywołania API wymagają
`ApiAuth__Role=Admin` (wartość domyślna); AdminWeb przerywa start, jeśli ustawiono inną rolę.

## 6. Monitoring i Logi
Panel zawiera wbudowany **Live Feed**, który rejestruje:
- Próby połączeń do API.
- Błędy autoryzacji.
- Wyniki automatycznych kontroli zdrowia (Health Checks).
- Zdarzenia systemowe bota (BotDirector).

## 7. Procedury Awaryjne

### 6.1 Restart Systemu
W przypadku krytycznych błędów bazy danych lub braku spójności:
```powershell
docker compose -f infra/docker-compose.yml restart api
```

### 6.2 Manualne Migracje
Jeśli automatyczne migracje nie zostały wykonane:
```powershell
.\tools\run-migrations.ps1
```

### 6.3 Czyszczenie Cache
API używa mechanizmu `OutputCache`. Aby wymusić odświeżenie danych bez restartu, należy poczekać 5 minut lub zrestartować usługę API.

## 8. Specyfikacja Zmiennych Środowiskowych
Pełna lista zmiennych znajduje się w `README.md` oraz `infra/.env.example`. Kluczowe dla admina to sekcja `AdminAuth` oraz `ApiAuth`.
