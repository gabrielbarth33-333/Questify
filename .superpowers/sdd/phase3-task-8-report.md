# Phase 3 — Task 8 report

## Status

Implemented activity management and evaluation-history application use cases,
HTTP endpoints, DTO mapping, tracked repository updates, recurrence XP
recalculation, immutable evaluation history, owner isolation, archive
idempotency, and optimistic-concurrency translation.

## TDD evidence

The required focused unit test was first added against the missing management
contract and the pre-implementation command failed because the new use-case
test surface was not present. After the implementation:

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~UpdateActivityUseCaseTests"
```

Result: **1 passed, 0 failed**.

The management HTTP test was then added and executed:

```powershell
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ActivityManagementTests"
```

Result: **1 passed, 0 failed**.

## Validation

- Unit suite: `466 passed, 0 failed`.
- Activity creation HTTP regression suite: `9 passed, 0 failed`.
- Full integration suite: `44 passed, 2 pre-existing failures`.
- Release project builds for Application and API: passed.

The two full integration failures are unrelated existing failures in
`UserProfileTests.UpdateProfile_WithProtectedFields_KeepsOnlyAllowedChanges`
and `LoginTests.Login_WhenRateLimitExceeded_ReturnsTooManyRequestsWithRetryAfter`.
Their reports and source were not modified.

## Files changed

- Added five management use cases and shared mapping/orchestration support.
- Added `UpdateActivityCommand`.
- Registered management services in application DI.
- Added list, detail, update, archive, and evaluation-history controller actions.
- Made activity detail loading tracked for updates.
- Added concurrency conflict translation in `UnitOfWork`.
- Omitted null evaluation from management responses while retaining it for
  creation and re-evaluation responses.
- Added focused unit and integration tests.

## Self-review

- Queries use owner-filtered repository methods; other owners receive 404.
- List defaults to `Active`; archived records require an explicit filter.
- Archived activities cannot be updated and cannot be reactivated.
- Archive is idempotent and returns 204.
- Evaluator runs before the transaction; evaluator failures occur before any
  entity/history mutation.
- Recurrence-only changes recalculate XP without evaluator calls or new
  evaluations and clamp start date to at least tomorrow in the owner timezone.
- Relevant input changes create a new immutable evaluation; unchanged hashes
  avoid AI.
- No request DTO exposes client-controlled XP.
- Existing strict JSON behavior remains enabled.

## Concerns

- Full integration validation remains red only in the two unrelated baseline
  tests listed above.
- The repository uses PostgreSQL `xmin` as the existing concurrency token;
  concurrency conflicts are normalized by the unit-of-work layer.

## Review-fix evidence

- **Nullable recurrence:** added an explicit null guard in
  `UpdateActivityUseCase` before recurrence normalization or `StartDate`
  access. It raises the existing application `ValidationException`, which the
  standard middleware maps to HTTP 400 with `validation_error`; no default
  recurrence is synthesized.
- **Evaluation relationship:** update-created evaluations now receive the
  activity identifier through the repository contract, preserving the
  activity/history foreign-key relationship and allowing immutable history to
  remain queryable after relevant updates.
- **Focused behavior tests:** `ActivityManagementTests` now covers recurrence-only
  XP recalculation without a new history row, unchanged input behavior,
  relevant updates and newest-first history, evaluator failure atomicity,
  archived and other-owner isolation errors, recurrence start-date clamping,
  active/status/category list behavior, archive idempotency, and the HTTP
  nullable-recurrence regression.
- **Response metadata:** management actions now declare applicable 400/404/422,
  429, and 503 responses in addition to their documented success responses.

## Review-fix validation

TDD regression sequence:

1. `UpdateWithNullRecurrence_ReturnsBadRequestInsteadOfServerError` failed
   RED with HTTP 500 before the guard.
2. The guard was implemented and the same test passed GREEN with HTTP 400 and
   `validation_error`.

Focused validation:

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~UpdateActivityUseCaseTests"
```

Result: **1 passed, 0 failed**.

```powershell
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ActivityManagementTests"
```

Result: **7 passed, 0 failed**.

Full validation:

- Unit suite: **466 passed, 0 failed**.
- Integration suite: **50 passed, 2 pre-existing failures** in the same
  `UserProfileTests` and `LoginTests` cases documented above.
- Release builds for Application and API: passed with zero warnings/errors.
- The repository `.slnx` cannot be built by the installed SDK because this
  SDK does not recognize the solution-file format; project-level Release
  builds passed.

## Review-fix self-review

- Null recurrence is rejected before any dereference, evaluator call, entity
  mutation, or transaction.
- Update-created evaluations are explicitly associated with the updated
  activity; recurrence-only and unchanged-input paths do not add history.
- Existing owner filtering, archived-update rejection, archive idempotency,
  newest-first history, and response omission of evaluation remain unchanged.
- Controller metadata changes are declarative only and do not alter runtime
  response handling.

## Task 8 remaining-fix evidence (2026-12-01)

### Completed fixes

- Added `401 Unauthorized` response metadata to every protected management action (`List`, `Get`, `Update`, `Archive`, and `Evaluations`).
- Added `409 Conflict` response metadata to `PUT /api/v1/activities/{id}` for the existing optimistic-concurrency translation.
- Replaced the command-shape-only `UpdateActivityUseCaseTests` with behavior tests covering recurrence-only XP recalculation without evaluator/history writes, relevant input re-evaluation and persistence, and evaluator-failure state/history preservation.
- Added a shared integration-test evaluator seam (`CountingActivityEvaluator`) and asserted recurrence-only updates invoke it zero times after resetting the counter after creation.
- Added owner-isolation coverage for list and evaluation history.
- Added integration coverage proving a stale tracked activity update is translated by `UnitOfWork` to `ConflictException` with code `activity_concurrency_conflict`.
- Serialized the activity-management integration collection because its database reset is intentionally shared, and retained the test-only evaluator seam without changing production evaluator behavior.

### Validation

Focused tests:

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~UpdateActivityUseCaseTests"
```

Result: **3 passed, 0 failed**.

```powershell
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ActivityManagementTests"
```

Result: **9 passed, 0 failed**.

Full unit suite:

- **468 passed, 0 failed**.

Full integration suite:

- **52 passed, 2 failures**. The failures remain unrelated baseline/environment-sensitive failures in `UserProfileTests.UpdateProfile_WithProtectedFields_KeepsOnlyAllowedChanges` and `LoginTests.Login_WhenRateLimitExceeded_ReturnsTooManyRequestsWithRetryAfter`; no source in those tests was changed.

Release builds:

- `Questify.Application.csproj`: passed, 0 warnings/errors.
- `Questify.API.csproj`: passed, 0 warnings/errors.

### Self-review

- Controller metadata is declarative only; runtime status handling remains unchanged.
- All `[Authorize]` management routes now advertise 401. Only update advertises 409 because only its persistence path can encounter the documented activity concurrency conflict.
- The recurrence-only test observes a shared evaluator invocation counter, not a local mock or vacuous assertion; creation calls are reset before the update under test.
- The concurrency test updates the same PostgreSQL row between a stale tracked read and `UnitOfWork.SaveChangesAsync`, proving the middleware-facing translation source rather than merely checking annotations.
- Existing tests for relevant re-evaluation, evaluator failure atomicity, archive idempotency, null recurrence, filters, and newest-first history remain present and focused management tests pass.
