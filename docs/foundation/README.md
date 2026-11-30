# Foundation Design Documents

These documents define **how** the SolvoSky Defender EASM platform is built before any business module is written. Every module (Organizations, Identifiers, Findings, SurfaceWatch …) must follow them.

| # | Document | Covers | Needs Docker |
|---|---|---|---|
| 01 | [Solution Structure](01-solution-structure.md) | Projects, layers, folders, naming | No |
| 02 | [Build & Packages](02-build-and-packages.md) | Central package management, build settings, tools | No |
| 03 | [Configuration & Secrets](03-configuration-and-secrets.md) | appsettings, environments, user-secrets, options validation | No |
| 04 | [Logging & Correlation](04-logging-and-correlation.md) | Serilog, request logging, correlation IDs, what never to log | No |
| 05 | [Error Handling](05-error-handling.md) | Exceptions → ProblemDetails, error format, status codes | No |
| 06 | [API Conventions](06-api-conventions.md) | Routes, versioning, JSON, IDs, dates, OpenAPI/Swagger UI | No |
| 07 | [Validation](07-validation.md) | FluentValidation rules and error responses | No |
| 08 | [CORS & Security Headers](08-cors-and-security-headers.md) | Allowed origins, cookies, headers, HTTPS | No |
| 09 | [Rate Limiting](09-rate-limiting.md) | API limit policies, 429 responses | No |
| 10 | [Health Checks](10-health-checks.md) | Liveness/readiness endpoints | Partly |
| 11 | [Local Infrastructure](11-local-infrastructure.md) | Docker Compose: PostgreSQL, Redis, pgAdmin | Yes |
| 12 | [Database](12-database.md) | EF Core, naming, base entity, tenancy filter, migrations, DB roles | Yes |
| 13 | [Caching](13-caching.md) | HybridCache + Redis, keys, TTLs, invalidation | Yes |
| 14 | [Pagination, Filtering & Sorting](14-pagination-filtering-sorting.md) | Offset + keyset paging, query params, response shape | Yes |
| 15 | [Frontend Foundation](15-frontend-foundation.md) | Folders, routing, data fetching, API client, auth, forms, UI | No |

## Status
All documents: **Draft v0.1 (2026-11-28)** – to be reviewed, then implemented in Phase A. Updated to v0.2: 12 (catalog schema), 15 (API-driven navigation).

## Related
- Security controls that every foundation rule supports: `docs/security/SECURITY-REQUIREMENTS.md`
- Order of work: `docs/plan/DEVELOPMENT-PLAN.md` (Phase A tasks A4–A19 implement these documents)

## Rules
- A change to any rule here is made in the document first (with a note in its Change History), then in code.
- Major decisions are also recorded as ADRs in `docs/adr/`.
- Requirement references (e.g. `FR-AUD-03`) point to `docs/requirements/SRS.md`.
