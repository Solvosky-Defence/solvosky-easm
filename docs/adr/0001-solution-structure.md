# ADR 0001: Modular monolith with layered solution

Date: 2026-11-28
Status: Accepted

## Decision
- One .NET 10 solution (backend/SolvoSky.Easm.slnx) with Domain, Application, Infrastructure, Api and Worker projects.
- Dependencies point inward: Api/Worker -> Infrastructure -> Application -> Domain.
- Api uses controllers. Long-running scans run in the separate Worker process, never in API requests.
- Business modules will be organized as folders/namespaces inside these projects (modular monolith).

## Reason
Clear separation without the operational cost of microservices. The Worker can later be scaled or moved to other machines independently.
