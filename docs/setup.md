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

## 2. Start PostgreSQL and Redis
```powershell
cd D:\Development\Solvosky-EASM\infrastructure
copy .env.example .env        # first time only – then put strong random passwords in .env
docker compose up -d
docker compose ps             # postgres and redis must show "healthy"
```

## 3. Set local secrets (never in appsettings or git)
Use the passwords from `infrastructure/.env`:
```powershell
cd D:\Development\Solvosky-EASM\backend\src\SolvoSky.Easm.Api
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Database=solvosky_easm;Username=easm_app;Password=<POSTGRES_PASSWORD>"
dotnet user-secrets set "ConnectionStrings:Redis" "localhost:6379,password=<REDIS_PASSWORD>"

cd ..\SolvoSky.Easm.Worker
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Database=solvosky_easm;Username=easm_app;Password=<POSTGRES_PASSWORD>"
dotnet user-secrets set "ConnectionStrings:Redis" "localhost:6379,password=<REDIS_PASSWORD>"
```
The API **refuses to start** without `ConnectionStrings:Postgres` – this is intentional (settings are validated at startup).

## 4. Build and test the backend
```powershell
cd D:\Development\Solvosky-EASM\backend
dotnet tool restore            # installs the repo-pinned dotnet-ef
dotnet restore
dotnet build -c Release        # must have 0 warnings (warnings are errors in Release)
dotnet test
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
| https://localhost:7289/scalar | API documentation (Development only) |

Or open `src/SolvoSky.Easm.Api/SolvoSky.Easm.Api.http` in Visual Studio / VS Code and send the requests.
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
