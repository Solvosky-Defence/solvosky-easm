# ADR 0003: React Router for frontend routing

Date: 2026-11-28
Status: Accepted

## Context
SRS v0.3 listed TanStack Router, while foundation document 15 and PROJECT_STATUS listed React Router. One choice is needed before the frontend foundation is built.

## Decision
Use **React Router** (data/library mode, lazy routes) together with **TanStack Query** for server state.

## Reason
- Widely used and documented; easy to hire for and to find answers.
- Works well with routes generated from the API-driven module registry (ADR 0002): routes are defined by route key, and the registry decides what is shown.
- TanStack Query already covers data fetching and caching, so TanStack Router's loader/search-param features are not essential.

## Consequences
- URL search params for tables (page, sort, filters) are handled with a small typed helper on top of React Router's `useSearchParams` and Zod.
- SRS §9 and foundation 15 updated to match.
