# Materiały Google Play

## Obowiązkowe / zalecane pliki

Materiały muszą przedstawiać aktualny build Androida. Makiety i assety prompt-pack z `data/art/` nie są automatycznie materiałami do uploadu.

| Plik docelowy | Typ i rozmiar | Status |
|---|---|---|
| `app-icon-512.png` | PNG 32-bit z alfa, 512×512, ≤1 MB | TODO — obecny `ic_launcher.xml` to stub |
| `feature-graphic-1024x500.png` | JPEG lub 24-bit PNG bez alfa, 1024×500 | TODO |
| `phone-01-duty.png` | PNG/JPEG, pion, aktualny ekran startu dyżuru | TODO |
| `phone-02-incident-queue.png` | PNG/JPEG, kolejka incydentów | TODO |
| `phone-03-tactical-map.png` | PNG/JPEG, mapa i wybrany alarm | TODO |
| `phone-04-team-dispatch.png` | PNG/JPEG, jednostki i współpraca | TODO |
| `promo-video-url.txt` | URL YouTube, opcjonalnie | TODO |

Google Play wymaga minimum dwóch screenshotów łącznie w obsługiwanych typach urządzeń. Dla tej aplikacji przygotuj cztery screenshoty telefonu z jednego aktualnego vertical slice, aby listing był czytelny i spójny.

## Zasady kompozycji

- Nie używaj logo Google Play ani badge’y sklepów.
- Nie pokazuj cen, promocji, rankingów, nagród ani tekstu „nr 1”.
- Nie używaj nieposiadanych znaków towarowych ani realnych emblematów służb.
- Nie pokazuj graficznej przemocy; interfejs ma komunikować fikcyjną symulację.
- Feature graphic powinien utrzymywać tytuł i główny motyw w centralnym safe area, z tłem odsuniętym do krawędzi.
- Screenshoty mają pokazywać prawdziwy ekran aplikacji, bez nieistniejących funkcji.
- Każdy asset otrzymuje alt text do 140 znaków, np. `Fikcyjna mapa miasta z kolejką zgłoszeń i jednostkami ratunkowymi.`

## Capture plan

1. Uruchom Release AAB na AVD Google Play API 36.1 lub fizycznym telefonie.
2. Wyczyść dane aplikacji i rozpocznij demo.
3. Zapisz ekrany: start, kolejka, mapa, wysłanie jednostki.
4. Usuń dane debugowe, adresy prywatne, tokeny i logi.
5. Sprawdź, czy każdy screenshot pokazuje aktualną wersję i nie ma poziomego overflow.
6. Zapisz finalne pliki w tym katalogu lub w zarządzanym repo assetów, a następnie dodaj je w Play Console Asset Library.
