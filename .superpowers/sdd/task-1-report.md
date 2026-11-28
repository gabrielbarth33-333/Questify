# Task 1 Report — Questify Phase 0

## Status
DONE_WITH_CONCERNS

## Commit Hashes
- `ccb4584` — `chore(phase-0): scaffold clean architecture solution`

## What Was Delivered
- Added clean-architecture project layout:
  - `src/Questify.Domain`
  - `src/Questify.Application`
  - `src/Questify.Infrastructure`
  - `src/Questify.API`
  - `tests/Questify.UnitTests`
  - `tests/Questify.IntegrationTests`
- Updated solution file `26E4_3.slnx` to include only the 6 new projects (removed root web project from active solution).
- Updated `26E4_3.csproj` from Web SDK to non-entrypoint SDK placeholder.
- Added marker types:
  - `DomainMarker`
  - `ApplicationMarker`
  - `InfrastructureMarker`
  - `ApiMarker`
- Added architecture tests in:
  - `tests/Questify.UnitTests/Architecture/ProjectDependencyTests.cs`
  - Includes:
    - `Domain_DoesNotReferenceForbiddenAssemblies` (exact brief assertion)
    - Dependency direction checks for Application, Infrastructure, and API.

## TDD Evidence

### RED (before scaffolding)
Command:
```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj -p:RestoreIgnoreFailedSources=true
```
Result: **FAIL** (expected red) with missing namespaces/types (`Questify.Domain`, `Questify.Application`, `Questify.Infrastructure`, `Questify.API`, `FactAttribute`), proving architecture test could not pass before scaffolding.

### GREEN (focused rerun after implementation)
Command:
```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj -p:RestoreIgnoreFailedSources=true
```
Result: **PASS**
- Failed: 0
- Passed: 5
- Total: 5

### Full test run
Command:
```powershell
dotnet test 26E4_3.slnx -p:RestoreIgnoreFailedSources=true
```
Result: **PASS**
- UnitTests: Passed 5/5
- IntegrationTests: project builds; no tests discovered yet (0 executed).

## Concerns
1. Local/private NuGet feed `https://pkgs.dev.azure.com/neomode/_packaging/NeoNuget%40Local/nuget/v3/index.json` returns `401 Unauthorized` in this environment.
2. To execute restore/test successfully, it was necessary to run with:
   - `-p:RestoreIgnoreFailedSources=true`
3. Running the exact brief command without that property fails at restore due to the unauthorized feed in this machine context.

---

## Task 1 Fix Report — Important Finding (All six assemblies)

### Changed files
- `tests/Questify.UnitTests/Architecture/ProjectDependencyTests.cs`
- `tests/Questify.UnitTests/Questify.UnitTests.csproj`
- `tests/Questify.IntegrationTests/IntegrationTestsMarker.cs`

### Exact commands run
```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~ProjectDependencyTests" -p:RestoreIgnoreFailedSources=true
dotnet test 26E4_3.slnx -p:RestoreIgnoreFailedSources=true
```

### Command outputs (exact key results)
- Architecture tests command:
  - `Aprovado!  – Com falha:     0, Aprovado:     5, Ignorado:     0, Total:     5`
  - Build output confirms six assemblies built including:
    - `Questify.Domain.dll`
    - `Questify.Application.dll`
    - `Questify.Infrastructure.dll`
    - `Questify.API.dll`
    - `Questify.IntegrationTests.dll`
    - `Questify.UnitTests.dll`
- Full solution tests command:
  - Integration test project builds and runs with no discovered tests:
    - `Não há nenhum teste disponível ... Questify.IntegrationTests.dll`
  - Unit tests pass:
    - `Aprovado!  – Com falha:     0, Aprovado:     5, Ignorado:     0, Total:     5`
- Both commands emitted `NU1900` warnings for the private Azure Artifacts feed, and succeeded with `-p:RestoreIgnoreFailedSources=true`.

### Commit hash
- `7185f69`

---

## Task 1 Contradiction Resolution — Remove UnitTests -> IntegrationTests Reference

### Changed files
- `tests/Questify.UnitTests/Questify.UnitTests.csproj`
- `tests/Questify.UnitTests/Architecture/ProjectDependencyTests.cs`

### Exact commands run
```powershell
dotnet test 26E4_3.slnx -p:RestoreIgnoreFailedSources=true
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~ProjectDependencyTests" -p:RestoreIgnoreFailedSources=true
```

### Command outputs (exact key results)
- Full solution test:
  - `Questify.IntegrationTests -> ...\Questify.IntegrationTests.dll`
  - `Aprovado!  – Com falha:     0, Aprovado:     5, Ignorado:     0, Total:     5, Duração: 76 ms - Questify.UnitTests.dll (net8.0)`
- Focused architecture test:
  - `Aprovado!  – Com falha:     0, Aprovado:     5, Ignorado:     0, Total:     5, Duração: 9 ms - Questify.UnitTests.dll (net8.0)`
- Both commands emitted `NU1900` warnings for the private Azure Artifacts feed.

### Validation flow note
- `ProjectDependencyTests` now loads `Questify.IntegrationTests.dll` dynamically from built output.
- To guarantee the sixth assembly is available without a project reference, run full solution build/test first (as above), then focused architecture tests.

### Commit hash
- `25084e1b508f2d28d922834f9e147424bc78b8f6`
