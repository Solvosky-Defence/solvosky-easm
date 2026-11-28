# 07 – Validation

## Goal
Reject bad input early with clear, field-level messages, in one consistent way.

## Layers of validation
| Layer | What | Example |
|---|---|---|
| Frontend (Zod) | Instant user feedback | Email format, required fields |
| API – request validation (FluentValidation) | **The real gate** – never trust the frontend | Domain syntax, max lengths, allowed enum values |
| Application – business rules | Needs data/state | Plan limit, duplicate domain, PoA approved |
| Database – constraints | Last safety net | NOT NULL, UNIQUE, FK, CHECK |

## FluentValidation
- One validator per command/query: `CreateOrganizationCommandValidator : AbstractValidator<CreateOrganizationCommand>`, in the same folder as the command.
- Registered automatically with `AddValidatorsFromAssembly(...)`.
- Executed by a shared **validation filter** in the Api before the handler runs (no deprecated auto-validation package).
- Failure → `ValidationException` → **400** Problem Details with `errors` (see 05).

## Common rules (shared extension methods)
| Rule | Applies to |
|---|---|
| `ValidDomain()` – lowercase, IDN converted to punycode, no scheme/path, max 253 chars | Domains, root domain |
| `ValidIpOrCidr()` | IP identifiers |
| `ValidEmail()` | Users, Email IDs |
| `SafeText(max)` – trims, rejects control characters | Names, comments |
| Paging: `page ≥ 1`, `1 ≤ pageSize ≤ 100`, `sort` in allow-list | All list queries |

## Rules
- Validate **shape** in validators; validate **state** (needs database) in handlers via `BusinessRuleException` / `ConflictException`.
- Messages are user-friendly and do not echo dangerous input back.
- Unicode is allowed in names (e.g. Hindi organisation names).
- Unknown JSON properties are ignored; missing required ones fail validation.

## Acceptance criteria
- Posting an invalid domain returns 400 with `errors.domain`.
- Validators have unit tests for valid and invalid cases.

## Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | Initial draft |
