# Task 3 Report — Questify Phase 0

## Status
DONE_WITH_CONCERNS

## Commit Hashes
- `37749b9` — `feat(phase-0): add application contracts and exceptions`

## Scope Delivered
- Added exception contract tests:
  - `tests/Questify.UnitTests/Application/ExceptionContractTests.cs`
- Added domain and application exception contracts:
  - `src/Questify.Domain/Exceptions/DomainException.cs`
  - `src/Questify.Application/Exceptions/ApplicationExceptionBase.cs`
  - `src/Questify.Application/Exceptions/ValidationException.cs`
  - `src/Questify.Application/Exceptions/UnauthorizedException.cs`
  - `src/Questify.Application/Exceptions/ForbiddenException.cs`
  - `src/Questify.Application/Exceptions/NotFoundException.cs`
  - `src/Questify.Application/Exceptions/ConflictException.cs`
  - `src/Questify.Application/Exceptions/ExternalServiceUnavailableException.cs`
- Added application abstractions:
  - `src/Questify.Application/Abstractions/IUnitOfWork.cs`
  - `src/Questify.Application/Abstractions/ICurrentUser.cs`

## TDD Evidence

### RED (failing first)
1. `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~ExceptionContractTests`
   - FAIL at restore with private feed NU1900.
2. `dotnet restore tests\Questify.UnitTests\Questify.UnitTests.csproj -p:RestoreIgnoreFailedSources=true -p:TreatWarningsAsErrors=false -p:NuGetAudit=false`
   - PASS (workaround applied).
3. `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore --filter FullyQualifiedName~ExceptionContractTests`
   - FAIL as expected with missing exception types:
     - `error CS0234: namespace "Questify.Application.Exceptions" does not exist`
     - `error CS0234: namespace "Questify.Domain.Exceptions" does not exist`

### GREEN
1. `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore --filter FullyQualifiedName~ExceptionContractTests`
   - PASS: `Com falha: 0, Aprovado: 3, Total: 3`

## Validation Runs and Outputs
1. Focused contracts:
   - `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore --filter FullyQualifiedName~ExceptionContractTests`
   - PASS: `Com falha: 0, Aprovado: 3, Total: 3`
2. Full unit suite:
   - `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore`
   - PASS: `Com falha: 0, Aprovado: 12, Total: 12`

## Concerns
1. Private feed remains unreachable in this environment (`NU1900` from `https://pkgs.dev.azure.com/neomode/_packaging/NeoNuget%40Local/nuget/v3/index.json`).
2. Restore workaround was required:
   - `-p:RestoreIgnoreFailedSources=true`
   - `-p:TreatWarningsAsErrors=false`
   - `-p:NuGetAudit=false`
3. All test executions after restore used `--no-restore`.
