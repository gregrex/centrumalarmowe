# Instrukcja Operacyjna Wdrożenia i Administracji (112 Centrum Alarmowe)

> Oficjalny przewodnik wdrożeniowy na wybrany serwer **SERVER_2 (`51.38.129.135`)**.

---

## 1. Wybrany Serwer Produkcyjny

- **Host SSH**: `ubuntu@51.38.129.135` (`gbcom2.vps.ovh.net`)
- **Katalog aktualnej instancji**: `/opt/apps/centrum-alarmowe`
- **Compose produkcyjny**: `/opt/apps/centrum-alarmowe/deploy/ovh/compose.production.yml`
- **Kontenery aktualnej instancji**: `centrum-alarmowe-api`, `centrum-alarmowe-web`,
  `centrum-alarmowe-db`
- **Uwaga**: katalog na VPS nie jest obecnie repozytorium Git; przed aktualizacją trzeba
  dostarczyć zweryfikowaną paczkę/checkout i wykonać backup.

---

## 2. Podstawowe Komendy Operacyjne

### Pierwsze Wdrożenie (First Deploy)
```bash
ssh ubuntu@vps-49d453fc.vps.ovh.net
cd /opt/apps/centrum-alarmowe
# Najpierw przygotuj checkout/paczkę i backup zgodnie z STATUS.md.
```

### Aktualizacja Wdrożenia (Update Deploy)
```bash
ssh ubuntu@vps-49d453fc.vps.ovh.net
cd /opt/apps/centrum-alarmowe
# Aktualizacja dopiero po przygotowaniu zweryfikowanego checkoutu.
```

### Wykonanie Kopia Zapasowej (Backup)
```bash
ssh ubuntu@vps-49d453fc.vps.ovh.net
cd /opt/apps/centrum-alarmowe
bash deploy/ovh/backup.sh
```

Nowe kopie tworzą prywatny katalog `0700` i pliki `0600` (`umask 077`), w tym `.env`, dump bazy i archiwum źródeł. Skrypt zapisuje `SHA256SUMS` dla plików kopii i weryfikuje je po utworzeniu. Weryfikator wymaga wpisów dla `source.tar.gz`, `.env`, `compose-ps.txt` i `database.sql`, a jeśli kopia zawiera fragment Caddy, wymaga również jego sumy. Odrzuca nieznane, powtórzone, niepoprawne i niekompletne wpisy zanim uruchomi `sha256sum --check --strict`. Rollback najpierw sprawdza sumy i integralność gzip archiwum, zanim wykona nowy backup lub zmieni źródła/kontenery. Starsze kopie bez `SHA256SUMS` dostają tylko kontrolę gzip. Te zmiany dotyczą kolejnych uruchomień skryptu; istniejące kopie nie są automatycznie przepisywane.

`deploy-update.sh` wymaga obok paczki sidecara `<nazwa-paczki>.sha256` i sprawdza go w trybie strict przed rozpakowaniem, wykonaniem safety backupu lub zmianą aplikacji. Skrypt sprawdza strukturę paczki i odrzuca `.env`, a dopiero potem robi safety backup i wdraża pliki. Po transferze użyj sidecara opublikowanego przez CI; brak lub niezgodność sumy kończy procedurę bez zmian.

Lokalny `tools/test-backup-verifier.sh` fixture sprawdza kompletny manifest, zmieniony plik, brakujący wpis, duplikat, traversal path oraz zgodność wsteczną kopii bez manifestu.

Fixture runbooka potwierdza, że zmieniony dump po checksumie zatrzymuje rollback przed wywołaniem Dockera i przed kopiowaniem plików aplikacji.

### Cofnięcie Wdrożenia (Rollback)
```bash
ssh ubuntu@vps-49d453fc.vps.ovh.net
cd /opt/apps/centrum-alarmowe
bash deploy/ovh/rollback.sh /home/ubuntu/backups/centrum-alarmowe/<UTC_TIMESTAMP>
```

Aktualizacja przyjmuje zweryfikowaną paczkę źródłową, ponieważ katalog produkcyjny nie jest
repozytorium Git:

```bash
bash deploy/ovh/deploy-update.sh /home/ubuntu/centrum-alarmowe-current.tar.gz
```

Workflow CI po buildzie, testach i walidacji contentu publikuje artifact
`deployment-source-<commit-sha>`. Zawiera on archiwum `centrum-alarmowe-<12-znakowy-sha>.tar.gz`,
sidecar `.sha256`, manifest exact-SHA i listę wpisów archiwum. Builder
`tools/create-deployment-package.sh` wymaga czystego worktree oraz zgodnego manifestu, odczytuje
wykluczenia legacy z `docs/deployment/release-inputs.json`, odrzuca `.env`/klucze i sprawdza
obecność produkcyjnego Compose oraz Dockerfile API/AdminWeb. Przed przekazaniem paczki na host
sprawdź checksumę:

```bash
sha256sum --check centrum-alarmowe-<12-znakowy-sha>.tar.gz.sha256
```

`tools/test-deployment-package.sh` jest fixture testem CI dla clean-manifest, wykluczeń legacy,
checksumy, dirty-worktree rejection i odrzucenia `.env`.
`tools/test-deploy-update.sh` sprawdza odrzucenie brakującego/niezgodnego sidecara przed
backupem i zmianą plików oraz poprawny przebieg wdrożenia i health wait przez mock Docker.

Paczka nie może zawierać `.env` ani innych sekretów środowiskowych. Skrypt odrzuca taką
paczkę przed podmianą plików; produkcyjny `.env` pozostaje na VPS i jest objęty osobnym backupem.

W produkcyjnym `.env` ustaw `ALLOW_ANONYMOUS_DEMO_SESSIONS=false`. API celowo przerywa start
w środowisku Production, gdy ta opcja jest włączona; plik `.env.production.example` i Compose
ustawiają teraz bezpieczne `false` jako wartość domyślną.

---

## 3. Dostęp Administracyjny i Dostępność

- **Cockpit (Panel Hosta PL)**: Dostępny bezpiecznie przez tunel SSH:
  `ssh -L 9090:127.0.0.1:9090 ubuntu@51.38.129.135` → `https://127.0.0.1:9090`
- **Portainer CE (Panel Kontenerów)**: Dostępny bezpiecznie przez tunel SSH:
  `ssh -L 9443:127.0.0.1:9443 ubuntu@51.38.129.135` → `https://127.0.0.1:9443`
