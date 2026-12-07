# 03 – Configuration & Secrets

## Goal
All settings come from configuration, are validated at startup, and **no secret is ever committed**.

## Sources (later overrides earlier)
1. `appsettings.json` – safe defaults, no secrets (committed)
2. `appsettings.{Environment}.json` – per environment, no secrets (committed)
3. **User Secrets** – developer machine secrets (`dotnet user-secrets`, stored outside the repo)
4. **Environment variables** – Docker, CI and production (`Section__Key`, double underscore)
5. Production secret store (e.g. Azure Key Vault / AWS Secrets Manager) – decided with hosting (SRS 11 #10)

Environments: `Development`, `Staging`, `Production` (`ASPNETCORE_ENVIRONMENT` / `DOTNET_ENVIRONMENT`).

## Configuration sections
| Section | Keys (examples) | Secret? |
|---|---|---|
| `ConnectionStrings` | `Postgres`, `Redis` | **Yes** |
| `Cors` | `AllowedOrigins` (array) | No |
| `RateLimiting` | per-policy limits (see 09) | No |
| `Serilog` | minimum levels, sinks | No |
| `Jwt` (Phase B) | `Issuer`, `Audience`, `SigningKey`, lifetimes | `SigningKey` **yes** |
| `Email` (Phase B) | SMTP host/port/user/password, from address | password **yes** |
| `App` | `PublicBaseUrl`, `DefaultTimeZone` (`Asia/Kolkata`) | No |
| `DataProtection` | `KeyCertificate` (base64 PFX), `KeyCertificatePassword` – encrypt the key ring at rest (`scripts/new-dataprotection-cert.ps1`) | **Yes** |

## Options pattern
- Each section maps to a class in the layer that uses it, e.g. `CorsOptions`, `RateLimitingOptions`.
- Registered with `AddOptions<T>().BindConfiguration("Section").ValidateDataAnnotations().ValidateOnStart()`.
- The app **fails to start** if a required setting is missing or invalid – better than failing at the first request.

## Local development secrets
```powershell
cd backend/src/SolvoSky.Easm.Api
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=15432;Database=solvosky_easm;Username=easm_app;Password=<from infrastructure/.env>"
dotnet user-secrets set "ConnectionStrings:Redis" "localhost:6379,password=<from infrastructure/.env>"
dotnet user-secrets list
```
The Worker gets the same secrets (its own `user-secrets init`).

## Templates committed to the repo
- `infrastructure/.env.example` – Docker variables with placeholder values.
- `backend/src/SolvoSky.Easm.Api/appsettings.Development.json` – no secrets, only local URLs and log levels.
- `docs/foundation/03-…` (this file) lists every required key.

## Rules
- Never put secrets in `appsettings*.json`, code, tests, Dockerfiles, commit messages, issues or chat.
- Never log configuration values of secret keys.
- `.gitignore` blocks `.env`, `.env.*` (except `.env.example`), `appsettings.*.local.json`, `*.pfx`.
- Rotate any secret that is accidentally committed – deleting the commit is not enough.

## Acceptance criteria
- Starting the API without `ConnectionStrings:Postgres` stops with a clear validation error (once the database is added).
- `git grep -i password` finds no real values.

## Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | Initial draft |
| 0.2 | 2026-12-07 | `DataProtection` certificate for encrypting the key ring at rest |
