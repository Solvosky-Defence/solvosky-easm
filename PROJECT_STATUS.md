# Project Status

## Repository
https://github.com/Solvosky-Defence/solvosky-easm

## Current phase
**AssetScope (scan foundation + first module)** on top of Phase B/C/D work (see `docs/plan/DEVELOPMENT-PLAN.md` §4 and docs/scanning.md). Phase A close-out items under "Next tasks" are still open.

### To do on the dev machine for AssetScope (not possible from the remote session: no .NET SDK / Docker there)
1. `cd backend; dotnet ef migrations add AssetScopeScanning --project src/SolvoSky.Easm.Infrastructure --startup-project src/SolvoSky.Easm.Api --output-dir Persistence/Migrations` – check it creates the six tables, the `finding_reference_seq` sequence and the two platform settings; it must sort **before** `20261231000000_AppendOnlyFindingEvents`
2. `dotnet build -c Release`, `dotnet format --verify-no-changes`, `dotnet test` (Docker running for the integration tests)
3. `.\scripts\db-update.ps1`, then run API + Worker and verify a domain to see the first scan (docs/scanning.md)
4. Frontend: `npm run lint`, `npm run format:check`, `npm run build`, `npm test`

## Completed
- **VulnIntel: Vulnerabilities** (2026-12-10): known CVEs of the server software Tech Stack and Open Ports found, one row per CVE, software and server, with severity, EPSS, CISA "used in attacks", fixed version and a details table. Data: NIST NVD, CISA KEV, FIRST EPSS. Library Scanner and Admin Portal stay Coming soon. Migration `20261231000005_VulnIntelVulnerabilities`
- **Domain Reputation checks subdomains** (2026-12-10): the live subdomains of Subdomain Mapper (up to 150 per domain) are checked too. A listed one gets its own row (where, issue, fix) and lowers its domain's score; clean ones are only counted; a listing of the whole domain is shown once. Details name only the sources that detected something
- **RepuTrac table and first scans fixed** (2026-12-10): IP address, score, country (and the Domain Reputation columns) were empty in the tables because the list query did not load RepuTrac's evidence. The first InfraSight, SurfaceWatch and RepuTrac scans of an organisation now wait for AssetScope, so every subdomain's address is included
- **IP Reputation: 44 blocklists instead of 2** (2026-12-10): every list of two public checkers (52 and 68) was tested live, `scripts/check-blocklists.ps1` shows the comparison; the working ones are checked next to Spamhaus ZEN, AbuseIPDB and Feodo Tracker, the closed ones are left out (table in `docs/scanning.md`). Network-wide listings (UCEPROTECT Level 2 / 3 …) are shown as "Network listed" and never counted; a list must also pass a control test, so a closed list cannot mark every address. The details show where an address was detected, the issue, the proof and the fix; sources that found nothing are not named
- **Platform settings template** (2026-12-10): CPanel → Platform settings shows all seven tabs with example data; no API calls, nothing is saved. The planned behaviour and how to build the backend are in `docs/platform-settings.md`; a first backend version is kept on the branches `feature/platform-settings`, `-plans` and `-security`
- **Four severity levels, Issued by, WHOIS location** (2026-12-03): Critical/High/Medium/Low everywhere (Info removed; data migration `FourSeverityLevels` moves Info → Low, then the generated migration tightens the check constraint). Issued by also from CT logs (crt.sh/Cert Spotter issuer, wildcard fallback). Location: WHOIS resolves the domain (else www), IP lookups use ipinfo.io → freeipapi.com → ipapi.co, domain IPs first and a few right after each scan.
- **AssetScope table columns** (2026-12-03): every results table in the tool ends with Severity · Status · Date detected · Actions (catalog seed + frontend). WHOIS WatchGuard: Location (hosting city/country of the domain), Registered date, Expiry date with days left underneath, Date detected = first found. Subdomain Mapper: parent domain under each subdomain (note removed from the cell), "Issued by" = TLS certificate issuer captured during the HTTPS check; hosts that only resolve through wildcard DNS are no longer added (known ones turn Inactive). Needs the generated migration `TableColumnsAndTlsIssuer`.
- **Global Threat Map + CPanel overview fix** (2026-12-02): Worker geolocates public IPs of assets (ipapi.co, cached in `results.ip_locations`, 15-min job), `GET /api/v1/dashboard/threat-map`, dotted world map with blinking severity-coloured markers and detail cards on the workspace dashboard. CPanel overview returned 500 (EF could not sort the projected activity rows) – fixed; the page now shows an error instead of silent dashes. Needs the generated migration `IpLocations`.
- **Findings core v2 – data history** (2026-12-02, additive, existing data and APIs unchanged): finding key (many findings per asset), JSON evidence per finding, finding↔scan links, asset change history (snapshot only on change; 1-year retention job in the Worker; UPDATE blocked by trigger), new asset kinds (IpAddress, Service, MailDomain, Url, Certificate, Application), `GET /findings/{id}/history`, "Change history" in the drawer. Needs the generated migration `FindingHistory` (see docs/setup.md).
- **Backend organised per module** (2026-12-02): AssetScope code in `Modules/AssetScope/` in Api, Application and Infrastructure (own controllers per sub-module with their own Swagger group, scanners, rules, data sources, table columns, DI registration); shared scan engine and findings core unchanged; CPanel controllers one file each; same URLs (no frontend change). Pattern and "adding a module" checklist in `docs/foundation/01-solution-structure.md`.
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
  - Module pages: summary cards, charts (dependency-free SVG), results table with fixed formatting per column kind, details drawer; all values come from scan results (the "Sample data" preview was removed on 2026-12-02)
  - Reusable server-side DataTable (sort, paging, column visibility) with table state in the URL (validated)
  - Vitest tests: API errors, table params, dates, DataTable (incl. untrusted text rendered as text)

- **A15 completion – column definitions** (2026-11-29), migration pending:
  - `catalog.column_definitions` (key, header, kind, order, optional, sortable, visible) seeded for all 31 sub-modules
  - Columns returned inside `GET /api/v1/catalog/modules` (cached); frontend uses them and falls back to its built-in layout
  - Integration tests: every sub-module has columns, no duplicate keys, Open Ports columns in order

- **Phase B stage 1 – sign-in, activation and sessions – done, built and tested** (2026-11-29/30, `feature/b-identity`, not yet committed):
  - Spec: `docs/requirements/LOGIN-USER-MANAGEMENT-SPEC.md` v1.0 adopted into SRS v0.6 (FR-AUTH-01–16); SECURITY-REQUIREMENTS and DEVELOPMENT-PLAN B2–B6 updated; ADR 0005 (own user model + reviewed primitives instead of full ASP.NET Core Identity)
  - B1: `docs/security/THREAT-MODEL-AUTH.md` (STRIDE, controls mapped to tests)
  - B2: `identity.users` + `tenancy.organizations` (Pending invitation → Setup pending → Active → Disabled), PBKDF2 hasher (210k iterations, re-hash), password policy 12–128 + common-password list + HIBP range check; migrations `IdentityAndTenancy`, `SignInSessions`
  - B3: `/api/v1/auth/login` (customers) and `/api/v1/auth/admin/login` (Super Admin) with server-side Turnstile, per-account throttling + `auth` rate limit, generic errors, timing-equal unknown-account path
  - B4: JWT (24 h, audience per surface) + rotating refresh-token cookie (7 days) with reuse detection, per-request session check + idle timeout (30/15 min), CSRF double-submit + Origin check, sign-out
  - B5 (part): TOTP (RFC 6238, replay-protected, secret encrypted with Data Protection) enrolled during activation; 10 hashed recovery codes
  - B6 (part): restricted activation flow (temporary password → set password → enrol MFA → Active); invitation emails not built yet
  - B14: `create-super-admin` operator command; `scripts/setup-auth-secret.ps1` puts the JWT key in user-secrets
  - B13 (part): frontend `/login` + `/admin/login` (password → TOTP, activation with QR code), Turnstile widget, AuthProvider (access token in memory, restored from refresh cookie), `RequireSession` guards, sign-out in header
  - 2026-11-30 additions: temporary password stays valid until the own password is set (interrupted activation can restart; old step tokens die with the security stamp); `Auth:RequireMfa` switch – `false` only in `appsettings.Development.json`, API refuses to start with it off outside Development; accounts activated without MFA must enrol at next sign-in once it is on; brand sign-in pages (animated attack-surface illustration, live example-findings feed, white card, invisible-unless-needed Turnstile, reduced-motion respected)
  - Verified 2026-11-30: Release build, `dotnet format`, no pending EF model changes, 157 unit + 31 integration tests pass; frontend lint (no new warnings), Prettier, typecheck, build, 20 Vitest tests pass

- **Phase C (CPanel) – backend + frontend written** (2026-11-30, `feature/c-cpanel`, needs migration `CPanelAdmin` + build/test on the dev machine):
  - Domain: organisation subscription (plan, term, start/end in IST, amount, status Trial/Active/Paused/Expired/Cancelled), allowances, modules, scanning switch, soft delete; append-only `SubscriptionEvent` history; `Identifier` (catalogue type + rule, Pending/Verified/Rejected, soft delete); `ModuleScanSetting`; `Takedown`; append-only `AuditEntry`; user reference numbers
  - API `/api/v1/admin/*` (Super Admin policy only): overview, activity, organisations (list/create/get/update/delete/suspend/reactivate), subscription (manage/renew/pause/resume/history), scanning + per-module scan mode / scan requests, identifiers (add bulk/review/remove/types), users (invite with one-time temporary password, edit, suspend/reactivate, credential resend), takedowns (list/file/status)
  - Rules enforced server-side: unique names, catalogue modules and identifier rules, seat and identifier allowances (never below usage), trial amount 0, renewals must extend, scans only when active, audit entry for every change (never secrets)
  - Frontend CPanel pages call the API with server-side paging/search/filters; preview store removed
  - Security hardening: append-only triggers + REVOKE on `audit.entries` / `tenancy.subscription_events` (migration `AppendOnlyAuditTables`); 409 `concurrency_conflict` / `duplicate` without database details; soft delete via flag (no EF cascade on tracked users); threat model `docs/security/THREAT-MODEL-CPANEL.md`
  - Tests: `AdminApiTests` (integration, real PostgreSQL), `AdminDomainTests`, `AdminValidatorTests`, `AdminHandlerTests` (unit, in-memory store); frontend `format.test.ts`, `use-table-state.test.ts`, `AdminTable.test.tsx`, `InvitationDialog.test.tsx`, `RequireSession.test.tsx`. How to run: `docs/testing.md`

- **Workspace module tables aligned with the Threat360 template** (2026-11-30, frontend only, sample data in development builds):
  - Table: search, eye column menu, Status / Risk filters with Reset, sortable headers, coloured status select, "Page x of y · Total n entries" with 10 rows by default
  - Cells: sub-text line under values, View for long text, Click to reveal (explains permission + audit; nothing revealed until the API exists), Takedown on BrandGuard and Domain Impersonation, comments count
  - Comments & History popup (status changes recorded), Takedown confirmation, module risk badge, line charts (Activity Timeline, Risk Trend, Threat Detection Timeline)
  - Tests: `ModuleTable.test.tsx`, `RowDialogs.test.tsx`, `module-view.test.tsx`

- **Phase D foundation – permissions, /me, module access, tenant isolation** (2026-11-30, `feature/d-workspace-foundation`, needs migration `WorkspacePermissions`):
  - B9: `catalog.role_permissions` seeded from the SRS 2.2 matrix (`Permissions.DefaultMatrix`); `[RequirePermission]` checks permissions from the database (cached), never role names
  - `GET /api/v1/me` (user, organisation, plan, effective subscription status, enabled modules, permissions; no secrets, `no-store`)
  - `GET /api/v1/workspace/modules` and `/workspace/modules/{code}` – only the organisation's subscription; others 403 `module_disabled` (SEC-AZ-06)
  - `GET /api/v1/watchlist` and `/watchlist/{id}` – first tenant-scoped endpoints, through the global tenant filter; other organisations' IDs are 404
  - `/api/v1/catalog/modules` now requires sign-in (was anonymous until B9)
  - Frontend: header shows the organisation; sidebar shows subscribed modules and permitted pages; typed URLs to other modules show "Not part of your subscription"
  - Tests: `WorkspaceApiTests` (isolation suite: org A never sees org B, header spoofing ignored, 404 not 403, deny by default without an organisation), `PermissionMatrixTests`, `WorkspaceHandlerTests`, `access.test.ts`, `WorkspaceLayout.test.tsx`

- **B6 – invitation e-mails** (2026-11-30, needs migration `EmailDelivery`; off by default) – docs/email.md:
  - Transactional outbox `notifications.email_outbox`; background processor in the API (5 s poll, `FOR UPDATE SKIP LOCKED`, retries 1/5/15/60 min, failed after 5)
  - Temporary password created at send time (hash first); never in the API response, outbox, logs or audit when e-mail is on
  - Resend revokes the old password at once, cancels unsent e-mails, max 5 per user / 24 h; suspended users' e-mails are cancelled
  - SMTP via MailKit (Brevo `smtp-relay.brevo.com:587` STARTTLS; Mailpit locally: `docker compose --profile mail up -d mailpit`); settings validated at startup, plain SMTP only in Development
  - CPanel: dialog says "Invitation e-mail on its way" instead of showing a password; Users list shows the e-mail status
  - `Email:Enabled=false` keeps the manual flow unchanged
  - Tests: `EmailDeliveryTests`, `InvitationEmailTests`, `EmailMessageTests`, `AdminHandlerTests.EmailOn_*`, `InvitationDialog.test`, `format.test` (`invitationLine`)

- **B7 – password reset** (2026-12-01, needs migration `PasswordReset`) – docs/email.md "Password reset":
  - `POST /api/v1/auth/password/forgot` (CAPTCHA, always 202 with the same message, max 3 e-mails per account per hour) and `POST /api/v1/auth/password/reset` (single-use 30-minute token, password policy, ends all sessions, lifts sign-in block, keeps MFA)
  - Token created by the e-mail sender at sending time; only its SHA-256 hash stored (`identity.password_reset_tokens`); link carries it in the URL fragment
  - Branded reset e-mail; both e-mails now share `EmailDesign`
  - Frontend: `/forgot-password`, `/reset-password` (token removed from the address bar), "Forgot password?" on the customer login; shared form parts in `pages/auth/auth-ui.tsx` / `auth-helpers.ts`
  - Customer accounts only; Super Admins are reset by the operator
  - Tests: `PasswordResetTests` (token, user rules, e-mail), `EmailDeliveryTests.ForgotPassword_*` (end to end: single use, newest link only, rate limit, no enumeration, sessions end, no secrets in audit), `PasswordResetPages.test.tsx`

- **Team management for Org Admins** (2026-12-01, spec 2.2, FR-AUTH-12/14) – no migration:
  - `GET/POST /api/v1/team`, `PUT /team/{id}`, `POST /team/{id}/suspend|reactivate|resend-invitation`; permissions `users.manage` / `users.analyst.create` (Analysts: 403)
  - Organisation from the token only; role always Analyst (body ignored); other organisations' users 404; Org Admin accounts and the own account cannot be changed (403 `analysts_only`)
  - Reuses the CPanel use cases: seat allowance, invitation e-mails, resend limit, audit with the Org Admin as actor
  - Frontend: `/app/ops/users` (Users page): invite Analyst, rename, suspend/reactivate, resend; e-mail delivery status
  - Tests: `TeamApiTests` (isolation, mass assignment, permissions, suspend ends sessions), `TeamPage.test.tsx`

- **Lost authenticator – self-service by e-mail code** (2026-12-01, FR-AUTH-09; product decision: replaces the administrator reset, needs migration `LostAuthenticatorEmailCode`):
  - Sign-in → password → "No recovery codes? Get a code by email" → 6-digit code (10 min, single use, 5 tries, newest only, max 3 per hour) → new QR code → new recovery codes
  - `POST /api/v1/auth/mfa/lost` (needs the password step token) and `/auth/mfa/lost/verify`; code created by the e-mail sender, only a per-user hash stored (`identity.email_otps`); address shown masked
  - Effect: old authenticator and unused recovery codes removed, every session ends, security-notice e-mail; audited (`user.mfa-email-code-requested`, `user.mfa-self-reset`)
  - Customer accounts only (Super Admins: operator); recovery codes still work as before
  - Accepted risk: someone with both the password and the e-mail inbox can replace the authenticator (mitigated by the notice e-mail and limits)
  - Tests: `LostAuthenticatorTests` (integration), `EmailOtpTests`, `UserMfaResetTests`, `MfaResetEmailTests`

- **AssetScope – first module with real data** (2026-12-01, uncommitted; needs migration `AssetScopeScanning` + build/test on the dev machine) – docs/scanning.md, ADR 0006, `docs/security/THREAT-MODEL-SCANNING.md`:
  - Decisions (2026-12-01): native C# scanners instead of subfinder/dnsx/httpx containers; own PostgreSQL scan queue instead of Hangfire; Auto scans daily for both sub-modules; Onboarding scan when a domain is verified
  - Tables: `scanning.scans`, `scanning.scan_steps`, `results.assets`, `results.whois_records`, `results.findings`, `results.finding_events` (append-only: interceptor + trigger, migration `AppendOnlyFindingEvents`); platform settings `scanning.enabled` (kill switch), `scanning.daily-manual-limit`
  - Scan engine (Worker): `ScanProcessingService` (claims with SKIP LOCKED, lease + heartbeat, up to `Scanning:MaxParallelScans`), `AutoScanService` (daily Auto scans), pre-checks again at run time; Subdomain Mapper (CT logs + MX/NS → wildcard check → proof on two DoH resolvers → light probe 80/443 → rules → New/Active/Inactive, auto-resolve after 2 misses) and WHOIS WatchGuard (RDAP, port-43 fallback, 12 h reuse, change/expiry/lock/privacy rules)
  - CPanel API: `POST /admin/organizations/{id}/scans` (202 / 422 with reason), `GET /admin/scans`, `GET /admin/scans/{id}`, `POST /admin/scans/{id}/cancel`, `GET /admin/scanning`, `PUT /admin/scanning/kill-switch`; the old `…/scan-requests` route now queues too; scan rate limit; verifying a domain queues the Onboarding scan
  - Workspace API (generic `{module}/{sub}`): findings list (paging, sort, search, status/severity/state/expiry band), summary (always fresh, not cached), detail with evidence, events, status change, comments, CSV export (formula-safe, export rate limit), `GET /scans`
  - Frontend: module pages on live data (server-side table, cards/charts from the summary, evidence in the details drawer, history/comments, status changes, Export CSV, "Last scanned"); the sample-data toggle and generator were removed (2026-12-02), so every module shows only real scan data; CPanel Scans page (list, steps, cancel, kill switch) and Scans + Scan now on the organization's Modules tab
  - Tests: unit `AssetScopeRulesTests`, `FindingLifecycleTests`, `AdminHandlerTests` (Scan now, onboarding); integration `AssetScopeApiTests` (isolation, triage, summary/detail/export, scan controls, kill switch); frontend `findings-api.test.tsx`

- **Automatic identifier verification + first scans** (2026-12-02, no migration): identifiers added in the CPanel (new organization or later) are verified automatically (`IdentifierOnboarding`; the Super Admin who added them is the reviewer); a value another organization already has stays Pending with a note for a manual ownership check; right after saving, every scannable module in the plan gets its first (Onboarding) scan; the Worker (every 5 min) queues first scans that could not start then (future start date, scanning paused, module added later). Manual Verify/Reject and Scan now still work. Tests: `AdminHandlerTests` (auto-verify, shared value, cannot scan yet), `AssetScopeApiTests.NewOrganisation_IsScannedAutomatically_*`, `AnotherOrganisationsDomain_*`
- **Scanning fixes from the first real runs** (2026-12-02): scan progress saves no longer fail after the 1-minute lease heartbeat (concurrency token refreshed, `ScanJobSaving`); identifiers that are hosts below a registered domain are scanned properly (the identifier itself is a Subdomain Mapper row; WHOIS walks up to the registered domain); overlapping identifiers share one asset per host; Cert Spotter 429 is retried; Worker log file `logs/worker-*.log` (HttpClient noise off); CPanel warns when scans wait > 2 min (no Worker) and shows "Retrying"; identifiers of deleted organisations no longer block automatic verification
- **Alert IDs per organisation** (2026-12-02, needs migration `PerOrganizationAlertIds` + data migration `20261230000000_RenumberAlertIdsPerOrganization`): format `AS-SD-2612-0001` (prefix, yyMM of first detection in IST, number per organisation and sub-module from `results.finding_counters`); unique index now (organization_id, reference); global sequence `finding_reference_seq` removed; existing findings renumbered once
- **Skeleton loaders everywhere** (2026-12-01, frontend only): `components/ui/Skeleton.tsx` (shimmer, stops with reduced motion, one screen-reader "Loading…" per group); used by every CPanel table (`AdminTable`), `DataTable`, module tables, stat cards, charts, the module page, workspace dashboard, CPanel overview (cards + activity), organization detail, sidebar module menu, session check (app shell), evidence drawer, scan steps and the module picker; tests `Skeleton.test.tsx`

## Next tasks (close Phase A → M1)
1. Generate + apply migration `CatalogColumnDefinitions`; `dotnet build -c Release`, `dotnet test`, `dotnet format`
2. Frontend: `npm run lint`, `npm run build`, `npm test`
3. Unzip `solvosky-github-folder.zip` into the repo root (`.github/`), add `npm test` to the CI frontend job
4. Commit on `feature/a-frontend-foundation`, push, open PR into `develop`; CI must pass
5. Branch protection on `main` and `develop` (PR required, CI checks required)
6. Verify exit criteria: `/health/ready` (PostgreSQL + Redis), frontend loads the module menu through the Vite proxy
7. Confirm Phase B decisions: S1 Row-Level Security, S2 JWT signing, S3 token lifetimes, S7 breached-password check, SRS §11 #2 and #11; add Mailpit to docker-compose
8. Phase B remaining: commit + PR for `feature/b-identity`; B5 rest (admin-assisted MFA reset, re-authentication for sensitive actions); B6 invitation emails (Mailpit) + resend; B7 password reset; B8 memberships, `ICurrentUser`/`ICurrentOrganization`; B9 permissions + `/me`; B11 audit log; B12 isolation tests; FR-AUTH-11 session list/revoke (Settings → Security). Original order: B1 threat model → B14/B2 identity + first Super Admin → B3/B4 login + tokens → B5 MFA → B8 organisations → B9 permissions + `/me` → B11 audit log → B6/B7 invitations + reset → B12 isolation tests → B13 frontend auth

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
