# Project Status

## Repository
https://github.com/Solvosky-Defence/solvosky-easm

## Current phase
**Phase A – Foundation** (see `docs/plan/DEVELOPMENT-PLAN.md` §4)

## Completed
- Laptop software installed and verified (PowerShell 7.7, Git, .NET 10 SDK, Node 26 LTS, VS Code, Visual Studio 2026, Postman, WSL 2, Docker)
- GitHub repository with `main` + `develop` branches and base files
- Backend solution skeleton (`backend/SolvoSky.Easm.slnx`) – ADR 0001
- Frontend skeleton (`frontend/`: React 19, TypeScript 7 strict, Vite 8, Tailwind 4, oxlint, Prettier)
- `infrastructure/docker-compose.yml` (PostgreSQL 18, Redis 8.10, pgAdmin 9.19) – tracked in git, health not yet verified
- Documentation set: SRS v0.5 + TEMPLATE-REVIEW, SECURITY-REQUIREMENTS v0.1, DEVELOPMENT-PLAN v0.2, foundation 01–15, ADRs 0001–0003, `docs/setup.md`
- **Phase A backend foundation – done, built and tested** (2026-11-28):
  - A1 (part): template code removed, PR + issue templates
  - A2/A3: `.github/workflows/ci.yml` (format, Release build, tests, vulnerable NuGet/npm, gitleaks), `codeql.yml`, `dependabot.yml`
  - A4: Central Package Management (`backend/Directory.Packages.props`), shared build props, NuGet audit, `dotnet-ef` tool manifest
  - A5: validated settings (App, ConnectionStrings, Cors, ForwardedHeaders, RateLimiting) – API refuses to start with invalid config
  - A6: Serilog (Api + Worker), request logging, `X-Correlation-Id`
  - A7: global exception handler → Problem Details (`code`, `traceId`), safe 400 for model-binding errors
  - A8: URL-segment API versioning `/api/v1`, JSON conventions, OpenAPI + Swagger UI (Development only, ADR 0004)
  - A9: FluentValidation action filter + shared rules (safe text, strict domain, strict public IP)
  - A10: security headers, CSP, no-store, HSTS, CORS allow-list, forwarded headers, no Server header, 1 MB body limit
  - A11: rate limiting – global (per IP), auth, api (token bucket per user), export, scan; 429 + Retry-After
  - A12: `/health/live`, `/health/ready` (PostgreSQL, Redis = degraded)
  - A16: `IAppCache` on HybridCache (memory + Redis) with organisation-scoped keys and tags
  - A17 (part): server-side sorting (allow-list + tie-breaker) and offset paging; cursor codec (keyset paging in Phase F)
  - Tests: unit tests (sorting, paging, cursor, domain/IP validation, cache keys) and integration tests (headers, correlation ID, Problem Details, CORS, rate limiting)

- **A13–A15 database layer – done, migration `InitialCatalog` applied, 97 tests passing** (2026-11-28):
  - A13: roles `postgres` (admin) / `easm_owner` (migrations) / `easm_app` (runtime, data only) via `infrastructure/postgres/init/01-roles.sh`
  - A14: EF Core + PostgreSQL (`EasmDbContext`), base entity (Guid v7, UTC audit columns, xmin concurrency), snake_case convention, schemas, tenant + soft-delete query filters, auditing interceptor with cross-tenant write guard
  - A15: `catalog` schema – modules (10), sub-modules (31), identifier types (9), permissions (23), platform settings, feature flags – seeded; `GET /api/v1/catalog/modules` (cached)
  - A19 (part): Testcontainers PostgreSQL integration tests (migrations, naming, seed, endpoint)

- **A18 frontend foundation – code written** (2026-11-28/29), first build/lint/test run pending:
  - React Router (lazy routes) for /login, /app (workspace), /admin (Super Admin Panel); TanStack Query; Axios API client with correlation IDs and one error type (ApiError)
  - SolvoSky Defender brand (black + red, Inter, real logo) with Threat360 page layout; dark default, light/system theme
  - Workspace sidebar from GET /api/v1/catalog/modules (dynamic), collapsible, one module open at a time
  - Module pages: summary cards, charts (dependency-free SVG), results table with fixed formatting per column kind, details drawer; development-only "Sample data" design preview (never in production builds)
  - Reusable server-side DataTable (sort, paging, column visibility) with table state in the URL (validated)
  - Vitest tests: API errors, table params, dates, DataTable (incl. untrusted text rendered as text)

- **A15 completion – column definitions** (2026-11-29), migration pending:
  - `catalog.column_definitions` (key, header, kind, order, optional, sortable, visible) seeded for all 31 sub-modules
  - Columns returned inside `GET /api/v1/catalog/modules` (cached); frontend uses them and falls back to its built-in layout
  - Integration tests: every sub-module has columns, no duplicate keys, Open Ports columns in order

## Next tasks (close Phase A → M1)
1. Generate + apply migration `CatalogColumnDefinitions`; `dotnet build -c Release`, `dotnet test`, `dotnet format`
2. Frontend: `npm run lint`, `npm run build`, `npm test`
3. Unzip `solvosky-github-folder.zip` into the repo root (`.github/`), add `npm test` to the CI frontend job
4. Commit on `feature/a-frontend-foundation`, push, open PR into `develop`; CI must pass
5. Branch protection on `main` and `develop` (PR required, CI checks required)
6. Verify exit criteria: `/health/ready` (PostgreSQL + Redis), frontend loads the module menu through the Vite proxy
7. Confirm Phase B decisions: S1 Row-Level Security, S2 JWT signing, S3 token lifetimes, S7 breached-password check, SRS §11 #2 and #11; add Mailpit to docker-compose
8. Then Phase B: B1 threat model → B14/B2 identity + first Super Admin → B3/B4 login + tokens → B5 MFA → B8 organisations → B9 permissions + `/me` → B11 audit log → B6/B7 invitations + reset → B12 isolation tests → B13 frontend auth

## Pinned versions
- .NET SDK 10.0.404 (`global.json`, rollForward latestFeature)
- Node.js 26 LTS (`.nvmrc`, `package.json` engines)
- NuGet versions: `backend/Directory.Packages.props` (update through Dependabot PRs)

## Decisions
- Linter: oxlint (Vite 8 template default) instead of ESLint
- API style: controllers (ADR 0001)
- Data-driven catalogues and permission-based authorization (ADR 0002)
- Frontend routing: React Router + TanStack Query (ADR 0003)
- MFA mandatory for Super Admins from Phase B (SRS FR-AUTH-09)
- Analyzer level `latest` (default severities) to start; raise to `latest-recommended` once the build is clean (Phase K)

## Open questions
- Confirm proposed defaults in SRS §11 (verification, plan values, risk formula, retention, MFA scope, hosting, support tickets)
- Desktop specs (laptop has ~6 GB usable RAM)
