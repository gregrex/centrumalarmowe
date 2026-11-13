<!-- generated-by: ops/New-ProjectCompletionPlans.ps1 -->

# Start realizacji — centrumalarmowe

Data planu: 2026-09-08

## Stan wejściowy

- Typ: .NET API/admin + Stride Android/Windows
- Werdykt: STOP — niegotowy
- Git: branch master, SHA 5fa7f8d, zmiany śledzone 82, pliki nieśledzone 129
- Najważniejszy blocker: Ponad 200 zmian/pliki nieśledzone, niekompletny klient Stride, otwarte sekrety, auth, TLS i konfiguracja produkcyjna; API na VPS unhealthy.
- Priorytet: Najpierw zgodny z AGENTS.md vertical slice (4 role, dyżur, coop i bot), potem auth/reconnect/liveops, bramki platform i staging.

## Zakres i decyzje platformowe

- Web/AdSense: TAK — po decyzji biznesowej i certyfikowanym CMP
- Android/AdMob/Google Play: TAK — natywna integracja i podpisany AAB
- Windows/Microsoft Store: TAK — preferowany MSIX/MSIXUpload
- VPS: Zachować VPS 1 dla API/admin; przed każdym deployem zdiagnozować unhealthy bez naruszania innych stacków.

## Jak uruchomić pracę

1. Najpierw przeczytać AGENTS.md i źródła produktu wskazane w tym pliku.
2. Przeczytaj PROMPT_DOKONCZENIE_WDROZENIE.md.
3. Wykonuj pliki z katalogu koniec kolejno od 01 do 08.
4. Po każdym kroku uzupełnij koniec/STATUS.md dowodem: komenda, wynik, SHA, artefakt lub URL.
5. Nie oznaczaj GO na podstawie opisu. GO wymaga czystego release SHA, zielonego CI dla tego SHA, wdrożenia/stores odpowiednich do zakresu, backup/restore i smoke produkcji.

## Pierwsza bezpieczna sesja

Uruchom odczytowo: git branch --show-current, git status --short, git diff --check, git remote -v. Nie cofaj lokalnych zmian i nie czyść repo automatycznie. W repo brudnym najpierw zinwentaryzuj właściciela i cel każdego diffu.

Sekretów nie wpisuj do dokumentacji, promptów, historii terminala ani repo. Jawny sekret pocztowy występujący w materiałach historycznych musi zostać zrotowany przed produkcją.
