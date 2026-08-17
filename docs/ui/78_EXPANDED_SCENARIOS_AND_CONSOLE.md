# 78 — Rozbudowa Scenariuszy Kampanii, Konsoli Operacyjnej i Grafiki (v28 Expansion)

> Dokumentacja nowych poziomów kampanii, interaktywnej konsoli operacyjnej 112 Command Shell oraz ulepszeń graficznych i taktycznej mapy 2D.

---

## 1. Rozbudowane Scenariusze i Nowe Poziomy Kampanii (Rozdziały 1–5)

Wdrożono 5 kompletnych rozdziałów kampanii, oferujących zbalansowany wzrost trudności, nowe typy zdarzeń oraz różnorodne modyfikatory środowiskowe.

### Rozdział 1: Śródmieście — Poranny Paraliż
- **Motyw**: `downtown_urban` (Strefa miejska)
- **Misje**:
  - `c1-m1`: *Stłuczka na Rondzie Dmowskiego* (Szybki onboarding, ranga Medium)
  - `c1-m2`: *Pożar w Gastronomii (Pasaż Wiecha)* (Wymaga Straży i Pogotowia, ranga High)
  - `c1-m3`: *Zasłabnięcie na Stacji Metro Centrum* (Eskalacja podziemna, ranga High)

### Rozdział 2: Dzielnica Przemysłowa — Wyciek Chemiczny
- **Motyw**: `industrial_zone` (Strefa przemysłowa / Hazmat)
- **Misje**:
  - `c2-m1`: *Pożar Magazynu Opadów Niebezpiecznych* (Szybkie rozprzestrzenianie)
  - `c2-m2`: *Wyciek Amoniaku w Zakładzie Chłodniczym* (Ewakuacja 2 stref)

### Rozdział 3: Trasa Toruńska — Karambol Masowy
- **Motyw**: `highway_transit` (Węzeł autostradowy)
- **Misje**:
  - `c3-m1`: *Zderzenie 12 Pojazdów na Węźle Głębocka* (Zdarzenie masowe, ranga Critical)
  - `c3-m2`: *Ewakuacja Medyczna LPR na Estakadzie* (Lądowanie śmigłowca, śnieżyca)

### Rozdział 4: Port Czerniakowski — Sztorm i Ewakuacja
- **Motyw**: `waterfront_harbor` (Nabrzeże i rzeka)
- **Misje**:
  - `c4-m1`: *Zalanie Bulwarów & Wywrócenie Łodzi Wycieczkowej* (Wodne jednostki ratunkowe)
  - `c4-m2`: *Awaria Awaryjnego Zasilania w Szpitalu Polowym* (Presja czasu 13 min)

### Rozdział 5: Sztab Kryzysowy — Stołeczny Blackout
- **Motyw**: `metropolitan_crisis` (Całe miasto / Koordynacja Sztabowa)
- **Misje**:
  - `c5-m1`: *Równoległe Awarie w 4 Strefach Miasteczka* (Koszmar / Legenda - 25 minut)

---

## 2. 112 Command Shell — Interaktywna Konsola Operacyjna

Wbudowano interaktywną konsolę runtime w pliku `Dashboard.html` zintegrowaną z `admin.js` i `admin.css`.

### Dostępne Komendy Konsoli:
1. `help`: Wyświetla wykaz komend i podpowiedzi.
2. `list-scenarios`: Pobiera i wyświetla listę wszystkich 5 rozdziałów i poziomów.
3. `trigger-event <incidentId> <zone>`: Bezpośrednie zdalne wyzwolenie zdarzenia w podanej strefie.
4. `spawn-unit <unitType> <status>`: Powołanie nowej jednostki operacyjnej (Ambulans, Gaśniczy, Patrol).
5. `set-city-pressure <1-100>`: Zmiana wskaźnika presji miasta w silniku wyliczania priorytetów.
6. `simulate-bot-drop <role>`: Symulacja rozłączenia gracza i aktywacji bota AI.
7. `clear-logs`: Czyszczenie konsoli z wpisów.

---

## 3. Ulepszenia Graficzne & Taktyczna Mapa 2D

1. **Wsparcie dla Taktycznej Mapy 2D**:
   - Wygenerowano i wdrożono dedykowaną grafikę UI taktycznej mapy 2D (`/images/tactical_city_map.jpg`).
   - Wbudowano animowany laserowy scanner radarowy z podświetleniem neonowych akcentów ról (`#ff4b1f`, `#38bdf8`, `#fb923c`, `#4ade80`).
2. **Dynamiczne Nakładki HUD**:
   - Odznaki statusu ról z efektem szkła (glassmorphism) informujące o liczbie zgłoszeń i gotowości jednostek w czasie rzeczywistym.
