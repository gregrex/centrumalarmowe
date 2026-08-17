# 77 — Szczegółowa Analiza UI/UX i Backlog Zadań

> Dokument zawiera audyt obecnego stanu interfejsu (Mobile Stride 2D & AdminWeb) oraz szczegółową listę zadań wykonawczych związanych z ulepszeniem UI i UX.

---

## 1. Podsumowanie Stanu Obecnego (UI/UX Status Matrix)

| Obszar | Element | Stan obecny | Do dopracowania / Cel |
|:---|:---|:---|:---|
| **Mobile UX** | Skalowanie & Resolution | ✅ `UIScaleManager` (1080x1920 base, stretch/letterbox) | Przetestowanie na nietypowych proporcjach (np. 19.5:9, 21:9) i zginanych ekranach. |
| **Mobile UX** | Touch Targets | ✅ Minimum 96px w przestrzeni projektowej (≥48dp) | Zapewnienie odstępów minimum 8dp między sąsiednimi przyciskami w dolnym pasku action bar. |
| **Mobile UX** | Role HUDs | 🟡 `RoleHudController` przełącza panele ról | Brak kompletnego układu kart i filtrowania dla Dispatchera i Coordinatora w UI Page. |
| **Mobile UX** | Visual Feedback | 🟡 Statyczny toast alertów | Brak pulsujących neonowych obramowań przy zagrożeniach krytycznych (severity 3). |
| **Mobile UX** | Onboarding / FTUE | ❌ Brak samouczka na żywo | Brak nakładki samouczka (highlight mask) wskazującej pierwsze kroki gracza. |
| **AdminWeb** | Design System | ✅ Dark Operations (`#080c12` base), CSS Tokens | Pełne udostępnienie podglądu zmiennych design-tokens w panelu styleguide. |
| **AdminWeb** | Live Dashboard | ✅ `Dashboard.html` (metryki live API, sesji, incydentów, jednostek) | Brak filtrowania i sortowania tabel na żywo. |
| **AdminWeb** | Auth UI | 🟡 HTTP Basic Auth prompt w przeglądarce | Dedykowana strona `/login` ze stylowym formularzem i tokenami JWT/Session. |
| **AdminWeb** | Dostępność WCAG | 🟡 Podstawowe kontrasty zachowane | Brak etykiet `aria-label` na wszystkich ikonach SVG oraz brak widocznych focus rings (`:focus-visible`). |

---

## 2. Głęboka Analiza Filarów UI/UX

### Filar 1: Ergonomia Mobilna (Portrait Mobile Ergonomics)
1. **Lower Thumb Zone (Strefa Kciuka)**: Wszystkie kluczowe przyciski akcji (Dysponuj, Odwołaj, Zmień Trasę, Priorytet) muszą znajdować się w dolnych 30% ekranu.
2. **Jedna rozwinięta karta naraz**: W widoku mobilnym rozwinięcie karty zdarzenia automatycznie zwija poprzednią otwartą kartę, zapobiegając przysłonięciu mapy.
3. **Hierarchy & Scannability**: Wykorzystanie zredukowanego tekstu – nagłówki o grubości `font-weight: 700`, numery 112 wyraźne, kolory ról natychmiast merytoryczne.

### Filar 2: Dynamiczne Stany Interfejsu (UI States & Visual Feedback)
Każdy ekran i komponent interfejsu (zarówno na telefonie, jak i w AdminWeb) musi jawnie obsługiwać 4 stany:
- **Loading State**: Skeleton screen z subtelnym pulsem.
- **Empty State**: Dedykowana ikona, jasny komunikat przyczyny oraz przycisk akcji (CTA).
- **Error State**: Czerwony akcent (`var(--err)`), ikona ostrzegawcza ⚠️ i guzik "Ponów próbę" (Retry).
- **Success State**: Zielony akcent (`var(--ok)`), micro-animation zatwierdzenia.

### Filar 3: Dostępność i Czytelność (WCAG 2.2 AA)
- **Kontrast kolorów**: Minimum 4.5:1 dla tekstu standardowego i 3:1 dla dużych nagłówków i neonowych akcentów.
- **Wskaźnik ostrości (Focus Visible)**: Wyraźny obrys `2px solid var(--accent)` z offsetem `2px` dla wszystkich elementów interaktywnych uruchamianych klawiaturą.
- **Czytniki ekranu**: Obowiązkowe atrybuty `aria-label`, `aria-expanded`, `aria-live="polite"` dla feedu alertów.

---

## 3. Szczegółowy Backlog Zadań UI/UX

### GRUPA A: Klient Mobilny 2D (Mobile Stride Game HUD & UI)

#### Zadanie A1: Wykonanie dedykowanych paneli ról (Role-Specific HUD Layouts)
- **Rola CallOperator**: Stwórz moduł rozmowy telefonicznej (Call Stack) z wyborem pytań i tagowaniem zgłoszenia (Policja/Straż/Pogotowie) w 2 klinknięcia.
- **Rola Dispatcher**: Stwórz panel jednostek z podziałem na statusy (*Free, EnRoute, OnScene, Returning*) i jednoprocesowym wysyłaniem jednostki do wybranego markeru incydentu.
- **Rola Coordinator**: Stwórz panel zarządzania zasobami międzysłużbowymi i wsparciem odwodów (rezerwy miejskie, śmigłowce LPR, straż miejska).
- **Rola CrisisOfficer**: Stwórz widok eskalacji kryzysowych z wskaźnikiem presji miasta (City Pressure Index) oraz przyciskami decyzji sztabowych.

#### Zadanie A2: System Bottom Sheet & Interactive Cards
- **Opis**: Zaimplementuj komponent przesuwanego z dołu arkusza (Bottom Sheet) z 3 stanami: Collapsed (tylko tytul i severity), Expanded (pełne szczegóły + jednostki), Full (historia zdarzenia).
- **Kryteria akceptacji**: Gładkie przejście animacji, wsparcie dla gestu swipe w dół/górę, nieprzysłanianie górnego paska statusu.

#### Zadanie A3: Visual Feedback & Alert Center
- **Opis**: Dodaj animowane banery alertów krytycznych (pulpit pulsacyjny w przypadku zgłoszeń o najwyższej randze - Severity 3) oraz listę ostatnich zdarzeń (Alert Feed) dostępną po kliknięciu ikony powiadomień.
- **Kryteria akceptacji**: Alerty nie nakładają się na siebie; maksymalnie 3 powiadomienia na raz; auto-dismiss po 5 sek. z opcją przywrócenia z poziomu Alert Center.

#### Zadanie A4: Onboarding & FTUE (First-Time User Experience)
- **Opis**: Dodaj nakładkę pierwszego uruchomienia dla nowych graczy – animowane strzałki, przyciemnienie tła i podświetlenie (spotlight) przycisków: *"Przyjmij zgłoszenie"* -> *"Sklasyfikuj"* -> *"Wyślij jednostkę"*.
- **Kryteria akceptacji**: Gracz może w każdej chwili pominąć samouczek; stan ukończenia samouczka zapisuje się w profilu.

#### Zadanie A5: Bot Takeover & Reconnect Status Banner
- **Opis**: Zbuduj widoczny indykator zastępstwa AI gdy gracz straci połączenie ("BOT AI AKTUALNY — Kliknij aby przejąć").
- **Kryteria akceptacji**: Pasek z neonową obwódką w kolorze roli; przycisk "Przejmij rolę" pozwalający na bezszwowe wejście gracza do trwającej sesji.

---

### GRUPA B: Panel Administracyjny Web (AdminWeb)

#### Zadanie B1: Dedykowany Ekran Logowania AdminWeb
- **Opis**: Zastąp domyślny prompt HTTP Basic Auth dedykowaną stroną logowania w technologii HTML/CSS z obsługą tokenów JWT i ładnym layoutem Dark Ops.
- **Kryteria akceptacji**: Stylowe pole wprowadzania loginu i hasła, obsługa pamięci sesji, walidacja po stronie klienta i serwera.

#### Zadanie B2: Interaktywne Tabele z Paginacją, Sortowaniem i Filtrowaniem
- **Opis**: Rozbuduj widoki sesji, incydentów i logów na dashboardzie AdminWeb o filtrowanie po statusie (Active/Ended), wyszukiwarkę tekstową po ID oraz sortowanie wg czasu.
- **Kryteria akceptacji**: Brak przeładowania całej strony (fetch API); aktualizacja danych live bez gubienia zaznaczonego filtra.

#### Zadanie B3: Wizualny Podgląd i Walidator Content Bundles
- **Opis**: Zbuduj panel w AdminWeb do wgrywania, sprawdzania poprawności JSON i testowania scenariuszy (szablony zdarzeń, jednostki, słowniki).
- **Kryteria akceptacji**: Podświetlanie błędów walidacji w konkretnych liniach pliku JSON; przycisk *"Załaduj do środowiska testowego"*.

#### Zadanie B4: Pełne Dostosowanie Dostępności WCAG 2.2 AA
- **Opis**: Dodaj atrybuty `aria-label` do przycisków ikonicznych w `Dashboard.html`, zadbaj o widoczne kontury nawigacji klawiaturą (`:focus-visible`) oraz przetestuj kontrast kolorów.
- **Kryteria akceptacji**: 100% elementów interaktywnych dostępnych z poziomu klawiatury (Tab, Enter, Space); wynik Lighthouse Accessibility ≥ 95/100.

---

## 4. Harmonogram Wdrożenia UI/UX

1. **Sprint 1 (Priorytet Mobilny - Core Playability)**:
   - Finalizacja układów HUD ról (Zadanie A1) i arkuszy Bottom Sheet (Zadanie A2).
2. **Sprint 2 (Priorytet Feedback & Onboarding)**:
   - Animacje alertów (Zadanie A3) oraz Samouczek FTUE (Zadanie A4).
3. **Sprint 3 (Priorytet AdminWeb & WCAG)**:
   - Dedykowany ekran logowania (Zadanie B1) i ulepszone tabele AdminWeb (Zadanie B2).
   - Audyt i poprawki WCAG 2.2 AA w obydwu aplikacjach (Zadanie B4).
