# 09 – Rate Limiting

## Two different kinds (do not mix)
| | API rate limiting (this document) | Scan rate limiting (Phase E) |
|---|---|---|
| Protects | Our API from abuse and brute force | Scanned targets from overload |
| Where | ASP.NET Core middleware | Worker / scanners |

## Mechanism
ASP.NET Core built-in rate limiter (`AddRateLimiter` / `UseRateLimiter`). In-memory per API instance. When we run more than one API instance, counters move to Redis (record as ADR).

## Partition key
- Signed-in requests: **user ID**.
- Anonymous requests (login, password reset): **client IP** (correct only with forwarded headers configured, see 08).

## Policies (values in configuration `RateLimiting`, defaults below)
| Policy | Applies to | Algorithm | Default limit |
|---|---|---|---|
| `global` | Every request (safety net) | Fixed window per IP | 600 / minute |
| `auth` | Sign-in, refresh, password reset, first-login password change | Fixed window per IP | 5 / minute, plus account lockout (SRS FR-AUTH-03) |
| `api` | Normal authenticated endpoints | Token bucket per user | 120 / minute, burst 30 |
| `export` | Report generation and CSV/PDF exports | Fixed window per user | 10 / minute |
| `scan` | Scan start (Super Admin) | Fixed window per user | 30 / hour |
Health check endpoints are exempt.

## Rejection response
- Status **429**, header `Retry-After: <seconds>`, Problem Details:
```json
{ "title": "Too many requests", "status": 429, "code": "rate_limited", "detail": "Try again in 42 seconds.", "traceId": "…" }
```
- Each rejection is logged at Warning with policy name and partition (user ID or IP – not email).
- Repeated `auth` rejections for the same account are written to the audit log as security events.

## Placement in the pipeline
`UseRouting` → `UseAuthentication` → **`UseRateLimiter`** → `UseAuthorization` → endpoints, so the user ID is known for per-user policies.

## Acceptance criteria
- The 6th login attempt within one minute from the same IP returns 429 with `Retry-After`.
- Limits can be changed in configuration without code changes.

## Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | Initial draft |
