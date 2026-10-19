<!-- generated-by: ops/New-ProjectCompletionPlans.ps1 -->

# Krok 7 — VPS, backup i odtworzenie

## Decyzja infrastrukturalna

Zachować VPS 1 dla API/admin; przed każdym deployem zdiagnozować unhealthy bez naruszania innych stacków.

## Prompt wykonawczy

1. Przed wyborem hosta odczytowo sprawdź uname, uptime, free -h, df -h, Docker/Compose, docker ps, sieci, wolumeny, porty, wspólny Caddy i istniejące katalogi. Zapisz pomiar capacity i 30% buforu.
2. Klientów Android/Windows nie wdrażaj na VPS. Na VPS trafiają tylko landing, Web, API, DB/cache/queue i workery, które tego wymagają.
3. Usługi mają unikalny prefix, restart policy, health/readiness, limity zasobów, log rotation, prywatne sieci i porty tylko przez Caddy lub 127.0.0.1. DB/cache nie są publiczne.
4. Utwórz lokalny, wersjonowany snapshot w E:/backup/centrumalarmowe/<yyyyMMdd-HHmmss>; nie używaj mirror/delete. Kopia obejmuje źródła, .git lub git bundle, konfiguracje niesekretne, dokumentację i manifest SHA-256, a pomija odtwarzalne bin/obj/node_modules/cache.
5. Osobno wykonaj zaszyfrowany backup produkcyjnych env/secret references, baz danych, obiektów, uploadów, wolumenów, compose i wpisu Caddy. Nie umieszczaj sekretów w repo ani zwykłym raporcie.
6. Dla Git utwórz git bundle --all i sprawdź git bundle verify. Dla plików policz Get-FileHash SHA256 i zapisz manifest.
7. Odtwórz snapshot do nowego katalogu testowego, sklonuj bundle, uruchom restore/build. Odtwórz bazę do izolowanej instancji i wykonaj smoke; nie testuj restore przez nadpisanie produkcji.
8. Ustal RPO/RTO, retencję (np. dzienne/tygodniowe/miesięczne), szyfrowanie, ownera i kwartalny test restore.

## Wzorzec lokalnego snapshotu do dopracowania po audycie

- Utwórz katalog: New-Item -ItemType Directory -Path 'E:/backup/centrumalarmowe/<yyyyMMdd-HHmmss>' -Force.
- Utwórz bundle: git -C 'D:/projekty_start/centrumalarmowe' bundle create 'E:/backup/centrumalarmowe/<timestamp>/repo.bundle' --all.
- Skopiuj źródła bez kasowania celu: robocopy 'D:/projekty_start/centrumalarmowe' 'E:/backup/centrumalarmowe/<timestamp>/repo' /E /COPY:DAT /DCOPY:DAT /XJ /R:2 /W:2 /XD bin obj node_modules .venv.
- Zweryfikuj: git bundle verify 'E:/backup/centrumalarmowe/<timestamp>/repo.bundle'.
- Wygeneruj SHA-256 dla plików snapshotu poleceniem Get-ChildItem -File -Recurse i Get-FileHash; manifest zapisz w katalogu snapshotu.

Kody robocopy 0–7 są wynikami niekrytycznymi, 8+ oznacza błąd. Przed uruchomieniem zamień znacznik czasu na konkretną nową wartość i nie używaj /MIR.

## Bramka

STATUS.md może otrzymać PASS wyłącznie po istnieniu E:/backup/centrumalarmowe/<timestamp>, poprawnym checksum/bundle verify oraz udokumentowanym restore rehearsal.
