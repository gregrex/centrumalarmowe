# Baseline istniejących projektów w Caddy

Data: 2026-08-03 UTC. Serwer: `SERVER_2` (`51.38.129.135`).

Przed zmianą i po dodaniu wyłącznie pliku `/opt/infra/caddy/sites/centrum-alarmowe.caddy` wykonano żądania HTTPS do hostów wykrytych w istniejących fragmentach Caddy.

- Hosty, które zwracały `200`, `401`, `404` lub `410`, utrzymały ten sam kod po wdrożeniu.
- Trzy wcześniejsze nazwy bez rekordu DNS nadal nie rozwiązywały się: `api.gbcom.pl`, `app.gbcom.pl`, `constructionleftovers.gbcom.pl`.
- Nie wykryto nowego `502`, `503`, `504`, pętli przekierowań ani błędu walidacji Caddy dla istniejących usług.

Nowe hosty projektu po wdrożeniu: `centrumalarmowe.51.38.129.135.sslip.io` oraz `centrumalarmowe.gbcom.pl` zwracają `200`; API tymczasowe odpowiada `200` na `/health`.
