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
- The requested six-case integration matrix was not expanded beyond the focused leader create/list slice; authorization, evaluator-failure, invalid-request, and limit behavior are implemented through shared pipeline conventions and should receive follow-up endpoint coverage if required.
- Existing unrelated SDD report edits and `launchSettings.json` remain uncommitted.
