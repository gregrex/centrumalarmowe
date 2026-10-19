<!-- generated-by: ops/New-ProjectCompletionPlans.ps1 -->

# Krok 4 — Web, AdSense, CMP i SEO

## Prompt wykonawczy

Przeanalizuj layouty, routing, role, plany płatne i istniejące consent flow. AdSense wdrażaj tylko po jawnej decyzji, że ta powierzchnia ma być monetyzowana.

1. Publisher ID traktuj jako konfigurację, nigdy jako sekret; nie wymyślaj slot IDs. Produkcja ma używać zweryfikowanego publishera, development nie wysyła realnego ruchu.
2. Dodaj centralny serwis decyzji: global kill switch, role/typy wyłączone, NoAds/Premium, zakazane trasy, stan CMP i readiness konfiguracji.
3. Dla EOG, UK i Szwajcarii użyj CMP certyfikowanego przez Google, zgodnego z aktualnym TCF. Reklama, storage i skrypt Google nie mogą ruszyć przed rozstrzygnięciem zgody; błąd oznacza fail-closed.
4. Nie pokazuj reklam na logowaniu/rejestracji, checkout, ustawieniach prywatności, stronach prawnych, błędach, treściach wrażliwych ani ekranach dziecięcych.
5. Udostępnij zmianę/wycofanie zgody i natychmiast zatrzymaj następne żądania reklam.
6. Dodaj ads.txt, politykę prywatności/cookies, rejestr dostawców, CSP i test, że skrypt ładuje się tylko raz.
7. Zmierz CLS/LCP i responsywność placementów; brak inventory nie może blokować UI.
8. Testy: gość, użytkownik, premium/no-ads, admin, odmowa, wycofanie, błąd CMP, SPA navigation, regiony i global kill switch.

## Dowód zakończenia

- screenshot/config CMP z produkcyjnej domeny bez sekretów;
- testy automatyczne decyzji reklamowej;
- curl HTTP 200 dla ads.txt, stron prawnych, robots i sitemap;
- brak żądań Google przed zgodą oraz brak reklam dla NoAds.
