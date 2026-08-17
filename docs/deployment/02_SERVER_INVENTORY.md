# Inwentaryzacja serwerów i wybór VPS

Data audytu: 2026-08-03 UTC. Dostęp SSH z kluczem oraz `sudo -n` potwierdzono dla obu hostów.

| Kryterium | SERVER_1 — 51.254.140.87 | SERVER_2 — 51.38.129.135 |
|---|---:|---:|
| System | Ubuntu 22.04.5 | Ubuntu 22.04.5 |
| CPU / RAM | 6 vCPU / 11 GiB | 6 vCPU / 11 GiB |
| Wolny dysk | ok. 25 GiB | ok. 36 GiB |
| Load average | ok. 2.2 | ok. 0.3–0.4 |
| Docker / Compose | aktywne | aktywne |
| Publiczny Caddy | wspólny Docker | wspólny Docker (`shared-caddy`) |
| Obciążenie projektu | istniejące `alarm112_*` i liczne usługi | istniejąca, niepełna kopia `centrum-alarmowe` oraz inne projekty |

## Decyzja

`SELECTED_SERVER=SERVER_2`. Wyboru dokonano na podstawie większej rezerwy dysku, istotnie niższego obciążenia i istniejącego katalogu projektu. Wybór nie oznacza, że host jest pusty — wspólny Caddy obsługuje inne aplikacje, dlatego wdrożenie ograniczono do własnych kontenerów, własnego wolumenu i pojedynczego fragmentu Caddy. SERVER_1 po audycie pozostał bez zmian.

## Stan bezpieczeństwa

UFW na SERVER_2 dopuszcza 22, 80 i 443. Usługa Cockpit może nasłuchiwać lokalnie na 9090, ale port nie jest dopuszczony przez UFW; dostęp administracyjny powinien odbywać się przez tunel SSH. Nie instalowano dodatkowego proxy, panelu ani nie zmieniano firewalla.
