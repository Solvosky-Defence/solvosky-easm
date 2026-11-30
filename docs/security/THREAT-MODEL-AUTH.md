# Threat model – Authentication, sessions and tenancy (Phase B, task B1)

| Item | Value |
|---|---|
| Version | 0.1 – 2026-11-29 |
| Scope | Customer login `/login`, CPanel login `/admin/login`, activation (invitation → password → MFA), tokens and sessions, password reset, MFA recovery, organisation/user management APIs |
| Based on | `LOGIN-USER-MANAGEMENT-SPEC.md` v1.0, `SECURITY-REQUIREMENTS.md` v0.2 (SEC-AUTH, SEC-AZ), SRS FR-AUTH / FR-ROLE |
| Method | Data flows + STRIDE per element; each threat maps to a control and a test |

## 1. Data flow and trust boundaries

```
 Browser (SPA)  ──TB1 (internet, TLS)──►  Reverse proxy  ──►  API (Kestrel)  ──TB2──►  PostgreSQL (identity, tenancy, audit)
      │                                                      │   ──TB2──►  Redis (session cache, rate-limit state)
      │◄── httpOnly refresh cookie / bearer access token ────┘   ──TB3──►  Cloudflare Turnstile (siteverify)
                                                             │   ──TB3──►  Have I Been Pwned range API (5-char prefix only)
 Operator console ──TB4 (server shell)──► create-super-admin │   ──TB3──►  SMTP provider (invitation / reset emails)
```

- **TB1** untrusted client: everything from the browser is attacker-controlled (headers, body, cookies, CAPTCHA token).
- **TB2** internal services: reached only from the API's network; least-privilege DB role `easm_app` (no DDL).
- **TB3** third parties: called over HTTPS with fixed hosts, timeouts and no user-controlled URLs.
- **TB4** server access: only operators with shell access can create a Super Admin.

## 2. Assets
Passwords and temporary passwords, MFA secrets and recovery codes, refresh tokens and session IDs, JWT signing key,
Turnstile secret, user/organisation records, the audit log, and the tenant boundary itself.

## 3. Threats and controls

| # | STRIDE | Threat | Control | Requirement | Verified by |
|---|---|---|---|---|---|
| T1 | S | Credential stuffing / password spraying on `/login` | Turnstile (server-side verify), per-IP + per-account throttling, breached-password check, mandatory TOTP | SEC-AUTH-02/03/05/13 | Rate-limit + throttle integration tests |
| T2 | S | Brute force of 6-digit TOTP | Separate TOTP attempt throttle per account, max 5 tries per challenge, challenge expires (5 min) | SEC-AUTH-03/05 | Unit + integration tests |
| T3 | S | Replay of an observed TOTP code | Store last accepted time step; reject same/earlier step | SEC-AUTH-05 | Unit test |
| T4 | S | Forged or tampered JWT (`alg=none`, key confusion) | Fixed HS256, ≥ 256-bit key from secret store, issuer/audience/lifetime/signature validation, separate audience for CPanel | SEC-AUTH-06/12 | Integration tests with forged tokens |
| T5 | S | Stolen access token used for 24 h | Per-request session check (`sid` + security stamp), idle timeout 30/15 min, revocation on logout/disable/reset | SEC-AUTH-06/08 | Integration tests: revoked session → 401 |
| T6 | S | Stolen refresh token | httpOnly + Secure + SameSite=Strict cookie, rotation on every use, reuse → revoke whole family | SEC-AUTH-07 | Integration test: reuse revokes family |
| T7 | S | Temporary password intercepted or reused | 24 h expiry, single use, hashed, only opens restricted activation session, resend invalidates previous | SEC-AUTH-04, FR-AUTH-13 | Domain + integration tests |
| T8 | S | Customer account used on CPanel login (or reverse) | Each login endpoint accepts only its account type; same generic error | SEC-AUTH-12 | Integration test |
| T9 | S | Default or hard-coded admin account | No seed admin; `create-super-admin` operator command; temporary password printed once, never logged | SEC-AUTH-11 | Integration test, code review |
| T10 | T | Mass assignment: user sets own role/organisation when invited | Role and organisation come from the server (inviter's org / CPanel form), never from request body for org users | FR-ROLE-01, spec 2.2 | Authorization tests |
| T11 | T | Cross-site request forgery on cookie endpoints (refresh, logout) | SameSite=Strict, `X-CSRF-Token` double submit, Origin check; other APIs use bearer header only | SEC-AUTH-14 | Integration test |
| T12 | R | User denies an action ("I never invited this analyst") | Audit log with actor, IP, time, correlation ID, hash chain | SEC-LOG-02/03 | Audit tests (B11) |
| T13 | I | Account enumeration via login / reset / invite responses or timing | Same message and status for unknown email, wrong password, disabled user; constant work (dummy hash verify) | SEC-AUTH-03, FR-AUTH-07 | Integration test comparing responses |
| T14 | I | Analyst reads user list or counts via direct API call | Permission `users.view` not granted to Analyst; 403 from API; UI hides menu | FR-AUTH-14, SEC-AZ-01 | Authorization matrix tests |
| T15 | I | Org A admin reads org B users | Organisation taken from token only; queries filtered by organisation; 404 for other org | SEC-AZ-03/05/07 | Tenant isolation suite (B12) |
| T16 | I | Secrets in logs, errors or audit | Log IDs only; source-generated log messages; Problem Details without internals; passwords/TOTP never logged | SEC-LOG-01 | Code review + log assertion tests |
| T17 | I | MFA secrets or hashes leaked from a DB dump | Passwords PBKDF2-SHA512 210k; recovery codes hashed; MFA secret encrypted (Data Protection, keys outside the table) | SEC-AUTH-01/05, SEC-DATA-03 | Unit tests |
| T18 | D | Attacker locks a victim out by failing logins | Temporary block only (15 min), never permanent; per-IP limits catch the attacker first | SEC-AUTH-03 | Unit test |
| T19 | D | Flooding Turnstile/HIBP/SMTP calls | Rate limits before any outbound call; timeouts; HIBP fails open, Turnstile fails closed | SEC-AUTH-02/13 | Unit tests |
| T20 | E | Analyst invites users or promotes self | Permission checks on every endpoint; Org Admin can only create Analysts in own org; role changes need re-auth | FR-AUTH-12, SEC-AZ-01 | Authorization matrix tests |
| T21 | E | Restricted activation session used to call module APIs | Activation token has its own audience/scope accepted only by activation endpoints | FR-AUTH-13 | Integration test |
| T22 | E | Password reset bypasses MFA | Reset changes the password only; sign-in still requires TOTP; reset revokes sessions | FR-AUTH-07 | Integration test |
| T23 | E | Lost-authenticator reset abused by social engineering | Only an administrator (Super Admin / Org Admin for Analysts) can reset, re-auth required, audited, user notified by email | FR-AUTH-09 | Integration + audit tests |

## 4. Residual risks (accepted, revisit in Phase K)
- **24 h access token** (product decision S3): mitigated by the per-request session check; a 15-minute token remains the
  recommended configuration.
- **HIBP unavailable** → breached-password check skipped (logged); local list still applies.
- **Turnstile outage** → logins fail closed (availability over security trade-off accepted for a security product).
- **Email account compromise** of an invited user before activation → mitigated by 24 h expiry and mandatory MFA enrolment.

## 5. Review
Re-run this review when adding SSO, API keys, a new login surface or a new third-party call in the auth flow.
