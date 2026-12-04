# Task 3 Phase 7 Report

## Implementation
- Added group-scoped create/list application use cases and facade.
- Added nested `GroupActivitiesController` for `POST` and `GET`.
- Reused the existing evaluator, validator, XP calculator, unit-of-work, access service, and activity mapping.
- Added group active-count repository support and enforced `GroupLimitsOptions.MaxActiveActivitiesPerGroup` under the group lock/transaction.
- Extended API activity responses with additive `Scope` and nullable `GroupId` fields.

## Files
- Added `src/Questify.Application/UseCases/Groups/CreateGroupActivityUseCase.cs`.
- Added `src/Questify.Application/UseCases/Groups/ListGroupActivitiesUseCase.cs`.
- Added `src/Questify.Application/UseCases/Groups/GroupActivityManagementUseCases.cs`.
- Added `src/Questify.API/Contracts/Groups/GroupActivityContracts.cs`.
- Added `src/Questify.API/Controllers/GroupActivitiesController.cs`.
- Added focused unit and integration tests.
- Modified repository contract/implementation, application DI, and activity response contract.
- Adjusted one existing nullable test call required by the scope-aware owner identity.

## RED/GREEN evidence
- Initial implementation build exposed unresolved mapping namespace and DI analyzer errors; both were corrected.
- Focused unit tests then passed: 6 tests, 0 failures.
- Focused integration test passed: 1 test, 0 failures.
- API project build passed with 0 warnings and 0 errors.

## Tests
- `dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore --filter "FullyQualifiedName~CreateGroupActivityUseCaseTests|FullyQualifiedName~GroupActivityAccessTests"`
- `dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --no-restore --filter FullyQualifiedName~GroupActivityTests`
- `dotnet build .\src\Questify.API\Questify.API.csproj --no-restore`

## Self-review
- Leader creation uses `ActivityDraft.ForGroup`, leaves `OwnerUserId` null, persists evaluation atomically, and maps group scope.
- Member/non-member authorization is delegated to the existing access service.
- Listing delegates visibility to the active-member repository query and returns active group activities only.
- Create is protected by the existing AI evaluation rate-limit policy.

## Concerns
- Existing unrelated SDD report edits and `launchSettings.json` remain uncommitted.

## Review Fixes

### High: lock, reload, and revalidate leader access

`CreateGroupActivityUseCase` now acquires the group lock before reloading the
group and membership through `GroupActivityAccessService.ResolveAsync` with
`requireLeader: true`. It revalidates the request against the reloaded
group's local date before counting and persisting. This prevents an archived
group or a membership/leadership change after the initial authorization check
from accepting a create. A unit regression test verifies that a leadership
change after the lock throws `ForbiddenException` and performs no persistence.

### Medium: complete group activity endpoint coverage

`GroupActivityTests` now covers:

- leader create/list success;
- member create rejection (`403`);
- non-member create rejection (`404`);
- invalid request (`400`);
- evaluator failure (`503`) with unchanged activity/evaluation row counts; and
- the 50-active-activities group limit (`422 activity_limit_reached`).

### Low: require real group active-count implementations

`IActivityRepository.CountActiveByGroupAsync` is now an abstract required
member instead of a default implementation returning zero. All test doubles
implement it explicitly, while `ActivityRepository` retains the database
`Active` count query.

## Review-Fix Verification

- `dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore --filter FullyQualifiedName~CreateGroupActivityUseCaseTests` — **3 passed, 0 failed** (red regression first failed with “No exception was thrown”; passed after the lock/reload fix).
- `dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore --filter "FullyQualifiedName~CreateGroupActivityUseCaseTests|FullyQualifiedName~GroupActivityAccess"` — **7 passed, 0 failed**.
- `dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --no-restore --filter FullyQualifiedName~GroupActivityTests` — **6 passed, 0 failed**.
- `dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore` — **588 passed, 0 failed**.
- `dotnet build .\src\Questify.API\Questify.API.csproj --no-restore` — **0 warnings, 0 errors**.
- Full integration suite — **119 passed, 1 pre-existing unrelated failure**:
  `ActivityRepositoryTests.GroupActivityQueries_ExcludeActivitiesFromArchivedGroups`
  fails during setup because the PostgreSQL `users` relation is absent
  (`42P01`), including when that test is run in isolation. The review-fix
  focused integration suite remains fully green.
