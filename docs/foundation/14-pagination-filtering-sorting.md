# 14 – Pagination, Filtering & Sorting

## Goal
Every list is paged, filtered and sorted **on the server**, stays fast with millions of rows, and works the same way on every page.

## Two paging styles
| | Offset paging | Keyset (cursor) paging |
|---|---|---|
| Query params | `page`, `pageSize` | `cursor`, `limit` |
| SQL | `ORDER BY … OFFSET … LIMIT …` | `WHERE (sort_col, id) < (@v, @id) ORDER BY … LIMIT …` |
| UI | Page numbers, "Sr No" column | "Load more" / infinite scroll / exports |
| Used for | Admin lists, users, organisations, reports, takedowns, audit log (with date range) | Assets, findings, scan results, very large audit ranges |

## Query parameters
| Param | Rule |
|---|---|
| `page` | ≥ 1, default 1 |
| `pageSize` | 1–100, default 25 |
| `cursor` | Opaque string from the previous response (Base64 of last sort values + id); never built by the client |
| `limit` | 1–100, default 50 |
| `sort` | Comma-separated, `-` = descending: `sort=-lastSeen,name`. Only fields in the endpoint's **allow-list**; always ends with `id` as a tie-breaker |
| `search` | Free text, max 100 chars; searched columns defined per endpoint |
| Filters | Named parameters per endpoint: `status=Open,Investigating&severity=Critical&from=2026-11-01&to=2026-11-30` |

## Response shapes
Offset:
```json
{ "items": [ … ], "page": 2, "pageSize": 25, "totalCount": 493, "totalPages": 20 }
```
Keyset:
```json
{ "items": [ … ], "nextCursor": "eyJ…", "hasMore": true }
```

## Shared building blocks
- Application: `PageRequest`, `CursorRequest`, `PagedResult<T>`, `CursorResult<T>`, `SortSpec` parser with allow-list.
- Infrastructure: `IQueryable` extensions `ApplySort(spec, map)`, `ToPagedResultAsync(...)`, `ToCursorResultAsync(...)`.
- Validation (07): invalid sort field → 400 listing allowed fields.

## Performance rules
- Every allowed sort and filter combination used by the UI has a matching index, starting with `organization_id`.
- `totalCount`: exact `COUNT(*)` with the same filters, cached 1 minute (see 13). For very large tables the UI may show "10,000+".
- Projection to DTOs in SQL (`Select`) – never load full entities for lists.
- Search uses PostgreSQL trigram indexes (`pg_trgm`) on searched text columns when needed.

## Frontend (see 15)
- Page, sort, filters and search live in the **URL** (shareable, survive refresh).
- TanStack Query keeps the previous page visible while the next loads (`placeholderData: keepPreviousData`).
- One reusable `DataTable` component handles paging controls, sort headers, column visibility (eye icon), filter panel (filter icon) and empty/loading/error states.

## Exports
CSV/PDF exports use the same filters and sort, run server-side with keyset paging, are rate-limited (`export` policy) and audit-logged.

## Acceptance criteria
- `pageSize=1000` returns 400.
- Sorting by a non-allowed column returns 400.
- Findings list with 1 million rows returns page 1 and a deep cursor page in < 1 s on reference hardware.

## Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | Initial draft |
