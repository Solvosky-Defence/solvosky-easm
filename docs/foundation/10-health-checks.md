# 10 – Health Checks

## Endpoints
| Endpoint | Purpose | Checks | Auth |
|---|---|---|---|
| `/health/live` | Is the process running? (restart if not) | None – always 200 if the app responds | Anonymous |
| `/health/ready` | Can it serve traffic? | PostgreSQL, Redis (Worker: also Hangfire storage) | Anonymous |

- Responses: `200 Healthy`, `200 Degraded` (e.g. Redis down but DB fine – app still works with fallback), `503 Unhealthy`.
- Public output is just the status. Detailed JSON (each check, duration) is returned only in Development or to Super Admin via an authenticated endpoint later.
- Checks time out after 5 seconds.
- Excluded from rate limiting and logged at Debug.

## Usage
- Docker Compose / container platforms use `/health/live` for restarts and `/health/ready` for routing traffic.
- Monitoring (Phase K) polls `/health/ready`.

## Acceptance criteria
- With PostgreSQL stopped, `/health/ready` returns 503 and `/health/live` returns 200.

## Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | Initial draft |
