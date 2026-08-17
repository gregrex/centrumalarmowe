# Instrukcja Operacyjna Wdrożenia i Administracji (112 Centrum Alarmowe)

> Oficjalny przewodnik wdrożeniowy na wybrany serwer **SERVER_2 (`51.38.129.135`)**.

---

## 1. Wybrany Serwer Produkcyjny

- **Host SSH**: `ubuntu@51.38.129.135` (`gbcom2.vps.ovh.net`)
- **Katalog Aplikacji**: `/opt/apps/centrum-alarmowe`
- **Katalog Wspólnego Proxy Caddy**: `/opt/infra/caddy`

---

## 2. Podstawowe Komendy Operacyjne

### Pierwsze Wdrożenie (First Deploy)
```bash
ssh ubuntu@51.38.129.135
cd /opt/apps/centrum-alarmowe
sudo ./deploy/ovh/deploy-first.sh
```

### Aktualizacja Wdrożenia (Update Deploy)
```bash
ssh ubuntu@51.38.129.135
cd /opt/apps/centrum-alarmowe
sudo ./deploy/ovh/deploy-update.sh main
```

### Wykonanie Kopia Zapasowej (Backup)
```bash
ssh ubuntu@51.38.129.135
cd /opt/apps/centrum-alarmowe
sudo ./deploy/ovh/backup.sh
```

### Cofnięcie Wdrożenia (Rollback)
```bash
ssh ubuntu@51.38.129.135
cd /opt/apps/centrum-alarmowe
sudo ./deploy/ovh/rollback.sh RELEASE_ID
```

---

## 3. Dostęp Administracyjny i Dostępność

- **Cockpit (Panel Hosta PL)**: Dostępny bezpiecznie przez tunel SSH:
  `ssh -L 9090:127.0.0.1:9090 ubuntu@51.38.129.135` → `https://127.0.0.1:9090`
- **Portainer CE (Panel Kontenerów)**: Dostępny bezpiecznie przez tunel SSH:
  `ssh -L 9443:127.0.0.1:9443 ubuntu@51.38.129.135` → `https://127.0.0.1:9443`
