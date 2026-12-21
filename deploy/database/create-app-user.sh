#!/bin/sh
# Runs once, when the database is first created. The apps log in as certverify_api: through the role
# certverify_app it can use the tables, but not change them, and never edit or delete ledger rows.
set -eu
psql --set ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" --set password="$APP_PASSWORD" <<'SQL'
CREATE ROLE certverify_app NOLOGIN;
CREATE ROLE certverify_api LOGIN PASSWORD :'password' IN ROLE certverify_app;
SQL
