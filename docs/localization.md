# Lokalizacja

## Web

Teksty landing page i dashboardu znajdują się w `src/Alarm112.AdminWeb/wwwroot/js/i18n.js`.
Aktualne języki to `pl`, `en`, `de`, `es`, `fr`, `cs`, `uk`; wybór jest zapisywany lokalnie,
a brakujący klucz wraca do języka bazowego. Dodając tekst:

1. dodaj klucz w sekcji polskiej;
2. dodaj odpowiednik w każdym języku albo jawnie zatwierdź fallback;
3. nie wpisuj tekstu użytkownika bezpośrednio w JS/HTML, poza bezpiecznym fallbackiem;
4. sprawdź długość na telefonie i w trybie dużego fontu;
5. uruchom test kluczy i przejdź landing ręcznie.

## Content gry

Scenariusze, role, incydenty i etykiety HUD są content-driven w `data/content` i `data/config`.
Tekst runtime powinien korzystać z kontraktu lokalizacyjnego, nie z przypadkowego stringa w
skrypcie gameplayu.

## Terminologia

| Termin | Znaczenie |
|---|---|
| Dyżur | Jedna rozgrywana sesja operacyjna |
| Zgłoszenie | Informacja o zdarzeniu wymagającym decyzji |
| Jednostka | Zasób wysyłany do obsługi incydentu |
| Bot fallback | Przewidywalne przejęcie nieobsadzonej roli |
| Koordynator | Rola pilnująca obrazu całego dyżuru |

Nie używaj w tekstach dla gracza terminów „endpoint”, „DTO”, „SignalR” ani „pipeline”,
chyba że ekran jest wyraźnie administracyjny lub deweloperski.
