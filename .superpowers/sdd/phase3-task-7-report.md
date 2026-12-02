# Questify Phase 3 — Task 7 report

## Status

Implemented the HTTP creation slice for activities only. GET, PUT, archive, and evaluation-history endpoints were not added.

## TDD evidence

### RED

Added `ActivityCreationTests` before the API implementation and ran:

```powershell
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ActivityCreationTests"
```

Result: 8 expected endpoint failures returned `404 NotFound` because `ActivitiesController` did not exist; the unauthenticated case passed with `401`.

### GREEN

After implementing the contracts, controller, strict JSON handling, pipeline/rate-limit behavior, and error mapping, the same command passed:

```text
Aprovado: 9, Ignorado: 0, Total: 9
```

Covered scenarios:

- 201, Location, accepted values, evaluation, and XP
- invalid request → 400
- unknown `xpReward` → 400
- evaluator failure → 503 `ai_evaluation_unavailable`, with no activity persisted
- evaluator adjustment → `wasAdjusted`
- invalid recurrence → 422
- active activity limit → 422
- rate limit → 429 with `Retry-After`
- unauthenticated request → 401

## Additional validation

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~CreateActivityUseCaseTests"
```

Result: 12 passed.

```powershell
dotnet build src\Questify.API\Questify.API.csproj --configuration Release --no-restore
```

Result: succeeded with 0 warnings and 0 errors.

PostgreSQL/Testcontainers was available and the integration suite completed successfully.

## Files changed

- `src\Questify.API\Contracts\Activities\ActivityRequest.cs`
- `src\Questify.API\Contracts\Activities\ActivityResponse.cs`
- `src\Questify.API\Contracts\Activities\ActivityEvaluationResponse.cs`
- `src\Questify.API\Controllers\ActivitiesController.cs`
- `src\Questify.API\Extensions\ServiceCollectionExtensions.cs`
- `src\Questify.API\Extensions\ApplicationBuilderExtensions.cs`
- `src\Questify.API\Middleware\ExceptionHandlingMiddleware.cs`
- `tests\Questify.IntegrationTests\ActivityCreationTests.cs`
- this report

## Self-review

- Request contracts contain no `xpReward` or internal persistence fields.
- `JsonUnmappedMemberHandling.Disallow` rejects unknown JSON properties.
- Controller uses `[Authorize]`, the existing AI evaluation policy, and `CreatedAtAction`.
- Authentication and authorization now run before rate limiting so authenticated users are partitioned correctly and unauthenticated calls remain 401.
- Rate-limit details are generic and Portuguese; `Retry-After` is preserved.
- AI failures are mapped to the specified code without exception details or secrets.
- Existing unrelated report modifications were not staged.

## Concerns

The Location header now targets the resource URI. The temporary GET action only supplies route metadata and returns 404; Task 8 may replace it with full management behavior.

## Task 7 review-finding fix evidence

### RED

Strengthened `ActivityCreationTests` to assert that the Location path equals
`/api/v1/activities/{created-id}`. Before the route fix, the focused test failed:

```text
Expected: /api/v1/activities/{created-id}
Actual:   /api/v1/activities
```

### GREEN

Added a minimal `[HttpGet("{id:guid}")]` action and changed `CreatedAtAction`
to target it. The focused test then passed, followed by:

```text
ActivityCreationTests: 9 passed
CreateActivityUseCaseTests: 12 passed
Questify.API Release build: 0 warnings, 0 errors
```
