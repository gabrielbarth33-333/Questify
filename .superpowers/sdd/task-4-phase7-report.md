# Phase 7 Task 4 — Group activity edit/archive report

## Implementation

- Added leader-only group activity update and archive use cases.
- Added `PUT /api/v1/groups/{groupId}/activities/{activityId}` and
  `DELETE /api/v1/groups/{groupId}/activities/{activityId}`.
- Reused activity validation, evaluation, input hashing, XP calculation, and
  completion-preserving `Activity.Update` behavior.
- Group recurrence edits normalize dates using the group `TimeZoneId`, with a
  minimum start date of group-local tomorrow.
- Group mutations lock the group, reload the activity, and revalidate active
  group/leader access before changing state.
- Added activity-scoped latest-evaluation repository support for group scope.
- Archived activities remain excluded from normal group listing and reject edits
  with `activity_archived`.

## Files changed

- `src/Questify.Application/UseCases/Groups/UpdateGroupActivityUseCase.cs`
- `src/Questify.Application/UseCases/Groups/ArchiveGroupActivityUseCase.cs`
- `src/Questify.Application/UseCases/Groups/GroupActivityManagementUseCases.cs`
- `src/Questify.Application/Abstractions/IActivityRepository.cs`
- `src/Questify.Infrastructure/Repositories/ActivityRepository.cs`
- `src/Questify.Application/DependencyInjection.cs`
- `src/Questify.API/Controllers/GroupActivitiesController.cs`
- `tests/Questify.UnitTests/Application/UpdateGroupActivityUseCaseTests.cs`
- `tests/Questify.IntegrationTests/GroupActivityTests.cs`

## RED/GREEN evidence

- RED: the focused Task 4 test target initially failed because the new group
  update/archive use cases did not exist.
- GREEN: focused unit tests passed: 5 total, including the group-local timezone
  recurrence test and the personal update regression tests.
- GREEN: focused integration tests passed: 8 `GroupActivityTests`.
- API build passed with zero warnings and zero errors.

## Self-review

- Controllers only translate requests, delegate, and map HTTP responses.
- Member access resolves to 403 for management attempts; non-members resolve to
  404 through the existing group access contract.
- Archive is idempotent for a leader and returns 204.
- Personal activity update behavior remains covered by the existing regression
  tests and passed unchanged.
- The group activity creation lock/limit path remains untouched and its existing
  integration coverage continues to pass.

## Concerns

- The new group update orchestration intentionally mirrors the established
  personal update evaluation/hash behavior; future shared extraction could
  reduce duplication, but was avoided to keep this slice scoped.
- Existing unrelated SDD report and `launchSettings.json` working-tree changes
  were not staged or modified.

## Review finding fixes

- Reworked `UpdateGroupActivityUseCase` so all group/activity access checks,
  activity reload, recurrence normalization, latest-evaluation lookup, input
  hash comparison, and mutation decisions occur after `LockGroupAsync` inside
  the transaction. This prevents stale pre-lock activity/evaluation data from
  driving an update while preserving the personal update path unchanged.
- Added a focused unit test that supplies stale pre-lock activity/evaluation
  state and verifies the current locked state causes the evaluator to run and
  the current activity to be updated.
- Added an explicit null-recurrence guard returning
  `ValidationException("validation_error", ...)` before recurrence
  dereferencing, plus unit and integration coverage.
- Confirmed `UpdateGroupActivityUseCase.cs` has no blank line at EOF.

## Review-fix validation

- Focused unit tests:
  `dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj
  --filter "FullyQualifiedName~UpdateGroupActivityUseCaseTests|FullyQualifiedName~UpdateActivityUseCaseTests"`
  — 7 passed.
- Focused integration tests:
  `dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj
  --filter "FullyQualifiedName~GroupActivityTests|FullyQualifiedName~ActivityManagementTests"`
  — 18 passed.
- `git diff --check` passed, including the EOF check.
- API build was covered by the test builds with zero warnings and zero errors.


## EOF correction verification

- Command: `git diff --check 8376278 HEAD` — exit code 0; output: `git diff --check 8376278 HEAD: passed`.
- Command: `dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~UpdateGroupActivityUseCaseTests" --no-restore` — exit code 0; result: `Com falha:     0, Aprovado:     3, Ignorado:     0, Total:     3`.
