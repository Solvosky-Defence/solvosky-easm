# ADR 0002: Data-driven (dynamic) configuration

Date: 2026-11-28
Status: Accepted

## Context
The platform has many catalogues that change over time: modules and sub-pages, plans, identifier types, permissions, scanners, scan profiles, finding types, risk weights, notification templates and settings. Hard-coding them in the frontend and backend means every change needs a release, and the frontend and backend can drift apart.

## Decision
- Catalogues are stored in PostgreSQL (platform-wide tables, schema `catalog`), seeded and versioned by EF Core migrations.
- The API serves them (cached with HybridCache, invalidated on change); Super Admins edit selected catalogues in Admin → Platform settings (SRS 4.9).
- Code refers to catalogue entries by **stable codes** (`surfacewatch.open-ports`, `cert.expired`, `findings.status.change`), never by display text or database IDs.
- Authorization checks permissions, not role names. Roles are permission sets stored as data.
- The frontend holds only code → component/icon mappings; labels, order, visibility and table columns come from the API.
- Every catalogue change is audit-logged with old and new values.

## Consequences
- Plans, module status, labels and scanner limits change without a redeploy.
- Adding a completely new sub-page with new data still needs code (scanner + API + possibly a component); the registry only controls whether and how it is shown.
- More tables and seed data to maintain; migrations must keep seed data in sync across environments.
- Caching and invalidation of catalogues must be correct (foundation 13).
