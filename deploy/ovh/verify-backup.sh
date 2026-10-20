#!/usr/bin/env bash
set -euo pipefail

BACKUP_DIR="${1:?Podaj katalog backupu do weryfikacji}"

[[ -d "$BACKUP_DIR" ]] || { echo "Brak katalogu backupu: $BACKUP_DIR" >&2; exit 1; }
for file in source.tar.gz database.sql .env; do
  [[ -f "$BACKUP_DIR/$file" && ! -L "$BACKUP_DIR/$file" && -s "$BACKUP_DIR/$file" ]] || {
    echo "Backup nie zawiera poprawnego pliku: $file" >&2
    exit 1
  }
done

gzip -t "$BACKUP_DIR/source.tar.gz"
if [[ -f "$BACKUP_DIR/SHA256SUMS" ]]; then
  required=(source.tar.gz .env compose-ps.txt database.sql)
  declare -A seen=()

  while IFS= read -r line || [[ -n "$line" ]]; do
    if [[ ! "$line" =~ ^([[:xdigit:]]{64})(\ \ |\ \*)(source\.tar\.gz|\.env|compose-ps\.txt|database\.sql|centrum-alarmowe\.caddy)$ ]]; then
      echo "Niepoprawny wpis w SHA256SUMS." >&2
      exit 1
    fi
    file="${BASH_REMATCH[3]}"
    [[ -z "${seen[$file]+present}" ]] || { echo "Powtórzony wpis SHA256SUMS: $file" >&2; exit 1; }
    seen[$file]=1
  done < "$BACKUP_DIR/SHA256SUMS"

  for file in "${required[@]}"; do
    [[ -n "${seen[$file]+present}" ]] || { echo "SHA256SUMS nie obejmuje wymaganego pliku: $file" >&2; exit 1; }
  done
  if [[ -f "$BACKUP_DIR/centrum-alarmowe.caddy" && -z "${seen[centrum-alarmowe.caddy]+present}" ]]; then
    echo "SHA256SUMS nie obejmuje pliku centrum-alarmowe.caddy." >&2
    exit 1
  fi

  (cd "$BACKUP_DIR" && sha256sum --check --strict SHA256SUMS)
else
  echo "Ostrzeżenie: legacy backup bez SHA256SUMS; zweryfikowano tylko gzip archive." >&2
fi
