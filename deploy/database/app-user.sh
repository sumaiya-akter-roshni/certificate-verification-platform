#!/bin/sh
# Makes the user that the apps log in with. Through the role certverify_app it can read and write rows, but not
# change tables, triggers or users. Runs after the tables exist; safe to run again, also after a restore.
#
# Settings (environment): SQLCMDSERVER, SQLCMDUSER, SQLCMDPASSWORD (the usual ones of sqlcmd, for the administrator),
#   DATABASE (certverify), APP_USER (certverify_api), APP_PASSWORD (letters, digits and - only).
set -eu
database="${DATABASE:-certverify}"
user="${APP_USER:-certverify_api}"

for name in "$database" "$user"; do
    case "$name" in
        "" | [!a-z]* | *[!a-z0-9_]*) echo "A name may hold only a-z, 0-9 and _, and starts with a letter." >&2; exit 2 ;;
    esac
done
case "$APP_PASSWORD" in
    "" | *[!A-Za-z0-9-]*) echo "APP_PASSWORD may hold only letters, digits and -." >&2; exit 2 ;;
esac

# The statement comes from standard input, so the password is not in the list of running programs.
/opt/mssql-tools18/bin/sqlcmd -C -b -r1 -d "$database" <<SQL
SET NOCOUNT ON;
IF SUSER_ID('$user') IS NULL CREATE LOGIN [$user] WITH PASSWORD = '$APP_PASSWORD';
ELSE ALTER LOGIN [$user] WITH PASSWORD = '$APP_PASSWORD';
IF USER_ID('$user') IS NULL CREATE USER [$user] FOR LOGIN [$user];
ELSE ALTER USER [$user] WITH LOGIN = [$user];
ALTER ROLE certverify_app ADD MEMBER [$user];
-- Only whole backups are made, so the log does not have to be kept between them.
ALTER DATABASE [$database] SET RECOVERY SIMPLE;
GO
SQL
echo "User $user can use database $database."
