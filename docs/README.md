# Documentation

| Folder / file | Contents |
|---|---|
| `requirements/SRS.md` | What the product must do (functional and non-functional requirements, `FR-*` / `NFR-*`) |
| `requirements/TEMPLATE-REVIEW.md` | Feature inventory of the Threat360 dashboard and Solvosky C-Panel templates, and the decisions taken from them |
| `security/SECURITY-REQUIREMENTS.md` | Security principles, threat model and controls (`SEC-*`), security Definition of Done |
| `plan/DEVELOPMENT-PLAN.md` | Phases, tasks, exit criteria, estimates, workflow, testing strategy, risks |
| `foundation/` | How the platform is built (structure, config, logging, errors, API, validation, security headers, rate limiting, health, Docker, database, caching, paging, frontend) |
| `adr/` | Architecture Decision Records |
| `platform-settings.md` | CPanel → Platform settings: what each tab must do, and how to build its backend later |
| `setup.md` | Local setup: Docker, secrets, build, test, run |

Order of authority when documents disagree: **Security requirements → SRS → Foundation → Plan**. Fix the conflict in the documents (with a Change History entry) before writing code.
