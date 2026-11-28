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
2. Fixes were delivered as an additive migration (`FixUserIdentityAndProgressDefaults`) because `dotnet ef migrations remove` required a reachable database in this environment.

---

## Task 2 Review Fixes Addendum

### Required fixes applied

1. Added DB defaults:
   - `users.time_zone_id` default `'America/Sao_Paulo'`
   - `user_progress.total_xp` default `0`
   - `user_progress.level` default `1`
   - `user_progress.current_streak` default `0`
   - `user_progress.longest_streak` default `0`
2. Enforced DB lowercase identity invariants:
   - `ck_users_email_lowercase`: `"email" = lower("email")`
   - `ck_users_username_lowercase`: `"username" = lower("username")`
   - kept unique indexes on email/username
3. Resolved username contract mismatch:
   - domain now rejects `-` and enforces length `3..30` in `User.ValidateUsernameFormat`
   - added focused test `CreateUser_RejectsUsernameWithHyphen`
4. Removed `user_progress.created_at` from domain, EF mapping, and persisted schema model.
5. Updated mapping tests to assert defaults, lowercase checks, and absence of `CreatedAt` in progress mapping.

### Files changed for review fixes

- `src/Questify.Domain/Entities/User.cs`
- `src/Questify.Domain/Entities/UserProgress.cs`
- `src/Questify.Infrastructure/Configurations/UserConfiguration.cs`
- `src/Questify.Infrastructure/Configurations/UserProgressConfiguration.cs`
- `src/Questify.Infrastructure/Data/Migrations/20261128124707_FixUserIdentityAndProgressDefaults.cs`
- `src/Questify.Infrastructure/Data/Migrations/20261128124707_FixUserIdentityAndProgressDefaults.Designer.cs`
- `src/Questify.Infrastructure/Data/Migrations/QuestifyDbContextModelSnapshot.cs`
- `tests/Questify.UnitTests/Domain/UserTests.cs`
- `tests/Questify.UnitTests/Domain/UserProgressTests.cs`
- `tests/Questify.UnitTests/Infrastructure/UserMappingTests.cs`

### Exact commands and outputs

RED (before fixes):
```powershell
dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~UserMapping
```
Output: failed (`Assert.Equal` expected timezone default `'America/Sao_Paulo'`, actual null).

```powershell
dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~RejectsUsernameWithHyphen
```
Output: failed (`Assert.Throws` no exception thrown).

Migration generation for fixes:
```powershell
dotnet ef migrations add FixUserIdentityAndProgressDefaults --project src\Questify.Infrastructure --startup-project src\Questify.API --configuration Release --output-dir Data\Migrations --namespace Questify.Infrastructure.Data.Migrations
```
Output: `Done.`

Migration script inspection:
```powershell
dotnet ef migrations script --idempotent --project src\Questify.Infrastructure --startup-project src\Questify.API --configuration Release
```
Output includes:
- `ALTER TABLE user_progress DROP COLUMN created_at;`
- `ALTER TABLE users ALTER COLUMN time_zone_id SET DEFAULT 'America/Sao_Paulo';`
- defaults for `total_xp`, `level`, `current_streak`, `longest_streak`
- `ADD CONSTRAINT ck_users_email_lowercase ...`
- `ADD CONSTRAINT ck_users_username_lowercase ...`

Focused verification:
```powershell
dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~UserMapping
```
Output summary: `Failed: 0, Passed: 1, Total: 1`

Full unit verification:
```powershell
dotnet test tests\Questify.UnitTests --configuration Release
```
Output summary: `Failed: 0, Passed: 59, Total: 59`

### Self-review (review fixes)

- [x] DB defaults now match documented model
- [x] DB-level lowercase identity invariants enforced for email and username
- [x] Domain and DB username contracts aligned to `^[a-z0-9_.]{3,30}$` (hyphen rejected)
- [x] `user_progress.created_at` removed from model and migration path
- [x] Focused mapping and full unit tests rerun and passing
