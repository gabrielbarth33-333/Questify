# Phase 7 Task 5 Report

## Status

Implemented group-aware activity completion authorization and the authorized group completion projection without changing the existing completion transaction, XP cap, progress, streak, event, or user-timezone flow.

## Implementation

- Added scope-aware completion lookups to `IActivityRepository`.
- Updated completion preparation and transactional reload to use the scope-aware lookups.
- Personal activities still require `OwnerUserId == current user`.
- Group activities require an active group, an existing active membership, and the current user.
- Archived groups, unknown activities, foreign activities, and ex-member access resolve as `activity_not_found` at completion.
- Preserved archived activity handling through `ActivityUseCaseSupport.EnsureCanBeCompleted`.
- Added `IGroupActivityCompletionQueries` and registered `GroupActivityCompletionQueries`.
- Authorized the caller before querying completion rows.
- Projected only completion id, user id, display name, occurrence date, completion timestamp, and awarded XP.
- Joined rows to current group membership and users, ordered by occurrence date descending, completion timestamp descending, and user id.
- Application-layer contracts contain no EF Core types.

## Files

Changed:

- `src/Questify.Application/Abstractions/IActivityRepository.cs`
- `src/Questify.Application/UseCases/Activities/CompletionPreparation.cs`
- `src/Questify.Application/UseCases/Activities/CompletionPersistence.cs`
- `src/Questify.Infrastructure/Repositories/ActivityRepository.cs`
- `src/Questify.Infrastructure/DependencyInjection.cs`

Created:

- `src/Questify.Application/Abstractions/IGroupActivityCompletionQueries.cs`
- `src/Questify.Infrastructure/Queries/GroupActivityCompletionQueries.cs`

Unrelated pre-existing SDD report changes and `src/Questify.API/Properties/launchSettings.json` were not staged.

## RED/GREEN Evidence

The checkout did not contain the new Task 5 integration cases, so a separate pre-implementation RED run for those cases was not available. Existing completion unit and integration coverage remained green after the implementation.

GREEN:

- Unit completion filter: 18 passed, 0 failed.
- Integration completion/group activity filter: 24 passed, 0 failed.
- `git diff --check`: passed.

NuGet vulnerability auditing was disabled for the test commands because the configured private feed was unreachable; package restore and compilation completed successfully.

## Self-review

- Personal completion tests remain unchanged and pass.
- Completion uniqueness remains keyed by activity, user, and occurrence date.
- Transaction retry and row-lock behavior remain in the existing persistence flow.
- Group authorization is applied both before preparation and during transactional reload.
- Group query authorization occurs before the completion projection.
- No nested group completion endpoint or combined agenda was added.
- No unrelated worktree changes were staged.

## Concerns

- The configured private NuGet feed remains unavailable for vulnerability auditing.

## Review Finding Fix

Added focused integration coverage to `tests/Questify.IntegrationTests/GroupActivityTests.cs` using the existing
`QuestifyApiFactory`, registration, invitation, group creation, and database fixtures/helpers. The tests exercise
the shared `POST /api/v1/activities/{id}/completions` endpoint for group-scoped activities and do not add a nested
endpoint or agenda behavior:

- active members can complete while a non-member receives `404 not_found`;
- two members completing the same occurrence receive independent progress and XP ledger rows;
- a removed/ex-member receives `404 not_found`;
- sequential duplicate completion returns `409 occurrence_already_completed`;
- concurrent duplicate requests produce one completion and one XP transaction, with all other responses `409`;
- members in `America/Sao_Paulo` and `Asia/Tokyo` resolve the same boundary instant to their own local occurrence
  dates.

The test class now resets the shared database per test, and the helpers count completions and user XP transactions
for the specific activity/user so assertions remain isolated from unrelated data.

Validation commands and results:

```powershell
dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter "FullyQualifiedName~GroupActivityTests" --no-restore
# Passed: 15, Failed: 0

dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter "FullyQualifiedName~ActivityCompletionTests|FullyQualifiedName~GroupActivityTests" --no-restore
# Passed: 30, Failed: 0

dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~CompleteOccurrenceUseCaseTests|FullyQualifiedName~ActivityCompletion" --no-restore
# Passed: 18, Failed: 0

git diff --check
# Passed
```

### Review-finding fix results

The completion repository lookup had an owner shortcut that was not explicitly
scope-aware:

```csharp
activity.OwnerUserId == userId || group-membership-check
```

The row-locking `FOR UPDATE` query had the same shape. Although the activity
schema currently enforces owner/group exclusivity, the authorization contract
must not allow an owner field to bypass group authorization. Both lookups now
require `GroupId == null` for the personal-owner branch; group activities must
pass the active-group and active-membership branch. This also keeps archived
groups inaccessible.

Added integration regressions:

- `Group_creator_removed_from_membership_cannot_complete_group_activity`
- `Group_creator_cannot_complete_activity_after_group_is_archived`

Both use the shared completion endpoint and assert HTTP `404` with
`not_found`. The tests were added before the repository change and pass with
the corrected implementation.

Focused verification:

```powershell
dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter "FullyQualifiedName~ActivityCompletionTests|FullyQualifiedName~GroupActivityTests" --no-restore
# Passed: 32, Failed: 0

dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~CompleteOccurrenceUseCaseTests|FullyQualifiedName~ActivityCompletion" --no-restore
# Passed: 18, Failed: 0
```
