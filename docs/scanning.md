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

## Module names and grouping (migration 000014)
The module **codes never change** (API routes, database, permissions); only the shown names and grouping did:

| Code | Shown name | Sub-modules (code → shown name) |
|---|---|---|
| `brandguard` | Brand Defense (Active since migration 000021) | domain-impersonation Domain Impersonation (scans); Coming soon: social-presence Social Surveillance, rogue-app-detection Rogue Apps, fake-website-detection Web Impersonation, code-exposure Code Exposure, brandmention-radar Brand Mentions (brand-visibility Hidden) |
| `assetscope` | Asset Radar | subdomain-mapper Subdomain Discovery, whois-watchguard WHOIS Discovery, historic-ip IP History, tech-stack Tech Fingerprint |
| `mailshield` | Mail Defense | email-spoofing, mail-security, bimi-records |
| `surfacewatch` | Surface Intelligence | open-ports Port Exposure, subdomain-takeover Dead Domain, header-health Security Headers (hidden from the menu since migration 000031; still scanned for the asset profile), certpulse SSL Certificates, waflyzer WAF Status, admin-portal Admin Exposure |
| `reputrac` | Threat Reputation | ip-reputation, domain-reputation |
| `vulnintel` | Vulnerability Radar | vulnerabilities, library-scanner Vulnerable Libraries, app-misconfig App Misconfiguration |
| `darkweb` | Dark Web & Leaks (Coming soon, last) | customer-leaks Credential Leaks, card-leak Card Leaks, employee-leaks Employee Leaks (third-party-leaks Hidden) |

InfraSight (`infrasight`) was merged into Asset Radar and is kept Hidden with no sub-modules; Admin Portal moved from
VulnIntel to Surface Intelligence. The migration moved existing findings and scans with them, gave plans with InfraSight
Asset Radar and plans with VulnIntel Surface Intelligence, and renamed existing Alert IDs. Moved sub-modules keep their
seed IDs and their fingerprints (`ScanModules.FingerprintModule`), so rescans match the existing findings. Old links
(`/app/m/infrasight/…`, `/app/m/vulnintel/admin-portal`) redirect to the new pages. In the text below, older names
still appear: AssetScope = Asset Radar, Email Security = Mail Defense, InfraSight = Asset Radar (Tech Fingerprint, IP
History), SurfaceWatch = Surface Intelligence, RepuTrac = Threat Reputation, VulnIntel = Vulnerability Radar.

## Alert IDs
Every finding gets a permanent Alert ID such as `AR-SD-2612-0001`: sub-module prefix from the shown module and
sub-module names (`ScanModules.ReferencePrefix`: `AR-SD` Subdomain Discovery, `AR-WD` WHOIS Discovery, `AR-IH` IP
History, `AR-TF` Tech Fingerprint, `MD-ES`/`MD-MS`/`MD-BI` Mail Defense, `SI-PE` Port Exposure, `SI-DD` Dead Domain,
`SI-SH` Security Headers, `SI-SC` SSL Certificates, `SI-WS` WAF Status, `SI-AE` Admin Exposure, `TR-IP`/`TR-DR` Threat
Reputation, `VR-VU` Vulnerabilities, `VR-VL` Vulnerable Libraries, `BD-DI` Brand Defense Domain Impersonation; the former prefixes are in
`ScanModules.FormerReferencePrefixes`, renamed by migration 000014 keeping date and number), two-digit year and month of first detection (India time), and a number counted **per
organisation and sub-module** (`results.finding_counters`, atomic upsert), so each customer's numbers run 0001, 0002 …
and reveal nothing about other customers. The number never resets; it is unique per organisation. Re-scans keep the
Alert ID of a finding (same fingerprint).

## Identifiers: domains, subdomains and IP addresses
An organisation can have several identifiers of different types; every verified one is scanned in the same scan,
one after another (domains, then subdomains, then IP addresses; 10 minutes at most per identifier). Adding any of
them in the CPanel starts the first scan of every module in the plan that works on that type
(`ScanModules.IdentifierTypes`); each sub-module then scans only the kinds it supports
(`IModuleScanner.TargetKinds`), and the scan's progress counts exactly those.

First scans of one organisation are queued together, but Surface Intelligence and Threat Reputation work on the hosts
Asset Radar finds, so their first (Onboarding) scan waits until the organisation's Asset Radar scan is finished
(`ScanJobRunner.ClaimNextAsync`). Without Asset Radar in the plan, or when its scan failed and waits for a retry, they
start at once. Vulnerability Radar works on the software Asset Radar (Tech Fingerprint) and Surface Intelligence (Port
Exposure) find, so its first scan waits for those two as well. Within Asset Radar, Tech Fingerprint and IP History run
after Subdomain Discovery; within Surface Intelligence, Admin Exposure runs last. A scan already running when an identifier is added is followed by a new one.

| Sub-module | Domain | Subdomain | IP address |
|---|---|---|---|
| Subdomain Mapper | ✓ (identifier + names below it) | ✓ (identifier + names below it) | – (the inventory is built from domain names; addresses are InfraSight's) |
| WHOIS WatchGuard | ✓ | ✓ (registered parent) | – (no registration data for addresses) |
| Email Spoofing · Mail Security · BIMI | ✓ | ✓ | – (e-mail security lives in DNS under a name) |
| Tech Stack | ✓ live hosts | ✓ live hosts | ✓ the web server on the address |
| IP Tracking | ✓ one row per host | ✓ one row per host | ✓ one row: network, ASN, location, host names seen on it (passive DNS); network owner changed since the last scan = Medium |
| Header Health · CertPulse (SurfaceWatch) | ✓ live web sites | ✓ live web sites | – (checked by name; IP addresses join with Open Ports) |
| Subdomain Takeover · WAFlyzer (SurfaceWatch) | ✓ (Takeover: every host; WAFlyzer: live web sites) | ✓ | – (a CNAME and a site belong to a name) |
| IP Reputation (RepuTrac) | ✓ addresses of live hosts | ✓ addresses of live hosts | ✓ the address itself |
| Domain Reputation (RepuTrac) | ✓ | ✓ | – |
| Vulnerabilities (VulnIntel) | ✓ software of live hosts | ✓ software of live hosts | ✓ software on the address |
| Library Scanner (VulnIntel) | ✓ live web sites | ✓ live web sites | – (checked by name) |
| App Misconfiguration (VulnIntel) | ✓ live web sites | ✓ live web sites | – (checked by name) |
| Admin Exposure (Surface Intelligence) | ✓ live web sites | ✓ live web sites | – (checked by name) |

A domain-type identifier can also be a host below a registered domain (`onlinesbi.sbi.bank.in`). Subdomain Mapper
always shows the identifier itself as a row and everything found below it; WHOIS WatchGuard looks up the registered
domain (it walks up from the identifier until the registry knows the name, e.g. `sbi.bank.in`). Overlapping
identifiers share one row per host. Adding just an IP address starts Asset Radar (its IP History and Tech Fingerprint
check addresses; Subdomain Discovery and WHOIS skip them) and the other address modules in the plan, not Mail Defense.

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
| `WafProbe` | `true` | SurfaceWatch WAFlyzer sends one harmless test request (attack-like text in an unused query parameter of the home page) to see whether a firewall blocks it; off = headers, cookie names and DNS only |
| `CommonNames` | `true` | also try ~570 common host names (vpn, mail, uat, api …) through DoH |
| `HistoryRetentionDays` | 365 | 30–3650; change history and scan links older than this are deleted daily |
| `SmtpStartTlsTest` | `true` | Email Security › Mail Security: EHLO / STARTTLS / QUIT on port 25 of up to 3 MX hosts (never sends mail); `false` when the Worker's network blocks port 25 |
| `SmtpHeloName` | `scanner.solvosky.in` | host name used in EHLO (must be a valid host name) |
| `InfraSightMaxHosts` | 150 | 10–1000 live hosts per verified domain for Tech Stack and IP Tracking |
| `OriginExposureCheck` | `true` | IP Tracking: test whether earlier (pre-CDN) addresses still serve the site |
| `SurfaceWatchMaxHosts` | 150 | 10–1000 live web sites per verified domain for Header Health and CertPulse |
| `LookalikeCandidatesPerDomain` | 3000 | 50–10,000 look-alike names generated and asked in DNS per verified domain (Domain Impersonation) |
| `LookalikeDeepChecksPerDomain` | 100 | 5–500 registered look-alikes per domain (most similar first) that get both resolvers, MX, RDAP and one home-page visit |
| `LookalikeCertificateLogs` | `true` | Domain Impersonation also searches crt.sh for names starting with the brand (only the brand word is sent) |
| `LookalikeNewDomainDays` | 7 | 0–30 days of the free WhoisDS newly registered domains lists searched for the brand (downloaded, nothing sent); 0 = off |
| `AddressScanMaxHosts` | 2000 | 10–5000 live hosts (and addresses) per verified domain for Open Ports and IP Reputation: every address the Subdomain Mapper found is checked – also wildcard names and hosts with a private address next to public ones (only public addresses are contacted), and the stored proven addresses when the resolvers disagree at scan time. A domain over the limit is marked partial (`address_limit`) |
| `PortScan` | true | SurfaceWatch Open Ports connects to the curated port list; switch off where active checks are not allowed |
| `PortProbesPerSecond` | 50 | 5–200 new TCP connections per second for the whole Open Ports scan |
| `AbuseIpDbKey` | – (secret) | RepuTrac IP Reputation: AbuseIPDB key; without it the abuse score is not checked |
| `SpamhausDqsKey` | – (secret) | RepuTrac: Spamhaus DQS key; Spamhaus ZEN (IP Reputation) and DBL (Domain Reputation) are checked only with it (the free DQS is for non-commercial use) |
| `AbuseChAuthKey` | – (secret) | RepuTrac: abuse.ch Auth-Key – Domain Reputation asks URLhaus only with it; also sent with the Feodo Tracker download (the free community API is for non-commercial use) |
| `NvdApiKey` | – (secret) | VulnIntel: optional free NIST NVD key; the same results, but 50 instead of 5 requests in 30 seconds, so the first scan of a day is faster |
| `ReputationMaxAddresses` | 2000 | 10–5000 public addresses checked per identifier by IP Reputation (more = partial, `address_limit`); AbuseIPDB is asked while its daily quota lasts |
| `GeoLocation` / `GeoLookupsPerRun` | `true` / 60 | IP location lookups for the Global Threat Map (Worker, every 15 min, 1 per second) |
| `GeoApiKey` | – | optional ipapi.co key for production volume; **user-secrets / secret store only** |
| `AutoScanIntervalHours` | 24 | 6–168 |
| `AutoScans` | `true` | `false` = no scheduled scans (daily Auto scans, catch-up first scans); only Scan now and the first scans queued when an identifier is verified run |
| `CertSpotterApiKey` | – | optional; **user-secrets / secret store only** |
| `OtxApiKey` | – | optional free AlienVault OTX key (OTX refuses requests without one); without it that source is skipped. **user-secrets / secret store only** |

**Discovery sources (Subdomain Mapper).** Certificate Transparency: crt.sh (full history; after two failures
unexpired certificates only) and Cert Spotter. Passive DNS / archives / indexes (free, best effort – a failure is a
failed step but does not make the scan Partial): HackerTarget, RapidDNS, AlienVault OTX (only with `OtxApiKey`), Wayback Machine, urlscan.io. The table lists only running subdomains: resolving now and answering on HTTP or HTTPS; a host that does not answer stays an asset for the other modules, but gets no finding (an earlier one auto-resolves).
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

**Issued by (Subdomain Mapper, stored but no longer a table column – migration 000025).** The issuer of the certificate the host presents during the HTTPS check; for hosts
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
| Email Spoofing (`ES-SP`) | SPF (include/redirect chain, 10-lookup limit, all policy), DMARC (p, pct, sp, rua; a name without its own record is protected by the closest parent that has one – its sp=, else p=, as receivers apply it), DKIM keys at 34 common selectors (key size, revoked, test mode) | Spoofable without SPF Critical · Spoofable High · Partial protection Medium · Spoof-protected Low |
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
| Tech Stack (`IS-TS`, one row per host) | One read-only page request (HTTPS, then HTTP; up to 2 MB of HTML – the evidence says how much was read). Redirects are followed on the same host and to other hosts **inside the scanned domain** (`example.com` → `www.example.com`) once both resolvers prove the new host; redirects elsewhere, block pages (401/403), 429 and error pages are not fingerprinted – the host keeps its last result and the scan step shows `sites_not_checked_N` (reasons in the Worker log). Headers, cookie **names**, HTML and the CNAME chain are matched against our own signature set (`TechSignatures.cs`, linear-time regexes); the page's links add own page types (`.php`, `.aspx`, `.jsp`, `.cfm` links on the site or inside the domain), libraries from public CDNs with the version from the path (jsDelivr, unpkg, cdnjs, Google, code.jquery.com, BootstrapCDN), libraries the site hosts itself by their file name (`jquery-3.7.1.min`, `owl.carousel.min.js`; known names only) and about 120 third-party services by the host they load from (`TechLinks.cs`); any generator meta tag is listed; the domain's own row adds its email provider (MX), sending services (SPF), DNS host (NS) and verified services (TXT, service name only, never the token) (`TechDns.cs`). At most 60 technologies per host; versions are checked against endoflife.date (product name only, cached 12 h) | 2+ end-of-life components Critical · 1 High · outdated version Medium · else Low |
| IP Tracking (code `historic-ip`, `IS-HI`, one row per host: current IP, IP version, ASN, network, location) | Current DNS (both resolvers) + AlienVault OTX passive DNS (domain name only) + earlier scans; location and network from `ip_locations` (≤ 30 new lookups per run). Behind a CDN/WAF today, earlier non-CDN addresses get one pinned HTTPS request: a valid certificate for the host there = origin exposed. Location tracking: when the location changes (new IP elsewhere, or the same IP located elsewhere) a change log records every IP change and location change (type, previous value, current value, day): the Changes column counts them and the row details show them as Change History; Location is the hosting country's flag. No Severity or Status column (migration 000027) | origin exposed High · recent move to another country/network Medium · else Low |

Clicking a Tech Stack row opens the evidence cards (`evidence.checks`), like Email Security. Clicking an IP
Tracking row expands it the same way into **Domain IP details**: summary cards (`evidence.profile`: current and previous IP,
ASN, network owner, location, total IPs seen) and the IP address history (`evidence.addresses`, up to 25 per host, current first; IP
address, location, network, date detected, status). The
history of each scan is carried into the next one, so addresses are kept even after passive DNS forgets them.
Rows of the earlier one-row-per-address layout are hidden from the table and resolve on their own.

## SurfaceWatch (module code `surfacewatch`)
Works on the live web sites AssetScope found for each verified domain or subdomain (hosts that answered on HTTP or
HTTPS in the last probe, the identifier itself first, capped by `SurfaceWatchMaxHosts`); every host is resolved again
on both resolvers (8 names at a time, paced by `DnsQueriesPerSecond`) and only proven public addresses are contacted (ports 80/443, Open Ports: the curated list below). No
third-party data source. Open Ports also takes verified IP address identifiers; Header Health and CertPulse take
names only, like Subdomain Takeover and WAFlyzer. The sub-modules run in this order; WAFlyzer runs last, so a
firewall that starts blocking the scanner after its test request cannot hide the other results.

| Sub-module | How | Severity |
|---|---|---|
| Header Health (`SW-HH`, one row per site and missing or weak header) | One read-only GET of the home page (HTTPS first, same-host redirects only, 512 KB, no cookies sent). Headers are judged by their values: HSTS (max-age 180 days or more), CSP (script-src/default-src without `'unsafe-inline'` – unless nonces/hashes or `'strict-dynamic'` –, without `'unsafe-eval'`, `*`, `http:`, `https:`, `data:` – host and scheme sources are ignored with `'strict-dynamic'`, as browsers do; a `<meta>` CSP counts, read with either quote style), X-Frame-Options DENY/SAMEORIGIN (a repeated identical value counts once, conflicting values fail) or CSP frame-ancestors in the CSP **header** (browsers ignore it in `<meta>`); repeated HSTS / nosniff headers are read by their first value, X-Content-Type-Options nosniff, Referrer-Policy, Permissions-Policy, COOP, CORP, X-Powered-By and a version in Server. Content headers (CSP, framing, Permissions-Policy, COOP) only for HTML pages. Only a 2xx/3xx answer on the site's own host is judged – block pages (401/403 bot protection or login), 429, error pages and redirects to another host keep the earlier result; the scan step shows how many sites were not checked (`sites_not_checked_N`) and the Worker log lists the reasons. Not checked: Expect-CT (retired by browsers), COEP (only for cross-origin isolation). Grade per site: 100 − 30 Critical / 20 High / 10 Medium / 3 Low; A+ nothing to fix, A ≥ 90, B ≥ 75, C ≥ 55, else F. A site with nothing to fix gets one `all_headers_set` row | HSTS missing (or HTTP only, or max-age=0) / CSP missing High · weak HSTS, weak or report-only CSP, framing not blocked, `unsafe-url` referrer Medium · the rest Low |
| CertPulse (`SW-CP`, one row per HTTPS site) | One TLS handshake on port 443 with the host name (SNI) to the pinned public addresses; nothing is sent over it. The chain is built from the local trust store with **certificate downloads and revocation lookups off**, so no URL from a certificate is ever fetched (a missing intermediate is reported as an incomplete chain). Days left are counted when the table is read (India date). Legacy-TLS support is not probed (the scanner's own OS may refuse TLS 1.0/1.1, which would give wrong answers) – only the negotiated version is reported. Only a **refused** connection on port 443 means the site has no HTTPS now (its earlier row resolves after two such scans); a site that does not answer in time or is unreachable keeps its earlier result and is counted in the step note `sites_not_checked_N` | expired Critical · not yet valid, wrong host name, self-signed, untrusted issuer, failed handshake, ≤ 7 days left High · ≤ 30 days, incomplete chain, RSA < 2048, SHA-1/MD5 signature, TLS 1.0/1.1 negotiated Medium · else Low |

| Open Ports (`SW-OP`, one row per IP address and open port) | The public addresses of all live hosts (not only web sites) and IP identifiers. **CDN / WAF edge addresses are skipped** (CNAME to CloudFront, Akamai, Fastly, Azure Front Door … or network owner Cloudflare, Akamai, Fastly, Imperva …, or an address inside Cloudflare's published ranges, `EdgeNetworks.cs`, for proxied sites with no CNAME) – they are the provider's servers; the step note shows `cdn_addresses_skipped_N`, and ports an earlier scan reported on such an address resolve after two scans. An address with 25 or more of the listed ports open is skipped as a firewall or proxy that answers on every port (no rows; step note `addresses_answer_all_ports_N`; several notes are joined with `;`). An address shared by several identifiers is checked once per scan. About 85 TCP ports (remote access, databases, caches, containers, admin panels, brokers, web, mail, DNS) with a plain TCP connect (3 s, `PortProbesPerSecond` for the whole scan, 8 addresses and 16 ports per address at a time); nothing is sent – up to 256 bytes of greeting are read for 2 s and the service is confirmed from it (SSH, VNC, MySQL, SMTP, FTP, POP3, IMAP), else named by the port ("By port"). UDP is not scanned. The Port column shows the protocol with the port (`3306 / TCP`; migration 000030 hides the Protocol column). The Domain column lists the host names on the address | Telnet, VNC, SMB, databases, Redis, Memcached, Elasticsearch, Docker API, etcd, Kubelet Critical · RDP, FTP, WinRM, admin panels, brokers High · SSH, plain HTTP, other web ports Medium · HTTPS, mail, DNS Low |
| Subdomain Takeover (`SW-TK`, one row per host whose CNAME leaves the organisation's domain) | Every host AssetScope found (not only web sites) is resolved again on both resolvers. A CNAME target that does not exist on both is **dangling**. Takeover when: the target is at a provider where anyone can create that name again (Azure: `azurewebsites.net`, `cloudapp.net`, `trafficmanager.net`, `blob.core.windows.net` …; AWS Elastic Beanstalk), or the target's own domain does not exist (not registered or expired – each parent is checked on both resolvers), or the target still resolves at a known provider and one read-only GET of the home page (pinned public addresses, no redirects, 64 KB) shows the provider's "no such resource" page (GitHub Pages, S3, Heroku, Shopify, Pantheon, Ghost, Surge, Read the Docs, WordPress.com, Fastly … – `TakeoverProviders.cs`, from the public can-i-take-over-xyz list; services that verify domain ownership today are left out). Other external CNAMEs are safe: they are checked every scan but not listed (only unsafe hosts are shown; a Safe row from an earlier version resolves and is hidden). A host whose CNAME is gone resolves after two scans; an unconfirmed DNS answer or a provider that does not answer keeps the last result (`sites_not_checked_N`) | Vulnerable Critical (High for "edge case" providers such as Heroku, Shopify, Fastly, Tumblr) · Dangling (target missing, provider unknown) High (Safe hosts are not listed) |
| WAFlyzer (`SW-WF`, one row per live web site) | One normal GET of the home page and, unless `WafProbe` is off, one GET of the home page with harmless attack-like text (script tag, SQL condition, path traversal) in the unused query parameter `solvosky_waf_check` – a plain GET, nothing is changed. Same safe fetch (pinned public addresses, ports 80/443, no redirects, no cookies sent, 64 KB). The firewall is named from vendor headers, cookie **names**, the CNAME chain, Cloudflare's address ranges and block pages (Cloudflare, Imperva, Akamai Bot Manager, F5 BIG-IP / ASM, Sucuri, Barracuda, Citrix NetScaler, FortiWeb, ModSecurity, AWS WAF, Azure WAF, Wordfence, DataDome, Radware, Wallarm, StackPath, Reblaze – `WafSignatures.cs`, after wafw00f). Blocked = 403/406/501, a block page or a dropped connection on the test while the normal request was answered. A CDN alone (CloudFront, Fastly, Akamai CDN, Azure Front Door, Edgio) is not counted as a firewall. A site with no answer, or a server error and no firewall marker, keeps the last result (`sites_not_checked_N`) | WAF detected and blocking (or not testable) Low · WAF detected but the test was not blocked (monitor mode) Medium · no WAF, test not possible Medium · no WAF and the test reached the site High |

A port found closed later resolves on its own after two scans; an address where no port answered at all keeps its
earlier results (it may be down or blocking the scanner). An Open Ports row expands into its details: IP, port,
service and how it was identified, the service greeting, the other ports open on that IP, and a searchable table of
every domain on the IP (up to 500). Header Health, CertPulse, Subdomain Takeover and WAFlyzer rows expand into their evidence cards (value found, value to publish, certificate, CNAME chain, firewall markers), like Email Security and InfraSight; **View** on a long Impact or Issue text opens the same row details, not a popup. Headers that are fixed,
and sites that stop serving HTTPS, resolve on their own after two scans.

## Brand Defense (module code `brandguard`)
Look-alike domains of the customer's verified domains, from real internet data. Domains and subdomains are both
accepted; a subdomain is checked for its registered domain (`onlinesbi.sbi.bank.in` → `sbi.bank.in`), once per scan.

| Sub-module | How | Severity |
|---|---|---|
| Domain Impersonation (`BD-DI`, one row per registered look-alike, filed under the verified identifier) | **1. Names** (`LookalikeGenerator`, no network): the same name under ~40 other TLDs; ASCII look-alike letters (`rn`/`m`, `0`/`o`, `1`/`l` …) and Unicode ones (Cyrillic, Greek, accents – registered as punycode); missing, doubled, swapped, wrong-key and extra-key letters, vowel swaps, hyphens, bit flips (under the domain's own suffix, `.com` and `.in`); a two-label suffix joined to the name (`varachhabank.in`); `www` joined; the brand with ~35 words (`-login`, `secure-`, `netbanking` …). At most `LookalikeCandidatesPerDomain`, most convincing first. Look-alikes found in earlier scans are always asked again. **1b. Names really seen** (asked while step 2 runs; a source that does not answer is noted, never read as "nothing found"): **Certificate Transparency logs** on crt.sh – names that *start with* the brand and with `www.` + brand (crt.sh has no "contains" search; only the brand word is sent; brands under 4 letters are not searched; tried twice, then unexpired certificates only, within 4 minutes; `ct_found_N`, `ct_unavailable`); **newly registered domains** – the free WhoisDS daily lists of the last `LookalikeNewDomainDays` days (up to 70,000 new names a day, a sample of all registrations; downloaded once per day and kept in memory; `new_domains_found_N`, `new_domains_days_missing_N`). A seen name counts when it imitates the brand (`BrandMatch`): the brand in the registered name (5+ letters: anywhere, also one typo away – two from 9 letters – and as read, `rn`→`m`, `0`→`o`; 4 letters: at the start or end of a word; 3 or fewer: the exact name or brand + hyphen), or – 5+ letters only – in a subdomain of someone else's domain (`kalupurbank.zapto.xyz` on free hosting or dynamic DNS), which is then the finding itself (no registration of its own; the evidence names the parent domain). The organisation's own verified domains never count. Seen names get technique *Certificate log* or *New registration* (or keep their generated technique) and "Found in" in the evidence, and a small head start for the full check. **2. Registered?** One DNS-over-HTTPS question per name (Google, Cloudflare when Google gives no answer): NXDOMAIN = not registered; own name servers, or an address without them = registered. A TLD that answers for a random name (wildcard) is skipped for the scan (`wildcard_tlds_…`). **3. Full check** of the registered ones, most similar first, at most `LookalikeDeepChecksPerDomain` (the rest: `more_registered_N`), 6 side by side: addresses, name servers and MX confirmed by both resolvers; the registry over RDAP (registrar, IANA ID, created / updated / expiry dates, status, owner hidden, DNSSEC; one registry call per second; a record of a parent zone is not the name's); **one GET of the home page** (https, then http) through the safe HTTP client – pinned public addresses, ports 80/443, valid certificates, no cookies, size-capped, other-site redirects reported, not followed, **nothing submitted**. The page is read as: login page (a password field and the brand), brand content (names the brand or links to the customer's site), live, parked, for sale or expired (text or parking name servers), redirect to the customer (probably theirs), redirect elsewhere, not reachable, no website. A server that answers with an error code still counts as a website when a browser would show one: a bot check (Cloudflare "Just a moment…"), 401 / 403 / 429, or another 4xx page with its own title; not a website: 5xx (also Cloudflare 52x), a bare "Not found" and hosting "not connected yet" pages (Wix, Firebase, Shopify …). A certificate that is not valid (expired, self-signed, another name) is read once more without checking it – port 443, read only – and shown as "Certificate: … (browsers show a warning)". **4. Lists:** the phishunt.io phishing domains (same cached download as Domain Reputation, nothing sent) and the IP location already looked up for the address (no new lookup). **Columns** (one line per look-alike: no charts, no row details – the KPI cards give the counts): **AI Score** 0–100 (Damerau-Levenshtein on the name as read – look-alike letters count as the letter they imitate, brand + word stays high, another TLD −6; only the identical name is 100); **IP address** (next to the Domain), **MX**, **Site** and **Location** (AI Score is a ring gauge with the match level: 85+ critical, 70+ high, 50+ medium, below low; MX and Site: green = found, red = not found, grey = unknown, the tooltip says Yes or No; Location: the flag of the country the first address is hosted in, its name in the tooltip – from results.ip_locations, addresses never located are looked up during the scan, at most 100, 2 a second, only the IP is sent; migration 000023 renamed Similarity and shows IP and Location, 000024 moved IP after Domain; the Registrar column was removed by 000022); hidden Registered on, Technique, Name servers, Page title. The scan still stores the evidence (Look-alike, DNS, Mail, Registration, Website) with the finding, for the API and exports. A look-alike both resolvers no longer know (NXDOMAIN) is resolved after two scans | On the phishing list, or a login page with the brand Critical · the site shows the brand, a name 80 %+ similar with MX, or registered under 30 days with a live site High · a live site, an MX, or registered under 90 days Medium · parked, no site, or apparently the customer's own (redirects to them, or all its name servers are under their domain) Low |

## RepuTrac (module code `reputrac`)
IP and domain reputation from outside sources.

| Sub-module | How | Severity |
|---|---|---|
| IP Reputation (`RT-IP`, one row per public IP address) | Addresses: the live hosts AssetScope found for each verified domain or subdomain (resolved again on both resolvers) and verified IP identifiers, at most `ReputationMaxAddresses` per identifier; CDN / WAF edge addresses are skipped (`cdn_addresses_skipped_N`), an address is checked once per scan. Sources (only the public address is sent): **AbuseIPDB** check API (abuse confidence score, country, reports in the last 90 days; key in the secret store, answers cached 24 h in Redis, stops for the scan when the daily limit is hit – `abuseipdb_limit`, no key – `abuseipdb_off`); **DNS blocklists** over DNS-over-HTTPS – 44 free public lists (see "IP blocklists" below) and Spamhaus ZEN (only with a DQS key, otherwise `spamhaus_off`; the key never appears in evidence): the address's octets reversed in front of the zone, an answer in 127.0.0.0/8 = listed, "does not exist" = not listed; each list is tested once per scan – 127.0.0.2 must be listed, 127.0.0.1 must not – and skipped when it fails or gives no answer three times in a row (`blocklists_unavailable_N`); refusal codes (127.255.255.x, 127.0.0.1) and answers outside 127/8 are never read as a listing; IPv4 only; **abuse.ch Feodo Tracker** botnet C&C list (CC0, downloaded, cached 15 min). Reputation score = 100 − risk: the AbuseIPDB score or the worst listing (botnet / Spamhaus DROP 100, Spamhaus SBL / CSS / XBL 70, community list 40), plus 10 per further list (at most 40, the lists overlap); listings that say nothing about the address itself (Spamhaus PBL, UCEPROTECT Level 2 / 3, South Korean networks, SPFBL 127.0.0.3–5) cost nothing; all but the SPFBL ones are shown. An address no source could check keeps its last result (`addresses_not_checked_N`). The table shows the blacklists and the host under each address. Rows expand into the address (identifier, host names, country, ISP, how the score was worked out), the blacklist status (listed on N of M), then **one row per detection**: where (the list or AbuseIPDB), the issue and its type, the proof and how to fix it and get removed. Spam, attacks and malware that were looked for and not found are one clean row each; **sources without a detection are never named**. A listing of the network, provider or country is its own row, "Network listed" | Feodo Tracker, Spamhaus DROP or AbuseIPDB 75+ Critical · Spamhaus SBL / CSS / XBL, AbuseIPDB 25–74 or 2+ lists High · one community list or AbuseIPDB 1–24 Medium · clean Low |
| Domain Reputation (`RT-DM`, one row per verified domain or subdomain, plus one per found subdomain that is listed itself) | **Domain blocklists** over DNS-over-HTTPS: SURBL multi (free for low volumes) and Spamhaus DBL (only with the DQS key; the key never appears in evidence) – the domain in front of the zone, an answer in 127.0.0.0/8 = listed; each list is tested once per scan with its test entry (`test.surbl.org`, `dbltest.com`) and skipped when it fails (`blocklists_unavailable_N`); SURBL 127.0.0.1 ("resolver blocked"), Spamhaus 127.0.1.255 / 127.255.255.x and answers outside 127/8 are never read as a listing. **abuse.ch URLhaus** host query (only with the abuse.ch Auth-Key, answers cached 6 h; `urlhaus_off` / `urlhaus_unavailable`): malware download URLs online now = critical, offline but added in the last 90 days = minor, older = history only (no cost). **phishunt.io** phishing domain list (CC0, downloaded, cached 1 h, nothing sent; the domain or a parent on the list = major, `phishing_list_unavailable` when it cannot be read). Plus results already in the database (no new lookups): the CertPulse certificate state, the WHOIS WatchGuard registration date and the Email Spoofing status. Trust score = 100 − the worst listing (phishing / malware / botnet / malware online on URLhaus 80, spam, compromised site or phishunt.io report 60, minor list or recent offline malware 30) − 10 per further source − certificate (expired / invalid 20, expiring 5) − domain age (under 30 days 15, under 180 days 5) − email (spoofable 15, partial 5). When no source answers, the last result is kept (`domain_not_checked`). **Subdomains:** the live hosts AssetScope found (at most `SurfaceWatchMaxHosts`) are checked on the same sources – 8 side by side within the DNS rate, URLhaus only for hosts with a web site, 3 per second, stopped for the domain after 3 failures. Lists answer for every name below a listed domain, so a listing the domain has too is not repeated; a subdomain listed on its own gets its own row and costs its domain 40 (phishing / malware / botnet), 30 (spam, compromised site) or 10 (minor, recent offline malware); clean ones are only counted. A subdomain that is no longer listed resolves after two clean scans, not when a source did not answer. Rows expand into the score and how it was worked out, the blacklist status (listed on N of M), **one row per source that detected something** (issue, proof, fix and removal link), the subdomains, the certificate, the domain age and email spoofing; sources without a detection are not named | Phishing, malware or botnet listing, or malware online on URLhaus Critical · spam / compromised-site listing, phishunt.io report or trust under 50 High · minor listing or trust under 75 Medium · else Low |

### VulnIntel
| Sub-module | How | Severity |
|---|---|---|
| Vulnerabilities (`VI-CV`, one row per CVE, software and server) | Contacts no customer server. **Software:** the versions Tech Stack (web servers, languages, CMS, applications) and Open Ports (SSH, MySQL / MariaDB, FTP, mail greetings) saw in the last 30 days, 30 products (`SoftwareCatalog`); JavaScript libraries belong to the Library Scanner. A version must name one release ("PHP 8" does not); software without one is counted (`versions_hidden_N`), never reported as safe. The server is its public address (one row for all sites on it), or the host when it is behind a CDN. **CVEs:** NIST NVD API 2.0, asked by product name only (by CPE name, and by the product's words for CVEs NVD has not analysed – their versions come from the vendor's CVE entry); kept in memory for 24 hours, an older copy for 7 days. Versions are compared here (`CveMatcher`): exact versions, ranges, OpenSSL letters, OpenSSH portable releases, Jenkins LTS; a condition (Windows, one Linux distribution, other software) leaves a server out when its system is known to be another one. **Attack data:** CISA KEV (downloaded, 6 hours) and FIRST EPSS (CVE numbers only, 12 hours). **How sure:** "Version match", or "Possible" when a Linux distribution is named (it fixes without a new version number), a condition is open or the CVE is disputed. At most 100 CVEs per software and server, the most dangerous first (`cves_capped_N`). A row resolves after two scans without it – not when the CVE data could not be read (`cve_data_unavailable_N`), the version got hidden or no software is known (`no_software_seen`). Rows expand into what to do, the problem, the risk (severity reason, CISA, exploit, EPSS, CVSS in plain words, weakness), the software (fixed version, support end, all its CVEs here and the one update that fixes most), where it was found with the proof, and the sources | Used in attacks (CISA KEV) or CVSS 9+ Critical · CVSS 7–8.9 or EPSS 50 %+ High · CVSS 4–6.9 or no score yet Medium · else Low; one step lower while a condition is open |
| Library Scanner (`VI-LB`, one row per JavaScript library version on a site) | Each live web site of a verified domain or subdomain: one read of the home page (same-site redirects followed), then the first 64 KB of at most 15 of the site's **own** `.js` files whose address names no version – files on other hosts are never downloaded. About 25 libraries (jQuery, jQuery UI, jQuery Migrate, jQuery Validation, Bootstrap, AngularJS, Angular, React, Vue.js, Lodash, Underscore, Moment.js, Handlebars, DOMPurify, Knockout, Backbone, Select2, DataTables, TinyMCE, CKEditor 4, Chart.js, Axios, Swiper, SweetAlert2). A library counts only with an exact version, read from the file address (`jquery-1.12.4.min.js`, `/npm/bootstrap@4.1.0/`, `/ajax/libs/vue/2.6.14/`, WordPress's `/wp-includes/js/…?ver=`), the file's licence comment (`/*! jQuery v1.12.4 */`, several in one bundle) or Angular's `ng-version`. Folder versions of the site itself are not trusted (only on public CDNs). Each version is checked on **OSV.dev** (`POST api.osv.dev/v1/query`, GitHub's npm advisories; only package and version are sent; kept 1 day, last answer used up to 7 days) and its latest release read from the **npm registry**. Same safe fetch as the other web checks (pinned public addresses, ports 80/443, no cookies, size-capped, paced). A version no longer on an answering site is resolved after two scans; a version OSV.dev did not answer for keeps its results (`libraries_not_checked_N`); a site that does not answer keeps its results (`sites_not_checked_N`) | The most severe known advisory of the version (GitHub rating; Medium when it has none) · no known advisory but a whole major version behind the latest release (Bootstrap 4 when 5 is current) Low · otherwise no finding |
| Admin Exposure (`SI-AE`, one row per tool and address on a site) | Each live web site of a verified domain or subdomain: one GET of an address that cannot exist (`/solvosky-admin-check-not-a-page`), then one GET of each known admin address (about 25: `/phpmyadmin/`, `/adminer.php`, `/manager/html`, `/cpanel`, `/whm`, `/login_up.php`, `/login`, `/jenkins/login`, `/actuator`, `/server-status`, `/wp-login.php`, `/wp-admin/`, `/administrator/`, `/user/login`, `/admin/`, VPN and Outlook sign-in pages …). **Read-only: no login is tried, no form is sent.** Same safe fetch as SurfaceWatch (pinned public addresses, ports 80/443, no redirects followed, no cookies, size-capped, paced). A page counts only with our own proof: the tool's name in the page plus a password field (or the working tool without a login, a redirect to its login – `wp-login.php`, `:2083` – or a 401 password prompt), and only when the impossible address did not get the same answer (sites that answer every address alike give no false alarms). 403 (blocked) is not a finding. The home page counts as an admin login only on admin-named hosts (`admin.`, `panel.`, `cpanel.` …), so a customer login page is never flagged. **Same-site redirects** (`/admin/` → `/admin/login.php`) are followed up to 2 steps, but never to another site or port, never where the impossible address is sent too, and for the generic admin login only while the address stays under an admin path. More tools: WebLogic console, cPanel Webmail (`:2096`), Zabbix, Apache Solr admin, Umbraco, Magento admin, `/admin.php`. **Real login address:** a redirect to a panel port of the same site (`/cpanel` → `https://site:2083/`) is opened once (read-only) to confirm the real login page; the row shows `/cpanel → :2083` and the evidence a clickable *Login address*. If that port does not answer, the row is *Redirect only (login port closed)*. **Panel ports:** once per server address the scanner also opens `/` on 2083 (cPanel), 2087 (WHM), 2222 (DirectAdmin), 8443 (Plesk) and 10000 (Webmin); a login counts only with the tool's name and a password field. Panels usually have self-signed certificates: the page is still read (nothing is sent) and the certificate problem is shown, as is an invalid certificate on the site itself (the browser's "not private" warning). A portal not found in two scans of an answering site is resolved; a site that does not answer keeps its results (`sites_not_checked_N`) | Database tool, server panel or build/monitoring tool **without login** Critical · their login page, Spring Boot Actuator open, or any admin login over plain HTTP High · website admin login (WordPress, Joomla, Drupal, /admin) or a password prompt, Apache server-status Medium · VPN / Outlook sign-in page, or a panel redirect whose login port is closed Low |
| App Misconfiguration (`VR-AM`, one row per site and issue; per file for exposed files – migration 000031, took over Security Headers in the menu) | Each live web site (up to `SurfaceWatchMaxHosts` per domain), about 100–110 read-only requests per site, paced with every other request: the home page (as Header Health reads it), `/` and `/login` over HTTPS and over HTTP and their same-site redirects (at most three; cookies, the HTTP redirect, login forms over HTTP), five GETs with test `Origin` headers (any site, `null`, a look-alike ending in and one starting with the domain, the site's own origin over HTTP) on `/` and on `/api/`, `/api/v1/` and `/graphql` when they exist (one request first; 404 or a redirect stops there), one OPTIONS and one TRACE of `/`, two error pages (`/solvosky-misconfig-check-not-a-page` and `/%ff`), up to five of the site's own scripts the home page loads (secrets in JavaScript) and each address of `ExposurePaths.cs` (.env and its copies, .git/HEAD, .git/config, .git/index, .svn, .hg, .DS_Store, web.config, appsettings.json, WEB-INF/web.xml, wp-config copies, config.json/yml, docker-compose.yml, .htpasswd, .htaccess, .aws/credentials, .npmrc, SFTP settings, id_rsa, .php copies, zip/tar/rar/gz backups, .sql and .sql.gz dumps, error and access logs, upload folders, phpinfo, server-info, elmah.axd, trace.axd, Symfony profiler, Go pprof, Tomcat examples, plus backups named after the site such as `/hdfc.zip` and `/www.example.com.sql`; `/server-status` and `/actuator` stay Admin Exposure's). Never: a request body, a login, a cookie, a write method, a payload. **A file counts only when its content matches its own signature** (`.git/HEAD` starts with `ref: refs/`, a dump has `CREATE TABLE`/`INSERT INTO`, a listing is an "Index of /" page …), so sites that answer every address with their home page give no false alarm. Cookie checks look at session and login cookies only (names such as PHPSESSID, JSESSIONID, session, auth, token; CSRF and analytics cookies are left out); cookie values and secrets are never stored (names, flags and a masked start only). Each finding stores its OWASP Top 10:2025 category (A01 access control, A02 misconfiguration, A04 cryptographic, A07 authentication, A10 error handling), the affected address, the current configuration, the evidence and a reference page. An issue not seen in two scans of an answering site resolves; a check that could not run (no answer, 429 Too Many Requests, 502/503/504 – often a WAF slowing the scanner) keeps its result (`sites_not_checked_N`) | Critical: database dump; .env or configuration file with passwords/keys. High: exposed .env, configuration, backup, source, repository or log; diagnostic console; CORS reflecting origins with credentials; secret in a page; session cookie over HTTP; password page over HTTP; form posting to HTTP. Medium: missing or weak HSTS / CSP, clickjacking, session cookie without Secure / HttpOnly / with SameSite=None, weak origin check, directory listing, stack trace, verbose error, debug mode, phpinfo, mixed content, HTTPS not enabled. Low: other headers, version banners, internal IP, broad cookie domain, any-origin CORS without credentials, TRACE, advertised write methods, default pages, no HTTP→HTTPS redirect |

### IP blocklists
Every list of two public checkers (52 lists of the first one, the 68 IPv4 lists of HetrixTools) was tested on 2026-12-10
through the two resolvers the scanner uses (Google and Cloudflare): the test entry 127.0.0.2, the control 127.0.0.1, 16
well-known clean addresses, 8 large mail servers, and addresses each list really contains. **Confirm it any time:**
```powershell
powershell -ExecutionPolicy Bypass -File scripts\check-blocklists.ps1 -Ip 172.253.116.14
```
It compares the lists in `Blocklists.cs` with both checkers (Checked / Covered / Left out with the reason; MISSING = look
at it) and shows the live answer of every list for the address. Test a new list the same way before adding it.

| Result | Lists |
|---|---|
| **Counted** (the address itself is listed) | bl.spamcop.net · psbl.surriel.com · b.barracudacentral.org · dnsbl-1.uceprotect.net · ips.backscatterer.org · dnsbl.dronebl.org · dnsbl.spfbl.net (127.0.0.2 only) · bl.mailspike.net · all.s5h.net · spam.dnsbl.anonmails.de · singular.ttk.pte.hu · spamsources.fabel.dk · spambot.bls.digibase.ca · spamrbl.imp.ch · dnsrbl.swinog.ch · bl.drmx.org · mail-abuse.blacklist.jippg.org · bl.spameatingmonkey.net · backscatter.spameatingmonkey.net · bl.suomispam.net · rbl.interserver.net · bl.nosolicitado.org · rbl.blockedservers.com · truncate.gbudb.net · rbl.abuse.ro · bl.nordspam.com · black.junkemailfilter.com · dnsbl.tornevall.org (flags 2, 4, 32, 64, 128) · torexit.dan.me.uk |
| **Low impact, shown but never counted** | Network or country: dnsbl-2 and dnsbl-3.uceprotect.net (Level 3 lists 8.8.8.8) · korea.services.net. Low-trust lists that also contain large services: 0spam.fusionzero.com and spam.pedantic.org (Gmail) · dnsbl.justspam.org (1.1.1.1) · bl.scientificspam.net and dnsbl.zapbl.net (Amazon mail) |
| **Covered** by another list | zen, sbl, xbl, pbl .spamhaus.org and cbl.abuseat.org by Spamhaus ZEN (needs the DQS key) · z and rep.mailspike.net by bl.mailspike.net · bb.barracudacentral.org by b. · netscan and spam.rbl.blockedservers.com by rbl. · hostkarma by black.junkemailfilter.com · bl.worst by bl.nosolicitado.org · multi.surbl.org is used in Domain Reputation |
| **Need an account or payment** | all, spam, dyna, noptr .spamrats.com (key and own DNS servers; commercial use is paid) · black and exploit.mail.abusix.zone (key) · invaluement SIP and SIP/24 · mail-abuse.com · Microsoft SNDS (owner of the address only) · talosintelligence.com (web site only) |
| **Closed or no usable answers** | all 9 sorbs.net lists (since June 2024) · blacklist.woody.ch · cdl.anti-spam.org.cn (answers with a web address for every IP) · db.wpbl.info · dnsbl.anticaptcha.net · dnsbl.inps.de · duinv and orvedb.aupads.org · dynip.rothen.com · ix.dnsbl.manitu.net · proxy and relays.bl.gweep.ca · relays.nether.net · short and virus.rbl.jp · ubl.lashback.com · ubl.unsubscore.com · wormrbl.imp.ch · cart00ney.surriel.com |
| **Asked, but only a listing is believed** (no way to test that they are alive; not counted as checked otherwise) | rbl.dns-servicios.com (counted) · low impact: bl.rbl.polspam.pl (lists 8.8.8.8), fnrbl.fast.net (home connections), dnsbl.kempt.net, dnsbl.net.ua, rbl2.triumf.ca, bl.rbl.scrolloutf1.com |
| **Left out on purpose** | bogons.cymru.com (unused address space only) |

Barracuda asks users to register for its free list. It answered through the public resolvers, but the terms of every
list (several are free for non-commercial use only) must be checked before the product is sold.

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
