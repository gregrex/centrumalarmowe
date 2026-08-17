# Plan — instrukcja testów ręcznych

## A. Rozpoznanie aplikacji

- **Nazwa dla użytkownika:** `112: Centrum Alarmowe`; potwierdzona w `README.md` oraz `src/Alarm112.AdminWeb/Templates/Landing.html`.
- **Technologia:** .NET 10, ASP.NET Core Minimal API (`src/Alarm112.Api`) i ASP.NET Core Minimal Web (`src/Alarm112.AdminWeb`); klient gry Stride dla Androida, iOS i Windows.
- **Projekt uruchomieniowy strony:** `src/Alarm112.AdminWeb`; szablony HTML są ładowane przez `Program.cs`, a zasoby statyczne są serwowane z `wwwroot`.
- **Routing i publikacja:** jawne endpointy Minimal API, `UseStaticFiles`, Docker Compose oraz Caddy jako reverse proxy. Nie ma fallbacku SPA.
- **Domena:** `centrumalarmowe.gbcom.pl` (potwierdzona przez właściciela projektu); konfiguracja Caddy używa zmiennej `DOMAIN`. Strona będzie używać ścieżki względnej `/instrukcja`.

## B. Wygląd do odwzorowania

Landing page znajduje się w `src/Alarm112.AdminWeb/Templates/Landing.html`; współdzielone tokeny w `wwwroot/css/site.css`. Styl jest ciemnym panelem operatorskim: granatowe tła, pomarańczowy alarmowy akcent (`#e8410c`), błękitne i zielone statusy, zaokrąglone panele, lekkie obramowania i blask tła. Typografia korzysta z `Segoe UI` i systemowych fontów. Desktop używa szerokiej siatki, a mobile składa widoki do jednej kolumny; instrukcja zachowa te tokeny w jednym własnym pliku bez zależności od JavaScriptu.

## C. Funkcje znalezione w projekcie

| Funkcja | Lokalizacja | Dostęp / rola | Stan i test negatywny |
|---|---|---|---|
| Landing, kontakt demo, język | `Alarm112.AdminWeb`, `Landing.html`, `landing.js` | publiczny | kompletny dla demo; puste i niepoprawne pola kontaktu |
| Dashboard gracza | `/app`, `UserDashboard.html` | publiczny demo dashboard | kompletny dla danych API; niedostępne API i dane puste |
| Kampania, briefing, quickplay | `CampaignEndpoints`, `MissionEndpoints`, `QuickPlayEndpoints` | JWT/dev demo | content-driven; brak autoryzacji, błąd API i odświeżenie |
| Sesje, dispatch i SignalR | `SessionEndpoints`, `SessionHub` | 4 role: CallOperator, Dispatcher, OperationsCoordinator, CrisisOfficer | kompletny vertical slice; błędna rola, duplikat CorrelationId, reconnect |
| AI bot fallback | `BotDirector`, `BotTickHostedService` | sesja z brakującą rolą | kompletny dla demo; przejęcie i powrót gracza |
| Panel admina i feature flags | `/admin`, `Dashboard.html`, `FeatureFlagEndpoints` | Basic Auth administratora | demo/beta; brak Basic Auth i nieprawidłowe dane |
| Klienci mobilni | `client-stride/Alarm112.Android`, `.iOS`, `.Windows` | aplikacje Stride | scaffold/runtime; portret, brak sieci, powrót z tła |

Nie znaleziono rejestracji kont końcowych, płatności, subskrypcji, uploadu plików, aparatu/galerii, PWA ani zewnętrznych funkcji generatywnej AI. Instrukcja nie będzie ich przedstawiać jako dostępnych funkcji.

## D. Scenariusze

1. Przygotowanie środowiska i bezpiecznych danych demo.
2. Landing page, nawigacja i formularz kontaktowy.
3. Dashboard gracza i stan niedostępnego backendu.
4. Kampania, briefing i quickplay.
5. Utworzenie sesji, cztery role oraz akcja dispatch z idempotencją.
6. Zastąpienie brakującej roli przez AI bota i reconnect.
7. Panel administratora oraz feature flags.
8. Błędy sieci, odświeżenie i komunikaty.
9. Widok mobilny i klient Android/iOS/Windows.
10. Raportowanie błędu i zakończenie testu.

## E. Implementacja `/instrukcja`

Powstanie `src/Alarm112.AdminWeb/wwwroot/instrukcja/index.html`, zawierający HTML, CSS i treść w jednym pliku. `Program.cs` otrzyma wyłącznie publiczne mapowanie `/instrukcja` i `/instrukcja/`, z `X-Robots-Tag` dla obu wariantów. `UseStaticFiles` obsłuży katalog z końcowym ukośnikiem; endpoint bez ukośnika będzie przekierowywał bez pętli. Plik będzie zawierał `meta robots`, nie zostanie dodany do nawigacji ani sitemap.

Testy: walidacja zawartości pliku, build AdminWeb, test HTTP obu ścieżek, health check i istniejących tras lokalnie/Dockerze.

## F. Ryzyka

- Domena i certyfikowany reverse proxy są środowiskowe — testować za docelowym Caddy.
- Brak pełnego klienta mobilnego ogranicza testy do scaffold/runtime.
- Współdzielony katalog jest brudny; nie należy nadpisywać istniejących zmian.
- Treść instrukcji nie może sugerować nieistniejącej rejestracji, płatności, PWA lub uploadu.
- Brak JavaScriptu oznacza statyczny spis treści i natywne `details`.

## G. Kryteria ukończenia

Gotowe oznacza: istnieje jedna responsywna strona HTML po polsku pod oboma adresami, z metadanymi noindex i nagłówkiem X-Robots-Tag; scenariusze wynikają z kodu; wszystkie dane są fikcyjne; AdminWeb nadal się buduje i publiczne trasy działają.
