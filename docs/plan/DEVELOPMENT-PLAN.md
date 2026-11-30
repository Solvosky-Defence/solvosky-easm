# SolvoSky Defender EASM – Development Plan

| Item | Value |
|---|---|
| Document version | 0.2 (draft) |
| Date | 2026-11-28 |
| Status | Draft – under review |
| Inputs | `docs/requirements/SRS.md` v0.5 · `docs/security/SECURITY-REQUIREMENTS.md` v0.1 · `docs/foundation/*` · `docs/adr/*` |

> **What this document is:** the order in which we build the product, what "finished" means for each step, and how we work day to day. Requirement IDs (`FR-*`, `NFR-*`, `SEC-*`) link every task to the SRS and the security requirements.
>
> **Estimates** assume **one full-time developer** with AI assistance and are rough (± 30 %). Re-estimate at the start of each phase.

---

## 1. Goals

1. Ship a **secure MVP** (Phases A–H + K): Super Admin Panel, organisation workspace, safe scan engine, unified findings and dashboard, the four EASM MVP modules, reports, takedowns and notifications.
2. Make security part of every phase: each phase has security tasks and exit criteria, not only Phase K.
3. Keep everything **dynamic**: modules, plans, permissions, scanners and settings are data (SRS 3.7, ADR 0002).
4. Keep the codebase simple enough for a small team: modular monolith, one use case per class, clear docs.

## 2. Timeline overview

| Phase | Name | Est. weeks | Cumulative | Milestone |
|---|---|---|---|---|
| A | Foundation (backend, frontend, CI, DB) | 3 | 3 | **M1 – Foundation ready** |
| B | Identity, MFA & tenancy | 3 | 6 | **M2 – Secure login & isolation** |
| C | Super Admin Panel v1 | 3.5 | 9.5 | |
| D | Workspace shell | 2.5 | 12 | **M3 – Platform shell demo** |
| E | Scan engine + AssetScope Subdomain Mapper | 4 | 16 | **M4 – First real scan** |
| F | Findings, Dashboard & auto scanning | 4 | 20 | |
| G | EASM MVP modules | 5 | 25 | **M5 – EASM feature-complete** |
| H | Operations (reports, PoA, takedowns, notifications, webhooks) | 3.5 | 28.5 | |
| K | Release hardening & go-live | 3 | 31.5 | **M6 – MVP go-live (pilot customer)** |
| I | Extended modules | 10–14 | – | Post-MVP releases |
| J | Later items | – | – | Backlog |

Phase K is scheduled right after H for the MVP release; Phases I and J follow as regular releases.

## 3. How we work

### 3.1 Git workflow
- Branches: `main` (released), `develop` (integration), `feature/<phase>-<short-name>` (e.g. `feature/a-logging`), `fix/<name>`, `hotfix/<name>` from `main`.
- **One small PR per task** (ideally < 400 changed lines), merged into `develop` with squash merge.
- Commit messages: Conventional Commits (`feat(api): …`, `fix(worker): …`, `docs: …`, `chore(ci): …`, `security: …`).
- Release: `develop` → `main` through a release PR at each milestone, tagged `v0.<milestone>.0`.
- Branch protection on `main` and `develop` (SEC-SDLC-01). GitHub 2FA for all org members (SEC-SDLC-12).

### 3.2 Work tracking
- GitHub Projects board with columns **Backlog → Ready → In progress → Review → Done**.
- One GitHub issue per task in this plan, labelled with phase (`phase:A`), area (`backend`, `frontend`, `infra`, `security`, `docs`) and requirement IDs in the description.
- Issue template sections: Goal · Requirement IDs · Acceptance criteria · Security notes · Out of scope.

### 3.3 Definition of Ready (before starting a task)
- Requirement IDs and acceptance criteria written.
- Open questions affecting the task answered (or a marked assumption accepted).
- For a new module or integration: short threat model written (SEC-SDLC-06).

### 3.4 Definition of Done (every task)
- Code follows the foundation documents; builds with zero warnings in Release.
- Unit tests for logic and validators; integration tests for endpoints (happy path, validation error, permission denied, other-organisation access → 404).
- **Security DoD checklist** passed (SECURITY-REQUIREMENTS §12).
- CI green (build, tests, lint, format, security gates).
- API documented in OpenAPI; UI has loading, empty and error states.
- Docs updated (foundation doc, SRS change history, ADR when a decision was made, `PROJECT_STATUS.md`).

### 3.5 Environments
| Environment | Where | When |
|---|---|---|
| Local | Laptop/desktop: Docker (PostgreSQL, Redis, later Mailpit, MinIO, ClamAV) + `dotnet run` + `npm run dev` | From Phase A |
| CI | GitHub Actions (PostgreSQL via Testcontainers or service container) | From Phase A |
| Staging | Same shape as production, test data only | From Phase D (basic), full in K |
| Production | Decided in Phase K (SRS 11 #10) | Phase K |

### 3.6 Hardware notes
Laptop has ~6 GB usable RAM: run only PostgreSQL + Redis in Docker, use VS Code for frontend work, keep pgAdmin and extra containers stopped. Heavier work (scanner containers in Phase E, full stack runs) is better on the desktop.

---

## 4. Phases in detail

Each phase lists tasks (one task ≈ one PR), the requirement IDs it covers, and exit criteria. Tick tasks off in this file or in the GitHub board.

### Phase A – Foundation (≈ 3 weeks) → M1

**Goal:** a secure, tested skeleton that every feature will reuse.

| # | Task | Covers |
|---|---|---|
| A1 | Repo hygiene: commit foundation/requirements/security/plan docs, remove WeatherForecast/UnitTest1 templates, update PROJECT_STATUS, add PR + issue templates, CODEOWNERS | Docs |
| A2 | **CI pipeline** (GitHub Actions): backend build + test, frontend lint + build + format check, `dotnet format --verify-no-changes`; branch protection | SEC-SDLC-01 |
| A3 | **CI security gates**: CodeQL (C#, TS), gitleaks, `dotnet list package --vulnerable`, `npm audit`, Dependabot config | SEC-SDLC-02/03 |
| A4 | Central Package Management (`Directory.Packages.props`), analyzers, local tool manifest (`dotnet-ef` 10.x) | Foundation 02 |
| A5 | Configuration & options validation, user-secrets setup | Foundation 03 |
| A6 | Serilog + request logging + correlation ID middleware (Api and Worker), log redaction rules | Foundation 04, SEC-LOG-01 |
| A7 | Global error handling → Problem Details, application exception types | Foundation 05 |
| A8 | API conventions: versioning, JSON settings, Guid v7, OpenAPI + Swagger UI (Development only) | Foundation 06 |
| A9 | Validation pipeline (FluentValidation filter + shared rules) | Foundation 07, SEC-IO-01 |
| A10 | Security headers, HTTPS/HSTS, CORS policy, forwarded headers | Foundation 08 |
| A11 | Rate limiting policies (configurable) | Foundation 09 |
| A12 | Health checks (`/health/live`, `/health/ready`) | Foundation 10 |
| A13 | Docker Compose verified; DB init script creating `easm_owner`/`easm_app` roles | Foundation 11/12 |
| A14 | EF Core: DbContext, snake_case, schemas, base entity + interceptor, tenant interfaces (`ITenantOwned`, `ICurrentOrganization`), first migration | Foundation 12 |
| A15 | **Catalogue tables** (schema `catalog`): module/sub-module/column definitions, identifier types, permissions, platform settings, feature flags + seed data; read endpoints with caching | SRS 3.7, ADR 0002 |
| A16 | HybridCache + Redis wrapper with org-scoped keys and tags | Foundation 13 |
| A17 | Paging, sorting, filtering building blocks (offset + keyset) | Foundation 14 |
| A18 | Frontend foundation: folders, React Router, TanStack Query, Axios client with Problem Details handling, layouts, theme, DataTable skeleton, Vitest | Foundation 15, ADR 0003 |
| A19 | Test infrastructure: integration tests with `WebApplicationFactory` + Testcontainers PostgreSQL, Shouldly | Foundation 02 |

**Exit criteria (M1):**
- CI runs on every PR with all security gates; `main`/`develop` protected.
- `/health/ready` reports PostgreSQL + Redis; errors are Problem Details with `traceId`; every response has security headers and correlation ID.
- First migration applies on a fresh database with seeded catalogues; `GET /api/v1/catalog/modules` returns the module registry from the DB (cached).
- Frontend starts, calls the API through the proxy and renders the registry-driven sidebar placeholder.

### Phase B – Identity, MFA & tenancy (≈ 3 weeks) → M2

**Goal:** nobody gets in without the right identity, and no organisation can see another.

| # | Task | Covers |
|---|---|---|
| B1 | Threat model for authentication & tenancy (STRIDE notes) | SEC-SDLC-06 |
| B2 | ASP.NET Core Identity on PostgreSQL (schema `identity`), account states (Pending → Setup pending → Active → Disabled), password policy + common-password list + **HIBP range check** | FR-AUTH-01/02/10/13/16, SEC-AUTH-01/02 |
| B3 | Sign-in for **two separate surfaces** (`/login` customers, `/admin/login` CPanel), **Cloudflare Turnstile** server-side check, throttling per account + IP (no permanent lockout), generic errors | FR-AUTH-01/03/15, SEC-AUTH-03/12/13 |
| B4 | JWT access tokens (24 h) + rotating refresh tokens (7 days) with family reuse detection, **per-request session check + idle timeout (30/15 min)**, session rotation, sign-out, revocation, CSRF on cookie endpoints | FR-AUTH-04/05/11, SEC-AUTH-06/07/08/14 |
| B5 | **TOTP MFA mandatory for all roles** (QR + manual key, replay protection, encrypted secret), recovery codes, admin-assisted MFA reset, re-authentication for sensitive actions | FR-AUTH-09/12, SEC-AUTH-05/11 |
| B6 | Invitations with 24 h temporary password (Mailpit locally), **restricted activation session** (set password → enrol MFA → Active), resend invalidates previous credentials | FR-AUTH-06/06a–c/13 |
| B7 | Password reset flow | FR-AUTH-07, SEC-AUTH-09 |
| B8 | Organisations & memberships tables; `ICurrentUser`/`ICurrentOrganization`; global tenant filter; `X-Organization-Id` for Super Admin only | FR-ROLE-01–04, SEC-AZ-03/04 |
| B9 | **Permission-based authorization** from data (permissions + role_permissions seed), policy provider, `GET /api/v1/me` with effective permissions | FR-ROLE-05/07, SEC-AZ-01/02 |
| B10 | Evaluate PostgreSQL Row-Level Security for tenant tables (ADR) | SEC-AZ-08 |
| B11 | **Audit log**: append-only table + DB grants, hash chain, writer service used inside transactions, events for all auth actions | FR-AUD-01–05, SEC-LOG-02/03 |
| B12 | **Tenant isolation & authorization test suite** (runs in CI for every endpoint) | NFR-SEC-01, SEC-AZ-07 |
| B13 | Frontend: login, MFA challenge/enrolment, first-login, forgot/reset password pages; auth state in memory; route guards | Foundation 15 |
| B14 | Seed: first Super Admin created by a one-time CLI command (no default password in code) | SEC-AUTH-11 |

**Exit criteria (M2):** Super Admin cannot sign in without MFA; refresh-token reuse revokes the session family; isolation tests prove org A cannot read/write org B; all auth events in the audit log with a valid hash chain.

### Phase C – Super Admin Panel v1 (≈ 3.5 weeks)

| # | Task | Covers |
|---|---|---|
| C1 | Admin layout (SUPERADMIN badge, sidebar from registry) | FR-UI-01/02 |
| C2 | Organizations list/search/filter, **one-form create** (plan, period, modules, allowances, identifiers, first Org Admin invite), Manage page with summary cards and tabs, suspend/reactivate, per-org allowances, org activity tab | FR-ADM-ORG-01–08 |
| C3 | Users across organisations: invite, role change, suspend, **invitation status + credential resend**, force reset, per-role allowance checks; Super Admin management | FR-ADM-USR-01–05 |
| C4 | Identifiers: **8 types with validation, multi-add editor** + bulk paste, verification queue (approve with evidence / reject with reason), exclusions | FR-ADM-IDN-01–03, FR-WL-01/02a/05–07, SEC-SCN-01 |
| C5 | Plans & subscriptions (data-driven): durations (trial / 1 y / 3 y / custom), INR amount, statuses incl. Paused, renew, pause/resume, subscription history, daily expiry job, expiry reminders, allowance and quota enforcement | FR-ADM-SUB-01–10, FR-DYN-02 |
| C6 | Module management per organisation (overrides) | FR-ADM-ORG-04, FR-DYN-03 |
| C7 | **Platform settings** pages for catalogues (modules, identifier types, settings, feature flags) with audit of old/new values | FR-ADM-SET-01/02, FR-DYN-13 |
| C8 | Activity (platform audit log) page | FR-ADM-ACT-01 |
| C9 | Overview KPIs + live recent activity (SignalR) | FR-ADM-OV-01–03 |

**Exit criteria:** Super Admin can onboard an organisation end-to-end (create org → invite Org Admin → add & verify identifiers → enable modules), and every step is audited.

### Phase D – Workspace shell (≈ 2.5 weeks) → M3

| # | Task | Covers |
|---|---|---|
| D1 | Workspace layout: header (org dropdown for Super Admin, bell, theme, user menu), API-driven sidebar | FR-UI-04/05, FR-ROLE-03 |
| D2 | In-app notifications (SignalR hub with auth, unread count) | FR-NOT-01/02 |
| D3 | Watch List (read-only for org users; edit for Super Admin with the multi-add editor) | FR-WL-01–07 |
| D4 | Org Users page (Org Admin invites/suspends Analysts, last Org Admin rule) | FR-OU-01/02 |
| D5 | Settings: profile, password, **MFA & sessions**, organisation profile | FR-SET-01/04/05, SEC-AUTH-10 |
| D6 | Audit Log page (cards, stream table, filters, export CSV) | FR-AL-01–04 |
| D7 | Module placeholder pages ("Coming soon" from registry status) | FR-DYN-01 |
| D8 | Staging environment (basic) + OWASP ZAP baseline scan | SEC-SDLC-08 |

**Exit criteria (M3):** clickable product shell for all three roles, with correct menus and permissions; ZAP baseline has no high findings.

### Phase E – Scan engine (≈ 4 weeks) → M4

| # | Task | Covers |
|---|---|---|
| E1 | Threat model for scanning (abuse, SSRF, untrusted output) | SEC-SDLC-06 |
| E2 | Hangfire in Worker (PostgreSQL storage), job queues, correlation ID propagation | FR-SCN-02 |
| E3 | Scanner and scan-profile catalogues (data), scan + scan step entities, lifecycle states | FR-DYN-06/07, FR-SCN-05/13 |
| E4 | **Scope engine**: verified-only, exclusions, derived-asset rules, private-range block list, run-time re-check | FR-SCN-01/09–11, SEC-SCN-01–04 |
| E5 | Scanner container runner: pinned images, non-root, read-only, resource limits, no internal network; results via queue; output schema validation & size limits | FR-SCN-08/12, SEC-SCN-07/10/12 |
| E6 | Rate limits/timeouts per target and organisation; identifying User-Agent; egress config | FR-SCN-04/14, SEC-SCN-06/08 |
| E7 | **AssetScope – Subdomain Mapper** end-to-end (passive enumeration + DNS resolution + HTTP probe), assets with first/last seen | 5.4, FR-MOD-07 |
| E8 | Scan start (Super Admin only): Run Scan dialog with profiles, **Modules & scanning tab with Manual "Scan now" per module**, pre-queue checks (subscription, quota, pause), live progress (SignalR), pause/resume/cancel/retry, scan history, **kill switch** | FR-DSH-06, FR-SCN-06/16/17/19/20, FR-ADM-SCN-03/04 |
| E9 | Scans & costs page (compute time + provider usage) | FR-ADM-SCN-01/02, FR-INT-04 |
| E10 | Scan audit events | FR-SCN-07, SEC-SCN-11 |

**Exit criteria (M4):** a verified domain is scanned in isolated containers, subdomains appear in the workspace, an unverified/excluded/private target is provably refused (tests), kill switch stops everything within seconds.

### Phase F – Findings, Dashboard & auto scanning (≈ 4 weeks)

| # | Task | Covers |
|---|---|---|
| F1 | Finding definitions catalogue + unified findings table, fingerprints, re-open logic | FR-MOD-09/11, FR-DYN-08 |
| F2 | Evidence storage and download (masking + reveal audit) | FR-MOD-06/10, SEC-AZ-09 |
| F3 | Status workflow, history, comments, bulk actions | FR-MOD-03/04/12 |
| F4 | Generic module page: summary cards + DataTable from column metadata, row detail drawer, exports (CSV, formula-injection safe) | FR-MOD-01/02, FR-DYN-15, SEC-IO-05 |
| F5 | Risk scoring (configurable weights), daily snapshots | FR-DSH-08, FR-DYN-09 |
| F6 | Dashboard: header, Security Overview + Posture gauges, counters, module risk cards, high-priority alerts, heatmap, trends, recent changes, **global threat map** (GeoIP ADR) | FR-DSH-01–05/07/09–11 |
| F7 | **Auto scanning** per module (Hangfire recurring jobs), intervals limited by plan, skipped-run reasons | FR-SCN-18/19, FR-ADM-SCN-05 |
| F8 | **Unified Findings page** + investigation drawer (evidence, timeline, IP intel from own data), **assignee** | FR-FND-01–06 |
| F9 | Command palette / quick search | FR-UI-08 |

### Phase G – EASM MVP modules (≈ 5 weeks) → M5

For each module: confirm sub-pages and fields → threat model (if new tool) → ADR for tool choice → scanner → findings definitions → UI → tests.

| # | Task | Covers |
|---|---|---|
| G1 | SurfaceWatch – Open Ports (top ports, service detection) | 5.4 |
| G2 | SurfaceWatch – CertPulse (TLS/certificates) | 5.4 |
| G3 | SurfaceWatch – Header Health | 5.4 |
| G4 | SurfaceWatch – Subdomain Takeover (dangling CNAME fingerprints) | 5.4 |
| G5 | SurfaceWatch – WAFlyzer | 5.4 |
| G6 | MailShield – SPF, DKIM (selectors), DMARC, Mail Server Health | 5.4 |
| G7 | InfraSight – Tech Stack (versions, outdated/EOL status) | 5.4 |
| G8 | AssetScope – WHOIS WatchGuard (expiry alerts) | 5.4 |

**Exit criteria (M5):** all MVP sub-pages show real data from a test organisation's verified assets, findings flow into the dashboard and workflow.

### Phase H – Operations (≈ 3.5 weeks)

| # | Task | Covers |
|---|---|---|
| H1 | Secure file storage (MinIO locally), upload pipeline with type/magic-byte checks and ClamAV | SEC-IO-06 |
| H2 | **Power of Attorney page** (upload, review, versions, expiry) + Takedown Requests (workspace + admin) | FR-POA-01–04, FR-TKD-01–04, FR-ADM-TKD-01 |
| H2a | Executive Security Report (dashboard PDF) | FR-DSH-07a |
| H3 | Reports: PDF/CSV generation in Worker, history, schedules | FR-RPT-01–03 |
| H4 | Email notifications, templates (catalogue), preferences, notification rules, de-duplication/digest | FR-NOT-03–06, FR-DYN-10 |
| H5 | **Webhooks**: signed payloads, retries, delivery log, SSRF-safe client | FR-INT-01, SEC-IO-07 |
| H6 | Data retention jobs | FR-AUD-04, SEC-DATA-07 |

### Phase K – Release hardening & go-live (≈ 3 weeks) → M6

| # | Task | Covers |
|---|---|---|
| K1 | Hosting decision + production infrastructure (separate scanner host/egress IP), secret manager | SRS 11 #10, SEC-DATA-05 |
| K2 | CD pipeline: build images, Trivy scan, SBOM, migrations as a separate step, deploy to Staging then Production | SEC-SDLC-04/05, foundation 12 |
| K3 | TLS, HSTS, frontend CSP, encrypted backups + restore test, monitoring & alerting | SEC-DATA-01/02/08, SEC-LOG-07 |
| K4 | Performance test (1 M findings per org) and tuning | NFR-PERF-01 |
| K5 | ASVS L2 self-assessment checklist; fix gaps | NFR-SEC-06 |
| K6 | **Independent penetration test**; fix or formally accept findings | SEC-SDLC-09 |
| K7 | security.txt, vulnerability disclosure, incident runbook, scanner abuse contact page | SEC-SDLC-10, SEC-SCN-13 |
| K8 | Legal review: terms, scanning authorisation template, privacy notice, CERT-In/DPDP obligations | NFR-COMP-01 |
| K9 | Pilot customer onboarding | – |

### Phase I – Extended modules (post-MVP, ≈ 10–14 weeks)
VulnIntel (safe templates allow-list), RepuTrac, BrandGuard (typosquats, fake sites with screenshots, rogue apps, code exposure, social presence), Threat Intelligence feed, InfraSight Historic IP, MailShield DMARC Reports, public API keys. Each module starts with provider selection (cost, licence, data quality) and a threat model.

### Phase J – Later
Supply Chain, Dark Web, DNS TXT auto-verification, custom roles, Slack/Teams/WhatsApp, SIEM connectors, MSSP/partner role.

---

## 5. Testing strategy

| Level | Tool | What | Gate |
|---|---|---|---|
| Unit | xUnit + Shouldly | Domain rules, validators, risk scoring, scope engine | CI |
| Integration | WebApplicationFactory + Testcontainers PostgreSQL | Every endpoint: success, 400, 401, 403, cross-tenant 404 | CI |
| Authorization matrix | Generated tests from the permission catalogue | Each role × each endpoint | CI |
| Frontend unit | Vitest + Testing Library | Hooks, forms, DataTable | CI |
| E2E | Playwright | Login + MFA, onboarding, scan → finding → status change | CI (nightly from Phase D) |
| Security | CodeQL, gitleaks, dependency + container scans, ZAP baseline | See SECURITY-REQUIREMENTS §11 | CI / Staging |
| Performance | k6 or NBomber | List endpoints at 1 M findings | Phase K |

Coverage target: ≥ 80 % for Domain and Application layers; 100 % of endpoints covered by authorization/isolation tests.

## 6. Risks and mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| Scanning a target without authorisation (legal risk) | Critical | Verified-only scope engine, PoA/evidence on verification, run-time re-check, kill switch, legal review (K8) |
| Platform abused to attack third parties | Critical | Only Super Admin adds identifiers, isolated scanners, rate limits, published egress IP and abuse contact |
| Cross-tenant data leak | Critical | Tenant filter + RLS evaluation + isolation test suite in CI |
| Limited laptop RAM slows development | Medium | Minimal Docker set, heavier work on desktop, scanners tested on desktop/staging |
| One-developer bottleneck / scope creep | High | Strict phase scope, MVP list frozen per milestone, small PRs |
| Third-party API cost or rate limits | Medium | Provider definitions with quotas and cost tracking; free tiers first |
| Scanner tools change licence or behaviour | Medium | Pinned versions, ADR per tool, wrapper interface so tools can be replaced |
| Requirements still marked [ASSUMPTION] | Medium | Review SRS §11 at the start of each phase; nothing marked [TBD] is built |

## 7. Decisions needed soon

| When | Decision | Proposal |
|---|---|---|
| Before Phase A ends | Confirm proposed defaults in SRS §11 (#2, #3, #6, #9, #11) | As proposed |
| Phase B | Row-Level Security (S1), JWT signing (S2), token lifetimes (S3) | Security doc §14 |
| Phase E | Scanner tool choices per module | ADR per tool |
| Phase H | File storage (S5) | MinIO locally, object storage in production |
| Phase K | Hosting and secret manager | India region VM + separate scanner host |

## 8. Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | First plan: phases A–K with tasks, exit criteria, estimates, workflow, testing strategy, risks |
| 0.2 | 2026-11-28 | Aligned with SRS v0.5 (template review): richer C2–C5, Manual scanning in E8, auto scanning F7, Findings page F8, command palette F9, PoA page H2, executive report H2a; C +0.5 week, F +1 week (MVP ≈ 31.5 weeks) |
