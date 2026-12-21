#!/bin/sh
# Saves the whole database to one compressed file and deletes files older than KEEP_DAYS.
# Guide: docs/10_Backup_and_Restore.md
#
# Settings (environment): PGHOST, PGPORT, PGUSER, PGPASSWORD (the usual PostgreSQL ones),
#   PGDATABASE (certverify), BACKUP_DIR (/backups), KEEP_DAYS (30).
# Exit code 0 means the backup is complete and readable; anything else means it is not.
set -eu
umask 077 # The files hold personal data: only the owner may read them.

database="${PGDATABASE:-certverify}"
folder="${BACKUP_DIR:-/backups}"
keep_days="${KEEP_DAYS:-30}"

case "$keep_days" in
    '' | *[!0-9]* | 0) echo "KEEP_DAYS must be a whole number, 1 or more." >&2; exit 2 ;;
esac

mkdir -p "$folder"
name="certverify_$(date -u +%Y-%m-%d_%H%M%S).dump"
unfinished="$folder/$name.partial"
trap 'rm -f "$unfinished"' EXIT

pg_dump --format=custom --no-owner --dbname="$database" --file="$unfinished"
pg_restore --file=/dev/null "$unfinished" # Reads the whole file once, so a damaged one is noticed today.

mv "$unfinished" "$folder/$name"
(cd "$folder" && sha256sum "$name" > "$name.sha256")

# Only reached when the new backup is good, so a failing backup never deletes the old ones.
find "$folder" -maxdepth 1 -type f -name 'certverify_*.dump*' -mtime "+$((keep_days - 1))" -delete

echo "Backup saved: $folder/$name ($(wc -c < "$folder/$name") bytes)"
