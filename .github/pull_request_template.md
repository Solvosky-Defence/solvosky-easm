## What and why

<!-- One or two sentences. Link the issue: Closes #123 -->

**Requirement IDs:** <!-- e.g. FR-ADM-ORG-03, SEC-AZ-07 -->

## How it was tested

- [ ] Unit tests
- [ ] Integration tests (success, 400, 401/403, other-organisation → 404)
- [ ] Manual check (describe)

## Security Definition of Done (SECURITY-REQUIREMENTS §12)

- [ ] Every new endpoint has a permission policy (or is explicitly anonymous and listed)
- [ ] Tenant-owned data uses the tenant filter; cross-tenant test added
- [ ] Input validated (validator + tests); sort/filter allow-lists defined
- [ ] List endpoints are server-side paginated (max 100) and rate-limited
- [ ] No secrets, tokens or personal data in code, logs, tests or fixtures
- [ ] Security-relevant actions write audit events
- [ ] Errors return Problem Details without internal details
- [ ] Untrusted content (scanner output, third-party data) validated and rendered as text
- [ ] Cached data uses `CacheKey` (organisation-scoped) and is invalidated on change
- [ ] New dependency: licence OK, no known high/critical vulnerabilities
- [ ] Threat-model notes updated if a new trust boundary was added

## Docs

- [ ] Foundation doc / SRS / ADR / `PROJECT_STATUS.md` updated where needed
