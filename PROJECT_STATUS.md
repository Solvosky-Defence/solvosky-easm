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

## Next tasks (Phase A)
1. **Run locally:** `dotnet restore`, `dotnet build -c Release`, `dotnet test`, `dotnet format` – fix any issues, then commit on a feature branch and open a PR (CI must pass)
2. Enable branch protection on `main` and `develop` (required checks: CI jobs)
3. A13 – Verify Docker; DB init script with `easm_owner` / `easm_app` roles
4. A14/A15 – EF Core + PostgreSQL, base entity, tenant interfaces, catalogue tables + seed
5. A17 – keyset paging helper once findings/assets tables exist (Phase F)
6. A18 – Frontend foundation; A19 – Testcontainers PostgreSQL for integration tests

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
