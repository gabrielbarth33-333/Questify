# Task 5 Report — Review Fixes (master, no worktree)

## Scope and references checked
- Implemented fixes directly on `master`.
- Reviewed implementation against:
  - `Docs\04_API.md`
  - `Docs\02_MODELO_DE_DADOS.md`
  - `Docs\FASE_1_DESIGN.md`
- Kept unrelated user files untouched, including `src\Questify.API\Properties\`.

## TDD log by review finding

### 1) PostgreSQL integration coverage (remove EF InMemory substitution)
**RED**
- Added regression tests in `tests\Questify.IntegrationTests\AuthenticationTests.cs` to require:
  - migrated schema usage,
  - DB constraint enforcement,
  - unique-index transaction rollback behavior.
- Updated tests to require deterministic DB reset per test (`ResetDatabaseAsync` on fixture).

Command:
`dotnet test tests\Questify.IntegrationTests --configuration Release --filter FullyQualifiedName~AuthenticationTests`

Observed failure:
- `CS1061: 'QuestifyApiFactory' não contém uma definição para "ResetDatabaseAsync"` (expected RED before fixture implementation).

**GREEN**
- Replaced in-memory override with real PostgreSQL Testcontainers in `QuestifyApiFactory` (inside `HealthTests.cs`):
  - `PostgreSqlBuilder` container,
  - real connection string injection,
  - environment `IntegrationTests` so startup applies migrations,
  - deterministic `ResetDatabaseAsync()` truncation (`user_progress`, `users`),
  - container lifecycle wired through `IAsyncLifetime`.
- Added assembly test setting to disable parallel integration execution:
  - `tests\Questify.IntegrationTests\TestAssemblyConfiguration.cs`
- Updated integration test project dependencies:
  - removed `Microsoft.EntityFrameworkCore.InMemory`
  - added `Testcontainers.PostgreSql`.

### 2) AuthResponse shape must match `Docs\04_API.md`
**RED**
- Updated contract/integration tests to require:
  - top-level `accessToken`, `expiresAt`, `user`,
  - `user.timeZoneId`.

**GREEN**
- Updated DTOs and mapping:
  - `src\Questify.Application\DTOs\AuthenticationDtos.cs`
  - `src\Questify.Application\UseCases\Users\RegisterUserUseCase.cs`
- `AuthResponse` is now:
  - `accessToken`
  - `expiresAt`
  - `user` (with `timeZoneId`)
- Updated unit contract assertions:
  - `tests\Questify.UnitTests\Application\AuthenticationContractTests.cs`

### 3) Replace message parsing for duplicate conflicts with typed/stable classification
**RED**
- Existing behavior relied on exception-message parsing in `RegisterUserUseCase`.

**GREEN**
- Introduced typed conflict classification at repository boundary:
  - `UserRegistrationConflict` enum
  - `IUserRepository.ClassifyRegistrationConflict(Exception)`
  - implemented via PostgreSQL typed metadata (`PostgresException.SqlState` + `ConstraintName`) in `UserRepository`.
- Removed message parsing from `RegisterUserUseCase`.
- Preserved API conflict codes:
  - `email_already_registered`
  - `username_already_taken`

## Verification commands and exact results

### Focused registration suite
Command:
`dotnet test tests\Questify.IntegrationTests --configuration Release --filter FullyQualifiedName~AuthenticationTests`

Result:
- `Aprovado!  – Com falha: 0, Aprovado: 6, Ignorado: 0, Total: 6`

### Full unit suite
Command:
`dotnet test tests\Questify.UnitTests --configuration Release`

Result:
- `Aprovado!  – Com falha: 0, Aprovado: 78, Ignorado: 0, Total: 78`

### Full integration suite
Command:
`dotnet test tests\Questify.IntegrationTests --configuration Release`

Result:
- `Aprovado!  – Com falha: 0, Aprovado: 19, Ignorado: 0, Total: 19`

## Self-review checklist
- ✅ EF InMemory substitution removed from integration tests.
- ✅ Integration tests now use real PostgreSQL via Testcontainers and run with migrations applied.
- ✅ Tests now exercise migration state, DB check constraint, unique index, and rollback-on-failure transaction behavior.
- ✅ `AuthResponse` JSON contract aligned to `Docs\04_API.md` (`accessToken`, `expiresAt`, `user`).
- ✅ `timeZoneId` included in user projection.
- ✅ Duplicate conflict mapping now uses typed DB error classification, not message parsing.
- ✅ Required conflict codes preserved (`email_already_registered`, `username_already_taken`).
