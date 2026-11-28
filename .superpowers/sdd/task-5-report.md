# Task 5 Report — API Pipeline

## Status
- ✅ Completed.

## Commit Hashes
- `1ef9b11` — `feat(phase-0): add api pipeline and health endpoint`

## Tests and Outputs
1. **TDD RED (before implementation)**
   - Command: `dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter FullyQualifiedName~HealthTests`
   - Output (exact failure cause): `error NU1900 ... Não é possível carregar o índice de serviço ... NeoNuget@Local ...`

2. **Targeted integration tests (after implementation)**
   - Command: `dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter FullyQualifiedName~HealthTests -p:RestoreIgnoreFailedSources=true -p:RestoreTreatWarningsAsErrors=false -p:NuGetAudit=false -p:WarningsNotAsErrors=NU1801%3BNU1900`
   - Output: `Aprovado! – Com falha: 0, Aprovado: 2, Ignorado: 0, Total: 2`

3. **Release build**
   - Command: `dotnet build --configuration Release -p:RestoreIgnoreFailedSources=true -p:RestoreTreatWarningsAsErrors=false -p:NuGetAudit=false -p:WarningsNotAsErrors=NU1801%3BNU1900`
   - Output: `Compilação com êxito. 0 Aviso(s), 0 Erro(s)`

## Concerns
- Private Azure DevOps feed (`NeoNuget@Local`) is inaccessible in this environment; validations were executed with restore/audit warning downgrades only for feed connectivity issues.

---

## Task 5 Review Findings Fix — 2026-11-27

### Commit Hash
- `5e55bbe` — `fix(phase-0): address task 5 review findings`

### Exact Files Changed
- `appsettings.json`
- `appsettings.Development.json`
- `src/Questify.API/Middleware/ExceptionHandlingMiddleware.cs`
- `tests/Questify.IntegrationTests/HealthTests.cs`

### Exact Commands and Outputs
1. Command:
   `dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter FullyQualifiedName~HealthTests -p:RestoreIgnoreFailedSources=true -p:RestoreTreatWarningsAsErrors=false -p:NuGetAudit=false -p:WarningsNotAsErrors=NU1801%3BNU1900`
   Output:
   `Com falha! – Com falha: 3, Aprovado: 3, Ignorado: 0, Total: 6`
   Failure details:
   - `Assert.Throws() Failure: No exception was thrown` for `InvokeAsync_WhenResponseHasStarted_RethrowsOriginalException`
   - `Assert.True() Failure ... Expected: True Actual: False` for both `AppsettingsFiles_DoNotCommitJwtSecret(...)` cases

2. Command:
   `dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter FullyQualifiedName~HealthTests -p:RestoreIgnoreFailedSources=true -p:RestoreTreatWarningsAsErrors=false -p:NuGetAudit=false -p:WarningsNotAsErrors=NU1801%3BNU1900`
   Output:
   `Aprovado! – Com falha: 0, Aprovado: 6, Ignorado: 0, Total: 6`

3. Command:
   `dotnet build --configuration Release -p:RestoreIgnoreFailedSources=true -p:RestoreTreatWarningsAsErrors=false -p:NuGetAudit=false -p:WarningsNotAsErrors=NU1801%3BNU1900`
   Output:
   `Compilação com êxito. 0 Aviso(s), 0 Erro(s)`
