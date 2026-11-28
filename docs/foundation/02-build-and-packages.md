# 02 – Build & Packages

## Goal
The same build on every machine and in CI: same SDK, same package versions, same compiler settings.

## SDK pinning
`global.json` (repo root) pins **.NET SDK 10.0.404** with `rollForward: latestFeature` (allows newer 10.0.x patch/feature bands, never .NET 11).

## Central Package Management (CPM)
- File: `backend/Directory.Packages.props` with `<ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>`.
- All versions live there as `<PackageVersion Include="…" Version="…" />`.
- Project files use `<PackageReference Include="…" />` **without** `Version`.
- Upgrading a package = one line change, reviewed in a PR.

## Planned packages (versions pinned at implementation time: latest stable compatible with .NET 10)
| Package | Used by | Purpose |
|---|---|---|
| Microsoft.AspNetCore.OpenApi | Api | OpenAPI document |
| Swashbuckle.AspNetCore.SwaggerUI | Api | Swagger UI for API testing (Development only) – ADR 0004 |
| Asp.Versioning.Mvc + Asp.Versioning.Mvc.ApiExplorer | Api | API versioning |
| Serilog.AspNetCore, Serilog.Sinks.File, Serilog.Formatting.Compact | Api, Worker | Logging |
| FluentValidation, FluentValidation.DependencyInjectionExtensions | Application | Validation |
| Npgsql.EntityFrameworkCore.PostgreSQL | Infrastructure | EF Core provider |
| (none – built-in convention `SnakeCaseNaming`) | Infrastructure | snake_case names without a third-party package |
| Microsoft.EntityFrameworkCore.Design | Api (startup project) | Migrations tooling |
| Microsoft.Extensions.Caching.Hybrid | Infrastructure | HybridCache |
| Microsoft.Extensions.Caching.StackExchangeRedis | Infrastructure | Redis L2 cache |
| AspNetCore.HealthChecks.NpgSql, AspNetCore.HealthChecks.Redis | Api | Health checks |
| Hangfire.AspNetCore, Hangfire.PostgreSql | Worker (Phase E) | Background jobs |
| xunit, Microsoft.NET.Test.Sdk, coverlet.collector | Tests | Testing |
| FluentAssertions alternative: **Shouldly** | Tests | Readable assertions (free licence) |
| Microsoft.AspNetCore.Mvc.Testing, Testcontainers.PostgreSql | IntegrationTests | API + real database tests |

> Licence check: every new package must have a licence that allows commercial use. Record unusual licences in an ADR.

## Shared build settings – `backend/Directory.Build.props`
| Setting | Value | Why |
|---|---|---|
| `Nullable` | enable | Catch null bugs at compile time |
| `ImplicitUsings` | enable | Less boilerplate |
| `TreatWarningsAsErrors` | true in Release | Clean builds in CI |
| `AnalysisLevel` | latest (default severities); raise to latest-recommended once the build is clean (Phase K) | Built-in code analyzers |
| `Company` / `Product` | SolvoSky / SolvoSky EASM | Assembly metadata |

## Local .NET tools
`backend/.config/dotnet-tools.json` (tool manifest) pins **dotnet-ef 10.x** for this repo. Restore with `dotnet tool restore`; run with `dotnet ef …`. This avoids the global dotnet-ef 11 mismatch.

## Code style
- `.editorconfig` at repo root (already present) is the single source of formatting rules.
- `dotnet format --verify-no-changes` runs in CI.

## Acceptance criteria
- No `Version="…"` attributes in any `.csproj`.
- `dotnet build -c Release` has zero warnings.
- `dotnet tool restore` then `dotnet ef --version` prints 10.x.

## Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | Initial draft |
| 0.2 | 2026-11-28 | Implemented in Phase A; AnalysisLevel starts at `latest`, NuGet audit (high) added |
