# SolvoSky Defender EASM – Software Requirements Specification (SRS)

| Item | Value |
|---|---|
| Document version | 0.6 (draft) |
| Date | 2026-11-29 |
| Status | Draft – under review |
| Repository | https://github.com/Solvosky-Defence/solvosky-easm |
| Related documents | `docs/security/SECURITY-REQUIREMENTS.md` (security controls, `SEC-*` IDs) · `docs/plan/DEVELOPMENT-PLAN.md` (phases, tasks) · `docs/foundation/*` (implementation rules) · `docs/adr/*` (decisions) |

> **How to read this document**
> - **Source of truth:** SolvoSky's own design (screenshots of the previous build). The Lovable "Threat360" prototype is a *visual reference only*.
> - Items marked **[ASSUMPTION]** are proposed defaults that still need confirmation (see Section 11).
> - Items marked **[TBD]** are not yet defined and must not be built until they are.
> - Requirement IDs (e.g. `FR-AUTH-01`) are used to link requirements to code, tests and tickets.

---

## 1. Introduction

### 1.1 Purpose
SolvoSky Defender EASM is a multi-tenant **External Attack Surface Management** platform. It continuously discovers an organisation's internet-facing assets, detects exposures and vulnerabilities on them, tracks changes over time, and supports triage, reporting and takedown workflows.

### 1.2 Scope
The product has two areas inside one web application:

1. **Super Admin Panel** (`/admin/*`) – platform administration of all organisations, users, identifiers, subscriptions, takedowns, activity and scan costs.
2. **Organisation Workspace** (`/app/*`) – the security tool used by an organisation: dashboard, security modules, and operations.

### 1.3 Out of scope (current release)
- Dark Web module (planned for a later phase).
- Supply Chain module functionality (shown in the menu as a placeholder only).
- Support tickets (shown in the Threat360 template; proposed for Phase J – see 11 #16).
- Online payment processing (subscriptions are managed manually).
- Native mobile apps.

### 1.4 Product principles
1. **Security first** – SolvoSky is a security product and must meet the controls in `docs/security/SECURITY-REQUIREMENTS.md` (target: OWASP ASVS Level 2, Level 3 for authentication, tenant isolation and audit). Where this SRS and the security document disagree, the stricter rule wins.
2. **Dynamic by design** – modules, sub-pages, plans, identifier types, permissions, scanners, scan profiles, finding types, notification channels and settings are **data stored in the database and served by the API**, not lists hard-coded in the frontend or backend. Adding a sub-page, changing a plan or tuning a scanner must not need a frontend release (see 3.7).
3. **Evidence-based** – every finding carries its evidence, source and timestamps; every decision carries its actor and reason.
4. **Safe scanning** – only verified, authorised targets are scanned, with non-destructive techniques (Section 6).

### 1.5 Reference products
Market reference: TechOwl SHIELD (EASM, dark web and brand monitoring, DMARC+). Capabilities seen there and adopted in this version: DKIM and email-health checks, severity × age risk heatmap and trends, alert delivery to external systems (webhook/SIEM), downloadable evidence. Visual reference: Lovable "Threat360" prototype (workspace) and the "Solvosky ASM C-Panel" prototype (Super Admin Panel). Their reviewed feature inventory and the decisions taken from them are in `docs/requirements/TEMPLATE-REVIEW.md`. Neither is a specification; SolvoSky's own design remains the source of truth.

### 1.6 Glossary
| Term | Meaning |
|---|---|
| Organisation (tenant) | A customer workspace. All of its data is isolated from other organisations. |
| Identifier | A target the organisation wants monitored (domain, IP, subdomain, app URL, email, keyword, BIN …). Listed in the Watch List. |
| Verified identifier | An identifier whose ownership/authorisation has been approved. Only verified identifiers may be actively scanned. |
| Asset | Something discovered from an identifier (subdomain, IP address, open port, certificate, technology …). |
| Finding | A detected issue on an asset (e.g. expired certificate, open admin panel, missing DMARC). |
| Module / Sub-module | A functional area of the tool (e.g. SurfaceWatch) and its pages (e.g. Open Ports). |
| Scan | A job that collects data for one or more modules on verified identifiers. |
| Takedown | A request to remove impersonating or malicious content (fake site, rogue app, fake social profile). |
| PoA | Power of Attorney – legal document authorising SolvoSky to act (e.g. file takedowns) for the organisation. |
| Permission | A named right such as `findings.status.change`. Roles are sets of permissions (stored as data). |
| Module registry | Database tables describing modules, sub-pages, their routes, columns and which plans enable them. |
| Scanner / Scan profile | A scanner is one data-collection tool (e.g. subdomain enumeration); a scan profile is a named, configurable set of scanners with limits. |
| Finding definition | Catalogue entry describing a type of finding (code, title, default severity, description, remediation). |
| Webhook | An HTTPS endpoint of the customer that receives signed event messages (e.g. new critical finding). |

---

## 2. Users and Roles

### 2.1 Roles
| Role | Belongs to | Summary |
|---|---|---|
| **Super Admin** | The platform (no single organisation) | Full access to the Super Admin Panel and to **every** organisation's workspace. |
| **Org Admin** | Exactly **one** organisation | Full access to their own organisation's workspace, including users, Watch List and settings. |
| **Security Analyst** | Exactly **one** organisation | Works under the Org Admin. Monitors their own organisation's modules and acts on results: status changes, comments, takedown requests. |

- `FR-ROLE-01` A non–Super Admin user belongs to exactly one organisation and one role.
- `FR-ROLE-02` A Super Admin is not a member of any organisation and can access all of them.
- `FR-ROLE-03` In the workspace header, **only Super Admins** see an organisation dropdown listing all organisations; selecting one opens that organisation's workspace. Each switch is recorded in the audit log.
- `FR-ROLE-04` Org Admins and Analysts never see the organisation dropdown, other organisations' names or data.

### 2.2 Permission matrix
| Capability | Super Admin | Org Admin | Security Analyst |
|---|---|---|---|
| Access Super Admin Panel | ✅ | ❌ | ❌ |
| Switch between organisations | ✅ | ❌ | ❌ |
| Create / edit / suspend organisations | ✅ | ❌ | ❌ |
| Manage plans, subscriptions, module access | ✅ | ❌ | ❌ |
| Approve / reject identifiers | ✅ | ❌ | ❌ |
| Create Org Admins | ✅ (any org) | ❌ | ❌ |
| Create Security Analysts | ✅ (any org, from Admin Panel) | ✅ (own org) | ❌ |
| Suspend / change roles of users | All orgs | Own org (Analysts) | ❌ |
| Add / pause / remove Watch List identifiers | ✅ (Admin Panel and workspace Watch List) | ❌ | ❌ |
| View Watch List | ✅ | ✅ (read-only) | ✅ (read-only) |
| View dashboard, modules, findings | ✅ | ✅ | ✅ |
| Change finding status, add comments on module results | ✅ | ✅ | ✅ |
| Assign findings to a user of the organisation | ✅ | ✅ | ✅ (to self) **[ASSUMPTION]** |
| Start scans (verified identifiers only) | ✅ | ❌ | ❌ |
| Create takedown requests | ✅ | ✅ | ✅ |
| Upload Power of Attorney | ✅ | ✅ | ❌ **[ASSUMPTION]** |
| Generate / export reports (PDF/CSV) | ✅ | ✅ | ✅ |
| View organisation audit log | ✅ (all orgs) | ✅ (own org) | ✅ (own org) |
| Organisation settings | ✅ | ✅ | ❌ |
| Platform-wide activity, scans & costs | ✅ | ❌ | ❌ |

- `FR-ROLE-05` Permissions are enforced by the API on every request. Hiding a menu item is not sufficient.
- `FR-ROLE-06` Menu items the user has no permission for are not shown.
- `FR-ROLE-07` The matrix above is implemented as **data**: a `permissions` catalogue and a `role_permissions` mapping seeded by migration. Code checks permissions (`can("findings.status.change")`), never role names. The API returns the signed-in user's effective permissions so the UI can adapt.
- `FR-ROLE-08` Custom roles per organisation (e.g. "Read-only auditor") **[later phase]** – the data model must allow it from the start.

### 2.3 Onboarding flow
1. **Super Admin** creates the organisation in the Admin Panel (4.2) and enters the Org Admin's name and email.
2. The system emails the **Org Admin** an invitation with the sign-in link and a temporary password (`FR-AUTH-06`).
3. The Org Admin completes **activation** (`FR-AUTH-13`): signs in with email + temporary password + CAPTCHA, sets a new password, enrols the authenticator app (QR code + 6-digit code), and only then lands in the workspace Dashboard of their organisation.
4. All identifiers (Watch List) are added **only by the Super Admin**, during onboarding in the Admin Panel or later. The Super Admin records the authorisation and verifies them, runs scans, and results appear module- and sub-module-wise in the workspace.
5. The **Org Admin** adds **Security Analysts** from workspace → Users (5.5.2). The **Super Admin** can also add Security Analysts to any organisation from Admin Panel → Users or Organizations → Manage → Users.
6. Each new Security Analyst receives the same invitation email and the same activation flow (`FR-AUTH-13`). Analysts can never invite users.
7. Security Analysts monitor the organisation's modules and, on each result row, change status, add comments and raise takedown requests.

---

## 3. Common Application Features

### 3.1 Authentication
- `FR-AUTH-01` Users sign in with email, password, **CAPTCHA** (Cloudflare Turnstile, validated server-side, `FR-AUTH-15`) and **TOTP code**. Customers (Org Admin, Analyst) use the workspace login `/login`; Super Admins use a **separate CPanel login** `/admin/login` (admin email, password, CAPTCHA, TOTP). Customer accounts are rejected on the CPanel login and Super Admin accounts on the customer login, with the same generic error. No public sign-up.
- `FR-AUTH-02` Passwords are hashed (ASP.NET Core Identity); never stored or logged in plain text.
- `FR-AUTH-03` Failed sign-in, TOTP, password-reset and invitation-resend attempts are throttled **per account and per IP** with progressive delays and temporary restrictions (default: after 5 failures in 15 minutes); no permanent lockout an attacker could trigger. Rate limits apply independently of CAPTCHA.
- `FR-AUTH-04` Access token (JWT, 24 h, configurable) + rotating refresh token (7 days absolute) in an httpOnly, Secure, SameSite=Strict cookie. **Idle timeout**: 30 minutes for customers, 15 minutes for Super Admins (CPanel), enforced server-side by the per-request session check (SEC-AUTH-06/12). The session ID is rotated after authentication.
- `FR-AUTH-05` Sign out revokes the refresh token.
- `FR-AUTH-06` Users are created by invitation email containing a **temporary password** (see 2.3).
- `FR-AUTH-06a` Temporary passwords are randomly generated, strong, single use, valid for **24 hours** (configurable), stored only as a hash, and never shown in the UI or logs. Permanent passwords are never emailed.
- `FR-AUTH-06b` A temporary password only opens a **restricted activation session** (no module or API access) – see `FR-AUTH-13`. It is invalidated after the first successful use, so it cannot be replayed.
- `FR-AUTH-06c` An administrator (Super Admin, or Org Admin for their Analysts) can resend the invitation, which issues a new temporary password and **invalidates all previous ones**. Expired or already used invitations are rejected.
- `FR-AUTH-07` Forgot password: single-use reset link valid 30 minutes, sent to the registered email; the response never reveals whether the email exists. Reset **does not bypass MFA** (the user still needs the TOTP code to sign in) and revokes all sessions.
- `FR-AUTH-08` Suspended/disabled users or users of suspended organisations cannot sign in; their existing sessions are revoked immediately.
- `FR-AUTH-09` Multi-factor authentication with a Google Authenticator-compatible app (TOTP, 6 digits, 30 s) is **mandatory for every role** and enrolled during activation. MFA secrets are encrypted at rest, a code is accepted only once (replay rejected), and attempts are throttled. 10 single-use recovery codes (hashed) are shown once at enrolment. **Lost authenticator**: recovery code, or administrator-assisted reset (Super Admin for Org Admins, Super Admin/Org Admin for Analysts) which revokes all sessions and forces MFA re-enrolment at next sign-in.
- `FR-AUTH-10` Password policy: minimum 12 / maximum 128 characters, no composition rules, no forced periodic change; rejects the common-password list, passwords containing the email or organisation name, and **known breached passwords** (`FR-AUTH-16`) (SEC-AUTH-02).
- `FR-AUTH-11` Sessions are revoked on sign-out, password change/reset, role change and suspension (SEC-AUTH-08). Users can view and revoke their active sessions (Settings → Security).
- `FR-AUTH-12` Sensitive actions (create Super Admin, change roles, disable MFA, global scan kill switch) require re-authentication (password + MFA) within the last 5 minutes.
- `FR-AUTH-13` **Account states and activation.** `Pending invitation` → (temporary password used) → `Setup pending` (restricted activation session: only *set new password* and *enrol MFA* are allowed, valid 30 minutes) → `Active` → `Disabled`. Users who are not Active can never reach the dashboard or any module API. If activation cannot resume (expired invitation), a new invitation must be sent.
- `FR-AUTH-14` Organisation Admins see and manage **only their own organisation's users**. Analysts receive no user lists, user counts or user-management data – not in the UI and not by direct API calls (403).
- `FR-AUTH-15` CAPTCHA: **Cloudflare Turnstile** on both login pages (and forgot-password); the token is verified server-side with the secret key (never trusted from the browser), single use, bound to the expected hostname and action. If Turnstile cannot be reached the login fails closed with a retry message. Turnstile's test keys are used in Development and automated tests.
- `FR-AUTH-16` Breached-password check: new and changed passwords are checked against **Have I Been Pwned Pwned Passwords** using the k-anonymity range API (only the first 5 hex characters of the SHA-1 hash leave the server, with response padding). A local common-password list is always checked as well. If the API is unavailable, the local list still applies and the event is logged (fail-open only for the breach API, never for the other rules).

### 3.2 Layout
- `FR-UI-01` Two layouts: Super Admin Panel layout and Workspace layout.
- `FR-UI-02` Collapsible left sidebar with SolvoSky logo; Super Admin Panel shows a **SUPERADMIN** badge.
- `FR-UI-03` Sidebar footer shows the signed-in user (name, role).
- `FR-UI-04` Workspace header: organisation dropdown (Super Admin only), notifications bell with unread count, light/dark theme toggle, user menu (profile, sign out).
- `FR-UI-05` Workspace sidebar is generated from the module registry, filtered by enabled modules and the user's role.
- `FR-UI-06` Responsive for desktop and tablet; accessible (keyboard navigation, labels, contrast).
- `FR-UI-07` Every data page has loading, empty and error states.
- `FR-UI-08` **Command palette / quick search** (Ctrl+K): jump to any page the user may open and search findings, assets and identifiers of the current organisation (results respect permissions and tenant isolation).
- `FR-UI-09` A **"Real-time monitoring"** status indicator in the workspace header shows whether live updates (SignalR) are connected.

### 3.3 Data tables (all list pages)
- `FR-TBL-01` Server-side pagination; maximum page size 100.
- `FR-TBL-02` Server-side search and filters; sorting only on allowed columns.
- `FR-TBL-03` Columns can be shown/hidden (eye icon) and filtered (filter icon).
- `FR-TBL-04` Page, sort and filters are kept in the URL so views can be shared and survive refresh.
- `FR-TBL-05` Export of the current filtered view (CSV; PDF where specified).

### 3.4 Date and time
- `FR-TIME-01` All timestamps are stored in UTC.
- `FR-TIME-02` Displayed in IST (Asia/Kolkata) by default, with UTC shown as secondary text where the design shows it (e.g. Audit Log). User/org time zone setting **[TBD]**.

### 3.5 Notifications
- `FR-NOT-01` In-app notifications (bell) for: scan completed/failed, new critical/high findings, identifier verified/rejected, takedown status change.
- `FR-NOT-02` Real-time delivery (SignalR) while the user is online.
- `FR-NOT-03` Email notifications per user preference (Settings).
- `FR-NOT-04` Notification **channels** are configurable per organisation (data-driven): in-app, email, **webhook** (Phase H); Slack / Microsoft Teams and WhatsApp **[later phase]**.
- `FR-NOT-05` **Notification rules** per organisation: event type + minimum severity + module → channels (e.g. "Critical findings in SurfaceWatch → email + webhook").
- `FR-NOT-06` Duplicate suppression: the same finding does not alert again until its status or severity changes; daily digest option.

### 3.6 Audit logging
- `FR-AUD-01` Every security-relevant action writes an audit event: sign-in/out, failed sign-in, user and role changes, organisation changes, identifier changes and verification decisions, scans (started/completed/failed), finding status changes, comments, takedowns, exports, settings changes, Super Admin organisation switches.
- `FR-AUD-02` Each event stores: UTC timestamp, event code (e.g. `Scan.Failed`), display name (e.g. "Discovery Scan Failed"), category (e.g. SCANNING, SECURITY INTEL, USER GOVERNANCE), actor (user or service), actor role, organisation, target entity type and ID, details (structured), source IP.
- `FR-AUD-03` Audit events are **append-only**: the application has no update or delete capability, enforced at database permission level.
- `FR-AUD-04` Retention: at least 1 year online, then archived; never less than 180 days **[ASSUMPTION – confirm with legal, see 11 #9]**.
- `FR-AUD-05` Tamper evidence: each audit event stores a hash chained to the previous event; a scheduled job verifies the chain (SEC-LOG-03).

### 3.7 Dynamic configuration (no hard-coded catalogues)
All catalogues below live in the database, are seeded by migrations, cached (foundation 13) and served by the API. Super Admins edit them from the Admin Panel (Platform settings) where marked ✏️; others change only through reviewed migrations.

| Catalogue | Contents | Editable in UI |
|---|---|---|
| `FR-DYN-01` Module registry | Modules, sub-pages, display order, icon key, route key, release status (Active / Beta / Coming soon / Hidden), required permissions | ✏️ status, order, names |
| `FR-DYN-02` Plans | Plan name, default identifier allowance, default Org Admin and Analyst allowances, enabled modules, monthly scan quota, minimum auto-scan interval, retention days, default price (INR) | ✏️ |
| `FR-DYN-03` Organisation module overrides | Enable/disable modules per organisation, overriding the plan | ✏️ |
| `FR-DYN-04` Identifier types | Type code, label, validation rule key, which modules use it, visible when module enabled | ✏️ labels/visibility |
| `FR-DYN-05` Permissions & roles | Permission catalogue, role → permission mapping | Migrations (UI later, FR-ROLE-08) |
| `FR-DYN-06` Scanner catalogue | Scanner code, tool + version, module(s) it feeds, default limits, enabled flag | ✏️ enable/limits |
| `FR-DYN-07` Scan profiles | Named sets of scanners (e.g. "Full", "Quick surface", "Mail only") with rate limits, timeouts, concurrency | ✏️ |
| `FR-DYN-08` Finding definitions | Code (e.g. `cert.expired`), title, default severity, description, remediation, references (CWE/CVE), module | ✏️ text and severity |
| `FR-DYN-09` Risk scoring weights | Severity weights, asset criticality factors, age factor, module weights (see FR-DSH-08) | ✏️ |
| `FR-DYN-10` Notification templates & event types | Email/in-app templates per event | ✏️ |
| `FR-DYN-11` Platform settings | Key/value settings with type, default and validation (e.g. invitation expiry hours, default time zone) | ✏️ |
| `FR-DYN-12` Feature flags | Turn features on/off globally or per organisation (e.g. `webhooks`, `reports.scheduled`) | ✏️ |

- `FR-DYN-13` Every change to a catalogue is audit-logged with old and new values.
- `FR-DYN-14` The frontend keeps only a mapping from `route key`/`icon key` to React components; labels, order, visibility and table columns come from the API.
- `FR-DYN-15` Module data tables are described by **column metadata** (key, label, type, sortable, filterable, default visible) returned by the API, so the generic DataTable renders any sub-page without page-specific code where possible.
- `FR-DYN-16` Changing a catalogue never needs an application redeploy; caches are invalidated on save.

### 3.8 Integrations and API access
- `FR-INT-01` **Outbound webhooks** per organisation (Phase H): HTTPS URL, event types, secret; payload signed with HMAC-SHA256 (`X-SolvoSky-Signature` header with timestamp); retries with exponential back-off (max 24 h); delivery log visible to Org Admin; URLs validated against SSRF rules (SEC-IO-07).
- `FR-INT-02` **Public API keys** per organisation **[Phase I]**: read-only scopes first (findings, assets, scans); key shown once, stored hashed, prefix visible, expiry date, revocable, every use rate-limited and audited.
- `FR-INT-03` SIEM delivery via webhook JSON first; Syslog/CEF or vendor connectors (Splunk HEC, Microsoft Sentinel) **[later phase]**.
- `FR-INT-04` Third-party data providers (WHOIS, passive DNS, reputation, threat intel) are configured as **provider definitions** with encrypted API keys, quotas and cost per call (feeds Scans & costs, 4.8).

---

## 4. Super Admin Panel (`/admin`)

Sidebar: **Overview** · TENANTS: **Organizations, Users, Identifiers** · BILLING: **Subscriptions** · OPERATIONS: **Takedowns, Activity, Scans & costs** · PLATFORM: **Platform settings** (new in v0.4, see 4.9).

### 4.1 Overview – `/admin`
- `FR-ADM-OV-01` KPI cards: Organizations (active/total), Platform users, Identifiers (with pending verifications), Scan queue (queued/running), plus failed scans (24 h), open critical findings and subscriptions expiring within 30 days.
- `FR-ADM-OV-01a` Organizations snapshot columns: Organization (avatar, enabled-module count), Plan, Amount (INR), Users / Allowed, Identifiers / Allowed, Status, Manage.
- `FR-ADM-OV-02` Organizations snapshot table (same columns as 4.2) with search and "View all".
- `FR-ADM-OV-03` **Recent activity** feed, live-updating (LIVE badge): e.g. "Target submitted: bank.sbi · State Bank of India · Pending verification", "Latest organization: test · Onboarded". "View all" opens Activity.

### 4.2 Organizations – `/admin/organizations`
- `FR-ADM-ORG-01` Table columns: Sr No, Organization (name + root domain), Plan, Identifiers (count of monitored targets), Status, Actions (**Manage**, **Open workspace**).
- `FR-ADM-ORG-02` Search by name, root domain or ID; filter by plan and status.
- `FR-ADM-ORG-03` Create organisation in **one form**: name (unique, Unicode, e.g. Hindi names supported), industry and primary domain (optional), plan, subscription period (4.5), enabled modules (with Select all), allowances (`FR-ADM-ORG-07`), initial identifiers via the multi-add editor (`FR-WL-06`), and the first Org Admin (name, email → invitation).
- `FR-ADM-ORG-04` **Manage** page: summary cards (Identifiers used/allowed, Org Admins used/allowed, Analysts used/allowed, Subscription status + days remaining + amount) and tabs **Profile, Users, Identifiers, Modules & scanning (`FR-SCN-16`), Subscription, Subscription history, Activity**.
- `FR-ADM-ORG-05` Organisation statuses: Active, Suspended. Suspending stops scans and blocks sign-in for the organisation's users. (Subscription status is separate, 4.5.)
- `FR-ADM-ORG-06` **Open workspace** opens `/app` with that organisation selected.
- `FR-ADM-ORG-07` **Allowances**: each organisation has an identifier allowance, an Org Admin allowance and a Security Analyst allowance. Defaults come from the plan; the Super Admin can override them per organisation. An allowance can never be set below current usage; changes are recorded in the subscription history and audit log.
- `FR-ADM-ORG-08` Organisation activity tab: all audit events of that organisation (IST + UTC).

### 4.3 Users – `/admin/users`
- `FR-ADM-USR-01` All users across organisations: name, email, organisation, role, status, last sign-in.
- `FR-ADM-USR-02` Create/invite users for any organisation (Org Admin or Security Analyst); change role; suspend/reactivate; resend invitation; force password reset.
- `FR-ADM-USR-03` Manage Super Admin accounts. At least one active Super Admin must always exist.
- `FR-ADM-USR-04` Each user row shows **invitation status** (Pending – sent at, Accepted, Expired, Delivery failed) with attempts count and **Credential resend** (`FR-AUTH-06c`). Adding a user or changing their email sends a new invitation.
- `FR-ADM-USR-05` Adding a user checks the organisation's per-role allowance (`FR-ADM-ORG-07`); an email can belong to only one organisation.

### 4.4 Identifiers – `/admin/identifiers`
- `FR-ADM-IDN-01` All identifiers across organisations: value, type, organisation, status, submitted by, submitted at, verified by/at.
- `FR-ADM-IDN-01a` Super Admin adds identifiers for an organisation (single or bulk), including during organisation onboarding.
- `FR-ADM-IDN-02` Verification queue (Pending first). Actions: **Approve** (with note / reference to authorisation e.g. PoA), **Reject** (reason required).
- `FR-ADM-IDN-03` Verification method: manual approval by Super Admin **[ASSUMPTION]**; automatic DNS TXT verification **[later phase]**.

### 4.5 Subscriptions – `/admin/subscriptions`
- `FR-ADM-SUB-01` Plans: Starter, Professional, Enterprise (data-driven, FR-DYN-02).
- `FR-ADM-SUB-02` Each plan defines defaults: identifier allowance, Org Admin and Analyst allowances, enabled modules, monthly scan quota, minimum auto-scan interval. **[ASSUMPTION – values in 11 #3]**
- `FR-ADM-SUB-03` Each organisation has one current subscription: plan, duration, start date, end date, amount (INR), status. Managed manually; no online payments.
- `FR-ADM-SUB-04` Warn when an organisation reaches its allowances; block adding identifiers or users beyond them; block plan changes that do not cover current usage.
- `FR-ADM-SUB-05` **Durations**: Free Trial (15 days, amount must be 0), 1 year, 3 years, Custom dates. The end date is calculated from the start date except for Custom. Trial length is a platform setting.
- `FR-ADM-SUB-06` **Statuses**: Trial, Active, Paused, Suspended, Expired, Cancelled. Expired is set automatically by a daily job at end date (IST). Scanning is allowed only in Trial or Active and only between start and end date; Paused/Suspended/Expired/Cancelled pause queued scans.
- `FR-ADM-SUB-07` Subscriptions table: organisation, plan / modules / identifiers used, onboarded, expiry date, **remaining days**, status, actions **Renew, Manage, Pause/Resume, History**.
- `FR-ADM-SUB-08` **Renew**: either "same plan, identifiers & modules" or "upgrade / change plan & modules"; the new end date must be later than today and the current end date; existing users and identifiers are kept.
- `FR-ADM-SUB-09` **Subscription history**: every create, update, renew, pause, resume, plan/module change and allowance change, with date, action, plan, modules, start → end, amount, status and allowances. Append-only.
- `FR-ADM-SUB-10` Expiry reminders to Super Admins (and optionally the Org Admin) 30, 7 and 1 day before end date.

### 4.6 Takedowns – `/admin/takedowns`
- `FR-ADM-TKD-01` Takedown requests from all organisations with the same fields and workflow as 5.5.4. Super Admin updates status and adds notes.

### 4.7 Activity – `/admin/activity`
- `FR-ADM-ACT-01` Platform-wide audit log (all organisations + platform events) with the same features as the workspace Audit Log (5.5.5), plus an Organisation filter.

### 4.8 Scans & costs – `/admin/scans`
- `FR-ADM-SCN-01` All scans: organisation, scan type, target, status (Queued, Running, Completed, Failed, Cancelled), started, duration, discovered assets count, error message.
- `FR-ADM-SCN-02` Costs per scan and aggregated per organisation/month (compute time and third-party API usage). **[ASSUMPTION – cost model TBD]**
- `FR-ADM-SCN-03` Retry or cancel a scan.
- `FR-ADM-SCN-04` **Kill switch**: stop all running and queued scans globally or for one organisation; requires re-authentication; audited (SEC-SCN-09).
- `FR-ADM-SCN-05` Scan schedules: Manual/Auto per module per organisation (`FR-SCN-16…20`), managed in Organizations → Manage → Modules & scanning; this page lists all schedules with next run.

### 4.9 Platform settings – `/admin/settings`
- `FR-ADM-SET-01` Tabs for the editable catalogues of 3.7: Modules, Plans, Identifier types, Scanners & scan profiles, Finding definitions, Risk scoring, Notification templates, Data providers, Feature flags, General settings.
- `FR-ADM-SET-02` Every form validates against the catalogue's rules; changes show who changed what and when (from the audit log).
- `FR-ADM-SET-03` Super Admin account security: list of Super Admins, MFA status, active sessions.

---

## 5. Organisation Workspace (`/app`)

Sidebar: OVERVIEW: **Dashboard, Findings** · SECURITY MODULES: **BrandGuard, AssetScope, MailShield, RepuTrac, InfraSight, SurfaceWatch, VulnIntel, Dark Web (hidden until Phase J), Supply Chain, Threat Intelligence** · OPERATIONS: **Watch List, Users, Reports, Takedown Requests, Power of Attorney, Audit Log, Settings** (Support Tickets: see 11 #16). The sidebar is generated from the module registry (3.7).

### 5.1 Dashboard – `/app`
- `FR-DSH-01` Organisation header: name, industry, root domain, last scan time.
- `FR-DSH-02` **Security Overview** gauge: overall security rating (0–10, higher = safer) and **Security Posture**: overall risk score (0–10, higher = riskier); findings by severity (Critical, High, Medium, Low, Info).
- `FR-DSH-03` Counters: Open findings, Mitigated findings, Exposed assets, Dark Web exposures (shown only when the Dark Web module is enabled).
- `FR-DSH-04` **Module-wise threat risk score** cards (0–10 per enabled module, colour by level); clicking a card opens the module.
- `FR-DSH-05` **Recent high-priority alerts** (Critical and High): Alert ID, Title, Indicator, Module, Severity, Status, Risk, action **Open module** / open finding.
- `FR-DSH-06` **Run Scan** dialog with scan profiles (Full Security Scan, Attack Surface, Email Security, Vulnerability, Reputation, Brand Protection, Threat Intelligence, Dark Web – only profiles of enabled modules are offered) and live progress stages – visible to **Super Admin only**.
- `FR-DSH-07` **Global threat map**: hosting locations of the organisation's monitored IPs and domains (and, later, related malicious infrastructure), from an offline IP-geolocation database refreshed monthly (licence to be checked in an ADR; approximate location only).
- `FR-DSH-07a` **Executive Security Report**: export the dashboard summary as PDF (generated server-side, uses the Reports engine, audit-logged).
- `FR-DSH-08` Risk score formula **[ASSUMPTION – proposed default, weights configurable via FR-DYN-09]**:
  - Finding score = severity weight (Critical 10, High 7, Medium 4, Low 1, Info 0) × asset criticality (1.0 default; 1.5 for root domain / production-tagged assets) × age factor (1.0 for < 30 days open, 1.2 for 30–90, 1.5 for > 90).
  - Module risk score (0–10) = `10 × (1 − e^(−Σ open finding scores / k))`, with `k` = 50 by default.
  - Overall security rating (0–10, higher = safer) = `10 − weighted average of module risk scores` (module weights configurable).
  - Accepted-risk and false-positive findings are excluded; mitigated/fixed findings count in trends only.
- `FR-DSH-09` **Risk heatmap**: open findings by severity (rows) × age bucket (columns: < 7 d, 7–30 d, 30–90 d, > 90 d); clicking a cell opens the filtered findings list.
- `FR-DSH-10` **Trends**: open findings by severity and overall rating over time (last 30/90/365 days), from daily snapshots.
- `FR-DSH-11` Recent changes: new assets, disappeared assets and new findings since the previous scan.

### 5.2 Security modules – catalogue and status
| Module | Sub-pages (reference: Lovable prototype – to confirm) | Data source | Release |
|---|---|---|---|
| **AssetScope** | Subdomain Mapper · WHOIS WatchGuard | Own scanning (subdomain enumeration, DNS) + WHOIS | MVP |
| **SurfaceWatch** | Open Ports · Subdomain Takeover · Header Health · CertPulse · WAFlyzer | Own scanning | MVP |
| **MailShield** | SPF · DKIM · DMARC Validation · Mail Server Health (MX, MTA-STS, TLS-RPT, BIMI) · DMARC Reports | DNS checks; DMARC aggregate (`rua`) report ingestion | MVP (SPF, DKIM, DMARC, Mail Server Health), Phase I (DMARC Reports) |
| **InfraSight** | Historic IP · Tech Stack | Tech Stack: own scanning; Historic IP: passive-DNS provider | MVP (Tech Stack), later (Historic IP) |
| **VulnIntel** | Vulnerabilities · Library Scanner · Admin Portal | Template-based scanning + CVE data | Phase 2 |
| **RepuTrac** | IP Reputation · Domain Reputation | Third-party reputation APIs | Phase 3 |
| **BrandGuard** | Social Presence · Rogue App Detection · Domain Impersonation · Fake Website Detection · Code Exposure · Brand Visibility · BrandMention Radar | Mixed: own (typosquats, code search) + APIs | Phase 3 |
| **Threat Intelligence** | Single page (threat feed) | External threat-intel feeds | Phase 3 |
| **Supply Chain** | Single page | **[TBD]** | Placeholder only – shown in menu, "coming soon" page |
| Dark Web | Card Leak · Customer Leaks · Employee Leaks · Third-Party Leaks | Commercial provider | Phase J – registered in the module catalogue with status Hidden |

### 5.3 Common module page behaviour
- `FR-MOD-01` Each sub-page shows summary cards and a data table of its assets/findings with search, filters, sorting, pagination and export.
- `FR-MOD-02` Row detail view (drawer/dialog) with full evidence, history and comments.
- `FR-MOD-03` Finding statuses: **Open, Investigating, Fixed, Mitigated, Accept Risk, False Positive**. Each change is recorded with user, time and optional note.
- `FR-MOD-04` Comments on findings, with history ("History & Past Comments").
- `FR-MOD-05` Severity: Critical, High, Medium, Low, Informative; plus a numeric risk score.
- `FR-MOD-06` Sensitive values are masked by default with **Click to reveal**; each reveal is audit-logged. Raw passwords, full card numbers (beyond BIN + last 4) and unnecessary personal data are **never stored or displayed**, even on reveal (SEC-DATA-06).
- `FR-MOD-07` Data shows first seen / last seen; disappearing assets are marked, not deleted.
- `FR-MOD-08` A disabled module is hidden from the menu and its API endpoints return 403.
- `FR-MOD-09` **Unified findings**: every module writes findings into one `findings` table (with module, sub-module and finding definition code), so status workflow, comments, dashboard, reports, notifications and exports work the same everywhere. Module-specific asset data lives in module tables or `jsonb` details.
- `FR-MOD-10` **Evidence**: each finding stores structured evidence (request/response summary, DNS records, certificate details, screenshot for web-based findings) with capture time; evidence can be downloaded (respecting masking, FR-MOD-06).
- `FR-MOD-11` Findings are de-duplicated by a stable fingerprint (definition code + asset + key attributes); a re-detected fixed finding is **re-opened** and the history shows it.
- `FR-MOD-12` Bulk actions on selected rows: change status, add comment, export.

### 5.4 MVP module details (fields to be refined during design of each module)

**AssetScope – Subdomain Mapper:** subdomain, resolved IPs, HTTP status/title, hosting/ASN, first/last seen, source.
**AssetScope – WHOIS WatchGuard:** domain, registrar, creation/expiry dates, name servers, changes detected; alert before expiry.
**SurfaceWatch – Open Ports:** host, IP, port, protocol, service/version, first/last seen, risk.
**SurfaceWatch – Subdomain Takeover:** subdomain, dangling CNAME target, provider, status.
**SurfaceWatch – Header Health:** URL, security headers present/missing (HSTS, CSP, X-Frame-Options, …), grade.
**SurfaceWatch – CertPulse:** host, issuer, valid from/to, days to expiry, TLS versions, weak ciphers, issues.
**SurfaceWatch – WAFlyzer:** host, WAF detected (vendor) or none.
**MailShield – SPF / DMARC:** domain, record found, record value, policy, issues, recommendation. SPF checks include the 10-DNS-lookup limit, `+all`/`?all`, multiple records; DMARC checks include policy level (none → quarantine → reject), `pct`, `rua`/`ruf` presence, subdomain policy, alignment.
**MailShield – DKIM:** domain, selector, key found, key type and length (flag < 2048-bit RSA), issues. Selectors: common selector list + selectors entered by the Super Admin per domain (DKIM selectors cannot be listed from DNS).
**MailShield – Mail Server Health:** MX records, MX host TLS (STARTTLS support, certificate validity), MTA-STS policy, TLS-RPT record, BIMI record (optional).
**MailShield – DMARC Reports (Phase I):** a dedicated mailbox/endpoint receives aggregate XML reports; parsed per sending source (IP, volume, SPF/DKIM pass rate) to show **unauthorized senders**; XML parsed with a safe parser (no external entities), size-limited.
**InfraSight – Tech Stack:** host, technology, category, version, status (Up to date / Outdated / Vulnerable / End-of-life).

### 5.5 Operations

#### 5.5.1 Watch List – `/app/watch-list`
- `FR-WL-01` Identifier types (catalogue FR-DYN-04) and validation:

| Type | Validation / normalisation | Used by |
|---|---|---|
| Domain | Lower-case, valid hostname, IDN → punycode, no scheme/path, ≤ 253 chars | AssetScope, SurfaceWatch, MailShield, InfraSight, RepuTrac, BrandGuard |
| Subdomain | As Domain; must belong to a verified Domain of the organisation, or be verified on its own | SurfaceWatch, InfraSight |
| IP Address / CIDR | IPv4 or IPv6, normalised; CIDR up to /24 (IPv4) or /120 (IPv6) **[ASSUMPTION]**; private/reserved ranges rejected | SurfaceWatch, InfraSight, RepuTrac |
| Android App URL | `https://play.google.com/...` URL, no embedded credentials | BrandGuard (Rogue App Detection) |
| iOS App URL | `https://apps.apple.com/...` URL, no embedded credentials | BrandGuard |
| Social Media URL | http(s) URL of a supported platform, no embedded credentials | BrandGuard (Social Presence) |
| VIP Email ID | Valid email, lower-case | Dark Web, BrandGuard |
| Keyword | 2–200 characters, case-insensitive uniqueness | BrandGuard, Threat Intelligence, Dark Web |
| BIN Number | Exactly 6 or 8 digits | Dark Web (Card Leak) |

  Types whose modules are not enabled for the organisation are hidden in its Watch List.
- `FR-WL-02` Only the Super Admin adds, edits, pauses or removes identifiers (Admin Panel → Organizations/Identifiers, or the workspace Watch List). Org Admins and Security Analysts see the Watch List read-only.
- `FR-WL-02a` A new identifier starts as **Pending verification** until the Super Admin records the authorisation (e.g. PoA, client agreement) and marks it Verified.
- `FR-WL-03` Statuses: Pending, Verified (Active), Paused, Rejected. Pausing stops scanning for that identifier.
- `FR-WL-04` Identifier allowance per organisation (`FR-ADM-ORG-07`); the editor shows "added · used / allowed · remaining".
- `FR-WL-05` Exclusions: hosts/IPs/paths that must never be scanned.
- `FR-WL-06` **Multi-add editor** (Super Admin): choose type → enter value → Add → repeat → Save; each entry validated on Add and again on the server; duplicates in the list or already in the organisation are rejected; bulk paste (one per line) also supported.
- `FR-WL-07` Columns: identifier, type, verification status, verified by/at, last scan time, scan history link; an identifier cannot be removed while one of its scans is queued or running (cancel first). Removal is a soft delete; its assets and findings stay for history.

#### 5.5.2 Users – `/app/users` (Org Admin)
- `FR-OU-01` List own organisation's users; invite Security Analysts; suspend/reactivate them. Only the Super Admin can create Org Admins.
- `FR-OU-02` An organisation must keep at least one active Org Admin.

#### 5.5.3 Reports – `/app/reports`
- `FR-RPT-01` Generate PDF reports: executive summary, findings by module and severity, trends. Report types: monthly, quarterly, on-demand. **[ASSUMPTION – templates TBD]**
- `FR-RPT-02` Scheduled reports delivered by email (Settings).
- `FR-RPT-03` Report history with download.

#### 5.5.4 Takedown Requests – `/app/takedowns`
- `FR-TKD-01` Create a takedown from a finding (fake website, rogue app, impersonating domain, fake social profile) or manually.
- `FR-TKD-02` Fields: request ID, alert/finding ID, target, module, sub-module, requested by/at, status, notes.
- `FR-TKD-03` Statuses: Submitted → In Review → Taken Down / Rejected.
- `FR-TKD-04` Takedowns can only be submitted when the organisation's Power of Attorney is **Approved** (5.5.4a); otherwise the page links to the PoA page. **[ASSUMPTION]**

#### 5.5.4a Power of Attorney – `/app/power-of-attorney`
- `FR-POA-01` Own Operations page (as in the Threat360 template). Org Admin uploads the signed PoA (PDF, secure upload per SEC-IO-06), with validity dates and signatory name.
- `FR-POA-02` Statuses: Not Uploaded → Pending Verification → Approved / Rejected (reason) → Expired (after validity end). Super Admin reviews in Admin → Takedowns.
- `FR-POA-03` Version history of uploaded documents; downloads are permission-checked and audit-logged.
- `FR-POA-04` A downloadable PoA template is provided **[ASSUMPTION – legal text from SolvoSky]**.

#### 5.5.4b Support Tickets – `/app/tickets`
Shown in the Threat360 template. **Not in MVP** – proposed for Phase J (see 11 #16). The module registry keeps it as Hidden.

#### 5.5.5 Audit Log – `/app/audit-log`
- `FR-AL-01` Summary cards: Total recorded events, Active actors, User governance events, Security & scan events.
- `FR-AL-02` "Audit Trail Stream" table: Sr No, Date (IST + UTC), Event/Action (name + code), Category, Actor & Role, Target Entity (type + ID), Details & IP.
- `FR-AL-03` Search (action, actor, target), filters (category, actor, date range), column visibility, Refresh, **Export Report** (CSV/PDF).
- `FR-AL-04` Only events of the current organisation are visible.

#### 5.5.6 Settings – `/app/settings`
- `FR-SET-01` Organisation profile (name, industry, logo). **[ASSUMPTION]**
- `FR-SET-02` Notification preferences (in-app/email per event type), report schedule.
- `FR-SET-04` User profile: name, password change.
- `FR-SET-05` Security: MFA setup and recovery codes, active sessions (FR-AUTH-09, FR-AUTH-11); Org Admin can require MFA for the organisation.
- `FR-SET-06` Integrations (Org Admin): webhooks and their delivery log (FR-INT-01); API keys **[Phase I]** (FR-INT-02).
- `FR-SET-07` Notification rules (FR-NOT-05).

### 5.6 Findings – `/app/findings` (unified triage queue)
- `FR-FND-01` One page listing findings from **all enabled modules** of the organisation (FR-MOD-09).
- `FR-FND-02` Search across ID, title, asset, indicator, module and country; filters: Module, Sub-module, Severity, Status, Assignee, date range; sort: Risk (high → low), Newest, Severity, Module; filters kept in the URL (FR-TBL-04).
- `FR-FND-03` Columns: ID (display code), Finding, Module, Severity, Risk, Asset / Indicator, Location (city, country), Last seen, Status, Assignee; column visibility toggle; CSV/PDF export of the filtered view.
- `FR-FND-04` **Investigation drawer** (also used by module pages, FR-MOD-02):
  - Summary, evidence (FR-MOD-10), remediation from the finding definition.
  - **IP / domain intelligence** where relevant: approximate geolocation, ASN, ISP, hosting provider, reverse DNS, associated domain, reputation score, abuse reports and blacklist hits (from RepuTrac providers, Phase I), confidence, first / last observed.
  - **Infrastructure history**: current and historical hosting locations (InfraSight Historic IP, Phase I).
  - **Timeline**: detected, re-detected, status changes, assignment, comments, takedown raised – from FindingStatusHistory and comments.
  - **Correlation graph** (asset ↔ indicator ↔ malware ↔ threat actor ↔ campaign) **[Phase I – Threat Intelligence]**, labelled "inferred, not confirmed".
- `FR-FND-05` **Assignee**: a finding can be assigned to a user of the organisation (Org Admin or Analyst); assignment is notified and audit-logged; filter "Assigned to me".
- `FR-FND-06` Recommendations are **advisory only**: the platform never blocks, changes or attacks anything on the customer's or a third party's systems.

---

## 6. Scanning and Scope Rules

- `FR-SCN-01` Active scans run **only** on Verified identifiers and assets derived from them; exclusions are always respected.
- `FR-SCN-02` Scans run in a background Worker, never inside an API request.
- `FR-SCN-03` Scans are started **only by the Super Admin**. Scan types: Full scan and per-module scans.
- `FR-SCN-03a` Manual (on-demand) and automatic (scheduled) scanning per module – see `FR-SCN-16…20`. Manual in Phase E, Auto in Phase F.
- `FR-SCN-04` Per-target rate limits and timeouts; no destructive tests (no brute force, denial of service or exploitation).
- `FR-SCN-05` Scan lifecycle: Queued → Running → Completed / Failed / Cancelled; failure reason stored and shown (e.g. "Interrupted").
- `FR-SCN-06` Live scan progress shown in the UI.
- `FR-SCN-07` Every scan is audit-logged with actor, scope and result.
- `FR-SCN-08` Scanner output is treated as untrusted input (validated, size-limited, encoded before display).
- `FR-SCN-09` Scope is re-checked at execution time inside the Worker (identifier still verified and not paused, organisation active, target not excluded, module enabled) – SEC-SCN-02.
- `FR-SCN-10` Discovered third-party hosts (CDN, SaaS, hosting providers) are recorded passively and never actively scanned unless separately verified – SEC-SCN-03.
- `FR-SCN-11` Private, reserved and cloud-metadata address ranges are never scanned – SEC-SCN-04.
- `FR-SCN-12` Scanners run as isolated containers with pinned versions, resource limits and no access to internal services; results return to the Worker through a queue and are validated there – SEC-SCN-07.
- `FR-SCN-13` Scans are composed from **scan profiles** (FR-DYN-07); each scanner step reports progress and its own result, so one failed step does not fail the whole scan (status `Completed with errors`).
- `FR-SCN-14` Scanning traffic leaves from published egress IPs with an identifying User-Agent – SEC-SCN-08.
- `FR-SCN-16` **Modules & scanning tab** (Admin → Organizations → Manage): one row per enabled module with scan mode (**Manual / Auto**), Auto frequency and next run, last scan time, number of scans, actions **Scan now** (Manual) and **History**; plus organisation-level **Pause / Enable scanning**.
- `FR-SCN-17` A module scan covers **all Verified, non-paused identifiers** of the types that module uses, minus exclusions.
- `FR-SCN-18` Auto frequencies: every 1 h, 6 h, 12 h, daily, weekly; the plan's **minimum auto-scan interval** limits the choice (e.g. Starter ≥ weekly). Schedules run in the Worker (Hangfire recurring jobs) whether or not anyone is signed in; missed runs (e.g. Worker down) run once on recovery, not repeatedly.
- `FR-SCN-19` Before queuing, every scan (manual or auto) checks: module enabled, organisation scanning not paused, organisation Active, subscription Trial/Active and within start–end dates, at least one eligible identifier, **monthly scan quota** not exceeded, no scan of the same module already queued/running for the organisation. A skipped auto run is recorded with its reason and notifies Super Admins.
- `FR-SCN-20` Scan history per module and per identifier: requested at (IST + UTC), mode (Manual/Auto), requested by (user or schedule), identifier count, status, duration, result counts; queued scans can be paused, resumed or cancelled.
- `FR-SCN-15` Candidate open-source tools (to confirm per module in an ADR: licence, safety, resource use): subdomain enumeration (subfinder, amass passive), DNS resolution (dnsx), HTTP probing and tech detection (httpx), port scanning (naabu, top ports only), TLS analysis (built-in .NET checks or tlsx), safe template checks (nuclei with an allow-listed template set – Phase I).

---

## 7. Data Model Overview

| Area | Entities |
|---|---|
| Tenancy | Organization (incl. allowances), Plan, PlanModule, Subscription, SubscriptionEvent (history, append-only), OrganizationModule (incl. scan mode, interval, next run), OrganizationSetting |
| Identity | User, Role, Permission, RolePermission, OrganizationMember (user → one organisation + role), Invitation, RefreshToken (token family), UserMfa, RecoveryCode, UserSession |
| Catalogues (3.7) | ModuleDefinition, SubModuleDefinition, ColumnDefinition, IdentifierType, ScannerDefinition, ScanProfile, ScanProfileStep, FindingDefinition, RiskScoringConfig, NotificationTemplate, EventType, PlatformSetting, FeatureFlag, DataProvider |
| Scope | Identifier, IdentifierVerification, Exclusion, DkimSelector |
| Scanning | Scan, ScanStep (per scanner), ScanSchedule, ScanCost, ProviderUsage |
| Results | Asset (Subdomain, IpAddress, Port, Certificate, Technology, MailRecord, …), AssetObservation (first/last seen), Finding (unified), FindingEvidence |
| Triage | FindingComment, FindingStatusHistory, FindingAssignment |
| Enrichment | IpIntel (geolocation, ASN, ISP, reverse DNS, reputation – cached per IP), GeoIpDatabaseVersion |
| Analytics | DailyRiskSnapshot (per organisation and module, for trends and heatmap) |
| Operations | TakedownRequest, PowerOfAttorney (document), StoredFile, Report, ReportSchedule, Notification, NotificationRule, Webhook, WebhookDelivery, ApiKey **[Phase I]** |
| Compliance | AuditLog (append-only, hash-chained) |

- Every organisation-owned entity has `OrganizationId`; the API filters by it automatically.
- Audit columns on all entities: CreatedAt/By, UpdatedAt/By. Soft delete where history matters.
- Catalogue entities (3.7) are platform-wide (no `OrganizationId`) except where an organisation override exists (e.g. OrganizationModule, OrganizationSetting).
- Secrets inside entities (webhook secrets, provider API keys, MFA secrets) are encrypted at field level (SEC-DATA-03); tokens and keys are stored hashed.

---

## 8. Non-Functional Requirements

| ID | Requirement |
|---|---|
| NFR-SEC-01 | Tenant isolation enforced in the data layer and covered by automated tests. |
| NFR-SEC-02 | HTTPS only; strict CORS; security headers; secrets never in source code. |
| NFR-SEC-03 | Input validation on every endpoint; parameterised queries only. |
| NFR-SEC-04 | API rate limiting (login, general API, scan start). |
| NFR-SEC-05 | Dependency vulnerability scanning in CI. |
| NFR-SEC-06 | Security verification target: OWASP ASVS Level 2 (Level 3 for authentication, tenant isolation, audit). All `SEC-*` controls in `docs/security/SECURITY-REQUIREMENTS.md` apply. |
| NFR-SEC-07 | MFA mandatory for Super Admins; encryption in transit (TLS 1.2+) and at rest; field-level encryption for secrets and leaked credentials. |
| NFR-SEC-08 | CI security gates: secret scanning, static analysis (CodeQL), dependency and container scanning block merges on high/critical issues. |
| NFR-SEC-09 | Independent penetration test before first customer go-live. |
| NFR-COMP-01 | Logs and audit retained per CERT-In Directions (≥ 180 days) and personal data handled per India's DPDP Act **[confirm with legal]**. |
| NFR-CFG-01 | Catalogues and settings are data-driven (3.7); no redeploy for configuration changes. |
| NFR-PERF-01 | List pages respond in < 1 s for 95% of requests at 1 million findings per organisation. **[ASSUMPTION]** |
| NFR-PERF-02 | Caching (Redis) for dashboard aggregates and reference data, with organisation-scoped keys. |
| NFR-SCAL-01 | API and Worker scale independently; scanners can run on separate machines. |
| NFR-AVL-01 | Health checks for API, database and Redis. |
| NFR-BAK-01 | Daily encrypted database backups kept 30 days (daily) + 12 months (monthly), stored off-site, restore tested quarterly. **[ASSUMPTION]** RPO ≤ 24 h, RTO ≤ 8 h. |
| NFR-OBS-01 | Structured logs with correlation IDs; error monitoring. |
| NFR-UX-01 | Light and dark themes; consistent component library. |
| NFR-I18N-01 | Unicode data supported everywhere (e.g. Hindi organisation names). UI language: English. |

---

## 9. Technology Stack
.NET 10 (ASP.NET Core Web API + Worker), EF Core + PostgreSQL 18, Redis 8, Hangfire, SignalR, React 19 + TypeScript + Vite 8 + Tailwind 4, **React Router** + TanStack Query (ADR 0003), Docker, GitHub Actions. Scanners: containerised open-source tools chosen per module (FR-SCN-15). Local dev extras: Mailpit (email), MinIO (files), ClamAV (upload scanning) – added when their phase starts. See `docs/adr/` for decisions.

---

## 10. Release Plan

| Phase | Content |
|---|---|
Detailed tasks, exit criteria and estimates: `docs/plan/DEVELOPMENT-PLAN.md`.

| Phase | Content |
|---|---|
| A – Foundation | Repo hygiene, **CI with security gates**, backend foundation (config, logging, errors, validation, headers, rate limiting, health), Docker, database + catalogue tables, caching, pagination, frontend foundation |
| B – Identity & tenancy | Login, **MFA for Super Admin**, sessions, 3 roles as data-driven permissions, organisation isolation (+ tests), invitations, audit log (hash-chained) |
| C – Super Admin Panel v1 | Overview, Organizations, Users, Identifiers + verification, Subscriptions/plans, module management, Platform settings (catalogues) |
| D – Workspace shell | Layout, API-driven sidebar, org dropdown (Super Admin), notifications (in-app), theme, Watch List, Users, Settings (incl. security), Audit Log |
| E – Scan engine | Worker + Hangfire, scanner containers, scan profiles, scope enforcement at run time, kill switch, first scanner end-to-end (AssetScope Subdomain Mapper), Scans & costs |
| F – Findings & Dashboard | Unified findings + evidence, fingerprints/re-open, workflow, comments, bulk actions, dashboard (rating, heatmap, trends), scan schedules |
| G – EASM MVP modules | SurfaceWatch (all sub-pages), MailShield (SPF, DKIM, DMARC, Mail Server Health), InfraSight Tech Stack, AssetScope WHOIS |
| H – Operations | Reports (PDF/CSV), Takedowns + PoA (secure uploads), email notifications, notification rules, **webhooks** |
| I – Extended modules | VulnIntel, RepuTrac, BrandGuard, Threat Intelligence, InfraSight Historic IP, MailShield DMARC Reports, public API keys |
| J – Later | Supply Chain, Dark Web, DNS TXT auto-verification, custom roles, Slack/Teams/WhatsApp, SIEM connectors |
| K – Release | Hardening, independent pentest, performance testing, CD pipeline, hosting, backups, monitoring, incident runbook |

**MVP = Phases A–H + K** (takedowns may move after MVP if scope must be reduced). Security work is part of every phase, not only Phase K.

---

## 11. Assumptions and Open Questions

| # | Topic | Current assumption | Status |
|---|---|---|---|
| 1 | Security Analyst permissions | Monitor, change status, comment, create takedowns, view own org audit log; no scans | Confirmed |
| 1a | Who creates Org Admins? | Super Admin only | Confirmed |
| 1b | Who adds Watch List identifiers? | Super Admin only | Confirmed |
| 1c | Who starts scans? | Super Admin only; auto/manual scheduling later | Confirmed |
| 1d | Can Org Admins / Analysts generate and export reports? | Yes, both (PDF/CSV) | Confirmed |
| 2 | Identifier verification | Manual approval by Super Admin with evidence reference (PoA / agreement); DNS TXT auto-verification in Phase J | Confirmed 2026-11-29 |
| 3 | Plan differences | Data-driven (FR-DYN-02). Proposed: **Starter** 25 identifiers, 5 users, core modules (AssetScope, SurfaceWatch, MailShield), weekly scans · **Professional** 100 identifiers, 20 users, + InfraSight, VulnIntel, RepuTrac, daily scans · **Enterprise** custom limits, all modules, custom frequency; manual billing | Proposed – confirm values |
| 4 | Power of Attorney | Inside Takedown Requests; required (Approved) before submitting takedowns | To confirm |
| 5 | Sub-pages of each module | As in 5.2 (Lovable reference + MailShield additions); confirm at the start of each module's phase | To confirm per module |
| 6 | Risk score / security rating formula | Proposed default in FR-DSH-08, weights configurable | Proposed – confirm |
| 7 | Report templates | Executive summary, technical findings, module report; monthly, quarterly, on-demand PDF + CSV | To confirm |
| 8 | Supply Chain module content | Placeholder only | TBD (Phase J) |
| 9 | Data retention | Audit log ≥ 1 year online (never < 180 days); application logs 180 days; raw scanner output 90 days; findings and assets for the subscription lifetime + 90 days after off-boarding; daily risk snapshots 3 years | Proposed – confirm with legal |
| 10 | Hosting target | Proposed: one Linux VM/cloud region in India for MVP (Docker Compose), separate scanner VM with its own egress IP; managed PostgreSQL later | Proposed – decide in Phase K |
| 11 | MFA scope | Mandatory TOTP for **all roles**, enrolled during activation (Login & User Management spec v1.0) | Confirmed 2026-11-29 |
| 12 | Leaked credential storage (Dark Web, later) | Store masked only by default | Proposed – confirm in Phase J |
| 13 | Notification channels | In-app + email (MVP), webhook (Phase H), Slack/Teams/WhatsApp later | Proposed – confirm |
| 14 | Third-party data providers and budget | WHOIS, passive DNS, reputation, threat-intel APIs chosen per module with free/low-cost tiers first | TBD per module |
| 15 | Team size and pace | Plan assumes one full-time developer (estimates in the development plan scale down with more people) | To confirm |
| 16 | Support Tickets page (in Threat360 template) | Not in MVP; Phase J | To confirm |
| 17 | Allowance and quota defaults per plan | C-Panel template used Starter 5 users / 10 identifiers / 10 scans per month, Professional 25 / 100 / 100, Enterprise 100 / 1000 / 1000; SRS #3 proposed 25 / 100 / custom identifiers. Proposed final: **Starter** 1 Org Admin + 4 Analysts, 25 identifiers, 30 scans/month, auto ≥ weekly · **Professional** 2 + 20, 100 identifiers, 300 scans/month, auto ≥ daily · **Enterprise** custom, auto ≥ 1 h | Proposed – confirm |
| 18 | Free trial length | 15 days (template), configurable | Proposed – confirm |
| 19 | IP geolocation data for the threat map | Offline database refreshed monthly; licence (e.g. attribution-based free databases) chosen in an ADR | Proposed – decide in Phase F |

---

## 12. Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | First draft from design screenshots and requirement discussion |
| 0.2 | 2026-11-28 | Onboarding flow with temporary-password invitations; Security Analyst permissions confirmed; Super Admin can add Analysts |
| 0.3 | 2026-11-28 | Scans and Watch List managed by Super Admin only; Analysts see own org audit log; only Super Admin creates Org Admins; Org Admins and Analysts can generate/export reports |
| 0.4 | 2026-11-28 | Product principles (security first, dynamic by design); link to security requirements and development plan; data-driven permissions (FR-ROLE-07/08); MFA for Super Admin in Phase B, password and session rules (FR-AUTH-09–12); notification channels/rules (FR-NOT-04–06); audit retention and hash chain (FR-AUD-04/05); new 3.7 Dynamic configuration and 3.8 Integrations; Admin Platform settings (4.9) and scan kill switch/schedules; risk formula proposal, heatmap and trends (FR-DSH-08–11); MailShield DKIM, mail server health, DMARC reports; unified findings, evidence, fingerprints, bulk actions (FR-MOD-09–12); scanning safety rules (FR-SCN-09–15); data model extended; NFR security/compliance/config; React Router confirmed; release plan aligned with development plan; open questions given proposed defaults |
| 0.5 | 2026-11-28 | Changes from the template review (`TEMPLATE-REVIEW.md`, Threat360 + C-Panel): command palette and live indicator (FR-UI-08/09); plan fields; Admin overview KPIs; one-form organisation creation, Manage summary cards and tabs, per-organisation allowances, org activity (FR-ADM-ORG-03–08); invitation status and per-role allowance (FR-ADM-USR-04/05); subscription durations, statuses, renewals, history, reminders (FR-ADM-SUB-01–10); workspace sidebar incl. Findings and Power of Attorney; dashboard gauges, counters, module cards, alerts, threat map, executive report (FR-DSH-02–07a); Dark Web sub-pages registered; identifier types with validation, multi-add editor (FR-WL-01/04/06/07); stronger sensitive-data rule (FR-MOD-06); Power of Attorney page (FR-POA-01–04); Support Tickets deferred; unified Findings page with investigation drawer and assignee (FR-FND-01–06); per-module Manual/Auto scanning, quotas and history (FR-SCN-16–20); open questions #16–19 |
| 0.6 | 2026-11-29 | Login & User Management spec v1.0 adopted (`LOGIN-USER-MANAGEMENT-SPEC.md`): separate CPanel login, Cloudflare Turnstile CAPTCHA, MFA mandatory for all roles, activation states and restricted activation session, 24 h temporary passwords, progressive throttling, breached-password check (HIBP range API), idle timeouts 30/15 min, user-management visibility (FR-AUTH-01/03/04/06a–c/07–10/13–16); #2 and #11 confirmed |
