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
