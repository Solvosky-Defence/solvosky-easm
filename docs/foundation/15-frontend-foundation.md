# 15 – Frontend Foundation

## Stack
React 19 · TypeScript 7 (strict) · Vite 8 · Tailwind CSS 4 · React Router · TanStack Query · Axios · React Hook Form + Zod · shadcn/ui-style components (Radix primitives) · Recharts (charts) · oxlint + Prettier · Vitest + Testing Library · Playwright (E2E).

Design source: SolvoSky design screenshots (SRS). Lovable "Threat360" is a visual reference only.

## Folder structure (`frontend/src`)
```
app/            App.tsx, providers (QueryClient, Router, Theme, Auth), route definitions
layouts/        AdminLayout (Super Admin Panel), WorkspaceLayout, AuthLayout
features/       one folder per area, each with api/, components/, hooks/, pages/, schemas/
  auth/  admin-overview/  organizations/  users/  identifiers/  subscriptions/
  dashboard/  findings/  modules/<module-id>/  watch-list/  reports/  takedowns/  audit-log/  settings/
components/
  ui/           generic primitives: Button, Input, Select, Dialog, Badge, Card, Tabs, Tooltip …
  data-table/   DataTable, Pagination, ColumnToggle, FilterPanel
  feedback/     EmptyState, ErrorState, LoadingState, Toasts
lib/            api client, query keys, date/time (IST) helpers, formatting, permissions
config/         module registry (ids, labels, icons, sub-pages, routes), navigation
types/          shared API types
```
Rule: pages compose feature components; **no API calls inside UI primitives**; business logic in hooks.

## Routing
| Area | Path | Layout | Access |
|---|---|---|---|
| Auth | `/login`, `/first-login` (set new password), `/forgot-password`, `/reset-password` | AuthLayout | Public |
| Super Admin Panel | `/admin/*` | AdminLayout | Super Admin |
| Workspace | `/app/*` (dashboard, `/app/m/:moduleId/:subPage?`, operations pages) | WorkspaceLayout | All signed-in roles |
- Route guards: `RequireAuth`, `RequireRole`, `RequireModule` (module enabled for the organisation).
- Pages are lazy-loaded per feature (smaller first load).

## Navigation (dynamic – SRS 3.7)
- The sidebar is built from the **module registry returned by the API** (`GET /api/v1/me/navigation`): modules, sub-pages, labels, order, status (Active / Beta / Coming soon) – already filtered by the organisation's enabled modules and the user's permissions.
- `config/modules.ts` contains only the mapping **route key / icon key → React component / icon**. It holds no labels, order or visibility rules.
- An unknown route key from the API renders a safe "Coming soon" page instead of breaking.
- Module tables use column metadata from the API (SRS FR-DYN-15) with the shared `DataTable`.
- UI permission checks use the effective permissions from `GET /api/v1/me` (`can('findings.status.change')`), never role names. The API still enforces everything.

## Server state – TanStack Query
- All server data through Query hooks (`useFindings`, `useOrganizations` …); no server data in global state.
- Query keys include the **organisation ID** and all list params: `['org', orgId, 'findings', params]`.
- Defaults: `staleTime` 30 s, retry once for GET (never for 4xx), `placeholderData: keepPreviousData` for lists.
- Mutations invalidate the related keys on success.

## API client (`lib/api`)
- One Axios instance, `baseURL: '/api/v1'` (Vite proxy in development).
- Request interceptor: `Authorization: Bearer <access token>`, `X-Correlation-Id`, `X-Organization-Id` (Super Admin in workspace only).
- Response interceptor: on 401 → call `/auth/refresh` once (cookie) → retry original request; if refresh fails → sign out → `/login`.
- Errors normalised from Problem Details (`status`, `code`, `detail`, `errors`, `traceId`) – see 05.

## Authentication state
- Access token kept **in memory only** (not localStorage). Refresh token is an httpOnly cookie set by the API.
- On app start: try `/auth/refresh` to restore the session.
- `useAuth()` exposes user, role, organisation, `isSuperAdmin`, `can(permission)`.
- Super Admin organisation switcher stores the selected organisation in the URL/session and resets cached queries.

## Forms
React Hook Form + Zod schemas in `features/*/schemas`. Server 400 `errors` are mapped onto form fields.

## UI states and accessibility
- Every data view: loading skeleton, empty state, error state (with trace ID), success.
- Keyboard accessible, visible focus, labels on all inputs, colour is never the only signal (severity badges include text).

## Theme
Light and dark mode with Tailwind CSS variables; choice saved per browser; default follows the OS.

## Date & time
API sends UTC; UI shows IST (`Asia/Kolkata`) with UTC as secondary text where the design shows it.

## Environment variables
Only `VITE_*` variables reach the browser; never put secrets in them. Example: `VITE_APP_NAME`.

## Testing
- Vitest + Testing Library for hooks and components.
- Playwright E2E for critical flows: login + first-login password change, Super Admin creates organisation, Analyst changes a finding status.

## Acceptance criteria
- `npm run lint`, `npm run build`, `npm run format:check`, `npm test` pass.
- Unauthenticated access to `/app` redirects to `/login`; Analyst opening `/admin` sees "No access".

## Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | Initial draft |
| 0.2 | 2026-11-28 | Navigation and module tables driven by the API (SRS 3.7); permission-based UI checks; React Router confirmed (ADR 0003) |
