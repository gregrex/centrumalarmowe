# 01 — Analiza Repozytorium i Komponentów Projektu

> Dokumentacja Fazy A zgodna ze specyfikacją PROMPT_CODEX_WDROZENIE_JEDEN_Z_DWOCH_VPS.md

---

## 1. Identyfikacja Produktu i Nazewnictwo

- **Marketingowa nazwa produktu**: `112 Centrum Alarmowe`
- **Slug techniczny (PROJECT_SLUG)**: `centrum-alarmowe`
- **Nazwa projektu Compose (COMPOSE_PROJECT_NAME)**: `centrum-alarmowe`
- **Główny język i framework**: C# / .NET 10 (ASP.NET Core Web API, AdminWeb)

---

## 2. Architektura i Wykryte Komponenty

1. **Landing Page (Strona Produktowa / Showcase)**:
   - Moduł Landing.html wbudowany i skonfigurowany w `Alarm112.AdminWeb` (serwowany pod domyślnym adres `centrum-alarmowe.gbcom.pl`).
   - Lekka, responsywna strona prezentacyjna z opisem misji, ról (Call Operator, Dispatcher, Coordinator, Crisis Officer), samouczkiem oraz odnośnikami do aplikacji.

2. **Aplikacja Web (AdminWeb / Player Web Interface)**:
   - Projekt `src/Alarm112.AdminWeb` (.NET 10 ASP.NET Core).
   - Serwuje panele dashboardu operacyjnego, wykaz sesji, walidator kontentu, 112 Command Shell oraz metryki live.

3. **Backend API (`Alarm112.Api`)**:
   - Projekt `src/Alarm112.Api` (.NET 10 ASP.NET Core Web API).
   - Obsługuje logikę biznesową, SignalR SessionHub dla synchronizacji czasu rzeczywistego 4 graczy, boty AI (BotDirector), REST endpoints i autentykację JWT.

4. **Baza Danych i Persystencja (`Alarm112.Infrastructure` / PostgreSQL)**:
   - Obsługa PostgreSQL z automatycznym uruchamianiem migracji DbUp przy starcie serwera.
   - Schemat bazy w `db/schema` (21 migracji SQL).

5. **Klient Mobilny / Silnik 2D**:
   - Projekt `client-stride` (Stride Engine 2D Mobile Portrait).
   - Skrypty UI: `RoleHudController.cs`, `UIScaleManager.cs`, `BottomSheetController.cs`, `FtueOnboardingController.cs`.
   - Adres produkcyjny API dla klienta mobilnego: `https://api.centrum-alarmowe.gbcom.pl`.

---

## 3. Wykaz Wymaganych Sekretów

Wymagane zmienne środowiskowe w produkcyjnym pliku `.env`:
- `Security__Jwt__SigningKey`: Unikalny, min. 64-znakowy losowy klucz szyfrujący JWT.
- `POSTGRES_PASSWORD`: Unikalne, bezpieczne hasło produkcyjne bazy danych PostgreSQL.
- `POSTGRES_USER`: Użytkownik bazy (domyślnie: `alarm112_user`).
- `POSTGRES_DB`: Nazwa bazy danych (domyślnie: `alarm112_db`).
- `AdminAuth__Username`: Nazwa użytkownika konta administracyjnego.
- `AdminAuth__Password`: Hasło administracyjne (min. 12 znaków).

---

## 4. Wynik Lokalnych Testów i Budowania

- **Kompilacja (.NET 10)**: Przebiegła bezbłędnie dla wszystkich 7 projektów solucji `Alarm112.sln`.
- **Testy xUnit (`Alarm112.Api.Tests`)**: **216/216 zaliczonych testów (100% PASS)**.
