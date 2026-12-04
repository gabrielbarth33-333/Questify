# Fase 7 — Atividades de grupo Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add group-scoped activities that leaders manage and active members complete independently, while preserving all personal-activity behavior.

**Architecture:** Reuse `Activity`, `ActivityEvaluation`, `ActivityCompletion`, XP, recurrence, agenda, and event infrastructure. Add an optional `GroupId` scope to activities, make ownership explicit as either a user or a group, and place group authorization in Application use cases. Keep group-management endpoints nested under `/groups/{groupId}` while retaining the existing generic completion endpoint.

**Tech Stack:** .NET 8, ASP.NET Core, EF Core 8, PostgreSQL/Npgsql, xUnit, Testcontainers PostgreSQL, FluentValidation, `TimeProvider`/`FakeTimeProvider`.

## Global Constraints

- Use `TimeProvider` for all current-time decisions; do not add `DateTime.Now` or `DateTime.UtcNow`.
- Activity XP is calculated by the existing decimal calculator and is never accepted from HTTP input.
- Personal activities remain `GroupId = null`; group activities have exactly one active `GroupId` and no personal owner.
- Group creation/edit/archive requires the active group leader; active members may list and complete; non-members receive `404 not_found`.
- Completion is independent per `(activity_id, user_id, occurrence_date)` and must not duplicate XP, progress, or streak.
- Completion “today” uses the completing member’s timezone; recurrence edits use the group timezone.
- Archived groups and activities are not visible through normal operations.
- Queries use `AsNoTracking()` unless a mutation explicitly needs tracking or a lock.
- Controllers map HTTP input/output only; authorization, recurrence, XP, persistence, and transactions stay outside controllers.
- Preserve the project quality limits from `01_ARQUITETURA.md`, including constructor dependency and method-size limits, with justified suppressions only where the existing pattern requires them.
- Fases 5 (conquistas) and 8 (ranking) are not implemented by this plan.
- The `.slnx` solution cannot be treated as validated unless the installed SDK/MSBuild supports that format; validate individual projects and test suites as in the previous phases.

---

## File Map

The implementation must stay within these boundaries unless a test or compiler error proves another existing file is required:

| Area | Files | Responsibility |
|---|---|---|
| Domain | `src/Questify.Domain/Entities/Activity.cs`, `src/Questify.Domain/ValueObjects/ActivityDraft.cs` | Represent personal/group scope and enforce identity invariants |
| Application contracts | `src/Questify.Application/DTOs/ActivityDtos.cs`, new group-activity DTO/abstraction files | Carry scope, group commands, completion projections, and query contracts |
| Application activities | `src/Questify.Application/UseCases/Activities/*` | Reuse completion/XP flow and add group-aware access checks |
| Application groups | new `src/Questify.Application/UseCases/Groups/GroupActivity*UseCase.cs` files | Orchestrate group activity create/list/update/archive/completions |
| Infrastructure | `src/Questify.Infrastructure/Configurations/ActivityConfiguration.cs`, `QuestifyDbContext.cs`, `ActivityRepository.cs`, `CompletionRepository.cs`, `AgendaQueries.cs`, new query/repository files | Persist `group_id`, authorize through projections, and compose agenda/completion reads |
| API | `src/Questify.API/Controllers/GroupActivitiesController.cs`, existing activity contracts/controller, new contracts | Expose nested group routes and preserve generic completion |
| Registration | `src/Questify.Application/DependencyInjection.cs`, `src/Questify.Infrastructure/DependencyInjection.cs` | Register new use cases and repository/query implementations |
| Tests | `tests/Questify.UnitTests/Domain/*`, `tests/Questify.UnitTests/Application/*`, `tests/Questify.IntegrationTests/*` | Red-green coverage for scope, authorization, concurrency, timezone, and regressions |
| Documentation | `Docs/03_REGRAS_DE_DOMINIO.md`, `Docs/04_API.md`, `Docs/06_PLANO_DE_IMPLEMENTACAO.md`, `Docs/08_EVOLUCOES_FUTURAS.md` | Align the public contract and first-delivery scope with `Docs/FASE_7_DESIGN.md` |

---

### Task 1: Model activity scope and migrate persistence

**Files:**
- Modify: `src/Questify.Domain/Entities/Activity.cs`
- Modify: `src/Questify.Domain/ValueObjects/ActivityDraft.cs`
- Modify: `src/Questify.Infrastructure/Configurations/ActivityConfiguration.cs`
- Modify: `src/Questify.Infrastructure/Data/QuestifyDbContext.cs` only if a model registration is required
- Create: `src/Questify.Infrastructure/Data/Migrations/<timestamp>_AddGroupActivityScope.cs`
- Create: `src/Questify.Infrastructure/Data/Migrations/<timestamp>_AddGroupActivityScope.Designer.cs`
- Modify: `src/Questify.Infrastructure/Data/Migrations/QuestifyDbContextModelSnapshot.cs`
- Test: `tests/Questify.UnitTests/Domain/ActivityTests.cs`
- Test: `tests/Questify.UnitTests/Infrastructure/GroupMappingTests.cs` or a focused new mapping test

**Interfaces:**
- Consumes: `Group` identity, existing `ActivityDraft`, existing `ActivityConfiguration` XOR check, and current personal activity construction.
- Produces: `Activity.GroupId`, nullable personal ownership, scope-aware `ActivityIdentity`, and a factory/update contract that rejects invalid personal/group combinations.

- [ ] **Step 1: Write failing domain tests for the two valid scopes and invalid identities.**

Add focused tests equivalent to:

```csharp
[Fact]
public void Create_GroupActivity_AllowsGroupScopeWithoutPersonalOwner()
{
    var draft = ActivityDraft.ForGroup(
        groupId: Guid.NewGuid(),
        createdByUserId: Guid.NewGuid(),
        details: ValidDetails(),
        schedule: ValidSchedule());

    var activity = Activity.Create(draft, Now);

    Assert.Null(activity.OwnerUserId);
    Assert.Equal(draft.GroupId, activity.GroupId);
    Assert.Equal(draft.CreatedByUserId, activity.CreatedByUserId);
}

[Fact]
public void Create_RejectsDraftWithNeitherOwnerNorGroup()
{
    var draft = new ActivityDraft(
        new ActivityIdentity(null, Guid.NewGuid()),
        ValidDetails(),
        ValidSchedule());

    Assert.Throws<ArgumentException>(() => Activity.Create(draft, Now));
}

[Fact]
public void Create_RejectsDraftWithOwnerAndGroup()
{
    var draft = new ActivityDraft(
        new ActivityIdentity(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()),
        ValidDetails(),
        ValidSchedule());

    Assert.Throws<DomainException>(() => Activity.Create(draft, Now));
}
```

Use the project’s existing helpers and exact domain exception style; do not introduce `DateTime.UtcNow` in the fixture.

- [ ] **Step 2: Run the focused domain tests and verify they fail for the missing group scope.**

Run:

```powershell
dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~ActivityTests
```

Expected: FAIL because `ActivityDraft` has no group factory/property and `Activity` cannot represent a nullable owner.

- [ ] **Step 3: Implement the smallest scope-aware domain model.**

Use an explicit identity shape rather than `Guid.Empty`:

```csharp
public sealed record ActivityIdentity(
    Guid? OwnerUserId,
    Guid CreatedByUserId,
    Guid? GroupId = null);

public sealed class ActivityDraft
{
    public static ActivityDraft ForPersonal(
        Guid ownerUserId,
        ActivityDetails details,
        ActivitySchedule schedule) =>
        new(new ActivityIdentity(ownerUserId, ownerUserId), details, schedule);

    public static ActivityDraft ForGroup(
        Guid groupId,
        Guid createdByUserId,
        ActivityDetails details,
        ActivitySchedule schedule) =>
        new(new ActivityIdentity(null, createdByUserId, groupId), details, schedule);

    public Guid? OwnerUserId => Identity.OwnerUserId;
    public Guid CreatedByUserId => Identity.CreatedByUserId;
    public Guid? GroupId => Identity.GroupId;
}
```

Update `Activity.Create`, `Activity.Update`, `Activity.OwnerUserId`, and mapping properties so that exactly one of `OwnerUserId` and `GroupId` is non-null, `CreatedByUserId` is non-empty, and group IDs are non-empty. Preserve personal behavior and normalization.

- [ ] **Step 4: Update EF mapping and create the migration.**

The migration must:

1. make the existing `owner_user_id` column nullable;
2. retain the existing nullable `group_id` column;
3. keep the XOR check `(owner_user_id IS NOT NULL) <> (group_id IS NOT NULL)`;
4. add the missing foreign key from `group_id` to `groups(id)` with `Restrict`;
5. retain the existing user foreign key and indexes;
6. retain the existing index on `(group_id, status)`;
7. avoid changing existing personal rows.

The current migrations already create `group_id` and the XOR check as database
primitives, but the domain property and group foreign key are incomplete. The
new migration must close that mismatch instead of recreating the column.

Run:

```powershell
dotnet ef migrations add AddGroupActivityScope --project .\src\Questify.Infrastructure\Questify.Infrastructure.csproj --startup-project .\src\Questify.API\Questify.API.csproj --output-dir Data\Migrations
```

If the repository’s migration naming convention requires a timestamped name, use that generated name and update the snapshot. Do not hand-edit a migration generated from a different model.

- [ ] **Step 5: Run domain, mapping, and infrastructure tests.**

Run:

```powershell
dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~ActivityTests|FullyQualifiedName~GroupMappingTests"
dotnet build .\src\Questify.Infrastructure\Questify.Infrastructure.csproj --no-restore
```

Expected: all selected tests pass and the infrastructure build exits 0.

- [ ] **Step 6: Commit the model/migration slice.**

```powershell
git add src/Questify.Domain/Entities/Activity.cs src/Questify.Domain/ValueObjects/ActivityDraft.cs src/Questify.Infrastructure/Configurations/ActivityConfiguration.cs src/Questify.Infrastructure/Data/Migrations tests/Questify.UnitTests/Domain/ActivityTests.cs tests/Questify.UnitTests/Infrastructure
git commit -m "feat: add group scope to activities"
```

---

### Task 2: Add scope-aware repositories, DTOs, and access services

**Files:**
- Modify: `src/Questify.Application/Abstractions/IActivityRepository.cs`
- Modify: `src/Questify.Infrastructure/Repositories/ActivityRepository.cs`
- Create: `src/Questify.Application/Abstractions/IGroupActivityQueries.cs`
- Create: `src/Questify.Application/DTOs/GroupActivityDtos.cs`
- Modify: `src/Questify.Application/DTOs/ActivityDtos.cs`
- Modify: `src/Questify.Application/UseCases/Activities/ActivityUseCaseSupport.cs`
- Create: `src/Questify.Application/UseCases/Groups/GroupActivityAccessService.cs`
- Modify: `src/Questify.Application/Options/GroupLimitsOptions.cs`
- Test: `tests/Questify.UnitTests/Application/GroupActivityAccessTests.cs`
- Test: `tests/Questify.UnitTests/Application/CreateActivityUseCaseTests.cs`

**Interfaces:**
- Consumes: `IGroupRepository`, `IGroupMemberRepository`, `Activity.GroupId`, and the existing user/group visibility rules.
- Produces: repository methods for group-scoped activity reads/locks and a reusable access service with explicit leader/member checks.

- [ ] **Step 1: Write failing access and projection tests.**

Cover these exact cases:

```csharp
[Theory]
[InlineData(true, true, false)]   // leader can manage and view
[InlineData(false, true, false)]  // member can view but cannot manage
[InlineData(false, false, true)]  // non-member is not visible
public async Task AccessService_ResolvesGroupActivityPermissions(
    bool isLeader,
    bool isMember,
    bool expectsNotFound)
{
    // Arrange repository doubles with the corresponding membership state.
    // Act: call ResolveAsync(groupId, userId, requireLeader: false/true).
    // Assert: leader/member permissions and NotFoundException semantics.
}
```

Also assert `ActivityResponse.Scope` is `Personal` for personal activities and `Group` with `GroupId` populated for group activities.

- [ ] **Step 2: Run the focused tests and verify they fail.**

```powershell
dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~GroupActivityAccess
```

Expected: FAIL because the access service and group-scoped DTO/query contracts do not exist.

- [ ] **Step 3: Define minimal DTO and abstraction contracts.**

Use records shaped like:

```csharp
public sealed record GroupActivityListQuery(Guid GroupId, Guid UserId);
public sealed record GroupActivityCompletionsQuery(Guid GroupId, Guid ActivityId, Guid UserId);
public sealed record GroupActivityCompletionResponse(
    Guid CompletionId,
    Guid UserId,
    string DisplayName,
    DateOnly OccurrenceDate,
    DateTime CompletedAt,
    int XpAwarded);
```

Add repository/query signatures with cancellation tokens:

```csharp
Task<IReadOnlyList<Activity>> ListVisibleGroupActivitiesAsync(
    Guid groupId, Guid userId, CancellationToken cancellationToken);

Task<Activity?> FindGroupActivityForMemberAsync(
    Guid groupId, Guid activityId, Guid userId, CancellationToken cancellationToken);

Task<Activity?> FindGroupActivityForLeaderAsync(
    Guid groupId, Guid activityId, Guid leaderUserId, CancellationToken cancellationToken);

Task LockGroupAsync(Guid groupId, CancellationToken cancellationToken);
```

Do not expose EF types from Application.

- [ ] **Step 4: Implement access and repository queries.**

`GroupActivityAccessService` must:

1. load the active group/member relationship;
2. return `404 not_found` for missing, archived, or non-visible groups;
3. return `403 forbidden` only after a visible group/member is confirmed and the user lacks leader permission;
4. distinguish active membership from a removed/unknown membership;
5. use `IGroupRepository`/`IGroupMemberRepository`, not direct DbContext access.

Repository list queries must filter `GroupId`, `Status == Active`, and membership visibility, and use `AsNoTracking()`.

- [ ] **Step 5: Run unit tests and the existing activity tests.**

```powershell
dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~GroupActivityAccess|FullyQualifiedName~CreateActivityUseCase|FullyQualifiedName~Activity"
```

Expected: all selected tests pass; existing personal activity tests remain unchanged.

- [ ] **Step 6: Commit the access/repository slice.**

```powershell
git add src/Questify.Application/Abstractions src/Questify.Application/DTOs src/Questify.Application/UseCases/Activities/ActivityUseCaseSupport.cs src/Questify.Application/UseCases/Groups/GroupActivityAccessService.cs src/Questify.Infrastructure/Repositories tests/Questify.UnitTests/Application
git commit -m "feat: add group activity access contracts"
```

---

### Task 3: Implement group activity create and list endpoints

**Files:**
- Create: `src/Questify.Application/UseCases/Groups/CreateGroupActivityUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/ListGroupActivitiesUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/GroupActivityManagementUseCases.cs`
- Create: `src/Questify.API/Contracts/Groups/GroupActivityContracts.cs`
- Create: `src/Questify.API/Controllers/GroupActivitiesController.cs`
- Modify: `src/Questify.API/Contracts/Activities/ActivityResponse.cs`
- Modify: `src/Questify.Application/DependencyInjection.cs`
- Test: `tests/Questify.UnitTests/Application/CreateGroupActivityUseCaseTests.cs`
- Test: `tests/Questify.IntegrationTests/GroupActivityTests.cs`

**Interfaces:**
- Consumes: Task 1 scope-aware `ActivityDraft.ForGroup`, Task 2 access/repository contracts, existing `IActivityEvaluationService`, `IUnitOfWork`, `TimeProvider`, and `GroupLimitsOptions`.
- Produces: `POST /api/v1/groups/{groupId}/activities` and `GET /api/v1/groups/{groupId}/activities`.

- [ ] **Step 1: Write failing unit tests for creation and list authorization.**

Required cases:

```csharp
[Fact]
public async Task Create_AsLeader_UsesGroupDraftAndPersistsEvaluation()
{
    var response = await sut.ExecuteAsync(groupId, ValidCommand(), CancellationToken.None);

    Assert.Equal("Group", response.Scope);
    Assert.Equal(groupId, response.GroupId);
    Assert.Equal(1, repository.AddCalls);
    Assert.Equal(groupId, repository.AddedActivity.GroupId);
    Assert.Null(repository.AddedActivity.OwnerUserId);
}

[Fact]
public async Task Create_AsMember_ThrowsForbidden()
{
    await Assert.ThrowsAsync<ForbiddenException>(
        () => sut.ExecuteAsync(groupId, ValidCommand(), CancellationToken.None));
}
```

Add integration cases for leader creation (`201`), member creation (`403`), non-member creation (`404`), invalid request (`400`), evaluator failure (`503` with no activity/evaluation rows), and active-group limit (`422 activity_limit_reached`).

- [ ] **Step 2: Run the focused tests and verify they fail.**

```powershell
dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~CreateGroupActivityUseCaseTests
dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter FullyQualifiedName~GroupActivityTests
```

Expected: FAIL because the use cases, route, and group activity contract do not exist.

- [ ] **Step 3: Implement group creation using the existing activity pipeline.**

The use case must:

1. authenticate;
2. call `GroupActivityAccessService.RequireLeaderAsync`;
3. lock/reload the group before counting active group activities;
4. validate with the same `ActivityRequestValidator`, using the group’s local date;
5. call the existing evaluator once;
6. calculate XP with accepted weight/difficulty and recurrence;
7. construct `ActivityDraft.ForGroup`;
8. persist activity/evaluation in one unit-of-work transaction;
9. map `Scope = "Group"` and `GroupId`.

Do not add a second evaluator, XP calculator, or recurrence implementation.
Add `MaxActiveActivitiesPerGroup = 50` to
`src/Questify.Application/Options/GroupLimitsOptions.cs`, bind it from
`Limits:MaxActiveActivitiesPerGroup`, and reject values below 1 in
`Validate()`. Keep the existing defaults (`30` members and `10` groups per
user) unchanged.

- [ ] **Step 4: Implement listing and the nested controller.**

The controller must use:

```csharp
[ApiController]
[Route("api/v1/groups/{groupId:guid}/activities")]
[Authorize]
public sealed class GroupActivitiesController(...) : ControllerBase
```

`POST` returns `201 Created` with the activity response and a location under
the nested route. `GET` returns `200` and only active activities visible to an
active member. Apply the existing AI rate-limit policy to create. Extend
`src/Questify.API/Contracts/Activities/ActivityResponse.cs` with additive
`Scope` and nullable `GroupId` fields, omitting `GroupId` for personal
activities when the current JSON policy requires omission.

- [ ] **Step 5: Run unit and integration tests.**

```powershell
dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~CreateGroupActivityUseCaseTests|FullyQualifiedName~GroupActivityAccess"
dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter FullyQualifiedName~GroupActivityTests
```

Expected: all selected tests pass.

- [ ] **Step 6: Commit the create/list slice.**

```powershell
git add src/Questify.Application/UseCases/Groups src/Questify.API/Contracts/Groups/GroupActivityContracts.cs src/Questify.API/Controllers/GroupActivitiesController.cs src/Questify.Application/DependencyInjection.cs tests/Questify.UnitTests/Application/CreateGroupActivityUseCaseTests.cs tests/Questify.IntegrationTests/GroupActivityTests.cs
git commit -m "feat: create and list group activities"
```

---

### Task 4: Implement group edit, archive, limits, and timezone semantics

**Files:**
- Create: `src/Questify.Application/UseCases/Groups/UpdateGroupActivityUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/ArchiveGroupActivityUseCase.cs`
- Modify: `src/Questify.Application/UseCases/Groups/GroupActivityManagementUseCases.cs`
- Modify: `src/Questify.API/Controllers/GroupActivitiesController.cs`
- Modify: `src/Questify.Application/UseCases/Activities/UpdateActivityUseCase.cs` only if shared recurrence/evaluation helpers must be extracted
- Modify: `src/Questify.Application/UseCases/Activities/ActivityUseCaseSupport.cs` only for shared mapping
- Test: `tests/Questify.UnitTests/Application/UpdateGroupActivityUseCaseTests.cs`
- Test: `tests/Questify.IntegrationTests/GroupActivityTests.cs`

**Interfaces:**
- Consumes: Task 2 leader access, Task 3 nested controller, current `UpdateActivityUseCase` evaluation/hash behavior, `Group.TimeZoneId`, and `TimeProvider`.
- Produces: `PUT /api/v1/groups/{groupId}/activities/{activityId}` and `DELETE /api/v1/groups/{groupId}/activities/{activityId}`.

- [ ] **Step 1: Write failing tests for edit/archive and recurrence timezone.**

Cover:

```csharp
[Fact]
public async Task Update_OnlyRecurrence_RecalculatesXpWithoutCallingEvaluator()
{
    var result = await sut.ExecuteAsync(groupId, activityId, CommandWithNewRecurrence(), CancellationToken.None);

    Assert.NotNull(result);
    evaluator.VerifyNoOtherCalls();
    Assert.Equal(groupLocalTomorrow, repository.UpdatedActivity.RecurrenceRule.StartDate);
}
```

Also cover member `403`, non-member `404`, archived activity `422`, leader archive `204`, archived activity hidden from list, and a concurrent group-activity creation that cannot exceed `MaxActiveActivitiesPerGroup`.

- [ ] **Step 2: Run focused tests and verify they fail.**

```powershell
dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~UpdateGroupActivityUseCaseTests
```

Expected: FAIL because group update/archive use cases do not exist.

- [ ] **Step 3: Implement update with shared evaluation/hash behavior and group date calculation.**

Use the group’s timezone to compute local today and tomorrow:

```csharp
var groupToday = LocalDateCalculator.GetDate(timeProvider, group.TimeZoneId);
var normalized = request with
{
    Recurrence = request.Recurrence with
    {
        StartDate = request.Recurrence.StartDate < groupToday.AddDays(1)
            ? groupToday.AddDays(1)
            : request.Recurrence.StartDate
    }
};
```

Do not use the authenticated user’s timezone for this edit rule. Re-evaluate only when relevant non-recurrence inputs changed and the input hash differs. Preserve prior completion snapshots.

- [ ] **Step 4: Implement archive and controller status mappings.**

`DELETE` or the project’s selected archive verb must call the group archive use case, require leader access, lock/revalidate the group/activity, and return `204`. Editing an archived activity returns `422 activity_archived`; normal list/get treats it as not visible.

- [ ] **Step 5: Run focused and regression tests.**

```powershell
dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~UpdateGroupActivityUseCaseTests|FullyQualifiedName~UpdateActivityUseCaseTests"
dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter "FullyQualifiedName~GroupActivityTests|FullyQualifiedName~ActivityManagementTests"
```

Expected: selected group tests pass and personal activity update tests remain green.

- [ ] **Step 6: Commit the edit/archive slice.**

```powershell
git add src/Questify.Application/UseCases/Groups src/Questify.API/Controllers/GroupActivitiesController.cs src/Questify.Application/UseCases/Activities tests/Questify.UnitTests/Application tests/Questify.IntegrationTests/GroupActivityTests.cs
git commit -m "feat: manage group activities"
```

---

### Task 5: Extend completion authorization and add group completion queries

**Files:**
- Modify: `src/Questify.Application/UseCases/Activities/CompletionPreparation.cs`
- Modify: `src/Questify.Application/UseCases/Activities/CompletionClock.cs`
- Modify: `src/Questify.Application/UseCases/Activities/CompletionPersistence.cs` only where owner assumptions exist
- Modify: `src/Questify.Infrastructure/Repositories/ActivityRepository.cs`
- Modify: `src/Questify.Infrastructure/Repositories/CompletionRepository.cs`
- Create: `src/Questify.Application/Abstractions/IGroupActivityCompletionQueries.cs`
- Create: `src/Questify.Infrastructure/Queries/GroupActivityCompletionQueries.cs`
- Modify: `src/Questify.Application/DTOs/GroupActivityDtos.cs`
- Modify: `src/Questify.Application/DependencyInjection.cs`
- Modify: `src/Questify.Infrastructure/DependencyInjection.cs`
- Test: `tests/Questify.UnitTests/Application/CompleteOccurrenceUseCaseTests.cs`
- Test: `tests/Questify.IntegrationTests/ActivityCompletionTests.cs`
- Test: `tests/Questify.IntegrationTests/GroupActivityTests.cs`

**Interfaces:**
- Consumes: `Activity.GroupId`, active membership, existing completion transaction, `ActivityCompleted`, and user timezone lookup.
- Produces: generic completion support for personal/group activities and a query for authorized group completion rows.

- [ ] **Step 1: Write failing tests for independent group completion.**

Required integration assertions:

```csharp
[Fact]
public async Task TwoMembersCompletingSameOccurrence_GetIndependentXpAndProgress()
{
    var first = await CompleteAsAsync(firstMemberClient, activityId);
    var second = await CompleteAsAsync(secondMemberClient, activityId);

    Assert.Equal(HttpStatusCode.Created, first.StatusCode);
    Assert.Equal(HttpStatusCode.Created, second.StatusCode);
    Assert.NotEqual(
        await ReadProgressTotalAsync(firstMemberClient),
        await ReadProgressTotalAsync(secondMemberClient));
    Assert.Equal(2, await CountActivityCompletionsAsync(activityId));
}
```

Also add tests for member-only visibility, ex-member `404`, duplicate completion `409`, concurrent duplicate completion, and distinct member timezones around midnight.

- [ ] **Step 2: Run completion tests and verify the new group cases fail before implementation.**

```powershell
dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter "FullyQualifiedName~ActivityCompletionTests|FullyQualifiedName~GroupActivityTests"
```

Expected: existing personal tests pass; new group cases fail because completion preparation currently resolves ownership only through `OwnerUserId`.

- [ ] **Step 3: Make activity visibility scope-aware in completion preparation.**

The preparation flow must:

1. load a personal activity only when `OwnerUserId == currentUser`;
2. load a group activity only when the group is active and the current user has an active membership;
3. return `404 not_found` for unknown, archived, foreign, or ex-member access;
4. keep `ActivityUseCaseSupport.EnsureCanBeCompleted` unchanged for archived status mapping;
5. pass the current user’s timezone to occurrence resolution for both scopes.

Do not change the completion key, XP cap, progress, or event payload semantics.

- [ ] **Step 4: Implement authorized group completion projection.**

The query must join `activity_completions` to active/current group membership and users, filter by group and activity IDs, order by occurrence date descending then completion timestamp descending then user ID, and project only:

```csharp
new GroupActivityCompletionResponse(
    completion.Id,
    completion.UserId,
    user.DisplayName,
    completion.OccurrenceDate,
    completion.CompletedAt,
    completion.XpAwarded)
```

Authorization must be checked before querying so non-members cannot infer rows.

- [ ] **Step 5: Run unit and integration completion suites.**

```powershell
dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~CompleteOccurrenceUseCaseTests|FullyQualifiedName~ActivityCompletion"
dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter "FullyQualifiedName~ActivityCompletionTests|FullyQualifiedName~GroupActivityTests"
```

Expected: all selected tests pass, including the previous 20-request concurrency test.

- [ ] **Step 6: Commit completion support.**

```powershell
git add src/Questify.Application/UseCases/Activities src/Questify.Application/Abstractions src/Questify.Application/DTOs src/Questify.Infrastructure/Repositories src/Questify.Infrastructure/Queries src/Questify.Application/DependencyInjection.cs src/Questify.Infrastructure/DependencyInjection.cs tests/Questify.UnitTests/Application/CompleteOccurrenceUseCaseTests.cs tests/Questify.IntegrationTests/ActivityCompletionTests.cs tests/Questify.IntegrationTests/GroupActivityTests.cs
git commit -m "feat: complete group activities independently"
```

---

### Task 6: Add group completion endpoint and combined agenda

**Files:**
- Modify: `src/Questify.API/Controllers/GroupActivitiesController.cs`
- Modify: `src/Questify.API/Contracts/Groups/GroupActivityContracts.cs`
- Modify: `src/Questify.Application/DTOs/AgendaDtos.cs`
- Modify: `src/Questify.Infrastructure/Queries/AgendaQueries.cs`
- Modify: `src/Questify.API/Contracts/Users/*` only if agenda response contracts are separate
- Test: `tests/Questify.UnitTests/Application/AgendaTests.cs`
- Test: `tests/Questify.IntegrationTests/HistoryAndAgendaTests.cs`
- Test: `tests/Questify.IntegrationTests/GroupActivityTests.cs`

**Interfaces:**
- Consumes: Task 5 completion query and existing agenda occurrence/status calculation.
- Produces: `GET /api/v1/groups/{groupId}/activities/{activityId}/completions` and agenda entries for active group activities.

- [ ] **Step 1: Write failing agenda and completion-query integration tests.**

Cover:

```csharp
[Fact]
public async Task GroupActivityCompletions_ListsEachMemberSeparately()
{
    await CompleteAsAsync(firstMemberClient, activityId);
    await CompleteAsAsync(secondMemberClient, activityId);

    var response = await leaderClient.GetAsync(
        $"/api/v1/groups/{groupId}/activities/{activityId}/completions");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var items = await response.Content.ReadFromJsonAsync<GroupCompletionResponse[]>();
    Assert.Equal(2, items!.Length);
    Assert.Equal(
        new[] { firstMemberId, secondMemberId }.OrderBy(id => id),
        items.Select(item => item.UserId).OrderBy(id => id));
}
```

Add tests that personal and group items coexist in `/users/me/agenda`, group items use the authenticated user’s local date, archived/removed group activities disappear, and out-of-range/inverted date parameters preserve existing error codes.

- [ ] **Step 2: Run focused tests and verify they fail.**

```powershell
dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~AgendaTests
dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter "FullyQualifiedName~HistoryAndAgendaTests|FullyQualifiedName~GroupActivityTests"
```

Expected: group completion route is missing and agenda currently filters only `OwnerUserId`.

- [ ] **Step 3: Add the completion query route.**

Implement a `GET` action under the nested controller that:

1. requires active membership;
2. verifies the activity belongs to the requested active group;
3. calls `IGroupActivityCompletionQueries`;
4. returns `200` with member-identifying completion projections;
5. returns `404` for non-members, archived groups, archived activities, or mismatched IDs.

- [ ] **Step 4: Extend agenda loading without duplicating activity rows.**

Replace the owner-only predicate with:

```csharp
activity.Status == ActivityStatus.Active
&& (
    activity.OwnerUserId == userId
    || dbContext.GroupMembers.Any(member =>
        member.GroupId == activity.GroupId
        && member.UserId == userId
        && activity.GroupId != null
        && dbContext.Groups.Any(group =>
            group.Id == member.GroupId && group.ArchivedAt == null)))
```

Keep the existing occurrence/status projection and completion-key query keyed by the authenticated user. Add `Scope` and nullable `GroupId` to `AgendaItem`, then map them in the API contract while preserving existing personal JSON semantics.

- [ ] **Step 5: Run agenda/history regression tests.**

```powershell
dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~AgendaTests|FullyQualifiedName~CompleteOccurrenceUseCaseTests"
dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter "FullyQualifiedName~HistoryAndAgendaTests|FullyQualifiedName~GroupActivityTests"
```

Expected: selected suites pass and personal agenda snapshots/expectations remain unchanged except for the additive scope fields approved by the contract.

- [ ] **Step 6: Commit query and agenda support.**

```powershell
git add src/Questify.API/Controllers/GroupActivitiesController.cs src/Questify.API/Contracts/Groups/GroupActivityContracts.cs src/Questify.Application/DTOs/AgendaDtos.cs src/Questify.Infrastructure/Queries/AgendaQueries.cs tests/Questify.UnitTests/Application/AgendaTests.cs tests/Questify.IntegrationTests/HistoryAndAgendaTests.cs tests/Questify.IntegrationTests/GroupActivityTests.cs
git commit -m "feat: expose group completions and agenda"
```

---

### Task 7: Complete documentation, traceability, and focused regression coverage

**Files:**
- Modify: `Docs/03_REGRAS_DE_DOMINIO.md`
- Modify: `Docs/04_API.md`
- Modify: `Docs/06_PLANO_DE_IMPLEMENTACAO.md`
- Modify: `Docs/08_EVOLUCOES_FUTURAS.md`
- Modify: `RASTREABILIDADE.md` if the repository’s traceability matrix contains the phase entries
- Test: any remaining focused unit/integration files required by uncovered design criteria

**Interfaces:**
- Consumes: implemented routes, error mappings, migration, and test names from Tasks 1–6.
- Produces: documentation that no longer labels Phase 7 as future and explicitly preserves Phases 5 and 8 as future.

- [ ] **Step 1: Build a requirement checklist from `Docs/FASE_7_DESIGN.md`.**

The checklist must explicitly map every requirement to a test or implementation location:

| Requirement | Evidence |
|---|---|
| leader-only management | `GroupActivityTests` authorization cases |
| member-only visibility | `GroupActivityAccessTests` and integration cases |
| independent completion/XP | `GroupActivityTests` plus completion transaction tests |
| late member no retroactive XP | integration test with invitation acceptance after completion |
| group/member timezone split | update and completion timezone tests |
| combined agenda | `HistoryAndAgendaTests` |
| active-group limit | create group activity limit test |
| re-evaluation RN-35 | group update evaluator tests |
| no achievements/ranking | docs and absence of handlers/endpoints |

- [ ] **Step 2: Update the domain rules and API contract.**

Document:

1. `Activity.GroupId` scope and owner/group XOR;
2. nested group activity routes;
3. generic completion route behavior for group activities;
4. group completion projection;
5. agenda `scope` and `groupId`;
6. exact `403`, `404`, `409`, `422`, and `503` mappings;
7. timezone rules and late-member behavior.

- [ ] **Step 3: Update the macro plan and future-evolution document.**

Mark Phase 7 included and implementation status accurately. Keep Phase 5 and Phase 8 marked as future and explicitly state that group activities do not imply ranking or achievement handling.

- [ ] **Step 4: Run documentation consistency checks.**

```powershell
git diff --check
rg -n "Fase 7.*futura|atividades de grupo.*futura|ranking|conquistas" .\Docs
```

Expected: no document claims Phase 7 is future; references to ranking/conquistas remain only as deferred scope where intended.

- [ ] **Step 5: Commit documentation and traceability.**

```powershell
git add Docs RASTREABILIDADE.md
git commit -m "docs: document group activities delivery scope"
```

---

### Task 8: Run full verification and close the phase

**Files:**
- Modify only files exposed by verification failures from Tasks 1–7.
- Update: `.superpowers/sdd/progress.md` with the approved Phase 7 status if the SDD ledger remains the project status source.

**Interfaces:**
- Consumes: all implementation and documentation tasks.
- Produces: fresh evidence for build, unit tests, integration tests, diff cleanliness, and requirement coverage.

- [ ] **Step 1: Run the individual project builds.**

```powershell
dotnet build .\src\Questify.Domain\Questify.Domain.csproj --no-restore
dotnet build .\src\Questify.Application\Questify.Application.csproj --no-restore
dotnet build .\src\Questify.Infrastructure\Questify.Infrastructure.csproj --no-restore
dotnet build .\src\Questify.API\Questify.API.csproj --no-restore
```

Expected: all commands exit 0 with no warnings treated as errors.

- [ ] **Step 2: Run all unit tests.**

```powershell
dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --no-build
```

Expected: 0 failures.

- [ ] **Step 3: Run all integration tests.**

```powershell
dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --no-build
```

Expected: 0 failures; Testcontainers PostgreSQL starts successfully and rate-limit isolation remains stable.

- [ ] **Step 4: Run final repository checks.**

```powershell
git diff --check
git status --short
```

Expected: no whitespace errors. Do not stage or revert unrelated pre-existing SDD reports or the untracked `src/Questify.API/Properties/launchSettings.json` unless the user explicitly requests cleanup.

- [ ] **Step 5: Validate the requirements line by line.**

Confirm every row in the Task 7 checklist has a passing test or documented implementation evidence. If any row lacks evidence, add the smallest focused test before closing the phase.

- [ ] **Step 6: Commit the phase ledger update.**

```powershell
git add .superpowers/sdd/progress.md
git commit -m "chore: close phase 7 verification"
```

Do not claim the phase is complete until the fresh commands above have been run and their exit codes/output confirm the result.
