#!/bin/sh
# Restores a backup into a NEW database and checks it. It never touches an existing database.
# Guide: docs/10_Backup_and_Restore.md
#
# Use: restore.sh <backup file> <new database name>
# Settings (environment): PGHOST, PGPORT, PGUSER, PGPASSWORD. The user must be allowed to create databases and roles.
set -eu

if [ $# -ne 2 ]; then
    echo "Use: restore.sh <backup file> <new database name>" >&2
    exit 2
fi
file="$1"
database="$2"

case "$database" in
    '' | [!a-z]* | *[!a-z0-9_]*) echo "The database name may hold only a-z, 0-9 and _, and starts with a letter." >&2; exit 2 ;;
esac

if ! (cd "$(dirname "$file")" && sha256sum -c "$(basename "$file").sha256"); then
    echo "STOP: the backup file is missing, or it is not the file that was saved. Use another backup." >&2
    exit 1
fi

# The tables' permissions name this role. It belongs to the server, so it is not inside the backup.
psql -X -q -v ON_ERROR_STOP=1 --dbname=postgres <<'SQL'
DO $$ BEGIN
    IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'certverify_app') THEN
        CREATE ROLE certverify_app NOLOGIN;
    END IF;
END $$;
SQL

createdb "$database" # Fails if it already exists.
if ! pg_restore --exit-on-error --single-transaction --no-owner --dbname="$database" "$file"; then
    dropdb "$database" # Ours, made two lines up, and empty.
    echo "STOP: the restore failed. Nothing was changed." >&2
    exit 1
fi

broken=$(psql -X -A -t -v ON_ERROR_STOP=1 --dbname="$database" <<'SQL'
SELECT count(*) FROM (
    SELECT "Sequence", "PayloadHash", "PreviousHash", "EntryHash",
           row_number() OVER (ORDER BY "Sequence") AS position,
           lag("EntryHash") OVER (ORDER BY "Sequence") AS before
    FROM "LedgerEntries") AS entry
WHERE "Sequence" <> position
   OR "EntryHash" <> sha256("PayloadHash" || "PreviousHash")
   OR (before IS NOT NULL AND "PreviousHash" <> before);
SQL
)

psql -X --dbname="$database" <<'SQL'
SELECT (SELECT count(*) FROM "Certificates") AS certificates,
       (SELECT count(*) FROM "LedgerEntries") AS ledger_entries,
       (SELECT max("CreatedAt") FROM "LedgerEntries") AS last_ledger_entry,
       (SELECT count(*) FROM "AspNetUsers") AS staff,
       (SELECT max("MigrationId") FROM "__EFMigrationsHistory") AS schema_version;
SQL

if [ "$broken" -ne 0 ]; then
    echo "WARNING: $broken ledger entries do not fit the hash chain. Do not use database '$database' before someone has looked at it." >&2
    exit 1
fi
echo "Restored into database '$database'. The ledger chain is complete."
