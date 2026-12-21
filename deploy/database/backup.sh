#!/bin/sh
# Saves the whole database to one file and deletes files older than KEEP_DAYS.
# Guide: docs/10_Backup_and_Restore.md
#
# Settings (environment): SQLCMDSERVER, SQLCMDUSER, SQLCMDPASSWORD (the usual ones of sqlcmd),
#   DATABASE (certverify), BACKUP_DIR (/backups), KEEP_DAYS (30),
#   SERVER_DIR (/var/opt/mssql/backup): SQL Server writes its file there, and this script must see the same folder.
# Exit code 0 means the backup is complete and readable; anything else means it is not.
set -eu
umask 077 # The files hold personal data: only the owner may read them.

database="${DATABASE:-certverify}"
folder="${BACKUP_DIR:-/backups}"
server_folder="${SERVER_DIR:-/var/opt/mssql/backup}"
keep_days="${KEEP_DAYS:-30}"

case "$keep_days" in
    "" | *[!0-9]* | 0) echo "KEEP_DAYS must be a whole number, 1 or more." >&2; exit 2 ;;
esac
case "$database" in
    "" | [!a-z]* | *[!a-z0-9_]*) echo "The database name may hold only a-z, 0-9 and _, and starts with a letter." >&2; exit 2 ;;
esac

sql() { /opt/mssql-tools18/bin/sqlcmd -C -b -r1 -Q "SET NOCOUNT ON; $1" > /dev/null; }

mkdir -p "$folder"
name="certverify_$(date -u +%Y-%m-%d_%H%M%S).bak"
unfinished="$folder/$name.partial"
trap 'rm -f "$unfinished" "$server_folder/$name"' EXIT

sql "EXEC master.sys.xp_create_subdir N'$server_folder'"
sql "BACKUP DATABASE [$database] TO DISK = N'$server_folder/$name' WITH INIT, CHECKSUM"
sql "RESTORE VERIFYONLY FROM DISK = N'$server_folder/$name' WITH CHECKSUM" # Reads it once, so a damaged one is noticed today.
cp "$server_folder/$name" "$unfinished"
cmp -s "$server_folder/$name" "$unfinished"

mv "$unfinished" "$folder/$name"
(cd "$folder" && sha256sum "$name" > "$name.sha256")

# Only reached when the new backup is good, so a failing backup never deletes the old ones.
find "$folder" -maxdepth 1 -type f -name 'certverify_*.bak*' -mtime "+$((keep_days - 1))" -delete

echo "Backup saved: $folder/$name ($(wc -c < "$folder/$name") bytes)"
