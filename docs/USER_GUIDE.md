# USER_GUIDE.md — Przewodnik Użytkownika / Demo

## 1. Wstęp
**112: Centrum Alarmowe** to innowacyjna gra mobilna typu co-op, w której gracze wcielają się w role pracowników centrum powiadamiania ratunkowego. System zarządza incydentami w czasie rzeczywistym, wymagając ścisłej współpracy między operatorami, dyspozytorami i koordynatorami.

## 2. Dostęp do Demo
Publiczny interfejs demonstracyjny dostępny jest pod adresem:
- **Landing Page:** `http://localhost:5081/`
- **Dashboard Gracza:** `http://localhost:5081/app`

### 2.1 Dashboard Gracza (`/app`)
To centrum dowodzenia dla demo. Pozwala na:
- Podgląd stanu połączenia z API.
- Przegląd dostępnych kampanii i misji.
- Odczytanie briefingu misji (cele, trudność, rekomendowane role).
- Symulację startu rozgrywki przez system "Quickplay".

## 3. Procesy Biznesowe (Gameplay Flow)

### 3.1 Przyjęcie zgłoszenia (Call Operator)
1. System generuje nowy incydent (np. "Wypadek drogowy").
2. Operator odbiera połączenie, kategoryzuje zdarzenie i określa priorytet.
3. Incydent trafia na tablicę oczekujących.

### 3.2 Dysponowanie jednostek (Dispatcher)
1. Dyspozytor widzi listę oczekujących incydentów na mapie miasta.
2. Wybiera najbliższą dostępną jednostkę (Policja, Straż, Pogotowie).
3. Wysyła jednostkę na miejsce zdarzenia (status `dispatched`).

### 3.3 Zarządzanie operacyjne (Coordinator)
1. Monitoruje czas dotarcia jednostek i statusy wszystkich akcji.
2. W przypadku komplikacji zarządza wsparciem lub eskaluje incydent.
3. Dba o optymalne wykorzystanie zasobów w całym mieście.

### 3.4 Zamknięcie incydentu (Resolution)
1. Po wykonaniu zadania jednostka zgłasza zakończenie działań.
2. System oznacza incydent jako `resolved`.
3. Jednostka wraca do bazy lub staje się dostępna (`available`).

## 4. Rola AI (BotDirector)
Jeśli w sesji brakuje ludzkich graczy na kluczowych stanowiskach, system automatycznie aktywuje **BotDirector**. Boty przejmują obowiązki nieobsadzonych ról, zapewniając ciągłość rozgrywki (np. automatyczne dysponowanie jednostek do niskopriorytetowych zdarzeń).

## 5. Rozwiązywanie problemów
- **Brak połączenia:** Upewnij się, że backend API (`Alarm112.Api`) jest uruchomiony.
- **Brak danych:** Sprawdź, czy baza danych została zmigrowana (system robi to automatycznie przy starcie, jeśli ma dostęp do Postgresa).
- **Wolne działanie:** Sprawdź statusy w panelu admina (`/admin`).
