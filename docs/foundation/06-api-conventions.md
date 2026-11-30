# 06 – API Conventions

## Base URL and versioning
- All endpoints: `/api/v{version}/…` – start with **v1**.
- Library: Asp.Versioning (URL segment). A breaking change creates v2 for that resource; v1 keeps working until retired.
- Super Admin endpoints: `/api/v1/admin/…`. Workspace endpoints: `/api/v1/…` and are scoped to the current organisation.

## Routes
| Rule | Example |
|---|---|
| Plural nouns, kebab-case | `/api/v1/admin/organizations`, `/api/v1/takedown-requests` |
| Resource by ID | `/api/v1/findings/{id}` |
| Sub-resources | `/api/v1/findings/{id}/comments` |
| Module data | `/api/v1/modules/surfacewatch/open-ports` |
| Actions that are not CRUD | `POST /api/v1/admin/identifiers/{id}/approve` |

## Organisation context
- Org Admin / Analyst: organisation comes from the **token**, never from the URL or body.
- Super Admin in the workspace: selected organisation is sent in header `X-Organization-Id`; the API checks the caller is Super Admin before honouring it. Every switch is audit-logged (SRS FR-ROLE-03).

## HTTP methods and status codes
| Method | Use | Success |
|---|---|---|
| GET | Read | 200 |
| POST | Create / action | 201 + `Location` header (create) or 200/202 (action; 202 for queued scans) |
| PUT | Replace | 200 |
| PATCH | Partial update (e.g. finding status) | 200 |
| DELETE | Delete / soft delete | 204 |
Errors: see 05.

## JSON
- `camelCase` property names; `null` properties omitted.
- Enums as **strings** (`"status": "Investigating"`).
- Dates/times: ISO 8601 **UTC** with `Z` (`2026-11-13T13:29:14Z`). The frontend converts to IST.
- Money/costs: decimal numbers with currency code field.

## IDs
- `Guid` **version 7** (`Guid.CreateVersion7()`): unique, time-ordered (good for indexes), not guessable.
- Human-friendly display codes (e.g. `PORT-1005`, `BG-TYP-301`) are separate fields where the design shows them.

## Lists
All list endpoints are paginated – see 14. Never return an unbounded array.

## OpenAPI and docs
- `Microsoft.AspNetCore.OpenApi` generates `/openapi/v1.json`.
- **Swagger UI** at `/swagger` in Development only (reads `/openapi/v1.json`) – ADR 0004. Not exposed in Staging/Production.
- Every endpoint declares its response types (`ProducesResponseType`) and has a summary.

## Idempotency and concurrency
- Updates of editable resources use optimistic concurrency (`ETag` / version field) → 409 on conflict.
- Scan start returns 202 with the scan ID; duplicate start while running returns 409.

## Acceptance criteria
- `/openapi/v1.json` lists all v1 endpoints with request/response schemas.
- Calling `/api/v2/...` for a non-existent version returns 400 Problem Details.

## Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | Initial draft |
