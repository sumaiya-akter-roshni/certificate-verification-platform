#!/bin/sh
# Restores a backup into a NEW database and checks it. It never touches an existing database.
# Guide: docs/10_Backup_and_Restore.md
#
# Use: restore.sh <backup file> <new database name>
# Settings (environment): SQLCMDSERVER, SQLCMDUSER, SQLCMDPASSWORD (an administrator),
#   SERVER_DIR (/var/opt/mssql/backup): SQL Server reads the file from there, and this script must see the same folder.
set -eu

if [ $# -ne 2 ]; then
    echo "Use: restore.sh <backup file> <new database name>" >&2
    exit 2
fi
file="$1"
database="$2"
server_folder="${SERVER_DIR:-/var/opt/mssql/backup}"

case "$database" in
    "" | [!a-z]* | *[!a-z0-9_]*) echo "The database name may hold only a-z, 0-9 and _, and starts with a letter." >&2; exit 2 ;;
esac

if ! (cd "$(dirname "$file")" && sha256sum -c "$(basename "$file").sha256"); then
    echo "STOP: the backup file is missing, or it is not the file that was saved. Use another backup." >&2
    exit 1
fi

sql() { /opt/mssql-tools18/bin/sqlcmd -C -b -r1 -h-1 -W -s"|" "$@"; }

if [ "$(sql -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM sys.databases WHERE name = '$database'")" != 0 ]; then
    echo "STOP: database '$database' already exists. Nothing was changed." >&2
    exit 1
fi

sql -Q "EXEC master.sys.xp_create_subdir N'$server_folder'"
copy="$server_folder/restore_$$.bak"
trap 'rm -f "$copy"' EXIT
cp "$file" "$copy"
chmod 644 "$copy" # SQL Server runs as another user and must read it.

# A backup remembers where its files were. The new database gets its own.
moves=$(sql -Q "SET NOCOUNT ON; RESTORE FILELISTONLY FROM DISK = N'$copy'" | awk -F"|" -v db="$database" '
    $3 == "D" || $3 == "L" { printf ", MOVE N\047%s\047 TO N\047/var/opt/mssql/data/%s_%d.%s\047", $1, db, NR, ($3 == "D" ? "mdf" : "ldf") }')

if ! sql -Q "RESTORE DATABASE [$database] FROM DISK = N'$copy' WITH CHECKSUM$moves" > /dev/null; then
    echo "STOP: the restore failed." >&2
    exit 1
fi

broken=$(sql -d "$database" -Q "SET NOCOUNT ON;
SELECT COUNT(*) FROM (
    SELECT Sequence, PreviousHash, ROW_NUMBER() OVER (ORDER BY Sequence) AS position, LAG(EntryHash) OVER (ORDER BY Sequence) AS before
    FROM LedgerEntries) AS entry
WHERE Sequence <> position OR PreviousHash <> COALESCE(before, CONVERT(binary(32), 0))")

/opt/mssql-tools18/bin/sqlcmd -C -b -W -d "$database" -Q "SET NOCOUNT ON;
SELECT (SELECT COUNT(*) FROM Certificates) AS certificates,
       (SELECT COUNT(*) FROM LedgerEntries) AS ledger_entries,
       (SELECT MAX(CreatedAt) FROM LedgerEntries) AS last_ledger_entry,
       (SELECT COUNT(*) FROM AspNetUsers) AS staff,
       (SELECT MAX(MigrationId) FROM __EFMigrationsHistory) AS schema_version"

if [ "$broken" -ne 0 ]; then
    echo "WARNING: $broken ledger entries do not fit the hash chain. Do not use database '$database' before someone has looked at it." >&2
    exit 1
fi
echo "Restored into database '$database'. The ledger chain has no gaps."
echo "Next: run app-user.sh for this database, then the ledger check of the program. It checks every entry and certificate."
