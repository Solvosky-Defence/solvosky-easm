# SolvoSky Defender EASM – Security Requirements

| Item | Value |
|---|---|
| Document version | 0.2 (draft) |
| Date | 2026-11-29 |
| Status | Draft – under review |
| Related | `docs/requirements/SRS.md` (functional), `docs/foundation/*` (implementation rules), `docs/plan/DEVELOPMENT-PLAN.md` |

> SolvoSky is a **security product**. Customers trust it with the map of their attack surface, and its scanners can reach any host on the internet. A weakness in this platform is a weakness in every customer. This document defines the security bar the product must meet. A feature is not "done" until it meets the controls that apply to it (see Section 12).

---

## 1. Principles

1. **Secure by default** – the safest setting is the default; weaker settings require an explicit, audited decision.
2. **Deny by default** – no endpoint, page, file or job is reachable unless a rule explicitly allows it.
3. **Least privilege** – users, database roles, containers, scanners and API keys get only the rights they need.
4. **Defence in depth** – every important rule is enforced in more than one layer (UI + API + database).
5. **Tenant isolation is absolute** – one organisation must never see, change or infer another organisation's data.
6. **Never trust input** – user input, scanner output, third-party API data, files and webhook responses are all untrusted.
7. **Everything security-relevant is audited** – and the audit trail cannot be changed by the application.
8. **No secrets in code** – ever (see foundation 03).
9. **Security is tested** – every control has an automated test or a review checklist item.

## 2. Standards and references

| Standard | How we use it |
|---|---|
| **OWASP ASVS (current version), Level 2** | Baseline verification standard for the web app and API. Level 3 controls for authentication, tenant isolation and the audit log. |
| **OWASP Top 10** (web) and **OWASP API Security Top 10** | Review checklist for every PR touching API or UI. |
| **NIST SP 800-63B** | Password and authenticator rules. |
| **CERT-In Directions (India, 2022)** | Log retention (minimum 180 days), clock synchronisation, incident reporting timelines – applies to the hosted service. **[Confirm with legal]** |
| **Digital Personal Data Protection Act, 2023 (India) + Rules** | Personal data handling (users, leaked emails/credentials found by scans). **[Confirm with legal]** |
| ISO/IEC 27001 Annex A | Long-term target for company certification; our controls are written to map to it. |

## 3. What we protect (assets)

| Asset | Why it matters | Impact if compromised |
|---|---|---|
| Customer findings & asset inventory | A ready-made attack plan for the customer | Critical |
| Tenant boundary | Core promise of a multi-tenant product | Critical |
| Super Admin accounts | Access to every organisation, can start scans | Critical |
| Scanner infrastructure | Could be abused to attack third parties | Critical |
| Credentials, sessions, API keys | Account takeover | High |
| Power of Attorney documents & legal records | Confidential legal documents | High |
| Leaked data found by scans (emails, credentials, BINs) | Sensitive personal/financial data | High |
| Audit log | Evidence for customers, regulators and investigations | High |
| Source code, CI/CD, secrets | Supply-chain compromise | High |

## 4. Threat model summary (STRIDE)

| Threat | Example against SolvoSky | Main controls |
|---|---|---|
| **S**poofing | Stolen password, phishing of Super Admin, forged JWT | MFA (SEC-AUTH-05), lockout, short-lived signed tokens, refresh-token reuse detection |
| **T**ampering | Analyst changes another org's finding (IDOR), editing audit rows, poisoned scanner output | Tenant filter + ownership checks, append-only audit with hash chain, output validation |
| **R**epudiation | "I never approved that identifier / started that scan" | Audit log with actor, IP, time, correlation ID; Super Admin actions always audited |
| **I**nformation disclosure | Cross-tenant data leak, cache key collision, verbose errors, secrets in logs | Global tenant filter, org-scoped cache keys, Problem Details without internals, log redaction |
| **D**enial of service | Login flooding, huge exports, scan flooding | Rate limits (foundation 09), page-size caps, job quotas per plan |
| **E**levation of privilege | Analyst calls an admin endpoint; Org Admin creates Org Admin | Permission policies on every endpoint, deny by default, authorization tests per role |
| **Scanner abuse** (product-specific) | Attacker adds a victim's domain and makes SolvoSky scan it; SSRF to cloud metadata | Only Super Admin adds identifiers, verification before scan, scope re-check at run time, private-range blocking |

A short STRIDE review is done for every new module or integration and recorded in its design notes.

## 5. Identity, authentication and sessions

| ID | Requirement |
|---|---|
| SEC-AUTH-01 | Passwords hashed with ASP.NET Core Identity's password hasher (PBKDF2, current Identity defaults) – never reversible, never logged. |
| SEC-AUTH-02 | Password policy (NIST 800-63B): minimum **12** characters, maximum 128, all characters allowed (including spaces and Unicode), no forced periodic change, no composition rules. Reject the 10,000 most common passwords, passwords containing the email/organisation name, and **breached passwords** via the Have I Been Pwned k-anonymity range API (first 5 hex chars of SHA-1 only, `Add-Padding: true`, 3 s timeout; on API failure the local list still applies and a warning is logged). |
| SEC-AUTH-03 | **Throttling, not permanent lockout**: password, TOTP, reset and invitation-resend attempts are limited per account **and** per IP (default 5 failures / 15 min → progressive delay and 15-minute temporary block, configurable). An attacker cannot lock a user out permanently. Every failure and block is audit-logged. Responses never reveal whether the email exists or which factor failed. |
| SEC-AUTH-04 | Temporary passwords (invitations): cryptographically random (≥ 16 chars), single use, **expire after 24 h**, hashed at rest, sent only by email, open only a **restricted activation session** (set password + enrol MFA, 30 min), invalidated on first use and on resend. Permanent passwords are never emailed. |
| SEC-AUTH-05 | **MFA (TOTP, Google Authenticator-compatible, 6 digits / 30 s, ±1 step) is mandatory for every role**, enrolled during activation before any access. Secrets encrypted at rest (SEC-DATA-03); each accepted time-step is stored so a code cannot be replayed; attempts throttled (SEC-AUTH-03). Recovery: 10 single-use hashed recovery codes, or administrator-assisted reset that revokes all sessions and forces re-enrolment (audited). |
| SEC-AUTH-06 | Access token: JWT, signed (HMAC-SHA256 with ≥ 256-bit key from secret store, or asymmetric later), lifetime **24 hours** (decision S3, configurable `Auth:AccessTokenLifetime`), validated issuer/audience/lifetime/signature, `alg` fixed (no `none`), clock skew ≤ 30 s. Because the token is long-lived, it carries a session ID (`sid`) and **every request checks that the session is still active** (server-side, cached ≤ 30 s, cache cleared on revoke), so sign-out, password change, MFA reset, role change, suspension and refresh-token theft take effect immediately – not after 24 h. |
| SEC-AUTH-07 | Refresh token: random 256-bit, stored hashed, httpOnly + Secure + SameSite=Strict cookie, lifetime **7 days absolute** (decision S3, configurable `Auth:RefreshTokenLifetime`; the user signs in again after 7 days), **rotated on every use**; reuse of an old token revokes the whole token family (theft detection). |
| SEC-AUTH-08 | Sessions are revoked immediately on: sign-out, password change/reset, role change, user or organisation suspension, MFA reset. **Idle timeout** 30 min (customers) / 15 min (Super Admin), absolute 7 days; the session ID is rotated after sign-in and after activation. A `security_stamp` check runs on refresh. |
| SEC-AUTH-09 | Password reset tokens: single use, 30-minute expiry, hashed at rest; reset invalidates all sessions. |
| SEC-AUTH-10 | Users can see their active sessions (device, IP, last used) and revoke them **[Phase D]**. |
| SEC-AUTH-11 | At least one active Super Admin must always exist; Super Admin creation and role changes require MFA re-authentication. |
| SEC-AUTH-12 | **Separate login surfaces**: `/login` for customers, `/admin/login` (CPanel) for Super Admins; each endpoint accepts only its own account type (same generic error otherwise). Super Admin tokens carry a distinct audience. |
| SEC-AUTH-13 | **CAPTCHA**: Cloudflare Turnstile on both logins and forgot-password; verified server-side (secret key from secret store, hostname + action checked, token single use); fails closed. Rate limits apply independently. |
| SEC-AUTH-14 | **CSRF**: the refresh/sign-out endpoints that use the cookie require SameSite=Strict + an anti-forgery header (`X-CSRF-Token` double-submit) and check `Origin`. Other APIs use the bearer token only (not cookies). |

## 6. Authorization and tenant isolation

| ID | Requirement |
|---|---|
| SEC-AZ-01 | Authorization is **permission-based**: each endpoint requires a named permission (e.g. `findings.status.change`). Roles map to permissions in data (see SRS 3.7), not in `if (role == …)` code. |
| SEC-AZ-02 | Fallback policy = authenticated user required; anonymous endpoints are explicitly marked and listed in a test. |
| SEC-AZ-03 | Organisation ID for Org Admin/Analyst comes **only from the token**; the `X-Organization-Id` header is honoured only for Super Admins and every switch is audited. |
| SEC-AZ-04 | EF Core global tenant filter on all tenant-owned entities; admin cross-tenant queries are isolated in dedicated handlers using `IgnoreQueryFilters()` and covered by tests. |
| SEC-AZ-05 | Objects from another organisation return **404**, never 403 (no existence leak). |
| SEC-AZ-06 | Disabled modules return 403 from the API, not only hidden in the menu. |
| SEC-AZ-07 | **Automated isolation tests**: for every endpoint, a test signs in as a user of org A and tries to read/write org B's resources. CI fails if any succeeds. |
| SEC-AZ-08 | PostgreSQL Row-Level Security on the most sensitive tables (findings, assets, identifiers) as a second layer (decision S1, ADR in Phase B). |
| SEC-AZ-09 | Sensitive "Click to reveal" values require a separate permission and are audit-logged per reveal. |

## 7. Data protection

| ID | Requirement |
|---|---|
| SEC-DATA-01 | TLS 1.2+ (prefer 1.3) for every external connection; HSTS in Staging/Production; internal service connections (DB, Redis) use TLS in Production. |
| SEC-DATA-02 | Encryption at rest: encrypted disks/volumes for database, backups and file storage. |
| SEC-DATA-03 | Field-level encryption (AES-256-GCM via ASP.NET Core Data Protection or envelope encryption with a KMS) for: leaked credential values, integration secrets (third-party API keys, webhook secrets), MFA secrets. |
| SEC-DATA-04 | Data Protection key ring persisted to a protected store (database or KMS), never to the container's local disk in Production. |
| SEC-DATA-05 | Secrets in a secret manager in Production (foundation 03); rotation procedure documented for JWT key, DB passwords, SMTP, third-party API keys. |
| SEC-DATA-06 | Data minimisation: store leaked passwords only masked/hashed unless the customer explicitly needs the value **[ASSUMPTION]**; no card numbers beyond BIN + last 4. |
| SEC-DATA-07 | Retention and deletion rules per data type (SRS 11) enforced by scheduled jobs; deletion of an organisation follows a documented off-boarding process (export, then delete/anonymise). |
| SEC-DATA-08 | Backups encrypted, stored off-site, restore tested at least quarterly (NFR-BAK-01). |
| SEC-DATA-09 | Personal data in logs: IDs only (foundation 04). |

## 8. Input, output and files

| ID | Requirement |
|---|---|
| SEC-IO-01 | Server-side validation on every input (foundation 07); allow-lists for sort fields, enums, identifier types. |
| SEC-IO-02 | Parameterised queries only (EF Core / Npgsql parameters). Raw SQL only through `FromSql` with parameters and code review. |
| SEC-IO-03 | Output encoding: React escapes by default; `dangerouslySetInnerHTML` is forbidden (lint rule). Scanner-provided HTML/titles are displayed as text only. |
| SEC-IO-04 | Content Security Policy on the frontend: no inline scripts, `object-src 'none'`, `base-uri 'none'`, `frame-ancestors 'none'`; nonce/hash only if unavoidable. |
| SEC-IO-05 | CSV exports neutralise formula injection (cells starting with `= + - @ \t \r` are prefixed with `'`). |
| SEC-IO-06 | File uploads (PoA, logos): allow-list of types (PDF; PNG/JPEG/SVG-sanitised for logos), magic-byte check, max size 10 MB, random storage name, stored outside the web root (object storage or protected volume), malware scan (ClamAV container) before the file is available, downloaded only through an authorised endpoint with `Content-Disposition: attachment`. |
| SEC-IO-07 | Outbound HTTP made by the platform (webhooks, third-party APIs) goes through one `SafeHttpClient`: HTTPS only, timeouts, size limits, no redirects to private ranges, **SSRF protection** blocking loopback, RFC 1918, link-local, CGNAT and cloud metadata addresses (`169.254.169.254`, `fd00:ec2::254`), with DNS resolved and checked before connecting (prevents DNS rebinding). |
| SEC-IO-08 | Deserialisation: System.Text.Json only, no polymorphic type handling from untrusted input. |
| SEC-IO-09 | Email templates escape all dynamic values; links point only to `App:PublicBaseUrl`. |

## 9. Scanner safety (product-specific)

The scanning engine is the most dangerous part of the product: it sends traffic to the internet on our behalf.

| ID | Requirement |
|---|---|
| SEC-SCN-01 | Only **Verified** identifiers (and assets derived from them) are scanned. Verification records who approved it, when, and the evidence (PoA / agreement reference). |
| SEC-SCN-02 | **Scope is re-checked at execution time** inside the Worker, not only when the scan is queued: identifier still verified, not paused, organisation active, target not in exclusions, plan allows the module. |
| SEC-SCN-03 | Derived assets (e.g. subdomains discovered from a verified domain) are in scope only if they belong to the verified root (same registrable domain) or the IP is listed as a verified identifier. Third-party hosts found by discovery (CDNs, SaaS) are **recorded passively but not actively scanned** unless explicitly verified. |
| SEC-SCN-04 | Private, reserved and special-use IP ranges are never scanned (same block list as SEC-IO-07). |
| SEC-SCN-05 | Non-destructive only: no brute force, no exploitation, no denial-of-service, no credential testing. Template-based checks (VulnIntel) use a reviewed allow-list of safe templates. |
| SEC-SCN-06 | Per-target and per-organisation rate limits, concurrency limits and timeouts, configurable per scan profile. |
| SEC-SCN-07 | Scanners run in **isolated containers**: non-root, read-only file system, no host mounts, CPU/memory limits, no access to the database or internal network – results are returned to the Worker through a queue/API and validated there. |
| SEC-SCN-08 | Dedicated egress IP(s) for scanning, published to customers so they can allow-list/recognise traffic; identifying User-Agent (e.g. `SolvoSkyEASM-Scanner (+https://…/scanner)`). |
| SEC-SCN-09 | **Kill switch**: Super Admin can stop all scans globally or per organisation immediately; audited. |
| SEC-SCN-10 | Scanner output is untrusted: schema-validated, size-limited (per field and per result), normalised, and HTML/JS never rendered. |
| SEC-SCN-11 | Every scan is audited with actor, scope (list of targets), profile, start/end, result. |
| SEC-SCN-12 | Third-party scanner tools are pinned by version and checksum/image digest, and updated through reviewed PRs. |
| SEC-SCN-13 | Abuse handling: a documented process and contact for third parties who report unwanted scanning. |

## 10. Logging, audit and monitoring

| ID | Requirement |
|---|---|
| SEC-LOG-01 | Structured logs with correlation IDs (foundation 04); secrets and personal data never logged. |
| SEC-LOG-02 | Audit log is append-only at database permission level (foundation 12). |
| SEC-LOG-03 | **Tamper evidence**: each audit row stores `hash = SHA-256(previous_hash + row data)`; a scheduled job verifies the chain and raises a critical alert on a break. |
| SEC-LOG-04 | Security alerts to Super Admins for: repeated failed sign-ins, MFA disabled, new Super Admin, kill switch used, audit chain break, unusual export volume. |
| SEC-LOG-05 | Retention: audit log ≥ 1 year online, application logs ≥ 180 days (CERT-In) **[ASSUMPTION – confirm]**. |
| SEC-LOG-06 | All servers synchronised to a trusted NTP source; all stored times UTC. |
| SEC-LOG-07 | Error monitoring with alerting (tool chosen with hosting, Phase K). |

## 11. Secure development lifecycle (SDLC)

| ID | Requirement | When |
|---|---|---|
| SEC-SDLC-01 | Branch protection on `main` and `develop`: PR required, at least one review (self-review checklist while solo), CI green, no force-push. | Phase A |
| SEC-SDLC-02 | **CI security gates** (GitHub Actions): build + tests, `dotnet list package --vulnerable --include-transitive`, `npm audit --audit-level=high`, secret scanning (GitHub secret scanning + gitleaks), static analysis (CodeQL for C# and TypeScript). High/critical findings block merge. | Phase A |
| SEC-SDLC-03 | Dependabot for NuGet, npm, Docker images and GitHub Actions; weekly. | Phase A |
| SEC-SDLC-04 | Container image scanning (Trivy) and pinned image digests for Api, Worker and scanner images. | Phase E |
| SEC-SDLC-05 | SBOM (CycloneDX) generated for each release. | Phase K |
| SEC-SDLC-06 | Threat model (Section 4 style) written for each new module/integration before coding. | Every phase |
| SEC-SDLC-07 | Security unit/integration tests: authorization matrix tests, tenant isolation tests, validation tests, rate-limit tests. | From Phase B |
| SEC-SDLC-08 | DAST: OWASP ZAP baseline scan against Staging in CI. | Phase K (baseline from Phase D) |
| SEC-SDLC-09 | Independent penetration test before first customer go-live; findings fixed or risk-accepted in writing. | Phase K |
| SEC-SDLC-10 | Vulnerability disclosure: `/.well-known/security.txt` and a security contact; internal fix SLAs – Critical 48 h, High 7 days, Medium 30 days, Low 90 days. | Phase K |
| SEC-SDLC-11 | Licence check for every new dependency (foundation 02). | Always |
| SEC-SDLC-12 | Signed commits recommended; GitHub account protected with 2FA (required for all org members). | Now |

## 12. Security Definition of Done (per feature / PR)

A PR is mergeable only when all applicable items are true:

- [ ] Every new endpoint has a permission policy (or is explicitly anonymous and listed).
- [ ] Tenant-owned data uses the tenant filter; cross-tenant test added.
- [ ] Input validated (validator + unit tests); sort/filter allow-lists defined.
- [ ] No secrets, tokens or personal data in code, logs, tests or fixtures.
- [ ] Security-relevant actions write audit events (SRS FR-AUD-01).
- [ ] Errors return Problem Details without internal details.
- [ ] Untrusted content (scanner output, third-party data) is validated and rendered as text.
- [ ] New dependency: licence OK, no known high/critical vulnerabilities.
- [ ] CI security gates green.
- [ ] Threat-model notes updated if the feature adds a new trust boundary (new integration, new file type, new outbound call).

## 13. Incident response (product operations)

1. **Detect** – security alerts (SEC-LOG-04), error monitoring, customer reports, security.txt reports.
2. **Contain** – kill switch for scans, revoke sessions/API keys, suspend accounts or organisations, rotate secrets.
3. **Investigate** – audit log + correlation IDs + application logs.
4. **Notify** – affected customers; CERT-In within the legally required time for reportable incidents **[confirm with legal]**.
5. **Recover and learn** – fix, test, write a post-incident review, add regression tests.

A one-page runbook is written in Phase K.

## 14. Open security decisions

| # | Decision | Proposed default | Decide by |
|---|---|---|---|
| S1 | PostgreSQL Row-Level Security as second tenant layer | **Decided 2026-11-29: Yes** for findings/assets/identifiers (ADR in Phase B) | Phase B |
| S2 | JWT signing: HMAC vs asymmetric (RS256/ES256) | **Decided 2026-11-29:** HMAC-SHA256 (≥ 256-bit key, key ID for rotation) now; asymmetric when another service validates tokens | Phase B |
| S3 | Token lifetimes | **Decided 2026-11-29 (product owner):** access token 24 h, refresh token 7 days absolute, both configurable. Compensating control: per-request session check (SEC-AUTH-06). Security recommendation kept on record: 15 min access token gives the same user experience with silent refresh – switch by configuration only | Phase B |
| S4 | Storage of leaked credential values | Masked only by default | Phase J (Dark Web) |
| S5 | File storage | MinIO (S3-compatible) locally, object storage in production | Phase H |
| S6 | Secret manager / KMS | Decided with hosting | Phase K |
| S7 | Breached-password API check | **Decided 2026-11-29:** on – HIBP k-anonymity range API + local list (SEC-AUTH-02) | Phase B |

## 15. Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | First draft: principles, threat model, controls for auth, authorization, data, I/O, scanners, logging, SDLC, security DoD |
| 0.2 | 2026-11-29 | Decisions S1, S2, S3 (access 24 h / refresh 7 days + per-request session check), S7; Login & User Management spec v1.0: MFA for all roles, activation session, 24 h temporary passwords, throttling instead of lockout, idle timeouts, breached-password check (HIBP), SEC-AUTH-12 separate logins, SEC-AUTH-13 Turnstile, SEC-AUTH-14 CSRF |
