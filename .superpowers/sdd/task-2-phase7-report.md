# Phase 7 Task 2 Report

## Implementation

Implemented the scope-aware activity repository and group access slice without adding Tasks 3–8:

- Extended `IActivityRepository` with visible group listing, member/leader activity lookup, and group locking contracts.
- Implemented the group activity queries in `ActivityRepository` with `GroupId`, active-status, membership/leader visibility predicates, and no-tracking reads.
- Added `IGroupActivityQueries` and reusable group activity query/response records.
- Updated `ActivityUseCaseSupport.Map` to emit `Scope = "Personal"` or `"Group"` and preserve `GroupId`.
- Added `GroupActivityAccessService`, which resolves active group membership, returns `not_found` for missing/archived/non-members, and returns `forbidden` only for confirmed members lacking leader permission.
- Added `MaxActiveActivitiesPerGroup` (default 50) and validation to `GroupLimitsOptions` for the next task’s approved contract.
- Registered the access service in application DI.
- Added focused access tests and preserved existing repository test doubles/personal activity behavior.

## TDD evidence

The focused access test was written before the production service. The first execution was blocked by the repository’s unreachable private NuGet audit source (`NU1900`); restore was then completed with `--ignore-failed-sources -p:NuGetAudit=false`. The implementation was iterated against compile/test failures, including membership fixture correction and quality-rule compliance.

Focused RED/GREEN command:

```powershell
dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore --filter "FullyQualifiedName~GroupActivityAccess|FullyQualifiedName~CreateActivityUseCase|FullyQualifiedName~Activity"
```

Final result: 131 passed, 0 failed.

## Verification

```powershell
dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore
```

Result: 584 passed, 0 failed.

`git diff --check` passes for the task changes.

## Self-review

- Personal repository contracts and behavior remain intact.
- Group reads require active membership; removed/unknown users do not receive group visibility.
- Leader checks occur only after group visibility and membership checks.
- EF/DbContext types are not exposed through Application contracts.
- Existing unrelated report modifications and `src\Questify.API\Properties\launchSettings.json` were not staged.
- No CRUD endpoints, completion changes, agenda changes, or migrations were added.

## Concerns

1. The initial test restore requires bypassing the unavailable private NuGet vulnerability feed in this environment.
2. `IGroupActivityQueries` is intentionally contract-only; its concrete query implementation belongs to later group activity/completion tasks.

## Review-fix follow-up

- Added focused coverage proving group activity mapping emits `Scope = "Group"` and preserves `GroupId`.
- Added repository-level coverage for archived-group exclusion across list, member lookup, and leader lookup, including an `AsNoTracking` assertion.
- Updated all three group activity repository predicates to require `ArchivedAt == null` on the group while preserving existing active-status, membership, and personal-activity behavior.

Commands and results:

```powershell
dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore --filter "FullyQualifiedName~CreateActivityUseCaseTests.Map_GroupActivity"
# 1 passed, 0 failed

dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore
# 585 passed, 0 failed
```
