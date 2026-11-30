# 04 – Logging & Correlation

## Goal
Structured, searchable logs that let us follow one request or one scan end-to-end, without ever leaking secrets or personal data.

> Logging (this document) is for developers and operations. The **Audit Log** (SRS 3.6) is a business feature stored in the database and is a separate mechanism.

## Library
**Serilog** for Api and Worker, configured from the `Serilog` configuration section.

## Sinks
| Environment | Console | File | Other |
|---|---|---|---|
| Development | Human-readable | `logs/api-.log`, daily rolling, 7 days | – |
| Staging / Production | Compact JSON (CLEF) | Optional | Central log platform (decided with hosting) |

`logs/` is git-ignored.

## Levels
| Level | Use for |
|---|---|
| Verbose / Debug | Developer detail (Development only) |
| Information | Normal important events (request completed, scan started) |
| Warning | Unexpected but handled (Redis unavailable → fallback, validation spike) |
| Error | Failed operation needing attention (unhandled exception, scan crashed) |
| Fatal | App cannot continue |

Default minimum: `Information`; `Microsoft.AspNetCore` and `Microsoft.EntityFrameworkCore` at `Warning` (EF SQL logging only in Development when needed).

## Request logging
`UseSerilogRequestLogging()` writes **one line per request**: method, path, status code, elapsed ms, correlation ID, user ID, organisation ID. Health check requests are logged at Debug only.

## Correlation ID
- Header: `X-Correlation-Id`.
- If the client sends one (valid, ≤ 64 chars, `[A-Za-z0-9-]`), it is reused; otherwise a new one is generated.
- It is returned in the response header, added to every log line (`CorrelationId` property), included in error responses as `traceId`, and passed to Worker jobs so a scan's logs link back to the request that started it.

## Standard log properties (enrichers)
`CorrelationId`, `UserId`, `OrganizationId`, `Environment`, `Application` (`Api`/`Worker`), `MachineName`, `ScanId` (Worker).

## Never log
- Passwords, temporary passwords, tokens (JWT, refresh, reset), API keys, connection strings, cookies, `Authorization` headers.
- Full request/response bodies.
- Personal data beyond IDs (no email addresses in logs except at Debug in Development).
- Leaked credential values or card data from scan results.

## Message style
Use message templates with named properties – not string concatenation:
`logger.LogInformation("Scan {ScanId} completed for organization {OrganizationId} in {ElapsedMs} ms", …)`

## Acceptance criteria
- Every response carries `X-Correlation-Id`.
- One request = one request-log line with status and duration.
- Searching logs by `CorrelationId` shows all lines for that request.

## Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | Initial draft |
