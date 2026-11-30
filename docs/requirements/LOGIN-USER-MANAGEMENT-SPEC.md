# ASM Login & User Management – Functional & Security Specification

| Item | Value |
|---|---|
| Source version | 1.0 (draft for development and review), received 2026-11-29 |
| Status | **Adopted** into `SRS.md` v0.6 and `SECURITY-REQUIREMENTS.md` v0.2 |
| Built in | Phase B (`docs/plan/DEVELOPMENT-PLAN.md`) |

> Purpose: define how organisations and users are onboarded, authenticated and authorised. All controls apply to both the user interface and the backend APIs.
> Decisions taken on 2026-11-29 are marked **Decision**.

## 1. Roles and access

| Role | Access area | Responsibilities |
|---|---|---|
| Super Admin | Internal CPanel (`/admin`) | Create and onboard organisations; provision the initial Org Admin; manage organisation and account access. |
| Organization Admin | Customer ASM portal (`/app`) | Use ASM features; add Analysts; view users and user counts of their own organisation. |
| Analyst | Customer ASM portal (`/app`) | Same ASM features as the Org Admin; **no** user management, user lists or user counts. |

| Permission | Super Admin | Org Admin | Analyst |
|---|---|---|---|
| Access internal CPanel | Yes | No | No |
| Create organisations | Yes | No | No |
| Provision initial Org Admin | Yes | No | No |
| Add Analysts | Yes (admin controls) | Yes, own org | No |
| View user list / count | Yes (admin controls) | Yes, own org | No |
| Use customer ASM modules | **Decision:** yes, by switching into an organisation's workspace as in SRS FR-ROLE-03 (every switch audited) | Yes, own org | Yes, own org |

No cross-organisation access is ever granted to customer roles.

## 2. Onboarding

### 2.1 New organisation (from CPanel)
1. Super Admin signs in to CPanel with credentials, CAPTCHA and TOTP.
2. Super Admin creates the organisation and enters the initial Org Admin's name and email. Unique organisation and user IDs are generated.
3. The system creates the organisation and a **pending** Org Admin account, generates a secure single-use temporary password and emails it with the login link.
4. The Org Admin signs in with email, temporary password and CAPTCHA. Successful use proves ownership of the email account.
5. The user must create and confirm a new permanent password. The temporary password is invalidated. No module access yet.
6. A Google Authenticator-compatible QR code and manual key are shown; the user submits a valid 6-digit TOTP code.
7. After MFA enrolment the account becomes **Active**, a full session is issued and the user is redirected to the dashboard.

### 2.2 Analyst onboarding (by Org Admin)
User Management → Add User → name + email. The backend assigns the **Analyst** role and the **inviting admin's organisation** (never taken from the request). Same invitation email, steps 4–7. Analysts can never invite users.

### 2.3 Account states

| State | Behaviour |
|---|---|
| Pending invitation | No ASM access; valid temporary credentials can start activation. |
| Setup pending | Restricted activation session: only the remaining activation steps. |
| Active | Normal login with password + MFA. |
| Disabled / suspended | Login denied; existing sessions revoked. |

Resending an invitation invalidates all previous temporary passwords. Permanent passwords are never emailed. The restricted activation session prevents replay of the first-use credential.

## 3. Login and authentication

- **Customer portal** (`/login`): email, password, CAPTCHA → backend checks credentials, account state and rate limits (pending users go only to activation) → 6-digit TOTP → session only after both factors.
- **CPanel** (`/admin/login`): admin email, password, CAPTCHA, mandatory TOTP; access only with the Super Admin role. Internal accounts are provisioned by a controlled internal process; no public sign-up.
- **Email**: verified through the invitation credential; unverified users never reach the dashboard. No separate email OTP on every login.
- **Forgot password**: single-use, time-limited link; never reveals whether the email exists; does not bypass MFA.
- **Lost authenticator**: recovery codes or administrator-assisted reset; revoke sessions; MFA enrolment required again.

| Screen | Elements |
|---|---|
| Customer login | Email, password, show/hide password, CAPTCHA, Login, Forgot password |
| CPanel login | Admin email, password, show/hide password, CAPTCHA, Login |
| First-time setup | New password, confirm password, password rules, QR code / manual key, TOTP input |
| MFA challenge | 6-digit code, Verify, recovery option |

## 4. Security controls

| Control | Requirement | Implementation decision |
|---|---|---|
| Password security | Server-side policy, long passwords, reject common or compromised passwords, salted adaptive hashes, never log passwords or temporary credentials | 12–128 chars; local common list + **Have I Been Pwned** k-anonymity range API (SEC-AUTH-02) |
| Rate limiting | Throttle password, TOTP, reset and resend attempts by account and IP; progressive delays; no permanent attacker-triggered lockout | SEC-AUTH-03 |
| CAPTCHA | Customer and CPanel login, validated server-side; rate limits independent of CAPTCHA | **Cloudflare Turnstile** (SEC-AUTH-13) |
| MFA | Mandatory TOTP for all roles; encrypted secrets; reject replayed codes; rate-limited; no dashboard before MFA | SEC-AUTH-05 |
| Tenant isolation & RBAC | Role and organisation checks on every protected API; Analysts get no user data, even by direct API call | SEC-AZ-01..07, FR-AUTH-14 |
| Sessions & transport | HTTPS, secure HttpOnly cookies, session rotation after authentication, revoke on logout / disable / reset, CSRF protection | SEC-AUTH-06/07/08/14 |
| Audit & email | Log invitations, logins, failures, MFA changes, role changes, disablement – without secrets; authenticated sending domain (SPF, DKIM, DMARC) | SEC-LOG-02/03, FR-AUD |

## 5. Configurable defaults (approved 2026-11-29)

| Setting | Value |
|---|---|
| Password minimum | 12 characters |
| Temporary password expiry | 24 hours |
| Reset link expiry | 30 minutes |
| Throttle | 5 failed attempts within 15 minutes → progressive delay / temporary block |
| TOTP | 6 digits, 30-second period |
| Idle session timeout | 30 minutes (customers), 15 minutes (CPanel) |
| Access token / refresh token | 24 hours / 7 days absolute, with per-request session check |

## 6. Acceptance criteria (QA sign-off)

- New organisations and Analysts complete invitation, password change and MFA before reaching the dashboard. Expired or reused invitations are rejected.
- Org Admins can add Analysts and see only their own organisation's users. Analysts cannot view user counts or call user-management APIs.
- Incorrect credentials, missing CAPTCHA, invalid MFA and rate-limit violations block access; customer accounts cannot sign in to CPanel.
- Reset, recovery, suspension and logout behave securely; audit events contain no passwords, MFA secrets or temporary credentials.
