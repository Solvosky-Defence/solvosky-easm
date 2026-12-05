# Testing

Every feature ships with tests at the lowest level that can prove it, plus an end-to-end check through the real API
where security or data integrity is involved. CI (`.github/workflows/ci.yml`) runs everything below on each push and PR.

## Run everything (before every commit)

```powershell
# Backend (from backend\)
dotnet format --verify-no-changes
dotnet build -c Release          # warnings are errors in Release
dotnet test                      # unit + integration (integration needs Docker Desktop running)

# Frontend (from frontend\)
npm run lint
npm run format:check
npm run build
npm test
```

Fast loops while working:

| Goal | Command |
| --- | --- |
| Backend unit tests only (no Docker, seconds) | `dotnet test tests\SolvoSky.Easm.UnitTests` |
| One test class | `dotnet test --filter "FullyQualifiedName~AdminHandlerTests"` |
| Integration tests only | `dotnet test tests\SolvoSky.Easm.IntegrationTests` |
| Frontend in watch mode | `npm run test:watch` |
| One frontend file | `npx vitest run src/features/admin/format.test.ts` |

## Test layers

| Layer | Project / location | What it proves | Speed |
| --- | --- | --- | --- |
| Domain | `UnitTests/<Area>/*DomainTests.cs` | Entity rules: subscription terms, allowances never below usage, renewals, status changes | ms |
| Validators | `UnitTests/Admin/AdminValidatorTests.cs` | Every request validator: lengths, enums, safe text, http(s)-only URLs, bulk limits, no Super Admin role | ms |
| Handlers | `UnitTests/Admin/AdminHandlerTests.cs` | Business rules of each use case against an in-memory `IAdminStore` (conflicts, seats, scanning, invitations, audit) | ms |
| API + database | `IntegrationTests/*Tests.cs` | Real HTTP pipeline + PostgreSQL in Testcontainers: authorization policies, Problem Details, migrations, triggers, soft delete | seconds |
| Frontend units | `src/**/*.test.ts` | Pure helpers: date terms, identifier checks, CSV injection guard, error messages, table state | ms |
| Frontend components | `src/**/*.test.tsx` | Rendering and behaviour with Testing Library (jsdom): tables, dialogs, route guards | ms |

## Conventions

- **Name tests after the rule**, e.g. `CreateUser_ChecksEmailUniquenessAndSeats`, so a failure reads as the broken requirement.
- **Assert the error code** (`ex.Code.ShouldBe("seat_allowance_reached")`), not only the exception type. The frontend and API clients rely on codes.
- **Every new endpoint** needs an integration test for: no token → 401, wrong role or audience → 403, invalid body → 400, success.
- **Every tenant-scoped endpoint** joins the isolation suite in `WorkspaceApiTests`: a user of organisation A must get 404 for B's IDs, never see B's rows in lists or search, and an `X-Organization-Id` header must change nothing. Use `TestAccounts` to create organisations and users.
- **Every new validator or handler** gets unit tests for the happy path and each rule that can reject.
- **Security cases are mandatory**: authorization, tenant isolation, input that looks like HTML/script, secrets never in responses, logs or audit entries. Add the threat ID from `docs/security/THREAT-MODEL-*.md` to the test name or a comment when a test covers one.
- **No real secrets in tests.** Use obviously fake values (`TEST-ONLY-not-a-secret`). Temporary passwords, tokens and recovery codes are never printed or logged by tests.
- **Time is injected** (`IClock`). Use a fixed clock; never `DateTime.Now` in tests. Business dates are India dates (`IstCalendar`).
- **Frontend**: query by role and accessible name (`getByRole('button', { name: 'Next page' })`), not CSS classes. Mock only the edge (API hooks, clipboard, `<dialog>` in jsdom). Clean up with `afterEach(() => cleanup())`.
- **Integration tests use their own database container**; never point tests at the development database.

## Troubleshooting

- `Docker is either not running or misconfigured`: start Docker Desktop, then rerun the integration tests.
- Errors such as `relation "identity.data_protection_keys" does not exist` at the top of the integration log are expected. They are logged while each test host starts before its migrations run. Only `[FAIL]` lines and the test summary matter.
- `prettier --check` fails: run `npm run format`, review the diff, and commit it.
