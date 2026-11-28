# Template Review – Threat360 Dashboard & Solvosky ASM C-Panel

| Item | Value |
|---|---|
| Date | 2026-11-28 |
| Reviewed | 1. Threat360 workspace prototype – https://ai321.lovable.app (Lovable, React + TanStack Router) · 2. Solvosky ASM C-Panel source – `Solvosky-ASM-CPanel-Source/solvosky-asm-cpanel` (HTML + vanilla JS, export of commit `346662315ec9`) |
| Result | Feature inventory and gaps; changes applied in SRS v0.5 |

> **Method.** The C-Panel source was read in full. The Threat360 site requires sign-in, so it was reviewed from its published front-end code (navigation, screens, labels, dialogs); the sub-page tables of each module load from its server after sign-in and were **not** visible. Those columns still come from SRS 5.4.
>
> **Both are prototypes.** Threat360 uses simulated intelligence data; the C-Panel stores everything in the browser (`localStorage`) and has no login, backend, email, billing or real scanning. They define **what the screens do**, not how to build them securely. SolvoSky's design remains the source of truth.

---

## 1. Solvosky ASM C-Panel (Super Admin Panel) – what exists

### 1.1 Navigation
Overview · Organizations · Users · Identifiers · Subscriptions · Activity. (A separate "Scanning" page existed earlier and was moved into the organisation's Modules tab.) Header: breadcrumb, "Open platform" link to the workspace.

### 1.2 Overview
- KPI cards: Organizations, Platform users, Identifiers, Scan queue.
- Organizations snapshot table: Organization (initials avatar, enabled-module count), Plan, Amount (INR), Users / Allowed, Identifiers / Allowed, Status, Manage.
- Recent activity feed (last 5 events).

### 1.3 Organizations
- List with search and organisation filter.
- **Create organisation** form: name (unique), plan, **multi-add identifier editor**, subscription period (duration, start, end, amount), enabled modules (checkbox list with Select all), **Admin users allowed**, **Analyst users allowed**, **Identifiers allowed**.
- **Organisation detail page**:
  - Summary cards: Identifiers used/allowed, Admins used/allowed, Analysts used/allowed, Subscription status + days remaining + amount.
  - Tabs: **Users · Identifiers · Modules (n) · Subscription · Activity · Subscription history** + Edit organization.
  - Edit organization: name, onboarded date, modules, allowances (cannot be set below current usage).

### 1.4 Users
- Table: user (name, email), organisation, role, status + **invitation status** (requested time), actions Edit / Suspend–Activate / **Credential resend**.
- Roles: Org Admin, Analyst (legacy "Viewer" kept only for old records).
- Adding a user checks the organisation's **per-role allowance**; duplicate email per organisation rejected; adding a user (or changing email) records an invitation request.

### 1.5 Identifiers
- Eight types with per-type validation:

| Type | Validation in template |
|---|---|
| Domain | lower-case, valid hostname, no scheme/path |
| IP Address | IPv4 or IPv6 (normalised) |
| Android App URL | http(s) URL, no embedded credentials |
| iOS App URL | http(s) URL, no embedded credentials |
| Social Media URL | http(s) URL, no embedded credentials |
| VIP Email ID | valid email, lower-case |
| Keyword | ≤ 200 characters, case-insensitive duplicate check |
| BIN Number | exactly 6 or 8 digits |

- Multi-add editor: pick type → enter value → Add → list → Save; shows "added · used/total · remaining" against the allowance; duplicates in list or organisation rejected.
- Verification status Pending → Verified (demo); remove blocked while scans are queued.
- Last scan request time per identifier.

### 1.6 Subscriptions
- Table: organisation, plan / modules / identifiers used, onboarded, expiry, **remaining days**, status, actions **Renew · Manage · Pause/Resume · History**.
- Durations: **Free Trial (15 days, amount must be 0)**, **1 year**, **3 years**, **Custom dates**; end date calculated automatically except Custom.
- Amount in **INR** (non-negative); no payment collected.
- Statuses: **Active, Trial, Paused, Suspended, Expired**.
- **Renew**: "same plan, identifiers & modules" or "upgrade/change plan & modules"; new end date must extend the current expiry; renewal history kept.
- **Pause** blocks scan requests (expiry unchanged); Suspended/Expired/Paused also pause queued scans.
- Plan change rejected if current users/identifiers exceed the new plan.
- **Subscription history**: every create/update/renew/pause/resume/module change with plan, modules, amount, start → end, status and allowances.
- Plans in template: Starter (5 users, 10 identifiers, 10 scans/month), Professional (25, 100, 100), Enterprise (100, 1000, 1000).

### 1.7 Modules & scan controls (organisation → Modules tab)
- Enabled-module list: BrandGuard, AssetScope, MailShield, RepuTrac, InfraSight, SurfaceWatch, VulnIntel, Dark Web.
- Per module: **Manual / Auto** mode; Auto frequency **every 1 h, 6 h, 12 h, daily, weekly** with next-run time; **Scan** button (manual); **History** (request time, mode, identifier count, status).
- A module scan covers **all verified identifiers** of the organisation.
- Organisation-level **Pause / Enable scanning**.
- Checks before queuing: module enabled, scanning not paused, subscription Active/Trial and started and not expired, at least one verified identifier, **monthly scan quota** of the plan.
- Queue states: Queued, Paused, Cancelled, Completed.

### 1.8 Activity
- Global activity log and per-organisation activity (IST timestamps).

### 1.9 Not suitable to copy as-is (prototype limitations)
No authentication or server-side authorisation; data in browser storage; invitations not sent; no temporary passwords; verification is a button without evidence; auto-scan runs only while the page is open; no audit immutability. SolvoSky implements all of these server-side per SRS and SECURITY-REQUIREMENTS.

---

## 2. Threat360 workspace (organisation tool) – what exists

### 2.1 Layout
- Collapsible sidebar with logo; footer note "prototype · simulated data".
- Header: **organisation switcher** ("Switch organization" – reloads modules for that tenant), "Real-time monitoring" indicator, **notifications** panel ("No new critical alerts"), **light/dark theme**, user menu (Profile & Settings, Sign out), **command palette / quick search** (keyboard: Tab / Enter).
- Sign-in page with ID + password.

### 2.2 Navigation (module registry)

| Group | Item | Sub-pages |
|---|---|---|
| Overview | Dashboard | – |
| Security Modules | BrandGuard | Social Presence · Rogue App Detection · Domain Impersonation · Fake Website Detection · Code Exposure · Brand Visibility · BrandMention Radar |
| | AssetScope | Subdomain Mapper · WHOIS WatchGuard |
| | MailShield | SPF · DMARC Validation |
| | RepuTrac | IP Reputation · Domain Reputation |
| | InfraSight | Historic IP · Tech Stack |
| | SurfaceWatch | Open Ports · Subdomain Takeover · Header Health · CertPulse · WAFlyzer |
| | VulnIntel | Vulnerabilities · Library Scanner · Admin Portal |
| | Dark Web | Card Leak · Customer Leaks · Employee Leaks · Third-Party Leaks |
| | Threat Fusion | Threat Feed |
| Operations | Watch List · Reports · Takedown Requests · **Power of Attorney** · **Support Tickets** · Audit Log · Settings | – |

Routes: `/` dashboard, `/m/<module>/<sub-page>`, `/m/operations/<page>`, `/findings`, `/login`.

### 2.3 Dashboard
- Organisation header: name, industry, domain, last scan.
- **Security Overview** gauge – overall security rating out of 10; **Security Posture** – overall risk score out of 10.
- Counters: Critical, High, Medium, Low, **Open**, **Mitigated**, **Exposed assets**, **Dark web**.
- **Global Threat Map** – hosting locations of monitored IPs and domains.
- **Module-wise Threat Risk Score** cards (risk out of 10 per module; click opens module).
- **Recent High Priority Alerts** table: Alert ID, Title, Indicator, Module, Severity, Status, Risk, **Open module** action.
- **Executive Security Report** – export of the dashboard summary.

### 2.4 Run Scan dialog
- Scan profiles: Full Security Scan, Brand Protection, Attack Surface, Dark Web, Threat Intelligence, Email Security, Vulnerability, Reputation.
- Live progress with stages: Initializing engine → Discovering assets → Analyzing infrastructure → Checking reputation → Searching brand threats → Analyzing exposure intelligence → Scanning vulnerabilities → Correlating threat intelligence → Calculating risk → Generating findings → Complete; "View updated results".

### 2.5 Findings (unified triage queue – `/findings`)
- Search (ID, title, asset, indicator, module, country); filters: **Module, Severity, Status**; sort: **Risk (high → low), Newest, Severity, Module**; export.
- Columns: ID, Finding, Module, Severity, Risk, Asset / Indicator, Location (city, country), Last seen, Status.
- Statuses seen: Open, Investigating, Mitigated, False Positive.
- **Investigation drawer**:
  - IP intelligence: geolocation (approximate), lat/long, ASN, ISP, hosting provider, reverse DNS, associated domain, risk score, abuse reports (90 days), blacklist hits, confidence, first/last observed.
  - Current and historical infrastructure locations; related malicious infrastructure.
  - **Correlation graph** (asset ↔ indicator ↔ malware ↔ credential exposure ↔ threat actor ↔ campaign), pan/zoom, "relationships are inferred, not confirmed".
  - **Timeline**: investigation opened, case created, **assigned** (e.g. SOC Tier 2), block recommendation generated (advisory only), marked false positive, escalated.
  - **Assignee** field; "Open in Findings".
  - Privacy rule shown in UI: raw credentials, full card numbers and personal data are never displayed.

---

## 3. Gap map – template vs SRS v0.4 → decision in SRS v0.5

| # | Template feature | SRS v0.4 | Decision (v0.5) |
|---|---|---|---|
| 1 | Per-organisation allowances (identifiers, Org Admins, Analysts) overriding the plan | Plan limits only | **Added** `FR-ADM-ORG-07`: plan gives defaults, Super Admin sets per-org allowances; cannot go below usage |
| 2 | Subscription durations (15-day trial, 1 y, 3 y, custom), INR amount, start/end, remaining days | Plan, start, end, status | **Added** `FR-ADM-SUB-05…09` |
| 3 | Subscription statuses Active / Trial / Paused / Suspended / Expired; pause blocks scans | Active / Expired / Cancelled | **Changed** to template statuses (+ Cancelled kept) |
| 4 | Renew (same / change plan), renewal & subscription history | Not specified | **Added** |
| 5 | Org creation in one form (plan, identifiers, period, modules, allowances, first Org Admin) | Partly | **Changed** `FR-ADM-ORG-03` |
| 6 | Org detail summary cards + tabs incl. Subscription history | Tabs without history/cards | **Changed** `FR-ADM-ORG-04` |
| 7 | Eight identifier types with exact validation, multi-add editor | Types listed loosely | **Changed** `FR-WL-01` + new `FR-WL-06/07` |
| 8 | Manual / Auto scanning **per module per organisation**, intervals 1 h–weekly, history, org-level pause, monthly scan quota | Super Admin starts scans; scheduling "later" | **Added** `FR-SCN-16…20` (manual in Phase E, auto in Phase F); minimum interval limited by plan |
| 9 | Users: invitation status, credential resend, per-role allowance | Resend existed; no status | **Added** `FR-ADM-USR-04` |
| 10 | Unified **Findings** page with filters, sort, export | Findings only inside module pages | **Added** 5.6 `/app/findings` |
| 11 | Investigation drawer: IP enrichment, timeline, **assignee**, correlation graph | Row detail with evidence/comments | **Added** `FR-FND-*`; correlation graph in Phase I (Threat Intelligence) |
| 12 | Dashboard counters (Open, Mitigated, Exposed assets, Dark web), Security Posture + Rating, module cards, high-priority alerts, Executive report export | Mostly present | **Changed** `FR-DSH-*` (+ executive report export) |
| 13 | Global threat map | [ASSUMPTION] | **Confirmed** for MVP using an offline IP-geolocation database (licence check required) |
| 14 | Run Scan dialog with profiles and live stages | Present (Super Admin only) | **Kept Super Admin only**; profile list aligned with template |
| 15 | Header: org switcher, notifications, theme, profile, **command palette** | No command palette | **Added** `FR-UI-08` |
| 16 | **Power of Attorney** as its own Operations page | Section inside Takedowns | **Changed**: own page `/app/power-of-attorney`; takedowns still require Approved PoA |
| 17 | **Support Tickets** page | Out of scope | **Open question** (#16 in SRS 11) – proposed Phase J |
| 18 | Dark Web sub-pages (Card Leak, Customer, Employee, Third-Party Leaks) | Dark Web later | **Recorded** in module catalogue as Hidden until Phase J |
| 19 | "Threat Fusion" name | "Threat Intelligence" | Keep **Threat Intelligence** (display name is editable in the registry) |
| 20 | Sign-in with "ID" | Email | Keep **email** sign-in |
| 21 | Legacy "Viewer" role | 3 roles | Not adopted; possible later as a custom role (FR-ROLE-08) |
| 22 | MailShield SPF + DMARC only | v0.4 added DKIM, Mail Server Health | Keep v0.4 (stronger than template) |
| 23 | Dashboard Run Scan visible in workspace | Super Admin only | Keep Super Admin only (confirmed decision) |
| 24 | Sensitive data never displayed (credentials, full card numbers, PII) | Masking with click-to-reveal | **Strengthened**: full card numbers and raw passwords are never stored or shown, even on reveal |
