# Phase 7 Task 1 — Activity scope and persistence

## Implementation

- Extended `ActivityIdentity` with nullable `OwnerUserId` and optional `GroupId`.
- Added `ActivityDraft.ForPersonal` and `ActivityDraft.ForGroup`, plus nullable scope properties.
- Updated `Activity` to persist nullable personal ownership and group ownership, while validating:
  - exactly one of owner and group is present;
  - owner and creator match for personal activities;
  - creator, owner, and group IDs are non-empty.
- Updated EF mapping to make `owner_user_id` nullable, map the CLR `GroupId`, preserve the XOR check and group/status index, and add the restricted `Group` foreign key.
- Generated migration `20261204223540_AddGroupActivityScope`, which only alters owner nullability and adds the missing group foreign key. Existing `group_id`, XOR constraint, indexes, user foreign keys, and personal rows are preserved.
- Added focused domain and mapping coverage. Updated the existing architecture quality rule allow-list for the new four-argument domain factory.

## Files changed

- `src/Questify.Domain/Entities/Activity.cs`
- `src/Questify.Domain/ValueObjects/ActivityDraft.cs`
- `src/Questify.Infrastructure/Configurations/ActivityConfiguration.cs`
- `src/Questify.Infrastructure/Data/Migrations/20261204223540_AddGroupActivityScope.cs`
- `src/Questify.Infrastructure/Data/Migrations/20261204223540_AddGroupActivityScope.Designer.cs`
- `src/Questify.Infrastructure/Data/Migrations/QuestifyDbContextModelSnapshot.cs`
- `tests/Questify.UnitTests/Domain/ActivityTests.cs`
- `tests/Questify.UnitTests/Infrastructure/GroupMappingTests.cs`
- `tests/Questify.UnitTests/Architecture/QualityRulesTests.cs`

## RED/GREEN evidence

The first focused test command was blocked during restore by unavailable private-feed vulnerability metadata (`NU1900`). Restore was then completed with unavailable sources ignored. The first post-implementation mapping run exposed the stale shadow-property index configuration; changing the index to the CLR `GroupId` property made the focused suite pass. The final focused and full unit runs are green.

## Tests

- `dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore --filter "FullyQualifiedName~ActivityTests|FullyQualifiedName~GroupMappingTests"` — 25 passed.
- `dotnet build .\src\Questify.Infrastructure\Questify.Infrastructure.csproj --no-restore` — succeeded, 0 warnings, 0 errors.
- `dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore` — 579 passed.
- `git diff --check` — clean for the implementation changes.

## Self-review

- Personal construction remains unchanged in behavior and still uses the owner/creator identity.
- Group activities have no personal owner and retain their creating user separately.
- Database migration is additive/reconciliatory rather than recreating the historical group column or check constraint.
- Existing modified `.superpowers/sdd` reports and untracked `src/Questify.API/Properties/launchSettings.json` were not staged.

## Concerns

- The migration has been generated and validated but was not applied to a live PostgreSQL database.
- EF design-time startup reports the pre-existing missing 32-byte `Jwt:Secret`, then correctly falls back to the design-time model.
- Test restore requires either access to the private NuGet feed or the offline/ignore-failed-sources workaround used here.

## Review finding fix

### Files changed

- `src/Questify.Application/UseCases/Activities/UpdateActivityUseCase.cs`
- `tests/Questify.UnitTests/Application/UpdateActivityUseCaseTests.cs`
- `.superpowers/sdd/task-1-phase7-report.md`

### Tests and commands

- `dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore --filter "FullyQualifiedName~UpdateGroupActivity_PreservesGroupScope"` — initially failed with `O proprietário ou grupo é obrigatório`, reproducing the dropped group scope.
- `dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore --filter "FullyQualifiedName~UpdateActivityUseCaseTests|FullyQualifiedName~ActivityTests"` — 25 passed.
- `dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore` — 580 passed.

### Self-review

- `BuildDraft` now copies `activity.GroupId` into the update identity, preserving group scope for both update branches.
- The regression test exercises a group activity through the shared recurrence-only update path and verifies that the group remains attached while personal ownership stays null.
- Only the targeted use case, its focused test suite, and this report were changed; unrelated pre-existing modifications remain unstaged.
