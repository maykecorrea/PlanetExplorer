#!/bin/sh
# Backup diário do banco de contas/saves do Planet Discover (SQLite online backup API).
# Instalado na VPS em /usr/local/bin/pd-db-backup.sh; cron em /etc/cron.d/pd-db-backup.
# Mantém 14 dias em /root/backups/pd-db/ (gzip).
set -eu
DB="${PD_DB:-/opt/planet-discover/server/data/accounts.sqlite}"
DIR="${PD_BACKUP_DIR:-/root/backups/pd-db}"
KEEP_DAYS="${PD_KEEP_DAYS:-14}"
umask 077
mkdir -p "$DIR"
[ -f "$DB" ] || { echo "$(date -u +%FT%TZ) banco não encontrado: $DB"; exit 1; }
TS=$(date -u +%Y%m%d-%H%M%S)
OUT="$DIR/accounts-$TS.sqlite"
nice -n 19 ionice -c3 sqlite3 "$DB" ".timeout 10000" ".backup '$OUT'"
if [ "$(sqlite3 "$OUT" 'PRAGMA integrity_check;')" != "ok" ]; then
  echo "$(date -u +%FT%TZ) integrity_check falhou: $OUT"; rm -f "$OUT"; exit 1
fi
nice -n 19 gzip -9 "$OUT"
find "$DIR" -maxdepth 1 -name 'accounts-*.sqlite.gz' -mtime +"$((KEEP_DAYS - 1))" -delete
echo "$(date -u +%FT%TZ) ok $(basename "$OUT").gz $(du -k "$OUT.gz" | cut -f1)KB"
