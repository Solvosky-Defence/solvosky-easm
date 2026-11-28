# 11 – Local Infrastructure (Docker Compose)

## Goal
Identical local PostgreSQL and Redis on every developer machine, started with one command.

## Files
| File | Committed | Purpose |
|---|---|---|
| `infrastructure/docker-compose.yml` | Yes | Service definitions |
| `infrastructure/.env.example` | Yes | Variable names with placeholder values |
| `infrastructure/.env` | **No** (git-ignored) | Real local passwords |

## Services
| Service | Image | Host port (localhost only) | Data volume | Notes |
|---|---|---|---|---|
| postgres | `postgres:18` | 15432 (avoids clashes with a local PostgreSQL install) | `postgres-data` → `/var/lib/postgresql` | Health check `pg_isready` |
| redis | `redis:8.10-alpine` | 6379 | `redis-data` | Password, AOF persistence, 256 MB max, LRU eviction |
| pgadmin | `dpage/pgadmin4:9.19` | 5050 | `pgadmin-data` | Profile `tools` – starts only on demand |
Later phases add: `api`, `worker`, scanner images, a mail catcher for invitation emails (e.g. Mailpit).

## Security
- All ports bound to `127.0.0.1` – not reachable from the network.
- Strong random passwords generated into `.env`; never shared in chat or committed.
- Image tags are pinned (never `latest`).

## Commands (run in `infrastructure/`)
| Command | Effect |
|---|---|
| `docker compose up -d` | Start PostgreSQL and Redis |
| `docker compose --profile tools up -d pgadmin` | Start pgAdmin (http://localhost:5050) |
| `docker compose ps` | Status (should be `healthy`) |
| `docker compose logs -f postgres` | Follow logs |
| `docker compose stop` | Stop, keep data |
| `docker compose down -v` | ⚠ Delete containers **and all data** |

## Resource notes
Laptop has ~6 GB usable RAM: keep pgAdmin stopped when not needed; Redis is capped at 256 MB.

## Acceptance criteria
- `docker compose ps` shows postgres and redis `healthy`.
- `psql … -c "select version();"` returns PostgreSQL 18; `redis-cli ping` returns `PONG`.

## Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | Initial draft |
