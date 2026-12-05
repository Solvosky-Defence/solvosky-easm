# E-mail delivery (invitations)

SolvoSky sends invitation e-mails through any SMTP server. We use **Brevo** (free plan, 300 e-mails/day) for
real e-mail, and **Mailpit** on your own machine when you only want to look at e-mails without sending them.

## How it works

1. A Super Admin invites a user (or creates an organisation with its first admin, or clicks *Resend invitation*).
2. In the **same database transaction** the API writes a row to `notifications.email_outbox` (the *outbox*).
   The row holds only the user ID and the kind of e-mail – no address list, no body, **no password**.
3. A background processor inside the API checks the outbox every 5 seconds. For each due row it
   - checks the user is still waiting for activation and the organisation is active (otherwise: *Cancelled*),
   - creates a new temporary password, **saves only its hash**, then
   - renders the e-mail and sends it over SMTP (TLS required).
4. Success → *Sent* and an audit entry `user.invitation-emailed`. Failure → *Retrying* after 1, 5, 15 and 60
   minutes; after 5 attempts → *Failed* and an audit entry. The Users list in the CPanel shows the status.

The plain password exists only in memory for a moment and in the e-mail itself. It is never returned to the
CPanel, never written to the outbox, the audit log or the application logs.

*Resend invitation* revokes the old temporary password **immediately**, cancels unsent e-mails for that user and
queues a new one. At most 5 invitation e-mails per user per 24 hours.

Several API instances can run at once: each row is claimed with `FOR UPDATE SKIP LOCKED`, so it is sent once.

### Switched off (default)

`Email:Enabled = false` keeps the original flow: the temporary password is shown once in the CPanel and the
Super Admin hands it over. Automated tests run this way unless they switch e-mail on.

## Password reset ("Forgot password?")

Customer accounts (Org Admin, Analyst) that are **Active** can reset their own password from `/login` →
*Forgot password?* → `/forgot-password`:

1. The person enters their email and passes the CAPTCHA. The API **always** answers with the same message, whether or
   not the address exists, so nobody can test which emails have accounts.
2. For an active account the API queues a `PasswordReset` e-mail (max **3 per account per hour**). The sender creates a
   256-bit random token at sending time, stores **only its SHA-256 hash** (`identity.password_reset_tokens`), and
   e-mails the link `…/reset-password#token=…`. The token sits in the URL *fragment*, so it is never sent to a server or
   leaked through the Referer header; the page removes it from the address bar at once.
3. The link works **once**, for **30 minutes**. A newer link makes older ones useless.
4. Saving the new password checks the full password policy, **ends every session** on every device and lifts a
   temporary sign-in block. It does **not** sign in, and it does **not** change the authenticator: the next sign-in
   needs the new password **and** the 6-digit code.
5. Audit entries: `user.password-reset-requested`, `user.password-reset-emailed`, `user.password-reset` – never the
   token or the password.

Super Admin passwords are not reset by e-mail (the CPanel has no self-service reset); the operator handles them.
With e-mail switched off, reset requests are accepted but nothing is sent (the API logs a warning).

## Lost authenticator ("No recovery codes? Get a code by email")

On the customer sign-in, after the password, the authenticator screen offers *Get a code by email*:

1. A 6-digit code is e-mailed (created by the sender at sending time; only a hash bound to the user is stored in
   `identity.email_otps`). Valid **10 minutes**, **once**, **5 wrong tries**, only the **newest** code works,
   at most **3 codes per account per hour**. The address is shown masked (`pr*****@gmail.com`). The e-mail has no link.
2. The correct code removes the old authenticator and unused recovery codes, **ends every session**, and the person
   sets up a new authenticator immediately (new QR code + new recovery codes).
3. A security-notice e-mail tells the person what happened ("If this was not you…").

Customer accounts only; Super Admin authenticators are reset by the operator. Requires e-mail to be switched on.
Product decision (2026-12-01): self-service instead of an administrator reset. Accepted risk: someone who has both
the password and access to the mailbox can replace the authenticator.

## Settings (section `Email`)

| Setting | Default | Notes |
|---|---|---|
| `Enabled` | `false` | Master switch. |
| `FromAddress` | `no-reply@solvosky.in` | Must be a verified sender/domain at the provider. |
| `FromName` | `SolvoSky Defender` | |
| `SubjectTag` | empty | e.g. `[QA]` so test e-mails stand out. |
| `SupportAddress` | empty | Optional help address shown in the security notice, e.g. `support@solvosky.in`. |
| `Smtp:Host` | – | `smtp-relay.brevo.com` or `localhost` (Mailpit). |
| `Smtp:Port` | `587` | 587 = STARTTLS, 465 = SslOnConnect, 1025 = Mailpit. |
| `Smtp:Security` | `StartTls` | `StartTls`, `SslOnConnect`, or `None` (**Development only** – the API refuses to start otherwise). |
| `Smtp:Username` / `Smtp:Password` | – | **Secrets.** user-secrets locally, secret store on servers. Required outside Development. |
| `Transport` | `Smtp` | `Smtp`, or `BrevoApi` = Brevo's HTTPS API (port 443) for hosts that block SMTP ports (Render free plan). |
| `BrevoApi:ApiKey` | – | **Secret.** Brevo → SMTP & API → API Keys. Required with `Transport = BrevoApi`. |
| `BrevoApi:TimeoutSeconds` | `20` | 5–120. |

The API checks these at startup and refuses to start with unsafe values. The login link in the e-mail is
`App:PublicBaseUrl` + `/login`.

**Never** put the SMTP key in `appsettings*.json`, `.env` files that are committed, chat messages or tickets.

## Option A – real e-mail with Brevo (local and production)

1. Create a free account at brevo.com.
2. **Senders, Domains & Dedicated IPs → Domains → Add domain** `solvosky.in`. Brevo shows DNS records
   (a Brevo code TXT, DKIM, and DMARC if you have none). Add them in **Hostinger → Domains → DNS / Nameservers**,
   then click *Verify* in Brevo. (Quick start while DNS propagates: verify a single sender address under *Senders*.)
3. **SMTP & API → SMTP** → *Generate a new SMTP key*. Copy it straight into the command below – don't paste it
   anywhere else.
4. Set the settings (from `backend/`):

```powershell
cd src\SolvoSky.Easm.Api
dotnet user-secrets set "Email:Enabled" "true"
dotnet user-secrets set "Email:Smtp:Host" "smtp-relay.brevo.com"
dotnet user-secrets set "Email:Smtp:Port" "587"
dotnet user-secrets set "Email:Smtp:Security" "StartTls"
dotnet user-secrets set "Email:Smtp:Username" "<your Brevo SMTP login, shown on the SMTP page>"
dotnet user-secrets set "Email:Smtp:Password" "<the SMTP key>"
dotnet user-secrets set "Email:SubjectTag" "[LOCAL]"
```

5. Restart the API and invite a user with an address you can open.

On the server use the same keys as environment variables (`Email__Enabled=true`, `Email__Smtp__Password=…`)
from the host's secret store.

Brevo's free plan may add a small "Sent with Brevo" footer. If the free plan ever stops fitting, any SMTP provider
works by changing `Smtp:Host`, username and key – no code change.

## Option A2 – Brevo HTTPS API (hosts that block SMTP, e.g. Render free)
Render's free web services cannot open SMTP ports 25/465/587, so use Brevo's API over HTTPS instead. On the host
(Render → solvosky-easm-api → Environment):

| Key | Value |
|---|---|
| `Email__Enabled` | `true` |
| `Email__Transport` | `BrevoApi` |
| `Email__BrevoApi__ApiKey` | Brevo API key (`xkeysib-…`) – Brevo → SMTP & API → **API Keys** (not the SMTP key) |
| `Email__FromAddress` | a sender verified in Brevo, e.g. `no-reply@solvosky.in` |
| `Email__SupportAddress` | optional, e.g. `support@solvosky.in` |

Add all of them together: with `Email__Enabled=true` and no key the API refuses to start. If sending fails with
`brevo_auth_failed` and Brevo's log mentions an unrecognised IP, allow it under Brevo → Security → Authorised IPs
(Render's addresses change, so the IP check must be off for this key). Failures show on the user in the CPanel
(e.g. `brevo_auth_failed`, `brevo_400`) and in the API log with Brevo's short reason.

## Option B – catch e-mails locally with Mailpit (nothing leaves your PC)

```powershell
cd infrastructure
docker compose --profile mail up -d mailpit
cd ..\backend\src\SolvoSky.Easm.Api
dotnet user-secrets set "Email:Enabled" "true"
dotnet user-secrets set "Email:Smtp:Host" "localhost"
dotnet user-secrets set "Email:Smtp:Port" "1025"
dotnet user-secrets set "Email:Smtp:Security" "None"
```

Open http://localhost:8025 to read the e-mails. (Mailpit listens on 127.0.0.1 only.)

To go back to the manual flow: `dotnet user-secrets set "Email:Enabled" "false"`.

## Troubleshooting

| Users list shows | Meaning / fix |
|---|---|
| `e-mail queued` for more than ~10 s | API not running, or `Email:Enabled` false on the running API. |
| `e-mail retrying` | Temporary problem; it retries automatically. |
| `e-mail failed – resend (smtp_auth_failed)` | Wrong SMTP login or key. Fix the secret, then *Resend invitation*. |
| `… (smtp_tls_failed)` / `(smtp_unreachable)` | Wrong host/port/security, or outbound port 587 blocked. |
| `… (smtp_5xx)` | Provider refused the message, e.g. sender not verified. |
| `e-mail cancelled` | User was suspended/activated or a newer resend replaced it. |
| E-mail sent but not received | Check spam; finish the Brevo domain verification (DKIM/DMARC). |

API logs contain only the message ID, attempt number and error code – never addresses, content or passwords.

## Database

Migration `EmailDelivery` creates schema `notifications` with table `email_outbox`. The runtime role `easm_app`
gets data access automatically through the default privileges in `infrastructure/postgres/init/01-roles.sh`.
