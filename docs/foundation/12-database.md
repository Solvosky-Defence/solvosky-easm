# 12 – Database

## Technology
PostgreSQL 18 · EF Core (Npgsql provider) · migrations as the only way to change the schema.

## Naming
- Tables and columns in **snake_case**: `OrganizationId` → `organization_id` (own convention `Persistence/SnakeCaseNaming.cs`; table names set explicitly in each configuration).
- Tables plural: `organizations`, `findings`.
- One PostgreSQL **schema per area** to keep the modular monolith tidy:
  `catalog` (platform-wide catalogues: module registry, identifier types, permissions, scanners, scan profiles, finding definitions, settings, feature flags – SRS 3.7, ADR 0002), `identity`, `tenancy` (organizations, plans, subscriptions, modules), `scope` (identifiers, exclusions), `scanning`, `results` (assets, findings, comments, history), `operations` (takedowns, PoA, reports, notifications, webhooks), `audit`.
- `catalog` tables are **not** tenant-owned (no `organization_id`); they are seeded by migrations and referenced by stable `code` columns (unique), not by display text.
- Indexes: `ix_<table>_<columns>`; unique: `ux_<table>_<columns>`; foreign keys: `fk_<table>_<ref>`.

## DbContext
- One `EasmDbContext` in Infrastructure, entity configuration in separate `IEntityTypeConfiguration<T>` classes per module (`Persistence/Configurations/<Module>/…`).
- No lazy loading. Read queries use `AsNoTracking()` and project to DTOs (`Select`) – never return entities from the API.

## Base entity
| Column | Type | Notes |
|---|---|---|
| `id` | uuid | Guid v7 generated in code |
| `created_at`, `updated_at` | timestamptz | UTC, set automatically |
| `created_by`, `updated_by` | uuid null | User ID; null for system/Worker |
| `xmin` | xid (system column) | Optimistic concurrency token |
Set automatically by a `SaveChanges` interceptor using `ICurrentUser` and `IClock`.

## Multi-tenancy (SRS NFR-SEC-01)
- Every organisation-owned entity implements `ITenantOwned` with `organization_id` (NOT NULL, FK, indexed – usually as the **first column** of composite indexes).
- EF Core **global query filter**: `e.OrganizationId == _currentOrg.Id` for all `ITenantOwned` entities.
- Super Admin platform queries explicitly use `IgnoreQueryFilters()` in dedicated admin handlers – never by accident.
- Inserting a tenant-owned entity without an organisation, or with a different one than the current context (non–Super Admin), throws.
- Integration tests prove that user A of org 1 cannot read org 2 data through any endpoint.

## Soft delete
Entities where history matters (organisations, users, identifiers, findings) use `is_deleted` + `deleted_at` with a global filter. Audit logs are never deleted.

## Audit log table (SRS FR-AUD-03)
- `audit.audit_logs` – append-only.
- The application database role has `INSERT, SELECT` only on this table (no `UPDATE`, `DELETE`, `TRUNCATE`).

## Database roles
| Role | Used by | Rights |
|---|---|---|
| `easm_owner` | Migrations only | Owns schemas, DDL |
| `easm_app` | Api + Worker at runtime | DML on application tables, restricted on audit |
| `easm_readonly` (later) | Reporting / support | SELECT |
Created by `infrastructure/postgres/init/01-roles.sh` on the first start of the database volume (passwords from `.env`: `EASM_OWNER_PASSWORD`, `EASM_APP_PASSWORD`). The superuser `postgres` is for administration only. Default privileges give `easm_app` data access (SELECT/INSERT/UPDATE/DELETE) on everything `easm_owner` creates. Local Docker uses the same roles as production.

## Migrations
- Live in Infrastructure (`Persistence/Migrations`), created with the repo-local `dotnet ef` (see 02):
  `dotnet ef migrations add <Name> --project src/SolvoSky.Easm.Infrastructure --startup-project src/SolvoSky.Easm.Api --output-dir Persistence/Migrations`
- Applied with the **owner** connection (never the app connection):
  `dotnet ef database update --project src/SolvoSky.Easm.Infrastructure --startup-project src/SolvoSky.Easm.Api --connection "<easm_owner connection string>"`
- History table: `public.__ef_migrations_history`.
- Seed data for catalogues uses `HasData` with deterministic IDs (`SeedId.For(name)`), so every environment gets identical IDs.
- Name: `YYYYMMDD_Description` style via EF timestamp + clear name, e.g. `AddOrganizations`.
- Never edit a migration that has been applied anywhere except your own machine; add a new one.
- Every migration PR includes the generated SQL (`dotnet ef migrations script`) for review.
- Development: applied automatically at startup (optional flag). Staging/Production: applied by a separate step in CI/CD using an idempotent script – never by the running app.

## Data types
| Data | Type |
|---|---|
| Timestamps | `timestamptz` (UTC) |
| Text | `text` with length checks in validation (+ `varchar(n)` only where a hard limit matters) |
| Enums | `text` (readable, safe to extend) with CHECK constraint where useful |
| Raw scanner output | `jsonb` (size-limited) |
| IP addresses / ranges | `inet` / `cidr` |
| Money | `numeric(18,4)` |

## Transactions
`SaveChangesAsync` is atomic. Operations that span several saves or must also write the audit log use an explicit transaction (`BeginTransactionAsync`) – the audit entry and the change commit together.

## Backups (local)
`docker exec easm-postgres pg_dump -U easm_owner -Fc solvosky_easm > backup.dump` into `D:\Development\Solvosky-EASM-Local\Backups`. Production backup strategy: Phase K.

## Acceptance criteria
- First migration creates schemas and the base tables; `dotnet ef database update` succeeds on a fresh container.
- Tenant-isolation integration test passes.

## Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | Initial draft |
| 0.2 | 2026-11-28 | Added `catalog` schema for data-driven catalogues (ADR 0002); webhooks in `operations` |
| 0.3 | 2026-11-28 | Implemented (A13–A15): own snake_case convention, xmin concurrency, tenant + soft-delete filters, auditing interceptor, roles init script, migration commands, catalogue seed |
