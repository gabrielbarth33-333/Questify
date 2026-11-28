# Task 2 Report — Questify Phase 1

Date/time: 2026-11-28  
Checkout: `master` (no worktree used)

## Requirements source

Read first: `C:\Users\gabriel\source\repos\26E4_3\.superpowers\sdd\task-2-brief.md`

Task implemented using Task 1 artifacts from commit `77cc20b`:
- `User`, `UserProgress`
- Domain `IUserRepository`

---

## TDD log (focused mapping tests first)

### RED — test written before implementation
Created:
- `tests/Questify.UnitTests/Infrastructure/UserMappingTests.cs`

Initial command:
```powershell
dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~UserMapping
```

First run failed with nullable compile errors in new test (fixed in test only).  
Second run failed as expected due missing mapping registration:
- `Assert.NotNull() Failure: Value is null`

### GREEN — minimal implementation and rerun
After implementing mappings/context/repository/DI:
```powershell
dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~UserMapping
```
Result: `Passed` (1/1).

---

## Implementation changes

### Added
- `src/Questify.Infrastructure/Configurations/UserConfiguration.cs`
- `src/Questify.Infrastructure/Configurations/UserProgressConfiguration.cs`
- `src/Questify.Infrastructure/Repositories/UserRepository.cs`
- `src/Questify.Infrastructure/Data/QuestifyDbContextFactory.cs`
- `src/Questify.Infrastructure/Data/Migrations/20261128123810_CreateUsersAndProgress.cs`
- `src/Questify.Infrastructure/Data/Migrations/20261128123810_CreateUsersAndProgress.Designer.cs`
- `src/Questify.Infrastructure/Data/Migrations/QuestifyDbContextModelSnapshot.cs`
- `tests/Questify.UnitTests/Infrastructure/UserMappingTests.cs`

### Modified
- `src/Questify.Infrastructure/Data/QuestifyDbContext.cs`
  - Added `DbSet<User> Users`
  - Added `DbSet<UserProgress> UserProgresses`
  - Added `OnModelCreating` + `ApplyConfigurationsFromAssembly`
- `src/Questify.Infrastructure/DependencyInjection.cs`
  - Registered `IUserRepository` as `UserRepository`
- `src/Questify.API/Questify.API.csproj`
  - Added `Microsoft.EntityFrameworkCore.Design` (tooling requirement for `dotnet ef` with API startup project)

### Mapping/repository behavior delivered
- `users`/`user_progress` tables in snake_case
- UUID keys, timestamps, one-to-one FK `user_progress.user_id -> users.id`
- Unique indexes for email/username
- Progress check constraints
- Case-insensitive repository lookups through normalized (trim + lowercase) identity matching

---

## Migration generation + inspection

### Commands run
```powershell
dotnet ef migrations add CreateUsersAndProgress --project src\Questify.Infrastructure --startup-project src\Questify.API --configuration Release
```
Initial failures encountered:
- missing EF Design package in startup project
- host startup validation (`Jwt:Secret`) while tooling attempted host-based creation

Resolution:
- add EF design package to API project
- add design-time factory (`QuestifyDbContextFactory`)

Final generation command (required folder/namespace):
```powershell
dotnet ef migrations add CreateUsersAndProgress --project src\Questify.Infrastructure --startup-project src\Questify.API --configuration Release --output-dir Data\Migrations --namespace Questify.Infrastructure.Data.Migrations
```
Result: `Done`.

Script inspection command:
```powershell
dotnet ef migrations script --idempotent --project src\Questify.Infrastructure --startup-project src\Questify.API --configuration Release
```

Inspection result:
- Creates only `users` and `user_progress`
- Includes PK/FK, check constraints, unique indexes
- No secret/default password values

---

## Test verification evidence

Focused:
```powershell
dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~UserMapping
```
Output summary: `Failed: 0, Passed: 1, Total: 1`

Full unit tests:
```powershell
dotnet test tests\Questify.UnitTests --configuration Release
```
Output summary: `Failed: 0, Passed: 58, Total: 58`

---

## Self-review

- [x] Requirements file read before implementation
- [x] TDD red/green performed for mapping tests
- [x] DbContext mappings/repository/DI implemented
- [x] Migration + snapshot created and inspected
- [x] Focused and full unit tests executed successfully
- [x] Did not modify unrelated `src\Questify.API\Properties\`

## Concerns

1. `dotnet ef` still prints host warning (`Jwt:Secret must be configured...`) before using the design-time factory; command still succeeds.
2. DB username regex follows `02_MODELO_DE_DADOS.md` (`^[a-z0-9_.]{3,30}$`), while current domain validation accepts `-`. This contract mismatch may require a follow-up alignment decision.
