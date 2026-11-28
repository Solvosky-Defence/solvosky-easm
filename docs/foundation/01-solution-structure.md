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
