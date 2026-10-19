# centrumalarmowe — docker_dev

Własny kontener developerski projektu. Uruchom z tego katalogu: docker compose build; docker compose up -d; docker compose exec dev bash.
Codex i Copilot uwierzytelniaj tylko wewnątrz kontenera. Nie używaj sekretów w obrazie ani repozytorium.
## SMTP (Prompty/Mail.txt)

Użyj sekretu z menedżera sekretów — nie zapisuj hasła w repozytorium ani obrazie:

- host: `ssl0.ovh.net`
- port: `465`
- TLS/SSL: `true`
- użytkownik: `biuro@gbcom.pl`
