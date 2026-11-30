# 13 – Caching

## Goal
Faster responses and lower database load for data that is read often and changes rarely – **without ever serving one organisation's data to another** or showing stale security data.

## Technology
**HybridCache** (`Microsoft.Extensions.Caching.Hybrid`):
- L1: in-process memory (very fast, per instance)
- L2: **Redis** (shared by Api and Worker)
- Built-in stampede protection (one database call when many requests miss at once) and **tags** for group invalidation.

## Pattern
Cache-aside through one wrapper interface `IAppCache` (Application layer), implemented in Infrastructure:
```
GetOrCreateAsync(key, factory, options, tags)  → read cache, else run factory (DB query), store, return
RemoveAsync(key) / RemoveByTagAsync(tag)
```

## Key format (mandatory)
`easm:{env}:{scope}:{area}:{name}[:{params}]`
| Scope | Format | Example |
|---|---|---|
| Organisation data | `org:{organizationId}` | `easm:dev:org:0193…:dashboard:summary` |
| Platform data (Super Admin) | `platform` | `easm:dev:platform:admin:overview` |
| Reference data | `ref` | `easm:dev:ref:modules:registry` |
- Organisation-scoped data **must** include the organisation ID – enforced by the wrapper (it builds the key from the current organisation; handlers do not build raw keys).
- Parameters are normalised (sorted, lowercase) so equal queries share one key.

## Tags
`org:{id}` (everything of one organisation), `org:{id}:findings`, `org:{id}:assets`, `org:{id}:module:{moduleId}`, `platform:organizations`, `platform:overview`.

## What we cache (initial)
| Data | TTL (L2 / L1) | Invalidated when |
|---|---|---|
| Module registry & plan definitions | 1 h / 5 min | Plan or module settings change |
| CPanel reference checks: active identifier types (`ref:identifier-types`), subscribable module codes (`ref:modules`) – `AdminReferenceCache` | 1 h / 5 min | Identifier type or module catalogue change (tag removal); after a catalogue migration clear Redis or wait for expiry |
| Organisation enabled modules | 10 min / 1 min | Super Admin changes modules/subscription |
| Dashboard summary & module risk scores | 5 min / 30 s | Scan completes, finding status changes |
| List total counts (large tables) | 1 min / 15 s | Writes to that table |
| Super Admin overview KPIs | 2 min / 30 s | Organisation/identifier/scan changes |

## What we do NOT cache
- Live scan progress (SignalR instead), notifications, audit log pages, authorization decisions that must be current (user suspended), any secret or token, revealed sensitive values ("Click to reveal").

## Invalidation
- Write handlers call `RemoveByTagAsync` after a successful commit.
- The Worker invalidates `org:{id}:findings` / `org:{id}:assets` / dashboard tags when a scan finishes.
- L1 is short-lived so other API instances converge quickly (no cross-instance L1 messaging initially).

## Failure behaviour
Redis down → app keeps working from L1/database, logs a Warning, `/health/ready` reports **Degraded**.

## Acceptance criteria
- Second request for the dashboard summary does not hit the database (verified in logs/tests).
- Changing a finding status updates the dashboard immediately (cache invalidated).
- A test proves cache keys for two organisations never collide.

## Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | Initial draft |
