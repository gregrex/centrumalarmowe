<!-- PORTFOLIO-AUDIT-START -->
# centrumalarmowe — pełny opis

Przegląd: 2026-11-15. Klasyfikacja: **gra edukacyjna / aplikacja**.

## Przeznaczenie i odbiorcy

112: Centrum Alarmowe — mobilna gra 2D coop o dyspozytorni, cztery role i boty; nie jest operacyjnym systemem służb ratowniczych.

Odbiorcy: Służby ratownicze, ośrodki szkoleniowe 112

## Stan i ocena

**45% — szacunek ukończenia zakresu docelowego, z niepewnością około ±15 punktów procentowych (dla koncepcji i archiwów ±25).**

Stare opisy 3D i certyfikowanej platformy szkoleniowej nie odpowiadają aktualnemu zakresowi 2D.

Manifesty i przykładowe źródła wskazano poniżej; wersje narzędzi należy przypiąć według aktywnego projektu.

Ocena obejmuje drogę od obecnego materiału do wersji użytecznej dla odbiorcy końcowego. Obecność kodu, APK, modeli, deklaracji README lub dawnych raportów testowych nie oznacza odbioru produkcyjnego. W tym audycie nie uruchamiano aplikacji, instalatorów, treningów ani wdrożeń. Przegląd dotyczy struktury i wybranych materiałów, nie każdej linii kodu.

## Materiały stanowiące podstawę przeglądu

- [AGENTS.md](<AGENTS.md>)
- [README.md](<README.md>)
- [client-stride/README.md](<client-stride/README.md>)
- [docker_dev/README.md](<docker_dev/README.md>)
- [client-stride/Alarm112.Web/README.md](<client-stride/Alarm112.Web/README.md>)
- [docs/adr/README.md](<docs/adr/README.md>)
- [Alarm112.sln](<Alarm112.sln>)
- [client-stride/Alarm112.Stride.sln](<client-stride/Alarm112.Stride.sln>)
- [docker_dev/Dockerfile](<docker_dev/Dockerfile>)
- [infra/docker-compose.yml](<infra/docker-compose.yml>)
- [tools/package.json](<tools/package.json>)
- [client-stride/Alarm112.Android/MainActivity.cs](<client-stride/Alarm112.Android/MainActivity.cs>)
- [client-stride/Alarm112.iOS/AppDelegate.cs](<client-stride/Alarm112.iOS/AppDelegate.cs>)
- [client-stride/Alarm112.Web/AlarmApiClient.cs](<client-stride/Alarm112.Web/AlarmApiClient.cs>)
- [client-stride/Alarm112.Web/PlayerAuthClient.cs](<client-stride/Alarm112.Web/PlayerAuthClient.cs>)
- [client-stride/Alarm112.Web/PlayerAuthMessageHandler.cs](<client-stride/Alarm112.Web/PlayerAuthMessageHandler.cs>)

## Weryfikacja i granice dowodów

Znalezione przykładowe pliki związane z testami (nie potwierdza to ich wyniku):

- [src/Alarm112.Contracts/GooglePlayInternalTestingDto.cs](<src/Alarm112.Contracts/GooglePlayInternalTestingDto.cs>)
- [src/Alarm112.Contracts/InternalTestBuildStepDto.cs](<src/Alarm112.Contracts/InternalTestBuildStepDto.cs>)
- [src/Alarm112.Contracts/InternalTestPackDto.cs](<src/Alarm112.Contracts/InternalTestPackDto.cs>)

Plan dojścia do wydania: [plandokonczenia.md](plandokonczenia.md). Zasoby do potwierdzenia: [braki.md](braki.md).
<!-- PORTFOLIO-AUDIT-END -->
