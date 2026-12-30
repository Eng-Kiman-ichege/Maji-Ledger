#!/usr/bin/env bash
set -euo pipefail

# MajiLedger Automated PostgreSQL Backup & Restore Verification Drill
# Usage:
#   DATABASE_URL="postgresql://..." VERIFY_DATABASE_URL="postgresql://..." ./scripts/backup-and-verify-restore.sh
#
# When VERIFY_DATABASE_URL is omitted, creates a local compressed pg_dump archive and verifies pg_restore --list integrity.

if [[ -z "${DATABASE_URL:-}" ]]; then
  echo "ERROR: DATABASE_URL is required (e.g. Neon branch connection URI)." >&2
  exit 1
fi

BACKUP_DIR="${BACKUP_DIR:-./backups}"
TIMESTAMP="$(date -u +%Y%m%dT%H%M%SZ)"
DUMP_FILE="${BACKUP_DIR}/majiledger_${TIMESTAMP}.dump"

mkdir -p "$BACKUP_DIR"

echo "[1/3] Creating custom-format PostgreSQL dump -> $DUMP_FILE"
pg_dump --format=custom --no-owner --no-acl --file="$DUMP_FILE" "$DATABASE_URL"

echo "[2/3] Verifying archive table-of-contents integrity"
pg_restore --list "$DUMP_FILE" | head -n 30

if [[ -n "${VERIFY_DATABASE_URL:-}" ]]; then
  echo "[3/3] Restoring dump into isolated verification database & checking row counts"
  pg_restore --clean --if-exists --no-owner --no-acl --dbname="$VERIFY_DATABASE_URL" "$DUMP_FILE"
  psql "$VERIFY_DATABASE_URL" -c "SELECT count(*) AS properties_count FROM \"Properties\";"
  psql "$VERIFY_DATABASE_URL" -c "SELECT count(*) AS persons_count FROM \"Persons\";"
  echo "Restore verification SUCCEEDED on $VERIFY_DATABASE_URL"
else
  echo "[3/3] Set VERIFY_DATABASE_URL to perform a live scratch-branch restore test."
fi

# Retain last 14 dumps locally
ls -1t "${BACKUP_DIR}"/majiledger_*.dump 2>/dev/null | tail -n +15 | xargs -r rm -f
echo "Backup complete: $DUMP_FILE"
