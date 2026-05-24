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

## 5. Monitoring i Logi
Panel zawiera wbudowany **Live Feed**, który rejestruje:
- Próby połączeń do API.
- Błędy autoryzacji.
- Wyniki automatycznych kontroli zdrowia (Health Checks).
- Zdarzenia systemowe bota (BotDirector).

## 6. Procedury Awaryjne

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

## 7. Specyfikacja Zmiennych Środowiskowych
Pełna lista zmiennych znajduje się w `README.md` oraz `infra/.env.example`. Kluczowe dla admina to sekcja `AdminAuth` oraz `ApiAuth`.
