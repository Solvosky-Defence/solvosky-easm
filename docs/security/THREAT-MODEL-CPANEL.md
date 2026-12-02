# Threat Model – Super Admin Panel (CPanel)

Scope: `/admin/*` pages and `/api/v1/admin/*` endpoints (SRS 4). Companion to `THREAT-MODEL-AUTH.md`.
Method: STRIDE per asset. Every control lists where it is implemented and which test proves it.

## Assets
| Asset | Why it matters |
|---|---|
| Organisations, subscriptions, allowances | Decide who may use the platform and what it scans |
| Organisation users and invitations | A temporary password gives first access to a customer account |
| Identifiers (domains, IPs, apps, VIP e-mails, BINs) | Define what is scanned – scanning a target we are not authorised for is a legal risk |
| Takedown cases | Contain attacker infrastructure and customer evidence |
| Audit log, subscription history | Evidence of who changed what; must not be altered |

## Trust boundaries
Browser (CPanel SPA) → API (Super Admin policy) → PostgreSQL (`easm_app`, least privilege).
The CPanel is the most powerful surface of the platform: one compromised Super Admin session affects every tenant.

## Threats and controls

| # | STRIDE | Threat | Control | Where | Test |
|---|---|---|---|---|---|
| C1 | Spoofing | Customer token used against admin API | Super Admin policy requires role `SuperAdmin` **and** CPanel audience; fallback policy denies anonymous | `AdminControllerBase`, `AuthenticationSetup` | `AdminApiTests.AdminEndpoints_RejectAnonymousAndCustomerUsers` |
| C2 | Spoofing | Stolen Super Admin session reused | MFA, 15 min idle timeout, rotating refresh token with reuse detection, per-request session check | Auth (Phase B) | `AuthFlowTests` |
| C3 | Tampering | Mass assignment (e.g. setting `status`, `reference` or `organizationId` on update) | Dedicated request records per action – only listed fields bind; IDs come from the route | `Application/Admin/*Request` | `AdminApiTests` (create/update flows) |
| C4 | Tampering | Invalid or dangerous identifiers (private IPs, look-alike app hosts, `user:pass@` URLs, scripts) | Catalogue validation rules (`public-ip`, `https-url:host`, …) on the server; normalisation; unique per organisation | `IdentifierRules`, `OrganizationChecks` | `IdentifierRulesTests`, `AdminApiTests.Identifiers_*` |
| C5 | Tampering | Allowances, plan or dates manipulated to exceed limits | Allowance never below usage; seats checked per role; trial amount 0; renewal must extend; dates must match the term | Domain `Organization`, handlers | `SubscriptionRulesTests`, `AdminApiTests.Allowances_*`, `Subscription_*` |
| C6 | Tampering | Audit log or subscription history altered or deleted | Append-only: EF interceptor **and** database triggers (UPDATE/DELETE/TRUNCATE rejected for every role) **and** `easm_app` lacks UPDATE/DELETE | `AuditingInterceptor`, migration `AppendOnlyAuditTables` | `AdminApiTests.AuditEntries_AreAppendOnly` |
| C7 | Tampering | Lost update when two admins edit the same record | `xmin` concurrency token → 409 `concurrency_conflict` | `Entity`, `GlobalExceptionHandler` | – (mapping covered by code review) |
| C8 | Repudiation | Admin denies an action | Every command writes an audit entry (actor, time, organisation, target) in the same transaction | `AdminContext.Audit` | `AdminApiTests.CreateOrganization_*` (activity check) |
| C9 | Information disclosure | Temporary password leaks (logs, audit, caches, browser storage) | Generated with CSPRNG, stored only as hash, returned once with `Cache-Control: no-store`, never written to audit/logs, never stored by the SPA | `UserInvitations`, controllers, `InvitationDialog` | `AdminApiTests` (audit has no password), `InvitationDialog.test` |
| C10 | Information disclosure | Error details reveal SQL, constraint names or stack traces | Problem Details with safe messages; unique violations → 409 `duplicate` without constraint names; no stack traces outside Development | `GlobalExceptionHandler` | `ApiFoundationTests` |
| C11 | Information disclosure | Tenant data of deleted organisations still visible | Soft delete; every admin query applies `!IsDeleted` explicitly after `IgnoreQueryFilters` at the query root | `AdminQueries`, `AdminStore` | `AdminApiTests.DeleteOrganization_*` |
| C12 | Information disclosure | Takedown target URLs opened by the CPanel (SSRF / drive-by) | Targets stored and shown as text only; never fetched or linked | `Takedown`, `TakedownDialog` | Code review |
| C13 | Injection | SQL injection through search | EF parameters; `ILIKE` patterns escape `%`, `_`, `\`; sort fields allow-listed | `Like`, `SortSpec` | `SortSpecTests` |
| C14 | Injection | CSV injection in takedown export | Cells starting with `= + - @` are prefixed with `'`; quotes escaped | `TakedownsPage` | `format.test.ts` (`csvCell`) |
| C15 | Injection | Stored XSS through names, notes, identifiers | React escapes all text; no `dangerouslySetInnerHTML` (lint rule `react/no-danger`); control characters stripped on the server | Frontend, `SafeText` | `AdminTable.test` (script text rendered as text) |
| C16 | Denial of service | Huge lists or bulk payloads | Paging max 100, search max 100 chars, bulk identifiers max 1,000, request body limit, rate limiting | `PagedQueryValidator`, validators, Kestrel limits | Validator tests |
| C17 | Elevation of privilege | Super Admin accounts created or changed through the CPanel | Not possible: only org users (OrgAdmin/Analyst) can be created/edited; Super Admins only via the internal command | `UserChecks`, validators | `AdminValidatorTests`, `AdminHandlerTests` (Super Admins not editable) |
| C18 | Elevation of privilege | Suspended users or users of suspended/deleted organisations keep access | Suspension disables the account and rotates the security stamp (sessions end); session check verifies organisation status | `User.Disable`, `SessionValidator` | `AdminApiTests.DeleteOrganization_*` |
| C18 | Information disclosure | Temporary password leaks through the invitation e-mail path (outbox, logs, API response, DB dump) | E-mail mode: password created only at send time, hash saved first; outbox stores user ID + kind only; API returns no password; logs hold message ID + error code; audit has no password | `EfEmailOutbox`, `EmailOutboxWorker`, `SmtpEmailSender` | `EmailDeliveryTests` |
| C19 | Spoofing / Tampering | E-mail content injection (names with markup or header line breaks), phishing look-alike links | Every value HTML-encoded; fixed subjects; control characters stripped from header names; one link only (`App:PublicBaseUrl`/login), no images or tracking | `InvitationEmail`, `SmtpEmailSender` | `InvitationEmailTests` |
| C20 | Information disclosure | SMTP credentials exposed or sent in clear | Key only in user-secrets / secret store; STARTTLS or TLS required (plain only in Development, startup refuses otherwise); certificates validated | `EmailOptions.Validate`, `SmtpEmailSender` | `EmailDeliveryTests.Settings_*` |
| C21 | Denial of service | Inbox flooding through repeated resends; stuck or duplicate sends | Max 5 invitation e-mails per user / 24 h; back-off 1/5/15/60 min, give up after 5; `FOR UPDATE SKIP LOCKED` claim with lock expiry; resend revokes the old password and cancels unsent e-mails | `ResendInvitationHandler`, `EmailOutboxWorker` | `AdminHandlerTests.EmailOn_*`, `EmailMessageTests`, `EmailDeliveryTests` |
| C22 | Spoofing / Information disclosure | Password-reset abuse: account enumeration, token guessing or theft, flooding a victim's inbox, reset bypassing MFA | Same 202 answer for every address; 256-bit token, SHA-256 hash at rest, 30 min, single use, newest only, in the URL fragment (not sent to servers or Referer); CAPTCHA + per-IP limit + 3 e-mails/account/hour; reset ends all sessions and keeps TOTP | `ForgotPasswordHandler`, `ResetPasswordHandler`, `EmailOutboxWorker` | `EmailDeliveryTests.ForgotPassword_*`, `PasswordResetTests` |
| C23 | Spoofing | Lost-authenticator self-service abused: attacker with the password (and the mailbox) replaces the authenticator; code guessing; inbox flooding | Needs the password step first; 6-digit code, hash bound to user, 10 min, single use, 5 tries + account throttle, newest only, 3 per hour; ends all sessions; notice e-mail; customer accounts only; audited. **Accepted risk** (product decision 2026-12-01): password + mailbox access is enough | `RequestLostAuthenticatorCodeHandler`, `VerifyLostAuthenticatorCodeHandler`, `EmailOutboxWorker` | `LostAuthenticatorTests` |

## Open items (tracked)
- Step-up re-authentication for destructive actions (delete organisation, suspend) – Phase B5 rest.
- Invitation e-mails (Mailpit locally) instead of showing the temporary password – B6.
- Daily job that sets subscriptions to Expired and sends reminders (FR-ADM-SUB-06/10) – Worker.
- Super Admin workspace switching with audited `X-Organization-Id` – B8.

## Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-30 | Initial CPanel threat model |
