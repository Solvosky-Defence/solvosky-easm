# Threat model – Scanning (AssetScope)

Version 0.1 · 2026-12-01 · Scope: scan queue, Worker scan engine, findings API, CPanel scan controls.
Method: STRIDE per element; each control is mapped to the code or test that enforces it.

## Assets and trust boundaries
- Customer findings and assets (confidential per organisation).
- The scanner's network position (must never become a path into our own network).
- The decision history of findings (evidence of who accepted which risk).
- Boundaries: browser → API; API → PostgreSQL; Worker → internet (registries, CT logs, customer hosts).

## Threats and controls

| # | Threat (STRIDE) | Control | Where |
|---|---|---|---|
| T1 | Scanning something we are not allowed to (Elevation) | Only verified identifiers are targets, read when the scan **starts** (not when queued); every discovered name must end in the verified domain. Identifiers can only be added by a Super Admin (after the customer's onboarding contract) and are then verified automatically; a value another organization already has is held for a manual ownership check and not scanned | `ScanJobRunner.TargetsAsync`, `CandidateNames.TryNormalize`, `IdentifierOnboarding`; `AssetScopeRulesTests.CandidateNames_*`, `AdminHandlerTests.ValuesOfAnotherOrganisation_*`, `AssetScopeApiTests.AnotherOrganisationsDomain_*` |
| T2 | SSRF: scanner used to reach internal networks (Elevation) | Private, loopback, link-local, metadata and reserved addresses are recorded but never probed; data-source clients connect only to public addresses over HTTPS; hosts are fixed in code | `OutboundSafety`, `SafeHttpProbe`, `IpRanges.IsPublic` |
| T3 | Malicious or huge source / target output (Tampering, DoS) | Size and time limits per request and per domain (10 min), max 5,000 names per domain, strict parsing, titles/headers clipped and stored as plain text | `ScanningOptions.Safe*`, `Asset.RecordProbe`, `RdapParser`, `DohParser` |
| T4 | Overloading a customer or being blocked (DoS) | Passive discovery only, 50 DNS q/s and 20 HTTP req/s per scan, ports 80/443 only, identifying User-Agent, one lookup per registry per second | `Pacer`, `ScanningOptions` |
| T5 | One organisation seeing another's results (Information disclosure) | Organisation ID on every row + global tenant filter; findings endpoints return 404 for other organisations; organisation taken from the token only | `FindingQueries`, `AssetScopeApiTests.Findings_ShowOnlyTheOwnOrganisation_*` |
| T6 | Abuse of "Scan now" (DoS, cost) | Super Admin only + `scans.start`; per-user scan rate limit; daily manual quota per organisation and module; one waiting scan per module; platform kill switch | `StartScanHandler`, `ScanQueue.PreCheckAsync`, `[ScanRateLimit]`; `AssetScopeApiTests.ScanNow_*`, `KillSwitch_*` |
| T7 | Denying who changed a status (Repudiation) | Status changes and comments in `results.finding_events`, append-only in the application and by database trigger; scan start/skip/cancel and the kill switch in the audit log | `AuditingInterceptor`, migration `AppendOnlyFindingEvents`; `AssetScopeApiTests.Triage_*` |
| T8 | Stored XSS through scanned data or comments (Tampering) | Everything is stored and returned as plain text; the UI renders text only (React escaping, no HTML rendering) | `FindingEvidence.tsx`, `cells.tsx`; `AssetScopeApiTests.Triage_*` |
| T9 | CSV / formula injection in exports (Tampering) | Cells starting with `= + - @ TAB CR` are prefixed with `'`; export rate limit | `ExportFindingsHandler.Cell`; `FindingLifecycleTests.CsvCells_CannotRunFormulas` |
| T10 | Third-party API keys leaking (Information disclosure) | Optional keys (Cert Spotter) only in user-secrets / the secret store, never in appsettings or git; gitleaks in CI | `ScanningOptions.CertSpotterApiKey`, `.gitleaks.toml` |
| T11 | A crashed Worker leaves scans stuck (DoS) | Leases expire after 5 minutes and another Worker continues; at most 3 attempts, then Failed | `ScanJobRunner.ClaimNextAsync`, `ScanJob.Fail` |
| T12 | Brand Defense contacts domains that are **not** the customer's (look-alikes, possibly phishing sites run by attackers) (Elevation, Tampering) | Only names generated from a verified domain or seen in public certificate logs / newly registered domain lists for its brand (only the brand word is sent to crt.sh; the WhoisDS lists are downloaded whole, nothing is sent); DNS questions go to Google / Cloudflare, never to the look-alike's servers; the look-alike itself gets at most one GET of its home page per scan through `SafeHttpProbe` (pinned public addresses, ports 80/443, valid certificates, no cookies, size-capped, off-site redirects not followed; only when the certificate is not valid, one more read-only GET on port 443 that accepts it and reports the problem, as for admin panels) – no form is sent, no login tried, no file downloaded; page text is stored clipped and shown as plain text; the UI opens a look-alike only when the user clicks it, in a new tab with no referrer and no handle back to the app (`noopener noreferrer`), and warns in the tooltip that it may be a phishing site | `DomainImpersonationScanner`, `SiteClassifier`, `cells.tsx` (`lookalike`); `DomainImpersonationTests` |

## Accepted risks / follow-ups
- Ownership is no longer checked per identifier (decision 2026-12-02): we rely on the Super Admin entering only
  identifiers the customer's contract covers. A typo or a wrong domain is scanned passively until removed. Optional
  follow-up: automatic proof of control (DNS TXT record) before Active scanning modules are added.
- IP geolocation (ipapi.co) receives only public IP addresses found by scans – never host names, organisation names or
  user data; results are cached so each address is sent at most once a month.
- Passive sources are third parties (crt.sh, Cert Spotter, HackerTarget, AlienVault OTX, Anubis, Wayback Machine, urlscan.io): they learn which domains we look up. Brand Defense sends crt.sh only the brand word of a verified domain (`kalupur%`); the WhoisDS lists are downloaded whole, so WhoisDS learns nothing about customers. Acceptable because
  certificate transparency data is public; revisit if a customer objects.
- Domain Impersonation: the operators of look-alike sites see one request from the scanner's address and User-Agent
  per scan; they may learn that the brand is being watched. Accepted (the same as any brand-protection service);
  a proxy or rotating egress can be added later if a customer objects.
- Scanners run inside the Worker process, not in separate containers. T2/T3 controls are in code; container isolation
  (no route to internal networks) is required for production hosting (Phase K).
