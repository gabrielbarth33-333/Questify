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

- New Task 5-specific integration coverage is not present in this checkout, so the member isolation, independent XP, timezone-boundary, and concurrency scenarios are covered by implementation logic and existing shared completion tests rather than newly added local tests.
- The configured private NuGet feed remains unavailable for vulnerability auditing.
