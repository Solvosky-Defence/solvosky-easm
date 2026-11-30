# 05 – Error Handling

## Goal
Every error returns the **same JSON shape** (RFC 9457 Problem Details), the right HTTP status code, a safe message, and a `traceId` for support. No stack traces or internal details leave the server outside Development.

## Mechanism
- `builder.Services.AddProblemDetails()` + a global `IExceptionHandler` (`GlobalExceptionHandler`) registered in the Api.
- `app.UseExceptionHandler()` is the **first** middleware.
- `app.UseStatusCodePages()` turns empty 401/403/404/405 responses into Problem Details too.

## Application exceptions → HTTP status
| Exception (Application layer) | Status | When |
|---|---|---|
| `ValidationException` (with field errors) | 400 | Input invalid (see 07) |
| (authentication failure) | 401 | Not signed in / token invalid |
| `ForbiddenException` | 403 | Signed in but not allowed (role, module disabled, other organisation) |
| `NotFoundException` | 404 | Resource does not exist **or belongs to another organisation** (never reveal it exists) |
| `ConflictException` | 409 | Duplicate (e.g. domain already registered), concurrency conflict |
| `BusinessRuleException` | 422 | Valid input but rule violated (e.g. plan identifier limit reached, takedown without approved PoA) |
| (rate limit) | 429 | See 09 |
| any other exception | 500 | Bug or infrastructure failure – logged as Error |

## Response format
```json
{
  "type": "https://docs.solvosky.local/errors/identifier-limit-reached",
  "title": "Identifier limit reached",
  "status": 422,
  "detail": "Your plan allows 10 identifiers.",
  "instance": "/api/v1/admin/organizations/0193.../identifiers",
  "code": "identifier_limit_reached",
  "traceId": "7f3c2a1e-…"
}
```
- `code`: stable machine-readable string the frontend can switch on.
- `errors` (validation only): `{ "domain": ["Domain is not valid."] }`.
- 500 responses: `title: "An unexpected error occurred."`, no `detail`, no exception message.

## Rules
- Throw specific exceptions from the Application layer; never return error strings from handlers.
- Do not catch exceptions just to log and re-throw; the global handler logs once.
- Expected failures (404, 409, 422) are logged at Information/Warning, unexpected ones (500) at Error with the exception.
- Development may include the exception details in an `exception` extension; Staging/Production never.

## Frontend handling (see 15)
The API client reads `status`, `code`, `detail`, `errors`, `traceId` and shows: field errors on forms (400), a "no permission" page (403), "not found" (404), a toast with `detail` (409/422), "Too many requests, try again in N s" (429), and a generic error with the trace ID (500).

## Acceptance criteria
- A thrown `NotFoundException` returns 404 Problem Details with `traceId`.
- An unhandled exception returns 500 without stack trace in Production configuration.

## Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | Initial draft |
