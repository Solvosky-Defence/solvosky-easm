# Local Setup

How to run and test SolvoSky EASM on a developer machine (Windows + PowerShell 7). Rules behind these steps:
`docs/foundation/02` (build), `03` (secrets), `11` (Docker).

## 1. Prerequisites
| Tool | Version | Check |
|---|---|---|
| .NET SDK | 10.0.404+ (pinned in `global.json`) | `dotnet --version` |
| Node.js | 26 LTS (`.nvmrc`) | `node --version` |
| Docker Desktop (WSL 2) | current | `docker version` |
| Git | current | `git --version` |

## Quick start (recommended)
```powershell
cd D:\Development\Solvosky-EASM
pwsh ./scripts/setup-local-env.ps1          # creates .env + user-secrets with random passwords (never printed)
cd infrastructure; docker compose down -v; docker compose up -d; cd ..
pwsh ./scripts/db-update.ps1                 # creates/updates the tables as easm_owner
```
Sections 2–3a below explain what these scripts do and how to do it by hand.

## 2. Start PostgreSQL and Redis
```powershell
cd D:\Development\Solvosky-EASM\infrastructure
copy .env.example .env        # first time only
notepad .env                  # replace every change-me (see below)
docker compose up -d
docker compose ps             # postgres and redis must show "healthy"
```
Make each password with PowerShell 7 (letters and digits only, safe in connection strings):
```powershell
[Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
```
| `.env` value | Used by |
|---|---|
| `POSTGRES_PASSWORD` | superuser `postgres` – administration only |
| `EASM_OWNER_PASSWORD` | role `easm_owner` – runs migrations only |
| `EASM_APP_PASSWORD` | role `easm_app` – API and Worker at runtime (data access only) |
| `REDIS_PASSWORD` | Redis |

The roles are created only when the database volume is **new**. After changing passwords or the init script, reset the local database (deletes local data):
```powershell
docker compose down -v
docker compose up -d
```

## 3. Set local secrets (never in appsettings or git)
The API and Worker connect as **easm_app**:
```powershell
cd D:\Development\Solvosky-EASM\backend\src\SolvoSky.Easm.Api
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=15432;Database=solvosky_easm;Username=easm_app;Password=<EASM_APP_PASSWORD>"
dotnet user-secrets set "ConnectionStrings:Redis" "localhost:6379,password=<REDIS_PASSWORD>"

cd ..\SolvoSky.Easm.Worker
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=15432;Database=solvosky_easm;Username=easm_app;Password=<EASM_APP_PASSWORD>"
dotnet user-secrets set "ConnectionStrings:Redis" "localhost:6379,password=<REDIS_PASSWORD>"
```
Optional – RepuTrac sources (Worker only; free accounts at abuseipdb.com, Spamhaus "Free Data Query Service" and
auth.abuse.ch). Without them only the free DNS blocklists, the Feodo Tracker list and the phishunt.io list are checked:
```powershell
cd D:\Development\Solvosky-EASM\backend\src\SolvoSky.Easm.Worker
dotnet user-secrets set "Scanning:AbuseIpDbKey" "<ABUSEIPDB_KEY>"
dotnet user-secrets set "Scanning:SpamhausDqsKey" "<SPAMHAUS_DQS_KEY>"
dotnet user-secrets set "Scanning:AbuseChAuthKey" "<ABUSECH_AUTH_KEY>"
```
Optional – VulnIntel (Worker only; free key from nvd.nist.gov/developers/request-an-api-key). The results are the same
without it, only the first scan of a day takes a few minutes longer:
```powershell
cd D:\Development\Solvosky-EASM\backend\src\SolvoSky.Easm.Worker
dotnet user-secrets set "Scanning:NvdApiKey" "<NVD_KEY>"
```
The API **refuses to start** without `ConnectionStrings:Postgres` – this is intentional (settings are validated at startup).

## 3a. Create / update the database tables (migrations)
Migrations run as **easm_owner** – never as the app user:
```powershell
cd D:\Development\Solvosky-EASM\backend
dotnet tool restore
dotnet ef database update --project src\SolvoSky.Easm.Infrastructure --startup-project src\SolvoSky.Easm.Api --connection "Host=localhost;Port=15432;Database=solvosky_easm;Username=easm_owner;Password=<EASM_OWNER_PASSWORD>"
```
When you change an entity, create a new migration first (then review the generated files):
```powershell
dotnet ef migrations add <Name> --project src\SolvoSky.Easm.Infrastructure --startup-project src\SolvoSky.Easm.Api --output-dir Persistence/Migrations
```

## 4. Build and test the backend
```powershell
cd D:\Development\Solvosky-EASM\backend
dotnet tool restore            # installs the repo-pinned dotnet-ef
dotnet restore
dotnet build -c Release        # must have 0 warnings (warnings are errors in Release)
dotnet test                    # Docker must be running (database tests use a throw-away PostgreSQL container)
dotnet format                  # fix formatting before committing (CI checks it)
```

## 5. Run the API
```powershell
cd D:\Development\Solvosky-EASM\backend
dotnet run --project src\SolvoSky.Easm.Api --launch-profile https
```
| URL | What |
|---|---|
| https://localhost:7289/health/live | Liveness |
| https://localhost:7289/health/ready | Readiness – detailed JSON in Development |
| https://localhost:7289/api/v1/system/info | Public API info |
| https://localhost:7289/swagger | Swagger UI – test the API (Development only) |

`AllowedHosts` is `localhost` – use `localhost`, not `127.0.0.1`.

## 6. Run the frontend
```powershell
cd D:\Development\Solvosky-EASM\frontend
npm ci
npm run dev                    # http://localhost:5173
```

## 7. Before every pull request
`dotnet format`, `dotnet build -c Release`, `dotnet test`, `npm run lint`, `npm run format:check`, `npm run build` – the same checks CI runs (`.github/workflows/ci.yml`), plus the security checklist in the PR template.

## Low-memory laptop (~6 GB)
Keep only PostgreSQL and Redis running in Docker (`docker compose stop pgadmin` / don't start the `tools` profile), close Visual Studio when using VS Code, and stop containers with `docker compose stop` when not needed.

## Two-step verification (Google Authenticator) in Development

`backend/src/SolvoSky.Easm.Api/appsettings.Development.json` sets `Auth:RequireMfa` to `false`, so local sign-in is
email + password only (repeated testing without a phone). The API logs a warning at start-up while it is off, and
**refuses to start** with `false` in any environment other than Development (production always requires it).

To test the authenticator flow locally, set `"RequireMfa": true` and restart the API. Accounts that were activated
while it was off are asked to set up the authenticator at their next sign-in (QR code → 6-digit code → recovery codes).
