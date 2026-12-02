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
