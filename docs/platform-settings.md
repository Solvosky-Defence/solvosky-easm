# Platform settings (CPanel)

What the Platform settings page has to do, so the backend can be built when it is needed. Page: `/admin/settings`,
Super Admin only. Requirements: SRS 3.7 and 4.9, ADR 0002.

## 1. Status

| Part | Status (10 Dec 2026) |
|---|---|
| Page with seven tabs | In the CPanel as a **template**: example data, no API calls, every Save and action button off |
| Backend | **Not in `develop`.** A full first version exists on the branches below |
| Database | No change needed (section 5) |

The template is in `frontend/src/features/admin/platform-settings/` and
`frontend/src/pages/admin/PlatformSettingsPage.tsx`. All example values are in `example-data.ts`.

### Ready-made backend code

| Branch | Contains | Checked so far |
|---|---|---|
| `feature/platform-settings` | Step 1: General, Modules, Scanning | Release build passed on 10 Dec 2026; test results not recorded |
| `feature/platform-settings-plans` | Steps 1 + 2: Plans, Identifier types | Not compiled |
| `feature/platform-settings-security` | Steps 1 + 2 + 3: Providers and e-mail, Super Admins | Not compiled |

Each branch builds on the one above it and was made from `develop` at `94efbd0`. They include the API, the connected
page and automated tests. Keep them on GitHub and do not delete them.

## 2. Rules for every tab

1. **Access:** permission `platform.settings.manage`, checked by the API on every request.
2. **Limits are checked on the server.** The limits in the page only help the person typing.
3. **Audit:** one entry in Activity for each changed value, with the old and the new value.
4. **Save only what changed.** A value nobody touched keeps following the server's configuration.
5. **No secrets.** API keys are never shown, returned or stored here. They stay in the server's secrets.
6. **Sensitive actions ask for the password and authenticator code again** (FR-AUTH-12): the kill switch, and adding,
   disabling, reactivating or giving a new temporary password to a Super Admin. Wrong entries count towards the normal
   block (5 failures, 15 minutes). Answer 422, not 401: a 401 makes the browser renew or end the session.
7. **Confirm first** before hiding a module, switching off an identifier type, or starting more scans.

## 3. The tabs

### 3.1 General

| Field | Limits | Today | Stored as |
|---|---|---|---|
| Free trial length | 1–90 days | 15, fixed in code | `subscription.trial-days` (row exists, not used yet) |
| Invitation expiry | 1–72 hours | 24, already read from the setting | `invitation.expiry-hours` |
| Display time zone | fixed list of IANA zones | Asia/Kolkata, fixed in the frontend | `app.default-time-zone` (row exists, not used yet) |

- A new trial length applies to new trials only. Editing a running trial must keep its end date.
- The time zone changes how times are shown in the CPanel and every workspace. Send it with `GET /me`.
  Subscription dates, daily limits and e-mails stay in India time.

### 3.2 Modules

For each module and each of its pages: name (1–100 characters), status (Active, Beta, Coming soon, Hidden) and order.

- Codes, icons and routes never change, because code refers to them.
- A module or page **without a scanner** cannot be set to Active or Beta. Check only a *change* of status: pages of a
  Coming soon module are already Active in the catalogue.
- Module names must be unique.
- Hiding removes the module from the menu. Its data stays and its scans continue.
- An organization that already has a hidden module must still be editable. Today the "unknown module" check would
  refuse it.
- After saving, clear the cache tag `ref:modules`, so the sidebar follows without a release.

### 3.3 Scanning

| Field | Limits | Stored as | Worker setting |
|---|---|---|---|
| Manual scans per day (per module and organization) | 1–100 | `scanning.daily-manual-limit` (exists) | – |
| Automatic scans | on / off | `scanning.auto-scans` | `AutoScans` |
| Time between automatic scans | 6–168 hours | `scanning.auto-interval-hours` | `AutoScanIntervalHours` |
| Port scan | on / off | `scanning.port-scan` | `PortScan` |
| WAF test request | on / off | `scanning.waf-probe` | `WafProbe` |
| IP location lookups | on / off | `scanning.ip-location` | `GeoLocation` |
| Scans at the same time | 1–8 | `scanning.parallel-scans` | `MaxParallelScans` |
| DNS lookups | 1–200 per second | `scanning.dns-per-second` | `DnsQueriesPerSecond` |
| Web requests | 1–50 per second | `scanning.http-per-second` | `HttpProbesPerSecond` |

- Until a value is saved, the Worker's own setting applies and the page shows "Server default". **A saved value wins**
  over the server setting.
- The Worker reads the saved values again before it picks up a scan, plans automatic scans or looks up locations, so no
  restart is needed.
- On Render's free plan keep "Scans at the same time" at 1 (512 MB of memory).
- The **kill switch** already works on the Scans page. When this tab is connected, show it here too and add the
  password check (rule 6).

### 3.4 Plans

For Starter, Professional and Enterprise: Org Admins (1–100,000), Analysts (0–100,000), identifiers (1–100,000) and the
modules selected by default.

| Plan | Org Admins | Analysts | Identifiers |
|---|---|---|---|
| Starter | 1 | 4 | 10 |
| Professional | 1 | 24 | 100 |
| Enterprise | 5 | 95 | 1,000 |

- These are today's values, fixed in the backend (`PlanDefaults`) and the frontend (`PLAN_DEFAULTS`).
- Changes apply to **new organizations only**. The "Add organization" form starts with the plan's values, and each one
  can still be changed there.
- Stored as `plan.<plan>.org-admins`, `.analysts`, `.identifiers` and `.modules` (codes with commas, or `none`).

### 3.5 Identifier types

For each type: name (1–100 characters, unique), order, and on / off. The page also shows what the type accepts and how
many identifiers use it.

- The code and the validation rule never change, because scanners rely on them.
- Switching a type off stops **new** identifiers. Existing ones stay and are still scanned.
- At least one type must stay on.
- After saving, clear the cache tag `ref:identifier-types`.

### 3.6 Providers and e-mail

| Provider | Used for | Server setting | Connection test |
|---|---|---|---|
| AbuseIPDB | IP Reputation | `Scanning__AbuseIpDbKey` | Check 127.0.0.1 (uses one of the day's checks) |
| Spamhaus | IP and domain blocklists | `Scanning__SpamhausDqsKey` | The list's own test entry must be listed |
| abuse.ch | Domain Reputation (URLhaus) | `Scanning__AbuseChAuthKey` | Ask about example.com |
| Brevo | Sending e-mail | `Email__BrevoApi__ApiKey` | Read the account; sends nothing |

- Status: Not set → Key set → Connected or Error after a test. Error messages never contain the key.
- **Send test e-mail** goes only to the signed-in Super Admin's own address.
- Limit how often tests can run; the first version uses the per-user scan limit.
- The page sees the **API's** keys. On Render the API and the Worker share them. On a computer or separate servers,
  set the keys for both.

### 3.7 Super Admins

Lists every Super Admin with status, two-step verification, last sign-in and active sessions (device, address, times).

| Action | Password and code again | Rule |
|---|---|---|
| Add | Yes | Shows a one-time temporary password once; never e-mailed. First sign-in at `/admin/login` |
| New temporary password | Yes | Only before the first sign-in is finished; the old password stops working |
| Disable | Yes | Not yourself; at least one active Super Admin must remain; all sessions end at once |
| Reactivate | Yes | – |
| End session | No (confirm only) | Not the session in use |

## 4. API of the first version

All under `/api/v1/admin`.

| Method and path | Purpose |
|---|---|
| `GET`, `PUT` `/settings/general` | General |
| `GET`, `PUT` `/settings/scanning` | Scanning |
| `PUT` `/scanning/kill-switch` | Exists today; gets `password` and `code` |
| `GET` `/settings/modules` | All modules, including hidden ones |
| `PUT` `/settings/modules/{code}` | Name, status and pages of one module |
| `PUT` `/settings/module-order` | Order of the modules |
| `GET` `/settings/plans`, `PUT` `/settings/plans/{plan}` | Plans |
| `GET`, `PUT` `/settings/identifier-types` | Identifier types |
| `GET` `/settings/integrations` | Is a key set? E-mail status |
| `POST` `/settings/integrations/{code}/test` | Connection test |
| `POST` `/settings/integrations/test-email` | Test e-mail |
| `GET`, `POST` `/super-admins` | List, add |
| `POST` `/super-admins/{id}/temporary-password`, `/disable`, `/reactivate` | Account actions |
| `DELETE` `/super-admins/{id}/sessions/{sessionId}` | End a session |

## 5. Storage

No migration is needed.

- Numbers, switches and texts go to `catalog.platform_settings`. Create a row only when somebody changes the value.
- Modules, pages and identifier types use their existing catalogue tables.
- Super Admins and sessions use the existing `identity` tables.
- If a later migration seeds one of the keys above, check first whether the row exists (the key is unique).

## 6. Building it later

Work in three steps, each on its own new branch and PR: **1** General, Modules, Scanning · **2** Plans, Identifier
types · **3** Providers and e-mail, Super Admins.

1. Make a new branch from `develop` and merge the ready-made branch of that step into it.
2. Expect conflicts in `PlatformSettingsPage.tsx`, `router.tsx` and `AdminPages.tsx`. For these, take the ready-made
   branch's version.
3. Delete the template folder `features/admin/platform-settings/`. After step 1 or 2, keep the tabs that are not
   connected yet and their template note.
4. Run `dotnet format`, `dotnet build -c Release` and `dotnet test` (Docker running), then in `frontend`
   `npm run lint`, `npm run build` and `npm test`.
5. Check the list below by hand, then open the PR.

### Checks by hand

- [ ] An Org Admin gets 403 for every address in section 4
- [ ] A value outside its limits is refused by the API, not only by the page
- [ ] Each change is in Activity with the old and new value, and no key or password appears there
- [ ] A new trial uses the new length; a running trial keeps its end date
- [ ] Hiding a module removes it from a customer's menu, and that organization can still be edited
- [ ] Switching automatic scans on or off works without a restart
- [ ] Existing organizations keep their limits after a plan changes
- [ ] The kill switch refuses a wrong password and a used authenticator code
- [ ] A disabled Super Admin is signed out at once; you cannot disable yourself
- [ ] Each provider test works with the real key

## 7. Not planned yet

Feature flags, risk scoring, finding definitions, notification templates and scan profiles (SRS 4.9) are not part of
the template. Each needs its own backend first.
