# Phase 3 — Task 6 report

## Status

Implementação concluída no slice Application de criação de atividade pessoal. Controllers e endpoints de gerenciamento permanecem fora do escopo.

## TDD evidence

### RED

Command:

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~CreateActivityUseCaseTests"
```

Result: **falhou como esperado** durante a compilação, porque `CreateActivityUseCase`, seus contratos e o namespace de atividades ainda não existiam. A primeira versão também revelou que o projeto não referencia Moq; os testes foram ajustados para doubles manuais, sem alterar dependências.

### GREEN

Focused creation tests:

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~CreateActivityUseCaseTests"
```

Result: **7 passed, 0 failed**.

Application tests:

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~CreateActivityUseCaseTests|FullyQualifiedName~Application"
```

Result: **58 passed, 0 failed**.

Full UnitTests Release:

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore
```

Result: **460 passed, 0 failed**.

Relevant builds:

```powershell
dotnet build src\Questify.Application\Questify.Application.csproj --configuration Release --no-restore
dotnet build src\Questify.Infrastructure\Questify.Infrastructure.csproj --configuration Release --no-restore
dotnet build src\Questify.API\Questify.API.csproj --configuration Release --no-restore
```

Result: all three builds succeeded with **0 warnings and 0 errors**. The `.slnx` file was not accepted by the installed MSBuild invocation (`MSB4068`), so project builds were used instead.

## Files changed

- `src\Questify.Application\DTOs\ActivityRequests.cs`
- `src\Questify.Application\DTOs\ActivityDtos.cs`
- `src\Questify.Application\Validators\ActivityRequestValidator.cs`
- `src\Questify.Application\UseCases\Activities\CreateActivityUseCase.cs`
- `src\Questify.Application\DependencyInjection.cs`
- `tests\Questify.UnitTests\Application\CreateActivityUseCaseTests.cs`
- `.superpowers\sdd\phase3-task-6-report.md`

## Implemented behavior

- Strict request validation and normalization, including recurrence validation.
- Authenticated current user is both owner and creator.
- Active personal activity limit of 100 is checked before evaluator invocation.
- External evaluator runs before the transaction.
- Evaluator output is normalized and validated through the existing validator.
- Accepted weight/difficulty, justification, confidence, provider, model, criteria version, hash and calculated XP are persisted.
- Input hash uses normalized fields and the evaluator criteria version.
- XP is calculated only with the existing `XpCalculator`; the command has no client XP property.
- Activity and its evaluation are added atomically through `IUnitOfWork.ExecuteInTransactionAsync`.
- Evaluator failures and validation failures occur before persistence.
- DI registration added for `CreateActivityUseCase`.

## Self-review

- No controllers or management endpoints were added.
- No pre-existing report files were changed.
- No dependency manifest changes were needed.
- Tests cover accepted evaluator values, XP, AI failure, active limit, owner/creator, normalized hash, UTC timestamps, invalid request, transaction call and no client XP.

## Concerns

- HTTP rate-limit metadata remains an endpoint/API concern and is intentionally not added before controllers, consistent with Task 6 scope.
- Solution-level build could not run because the installed `dotnet build` does not recognize the repository `.slnx`; all affected projects built successfully.

## Review-fix evidence

The Task 6 review findings were fixed on the current branch:

1. `CreateActivityCommand` validation now uses `FluentValidation` through
   `ActivityRequestValidator : AbstractValidator<CreateActivityCommand>`.
   The validator preserves the existing normalized command values and maps
   validation failures to the stable application `ValidationException`
   (`validation_error`) expected by the middleware and tests. The minimal
   `FluentValidation` package reference was added to
   `Questify.Application.csproj`.
2. `ActivityEvaluationResultValidator` is registered in the application
   container and exposed through `IActivityEvaluationResultValidator`.
   `CreateActivityUseCase` receives that abstraction and no longer constructs
   the evaluator validator, so DI substitutions remain possible.
3. Focused regression tests now prove that invalid evaluator output does not
   enter the transaction, unauthenticated users are rejected before
   persistence, a transaction-start failure does not invoke repository
   persistence, and the injected evaluator validator is actually called.

## Review-fix TDD and verification

RED was observed by running the focused creation tests immediately after
adding the regression tests: compilation failed because the new injectable
validator abstraction did not yet exist. After implementation, the focused
suite passed with **11 passed, 0 failed**.

Additional verification:

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~CreateActivityUseCaseTests|FullyQualifiedName~Application"
```

Result: **62 passed, 0 failed**.

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~QualityRulesTests"
```

Result: **4 passed, 0 failed**.

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore
```

Result: **464 passed, 0 failed**.

Release builds for Application, Infrastructure and API all completed with
**0 warnings and 0 errors**. Self-review found no controller changes,
management behavior changes, unrelated dependency changes, or unresolved
review findings. The only build limitation remains the pre-existing
`.slnx` incompatibility documented above.

## Remaining review-fix evidence — injected time provider

`CreateActivityUseCase` now consumes the registered `TimeProvider` and uses
`GetUtcNow()` for request date handling and entity timestamps; the direct
`TimeProvider.System` call was removed. Because the constructor dependency
quality rule allows at most five parameters, evaluator invocation and result
validation are composed behind the new `IActivityEvaluationService`, while
the existing evaluator/validator DI registrations remain intact.

The regression test
`ExecuteAsync_UsesInjectedTimeProviderForTimestampsAndDateHandling` uses
`FixedTimeProvider` and asserts deterministic UTC `CreatedAt` and `UpdatedAt`
values.

Verification:

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~CreateActivityUseCaseTests"
```

Result: **12 passed, 0 failed**.

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~QualityRulesTests"
```

Result: **4 passed, 0 failed**.

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore
```

Result: **465 passed, 0 failed**.

Application, Infrastructure and API Release builds completed with **0
warnings and 0 errors**.
