# 01 – Solution Structure

## Goal
A clear, layered **modular monolith** that is easy to understand, test and later split (e.g. Worker on separate machines). See ADR 0001.

## Repository layout
```
Solvosky-EASM/
├─ backend/            .NET solution (SolvoSky.Easm.slnx)
│  ├─ src/
│  │  ├─ SolvoSky.Easm.Domain/          entities, value objects, enums, domain rules – no external dependencies
│  │  ├─ SolvoSky.Easm.Application/     use cases (commands/queries), DTOs, validators, interfaces
│  │  ├─ SolvoSky.Easm.Infrastructure/  EF Core, Redis, email, scanners, external APIs (implements Application interfaces)
│  │  ├─ SolvoSky.Easm.Api/             HTTP: controllers, middleware, auth, OpenAPI
│  │  └─ SolvoSky.Easm.Worker/          background jobs: scans, schedules, report generation
│  └─ tests/
│     ├─ SolvoSky.Easm.UnitTests/
│     └─ SolvoSky.Easm.IntegrationTests/
├─ frontend/           React app (see 15)
├─ infrastructure/     docker-compose, Dockerfiles, scanner images (see 11)
└─ docs/               requirements, foundation, ADRs
```

## Dependency rule
`Api / Worker → Infrastructure → Application → Domain`. Inner layers never reference outer ones. Domain has no NuGet packages except, at most, small helpers.

## Inside each project: folders by module (feature)
```
SolvoSky.Easm.Application/
├─ Common/            shared abstractions (paging, results, interfaces like ICurrentUser, IClock)
├─ Organizations/
│  ├─ CreateOrganization/   CreateOrganizationCommand.cs, Handler.cs, Validator.cs
│  └─ GetOrganizations/     GetOrganizationsQuery.cs, Handler.cs, OrganizationListItemDto.cs
├─ Identifiers/
└─ Findings/
```
The same module names are used in Domain (`Domain/Organizations/Organization.cs`), Infrastructure (`Infrastructure/Persistence/Configurations/Organizations/…`) and Api (`Api/Controllers/OrganizationsController.cs` or `Api/Controllers/Admin/…`).

## Security modules: one folder per module, shared core (2026-12-02)
Every security module (AssetScope, SurfaceWatch …) lives in its own `Modules/<Module>/<SubModule>/` folder in each
layer. What all modules share (scan queue and runner, finding writer, DNS verification, outbound HTTP safety,
findings queries, finding detail/status/comments) stays in one core and is never copied into a module.

```
Api/Controllers/
├─ Admin/                            one file per CPanel controller (AdminOrganizationsController.cs …)
├─ FindingsController.cs             any finding by id: detail, history, status, comments; recent scans
└─ Modules/
   ├─ ModuleFindingsControllerBase.cs   list / summary / export + permissions (shared actions)
   ├─ GenericModuleFindingsController.cs fallback for modules without their own controller yet
   ├─ AssetScopeController.cs        /api/v1/modules/assetscope/{subdomain-mapper|whois-watchguard}/…
   ├─ EmailSecurityController.cs     /api/v1/modules/mailshield/{email-spoofing|mail-security|bimi-records}/…
   ├─ InfraSightController.cs        /api/v1/modules/infrasight/{tech-stack|historic-ip}/…
   └─ SurfaceWatchController.cs      /api/v1/modules/surfacewatch/{header-health|certpulse}/…

Application/
├─ Findings/                         shared finding use cases and DTOs
├─ Scanning/                         scan queue use cases, ScanModules (module/sub-module codes)
└─ Modules/<Module>/               one columns file per sub-module (AssetScope, MailShield, InfraSight)
   ├─ SubdomainMapperColumns.cs      table columns (and KPI groups) of the sub-module
   └─ …

Infrastructure/
├─ Scanning/                         shared engine: ScanQueue, ScanJobRunner, AutoScanScheduler, FindingWriter,
│                                    ScanRunContext (IModuleScanner, RuleResult), Dns/, Http/, OutboundSafety, Pacer
└─ Modules/AssetScope/
   ├─ AssetScopeModule.cs            AddAssetScopeModule(): the module's DI registrations (Worker only)
   ├─ SubdomainMapper/               SubdomainMapperScanner, SubdomainRules, Discovery/ (crt.sh, Cert Spotter …)
   └─ WhoisWatchGuard/               WhoisWatchGuardScanner, WhoisRules, Lookup/ (RDAP, port 43)

tests/SolvoSky.Easm.UnitTests/Modules/AssetScope/   rules and source parser tests of the module
```

### Adding a module (checklist)
1. Codes in `Application/Scanning/ScanModules` (module, sub-modules, Alert ID prefix, identifier types).
2. `Infrastructure/Modules/<Module>/<SubModule>/<SubModule>Scanner.cs` implementing `IModuleScanner`, its
   `<SubModule>Rules.cs`, and `<Module>Module.cs` with `Add<Module>Module()`; add one line to `AddScanEngine`.
3. `Application/Modules/<Module>/<SubModule>Columns.cs` and one `case` in `FindingColumns.Data`.
4. One controller per module: `Api/Controllers/Modules/<Module>Controller.cs` deriving from
   `ModuleFindingsControllerBase`, route `modules/<module>/{subModuleCode}` restricted to the module's own
   sub-modules by a route constraint, `[Tags("<Module>")]`. URLs stay the same for the frontend.
5. Tests in `tests/…/Modules/<Module>/`. Security is inherited (token organisation, permission attributes,
   subscription check, rate limits, outbound safety) – a module must not bypass the shared core.

## Modules (initial list)
Platform: `Organizations`, `Subscriptions`, `Users` (identity), `Identifiers`, `Scans`, `Audit`, `Notifications`, `Takedowns`, `Reports`.
Security modules: `AssetScope`, `SurfaceWatch`, `MailShield`, `InfraSight`, `VulnIntel`, `RepuTrac`, `BrandGuard`, `ThreatIntelligence`, `SupplyChain` (placeholder), shared `Findings`.

## Use-case style
- One class per use case (command or query) + one handler. No generic "service" classes with 30 methods.
- No mediator library at the start: handlers are registered in DI and called from controllers. (Re-evaluate if needed; record as ADR.)
- Controllers are thin: bind input → call handler → return result.

## Naming conventions
| Item | Convention | Example |
|---|---|---|
| Namespaces | Match folders | `SolvoSky.Easm.Application.Organizations.CreateOrganization` |
| Classes, methods, properties | PascalCase | `OrganizationId` |
| Private fields | `_camelCase` | `_dbContext` |
| Async methods | `Async` suffix, take `CancellationToken` | `GetAsync(id, ct)` |
| Interfaces | `I` prefix | `ICurrentUser` |
| DTOs | `…Dto`, `…Request`, `…Response` | `OrganizationDto` |
| Tests | `Method_State_Expected` | `Create_WithDuplicateDomain_ReturnsConflict` |

## Acceptance criteria
- `dotnet build` and `dotnet test` succeed from `backend/`.
- No project references point outward (checked in code review; architecture tests later).

## Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | Initial draft |
| 0.2 | 2026-12-02 | Security modules in `Modules/<Module>/` folders with a shared core; one file per controller |
