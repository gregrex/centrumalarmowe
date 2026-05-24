# 13 — Raport: Grafika i Scenariusze

## 1. Warstwa Wizualna (Graphics)
System posiada spójny język projektowy **Dark Operations v26**, oparty na design tokens i wektorowych zasobach SVG.

### 1.1 Design Tokens (`assets/ui/design-tokens.css`)
- **Paleta barw:** Głęboki granat (`#080c12`), alarmowy pomarańcz (`#ff4b1f`), neonowe kolory ról (Operator: niebieski, Dispatcher: bursztynowy, Coordinator: zielony, Crisis: czerwony).
- **Efekty:** System poświaty (**glow**) dla elementów interaktywnych, glassmorphism dla paneli.
- **Typografia:** Wykorzystanie fontów Rajdhani (display) i Inter (body) dla technicznego, precyzyjnego wyglądu.

### 1.2 Assety SVG
- **HUD Backgrounds:** Pełnowymiarowe szablony 1080x1920 dla UI mobilnego.
- **Incident Cards:** Dynamiczne szablony kart zdarzeń z obsługą priorytetów (Low/Medium/High/Critical).
- **Icons:** Biblioteka spójnych ikon technicznych (Map pins, Mission Master, Status indicators).
- **Radar FX:** Animowane komponenty radarowe wbudowane w interfejs webowy (CSS + HTML).

## 2. Scenariusze Gry (Scenarios)
System operuje na osi czasu (**Timeline-based scenarios**), zdefiniowanych w formacie JSON w `data/content/`.

### 2.1 Struktura Scenariusza
Każda misja definiuje:
- `atSeconds`: Czas wystąpienia zdarzenia od startu misji.
- `event`: Typ zdarzenia (spawn incydentu, blokada drogi, akcja wspólna).
- `label`: Czytelna nazwa dla systemu logów i UI.

### 2.2 Dostępne Pakiety Scenariuszy
- **Pierwsze 20 misji:** Podstawowy ciąg progresji (stłuczki, awantury, pożary).
- **Drille Coop:** 12 specjalistycznych treningów dla 4 graczy, skupiających się na konkretnych mechanikach (np. `shared_action.lockdown`).
- **Showcase Master (`mission.showcase.master.json`):** Nowy, flagowy scenariusz "Finał Pucharu" demonstrujący pełną skalę systemu (wiele służb, blokady dróg, ewakuacja).

### 2.3 System AI (BotDirector)
Każdy scenariusz jest w pełni grywalny solo dzięki botom, które:
- Automatycznie dysponują jednostki do incydentów o niskim priorytecie.
- Reagują na prośby o wsparcie ze strony gracza.
- Eskalują incydenty, jeśli gracz nie podejmuje akcji w wymaganym czasie.

## 3. Status Produkcyjny
- [x] Wszystkie JSONy scenariuszy przechodzą walidację (`tools/content-verify.ps1`).
- [x] Zasoby graficzne są zoptymalizowane pod kątem wydajności (SVG).
- [x] System posiada gotowe szablony dla nowych misji.
