<!-- generated-by: ops/New-ProjectCompletionPlans.ps1 -->

# Krok 1 — Audyt i uporządkowanie repozytorium

## Prompt wykonawczy

1. Przeczytaj źródła prawdy i obowiązujące AGENTS/state/readiness. Najpierw przeczytać AGENTS.md i źródła produktu wskazane w tym pliku.
2. Zapisz branch, SHA, remotes, upstream, status tracked/untracked, stash, tagi i ostatnie CI. Stan planu: branch master, SHA 5fa7f8d, tracked 82, untracked 129.
3. Przejrzyj każdy diff bez cofania go. Podziel na: kod produktu, testy, dokumentacja, generowane artefakty, sekrety, duplikaty i pliki obce.
4. Zweryfikuj .gitignore; usuń z przyszłego śledzenia wyłącznie cache/build, po potwierdzeniu że nie są źródłem. Podejrzane sekrety rotuj, a historię skanuj przed push.
5. Ustal jeden kanoniczny build dla każdej powierzchni i mapę: klient → API → DB/cache/queue/storage → usługi zewnętrzne.
6. Zrób macierz funkcji: działa / częściowo / atrapa / brak / zewnętrznie zablokowane. Punkt startowy: Ponad 200 zmian/pliki nieśledzone, niekompletny klient Stride, otwarte sekrety, auth, TLS i konfiguracja produkcyjna; API na VPS unhealthy.
7. Utwórz małe, odwracalne etapy i nie mieszaj porządkowania z dużą zmianą architektury.
8. Zakończ krokiem git diff --check i raportem ryzyk P0/P1/P2.

## Artefakty

- koniec/AUDYT.md z inventory, diagramem zależności, decyzjami N/D i właścicielami;
- lista plików do zachowania/usunięcia/migracji;
- mapa release commands i docelowych środowisk;
- uzupełniony STATUS.md.
