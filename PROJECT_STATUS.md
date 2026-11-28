# Project Status

## Repository
https://github.com/Solvosky-Defence/solvosky-easm

## Current phase
Phase 4 - Repository and initial setup

## Completed
- Phase 3: Laptop software installed and verified (PowerShell 7.7, Git, .NET 10 SDK, Node 26 LTS, VS Code, Visual Studio 2026, Postman, WSL 2, Docker)
- Phase 4: GitHub repository with main + develop branches and base files
- Phase 4: Backend solution skeleton (backend/SolvoSky.Easm.slnx: Domain, Application, Infrastructure, Api, Worker, UnitTests, IntegrationTests) - see docs/adr/0001
- Phase 4: Frontend skeleton (frontend/: React 19, TypeScript 7 strict, Vite 8, Tailwind 4, oxlint, Prettier)

## In progress / skipped for now
- infrastructure/docker-compose.yml (PostgreSQL 18, Redis 8.10, pgAdmin 9.19) created but not yet verified or committed

## Pinned versions
- .NET SDK 10.0.404 (global.json, rollForward latestFeature)
- Node.js 26 LTS (.nvmrc, package.json engines)

## Decisions
- Linter: oxlint (Vite 8 template default) instead of ESLint
- API style: controllers (ADR 0001)

## Open questions
- Requirements Section 2 (users, tenancy, MVP modules, scanning approach)
- Laptop has ~6 GB usable RAM: desktop specs still needed

## Next step
- Frontend foundation: folder structure, React Router, TanStack Query, Axios API client
