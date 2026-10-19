#!/usr/bin/env bash
set -euo pipefail

BACKUP_DIR="${1:?Podaj katalog backupu do weryfikacji}"

[[ -d "$BACKUP_DIR" ]] || { echo "Brak katalogu backupu: $BACKUP_DIR" >&2; exit 1; }
for file in source.tar.gz database.sql .env; do
  [[ -s "$BACKUP_DIR/$file" ]] || { echo "Backup nie zawiera poprawnego pliku: $file" >&2; exit 1; }
done

gzip -t "$BACKUP_DIR/source.tar.gz"
if [[ -f "$BACKUP_DIR/SHA256SUMS" ]]; then
  (cd "$BACKUP_DIR" && sha256sum --check SHA256SUMS)
else
  echo "Ostrzeżenie: legacy backup bez SHA256SUMS; zweryfikowano tylko gzip archive." >&2
fi
