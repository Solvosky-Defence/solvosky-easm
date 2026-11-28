#!/bin/bash
# Creates the least-privilege database roles (docs/foundation/12-database.md, SECURITY-REQUIREMENTS §1 "least privilege").
# Runs automatically ONCE, when the PostgreSQL data volume is created for the first time.
#
#   postgres    – superuser, only for administration (never used by the application)
#   easm_owner  – owns the database and schemas; used ONLY to run EF Core migrations
#   easm_app    – used by the API and Worker at runtime: SELECT/INSERT/UPDATE/DELETE only, no DDL
set -euo pipefail

: "${EASM_OWNER_PASSWORD:?EASM_OWNER_PASSWORD must be set in infrastructure/.env}"
: "${EASM_APP_PASSWORD:?EASM_APP_PASSWORD must be set in infrastructure/.env}"

psql -v ON_ERROR_STOP=1 \
  --username "$POSTGRES_USER" \
  --dbname "$POSTGRES_DB" \
  -v owner_password="$EASM_OWNER_PASSWORD" \
  -v app_password="$EASM_APP_PASSWORD" <<'EOSQL'
CREATE ROLE easm_owner LOGIN PASSWORD :'owner_password' NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION;
CREATE ROLE easm_app   LOGIN PASSWORD :'app_password'   NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION;

-- The database and the public schema belong to easm_owner (migrations create schemas and tables).
SELECT format('ALTER DATABASE %I OWNER TO easm_owner', current_database()) \gexec
ALTER SCHEMA public OWNER TO easm_owner;

-- Nobody else may connect or create objects.
SELECT format('REVOKE ALL ON DATABASE %I FROM PUBLIC', current_database()) \gexec
SELECT format('GRANT CONNECT ON DATABASE %I TO easm_owner, easm_app', current_database()) \gexec
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA public TO easm_app;

-- Everything easm_owner creates later (schemas, tables, sequences) is usable by easm_app for data access only.
ALTER DEFAULT PRIVILEGES FOR ROLE easm_owner GRANT USAGE ON SCHEMAS TO easm_app;
ALTER DEFAULT PRIVILEGES FOR ROLE easm_owner GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO easm_app;
ALTER DEFAULT PRIVILEGES FOR ROLE easm_owner GRANT USAGE, SELECT ON SEQUENCES TO easm_app;

-- The migrations history table is not needed by the application.
-- (Audit tables get INSERT/SELECT only in Phase B – see foundation 12 "Audit log table".)
EOSQL

echo "SolvoSky EASM: roles easm_owner and easm_app created."
