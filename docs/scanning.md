# Scanning (AssetScope)

How scans run, how to start the Worker locally and what to check when nothing appears. Design: `AssetScope Module –
Strategy, Logic & Backend API Plan` (2026-12-01), decisions in ADR 0006, threats in `security/THREAT-MODEL-SCANNING.md`.

## Flow
1. A scan is requested: **Onboarding** (automatic first scan – see below), **Manual** (CPanel → organization →
   Modules → *Scan now*), or **Auto** (module set to Auto → queued daily by the Worker).

   **Automatic verification and first scans** (decision 2026-12-02): identifiers added in the CPanel (with a new
   organization or later) are verified automatically – the Super Admin who added them is recorded as reviewer.
   Right after saving, every scannable module in the plan gets its first scan, so the module tables fill without
   anyone pressing a button. A value another organization already has stays **Pending** with a note and is not
   scanned until a Super Admin verifies it (Identifiers → Verify). The Worker checks every 5 minutes for modules
   that have verified identifiers but were never scanned (subscription starting later, scanning paused, module
   added afterwards) and queues their first scan.
2. `ScanQueue` runs the pre-checks: kill switch on, module scannable and in the plan, organisation active within its
   subscription with scanning enabled, at least one verified domain, daily manual limit. A refused request is stored as
   **Skipped** with its reason (shown in the CPanel). A request while another waits joins it.
3. The Worker (`ScanProcessingService`) claims the scan, checks again, reads the verified domains **now**, and runs
   Subdomain Mapper and WHOIS WatchGuard. Progress and steps are stored per target.
4. Results are written to `results.assets`, `results.whois_records`, `results.findings` and the append-only
   `results.finding_events`; the organisation's findings cache is cleared.
5. The workspace pages read `GET /api/v1/modules/assetscope/{sub}/findings` and `/summary`.

Nothing is scanned inside a web request. The API only queues.

## Run locally
```powershell
# once: connection strings for API and Worker
.\scripts\setup-local-env.ps1
# database (after pulling new migrations)
.\scripts\db-update.ps1
# API and Worker in two terminals
cd backend\src\SolvoSky.Easm.Api;    dotnet run
cd backend\src\SolvoSky.Easm.Worker; dotnet run
```
Then: CPanel → create an organization with AssetScope in its plan and a domain identifier. The first scan starts
within 5 seconds; follow it under CPanel → Scans (*Steps* shows each source, resolve, probe and WHOIS step), and the
results appear on the organization's AssetScope pages when it finishes.

## Alert IDs
Every finding gets a permanent Alert ID such as `AS-SD-2612-0001`: sub-module prefix (`AS-SD` Subdomain Mapper,
`AS-WH` WHOIS WatchGuard), two-digit year and month of first detection (India time), and a number counted **per
organisation and sub-module** (`results.finding_counters`, atomic upsert), so each customer's numbers run 0001, 0002 …
and reveal nothing about other customers. The number never resets; it is unique per organisation. Re-scans keep the
Alert ID of a finding (same fingerprint).

## Identifiers: domains, subdomains and IP addresses
An organisation can have several identifiers of different types; every verified one is scanned in the same scan,
one after another (domains, then subdomains, then IP addresses; 10 minutes at most per identifier). Adding any of
them in the CPanel starts the first scan of every module in the plan that works on that type
(`ScanModules.IdentifierTypes`); each sub-module then scans only the kinds it supports
(`IModuleScanner.TargetKinds`), and the scan's progress counts exactly those.

| Sub-module | Domain | Subdomain | IP address |
|---|---|---|---|
| Subdomain Mapper | ✓ (identifier + names below it) | ✓ (identifier + names below it) | – (the inventory is built from domain names; addresses are InfraSight's) |
| WHOIS WatchGuard | ✓ | ✓ (registered parent) | – (no registration data for addresses) |
| Email Spoofing · Mail Security · BIMI | ✓ | ✓ | – (e-mail security lives in DNS under a name) |
| Tech Stack | ✓ live hosts | ✓ live hosts | ✓ the web server on the address |
| IP Tracking | ✓ one row per host | ✓ one row per host | ✓ one row: network, ASN, location, host names seen on it (passive DNS); network owner changed since the last scan = Medium |

A domain-type identifier can also be a host below a registered domain (`onlinesbi.sbi.bank.in`). Subdomain Mapper
always shows the identifier itself as a row and everything found below it; WHOIS WatchGuard looks up the registered
domain (it walks up from the identifier until the registry knows the name, e.g. `sbi.bank.in`). Overlapping
identifiers share one row per host. An IP address identifier is scanned by InfraSight only, so adding just an IP
starts InfraSight (not AssetScope or Email Security).

**What counts as a subdomain.** A candidate name (from CT logs, the domain's MX/NS records or the common-names
list) is stored only when both resolvers return at least one IP address for it, or when it is a dangling CNAME
(takeover risk). Some DNS servers answer "exists, no record" (NOERROR/NODATA) for every name; such names have no
address, nothing runs there, and they are not stored – a known one turns Inactive and its finding resolves after two
scans. A host with an address that serves no web page (mail, VPN, API, firewalled) is still real and stays listed.

Safety: the Worker validates every identifier again before scanning (a valid host name, or a public IPv4/IPv6
address in canonical form – private, reserved and odd forms such as `127.1` are never scanned); an address is
contacted only on ports 80/443, pinned, through the same public-address guard as host names. Asking a name-only
check for the domain of an address target fails at once (`ScanTarget.Domain`), so no DNS check runs on an address.

Cert Spotter allows few requests without an API key; it is retried twice after its "too many requests" answer and
otherwise marks the scan **Partial** (crt.sh and DNS results are still saved). For many or large identifiers, create a
free Cert Spotter key and store it: `dotnet user-secrets set "Scanning:CertSpotterApiKey" "<key>" --project src\SolvoSky.Easm.Worker`.

## Settings (section `Scanning`, Worker)
| Key | Default | Notes |
|---|---|---|
| `ProcessScans` | `true` | `false` = this Worker does not scan (e.g. a reporting-only instance) |
| `MaxParallelScans` | 2 | 1–8 per Worker process |
| `MaxSubdomainsPerDomain` | 5000 | 10–20,000 |
| `DomainTimeoutMinutes` | 10 | 1–60 |
| `DnsQueriesPerSecond` / `HttpProbesPerSecond` | 50 / 20 | per scan |
| `ProbeHttp` | `true` | light probe of ports 80 and 443 |
| `CommonNames` | `true` | also try ~570 common host names (vpn, mail, uat, api …) through DoH |
| `HistoryRetentionDays` | 365 | 30–3650; change history and scan links older than this are deleted daily |
| `SmtpStartTlsTest` | `true` | Email Security › Mail Security: EHLO / STARTTLS / QUIT on port 25 of up to 3 MX hosts (never sends mail); `false` when the Worker's network blocks port 25 |
| `SmtpHeloName` | `scanner.solvosky.in` | host name used in EHLO (must be a valid host name) |
| `InfraSightMaxHosts` | 150 | 10–1000 live hosts per verified domain for Tech Stack and IP Tracking |
| `OriginExposureCheck` | `true` | IP Tracking: test whether earlier (pre-CDN) addresses still serve the site |
| `GeoLocation` / `GeoLookupsPerRun` | `true` / 60 | IP location lookups for the Global Threat Map (Worker, every 15 min, 1 per second) |
| `GeoApiKey` | – | optional ipapi.co key for production volume; **user-secrets / secret store only** |
| `AutoScanIntervalHours` | 24 | 6–168 |
| `CertSpotterApiKey` | – | optional; **user-secrets / secret store only** |

**Discovery sources (Subdomain Mapper).** Certificate Transparency: crt.sh (full history; after two failures
unexpired certificates only) and Cert Spotter. Passive DNS / archives / indexes (free, best effort – a failure is a
failed step but does not make the scan Partial): HackerTarget, AlienVault OTX, Anubis, Wayback Machine, urlscan.io.
DNS: apex, www, MX/NS hosts and the common-names list. Every hint must resolve on BOTH resolvers to be stored;
historical names that no longer resolve are not shown. A guessed common name answered by wildcard DNS is dropped.

**Findings and data history (shared by every module).**
- A finding is identified by module, sub-module, type, asset and an optional **key** (e.g. `tcp/3389`,
  `CVE-2024-1234`), so one asset can carry many findings; without a key the fingerprint is the original one.
- **Evidence**: the latest scan's evidence per finding as JSON (`results.findings.evidence`, max 64 KB), for
  modules that do not keep it on the asset.
- **Finding history** (`results.finding_events`): created, severity/status changes, comments – append-only, kept forever.
- **Scan links** (`results.finding_scans`): every scan that saw a finding ("seen in 12 scans").
- **Asset change history** (`results.asset_observations`): a snapshot only when observed values change (Subdomain
  Mapper: resolving, addresses, CNAME, HTTP/HTTPS, title, server; WHOIS: registrar, dates, status, name servers,
  privacy, DNSSEC). Never updated (trigger); deleted after `HistoryRetentionDays` (365) except the latest per asset.
- API: `GET /api/v1/findings/{id}/history`; shown as "Change history" in the details drawer.

**Global Threat Map.** The Worker looks up where the public IP addresses of live assets are (ipinfo.io, then freeipapi.com,
then ipapi.co – a rate-limited service is skipped for the rest of the run; only the IP is sent) and caches it in `results.ip_locations` (shared reference data, refreshed every 30 days, failures retried
daily). `GET /api/v1/dashboard/threat-map` returns the current organisation's places (rounded to ~10 km) with assets,
IPs, network owner and worst open finding; the dashboard draws them as blinking markers on a dotted world map.
The free ipapi.co tier is limited (about 1,000 lookups a day) and meant for development – set a paid `GeoApiKey`, or
switch the `IIpGeolocator` implementation, for production.

**Severity.** Every module uses four levels: Critical, High, Medium, Low (no "Info"; older Info findings became Low).

**Issued by (Subdomain Mapper).** The issuer of the certificate the host presents during the HTTPS check; for hosts
that do not answer on HTTPS, the issuer of the newest certificate the CT logs list for the name (or a wildcard
certificate of its parent).

**Location (WHOIS WatchGuard).** WHOIS WatchGuard resolves the domain itself (else www.domain) on both resolvers;
that address is located first, right after the scan. The column shows "City, Country", "Locating…" until the
lookup is done, or "No public website" when neither name resolves.

**Timing with several identifiers.** Identifiers of one scan are processed one after another (one database
context), but the passive sources (crt.sh, Cert Spotter – usually the slowest step) of the next identifier already
run while the current one is resolved, probed and saved. HTTP and HTTPS are probed at the same time, up to 32 hosts
in parallel (still paced by `HttpProbesPerSecond`), and existing findings are loaded in one query per identifier.
Typical time: 1–3 minutes per domain with a few hundred subdomains; much longer only when crt.sh is slow or
Cert Spotter rate-limits (set `CertSpotterApiKey`).

Platform settings (database, CPanel → Scans): `scanning.enabled` (kill switch) and `scanning.daily-manual-limit`.

## Email Security (module code `mailshield`)
One finding per verified domain and sub-module, on a `MailDomain` asset; DNS answers need both resolvers to agree,
otherwise the previous result is kept (step `dns_unconfirmed`).

| Sub-module | Checks | Severity |
|---|---|---|
| Email Spoofing (`ES-SP`) | SPF (include/redirect chain, 10-lookup limit, all policy), DMARC (p, pct, sp, rua), DKIM keys at 34 common selectors (key size, revoked, test mode) | Spoofable without SPF Critical · Spoofable High · Partial protection Medium · Spoof-protected Low |
| Mail Security (`ES-MS`) | MX (incl. null MX), MTA-STS record + policy file over HTTPS, TLS-RPT, light STARTTLS test | STARTTLS not offered High · invalid certificate, policy error or no MX Medium · else Low |
| BIMI Records (`ES-BI`) | `default._bimi` record, SVG Tiny PS logo (≤ 1 MB, never rendered), mark certificate (PEM, BIMI EKU, expiry), DMARC enforcement | broken setup Medium · else Low |

The scanners store table values and the detail cards in the finding evidence; clicking a row opens the cards
(`GET /findings/{id}/history` → `evidence.checks`). Files (MTA-STS policy, logo, certificate) are fetched only over
HTTPS on port 443 from public addresses, without redirects, with size limits.

## InfraSight (module code `infrasight`)
Works on the live hosts AssetScope found for each verified domain (the domain itself first, capped by
`InfraSightMaxHosts`); every host is resolved again on both resolvers and only proven public addresses are contacted.

| Sub-module | How | Severity |
|---|---|---|
| Tech Stack (`IS-TS`, one row per host) | One read-only page request (HTTPS, then HTTP; same-host redirects only; 512 KB max). Headers, cookie **names**, HTML and the CNAME chain are matched against our own signature set (`TechSignatures.cs`, linear-time regexes); versions are checked against endoflife.date (product name only, cached 12 h) | 2+ end-of-life components Critical · 1 High · outdated version Medium · else Low |
| IP Tracking (code `historic-ip`, `IS-HI`, one row per host: current IP, IP version, ASN, network, location) | Current DNS (both resolvers) + AlienVault OTX passive DNS (domain name only) + earlier scans; location and network from `ip_locations` (≤ 30 new lookups per run). Behind a CDN/WAF today, earlier non-CDN addresses get one pinned HTTPS request: a valid certificate for the host there = origin exposed | origin exposed High · recent move to another country/network Medium · else Low |

Clicking a Tech Stack row opens the evidence cards (`evidence.checks`), like Email Security. Clicking an IP
Tracking row expands it the same way into **Domain IP details**: summary cards (`evidence.profile`: current and previous IP,
ASN, network owner, location, total IPs seen) and the IP address history (`evidence.addresses`, up to 25 per host, current first; IP
address, location, network, date detected, status). The
history of each scan is carried into the next one, so addresses are kept even after passive DNS forgets them.
Rows of the earlier one-row-per-address layout are hidden from the table and resolve on their own.

## API
Customer workspace (permission in brackets):
- `GET /api/v1/modules/{module}/{sub}/findings` (findings.view) – `page, pageSize, sort, search, status, severity, state, expiryBand`
- `GET /api/v1/modules/{module}/{sub}/summary` (findings.view)
- `GET /api/v1/modules/{module}/{sub}/export` (reports.generate) – CSV, export rate limit
- `GET /api/v1/findings/{id}`, `GET /api/v1/findings/{id}/events` (findings.view)
- `POST /api/v1/findings/{id}/status` (findings.status.change), `POST /api/v1/findings/{id}/comments` (findings.comment)
- `GET /api/v1/scans?module=assetscope` (findings.view)

CPanel (Super Admin):
- `POST /api/v1/admin/organizations/{id}/scans` `{ moduleCode, subModuleCode? }` → 202, or 422 with the skip reason
- `GET /api/v1/admin/scans`, `GET /api/v1/admin/scans/{id}`, `POST /api/v1/admin/scans/{id}/cancel`
- `GET /api/v1/admin/scanning`, `PUT /api/v1/admin/scanning/kill-switch` `{ enabled }` (platform.settings.manage)

## Troubleshooting
| Symptom | Check |
|---|---|
| Scan stays **Queued** | The CPanel shows a yellow warning after 2 minutes. Start the Worker (`dotnet run --project src\SolvoSky.Easm.Worker` from `backend`) and check `src/SolvoSky.Easm.Worker/logs/worker-*.log` for "Scan processing started" or errors (e.g. missing user-secrets). The API alone never runs scans. |
| Scan **Retrying** | It failed and is queued again (retries after 5 and 10 minutes, then **Failed**). The Worker log shows the error. Use *Scan now* after fixing the cause. |
| Scan **Skipped** | The reason column: no verified domain, module not in plan, organisation paused/expired, kill switch, daily limit. |
| **Partial** | Steps show which source or registry failed; proven results were still saved. Re-run later. |
| No rows on the page | Sample data toggle is off? Scan finished? Findings belong to the organisation of the signed-in user only. |
