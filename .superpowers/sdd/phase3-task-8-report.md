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
