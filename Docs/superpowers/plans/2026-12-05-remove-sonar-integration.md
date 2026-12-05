# Remove Sonar Integration Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Remove the Sonar analyzer integration and Sonar-specific suppressions while preserving built-in .NET analyzers, runtime behavior, and existing delivery checks.

**Architecture:** Remove the Sonar package and `SonarLint.xml` inputs from each production project, then remove only `Sxxx` configuration and attributes. Keep `CodeMetricsConfig.txt`, `CA1502`, `CA1506`, and all other .NET analyzer settings unchanged. Update the two architecture/process documents that currently describe Sonar as active.

**Tech Stack:** .NET 8, MSBuild, C# analyzers, PowerShell, xUnit, PostgreSQL integration tests.

## Global Constraints

- Do not change runtime behavior, public contracts, APIs, persistence, or tests except where a test contains a Sonar-only suppression.
- Remove `SonarAnalyzer.CSharp`, `SonarLint.xml`, and active `Sxxx` configuration.
- Preserve `CodeMetricsConfig.txt`, built-in .NET analyzers, `CA1502`, `CA1506`, and non-Sonar `SuppressMessage` attributes.
- Preserve unrelated pre-existing worktree changes in `.superpowers\sdd\*.md` and `src\Questify.API\Properties\launchSettings.json`.
- Validate project builds individually because the checked-in `.slnx` is not supported by the installed SDK.

---

### Task 1: Remove Sonar project and configuration inputs

**Files:**
- Modify: `src\Questify.API\Questify.API.csproj`
- Modify: `src\Questify.Application\Questify.Application.csproj`
- Modify: `src\Questify.Domain\Questify.Domain.csproj`
- Modify: `src\Questify.Infrastructure\Questify.Infrastructure.csproj`
- Modify: `.editorconfig`
- Delete: `SonarLint.xml`

**Interfaces:**
- Consumes: Existing project package and `AdditionalFiles` item groups.
- Produces: Production projects that no longer load SonarAnalyzer or SonarLint configuration while retaining `CodeMetricsConfig.txt`.

- [ ] **Step 1: Write the configuration regression check**

Create a temporary PowerShell check in the command line, not a committed file:

```powershell
$projects = @(
  'src\Questify.API\Questify.API.csproj',
  'src\Questify.Application\Questify.Application.csproj',
  'src\Questify.Domain\Questify.Domain.csproj',
  'src\Questify.Infrastructure\Questify.Infrastructure.csproj'
)
foreach ($project in $projects) {
  $content = Get-Content -Raw $project
  if ($content -match 'SonarAnalyzer|SonarLint') { throw "$project still references Sonar" }
  if ($content -notmatch 'CodeMetricsConfig.txt') { throw "$project lost CodeMetricsConfig" }
}
```

- [ ] **Step 2: Run the check before implementation**

Run the command above. Expected: it fails because each project currently references Sonar.

- [ ] **Step 3: Remove Sonar inputs**

For each project, remove the complete `PackageReference` block for `SonarAnalyzer.CSharp` and the `AdditionalFiles` line for `SonarLint.xml`. Keep the `CodeMetricsConfig.txt` line unchanged.

Delete `SonarLint.xml`.

In `.editorconfig`, remove only these active Sonar diagnostic entries:

```ini
dotnet_diagnostic.S138.severity = error
dotnet_diagnostic.S107.severity = error
dotnet_diagnostic.S134.severity = error
dotnet_diagnostic.S104.severity = error
```

Keep all `CA1502`, `CA1506`, and unrelated analyzer entries unchanged.

- [ ] **Step 4: Run the configuration check**

Run the PowerShell check from Step 1. Expected: it passes for all four projects and confirms `CodeMetricsConfig.txt` remains.

- [ ] **Step 5: Commit**

```powershell
git add -- src\Questify.API\Questify.API.csproj src\Questify.Application\Questify.Application.csproj src\Questify.Domain\Questify.Domain.csproj src\Questify.Infrastructure\Questify.Infrastructure.csproj .editorconfig
git rm -- SonarLint.xml
git commit -m "build: remove Sonar analyzer integration"
```

### Task 2: Remove Sonar suppressions and update documentation

**Files:**
- Modify: all `src\**\*.cs` files containing `S107` or `S138` suppressions
- Modify: `Docs\01_ARQUITETURA.md`
- Modify: `Docs\06_PLANO_DE_IMPLEMENTACAO.md`
- Modify: `Docs\07_INSTRUCOES_PARA_O_AGENTE.md`
- Modify: `Docs\FASE_2_IMPLEMENTATION_PLAN.md`

**Interfaces:**
- Consumes: Source attributes and documentation references to the removed Sonar integration.
- Produces: No active `Sxxx` suppression attributes or documentation claims that Sonar is configured.

- [ ] **Step 1: Write the source/documentation regression checks**

Use these searches before editing:

```powershell
rg --line-number --glob "*.cs" "SuppressMessage.*S[0-9]{3}|S107|S138|S134|S104" src tests
rg --line-number "SonarAnalyzer|SonarLint|SonarLint.xml|S107|S138|S134|S104" Docs .editorconfig *.csproj src tests
```

Expected: matches exist before implementation.

- [ ] **Step 2: Remove only `Sxxx` attributes**

Delete complete `SuppressMessage` attributes whose rule is `S107` or `S138`, including fully-qualified `System.Diagnostics.CodeAnalysis.SuppressMessage` forms. Do not remove adjacent attributes or any `CA...` suppression.

Do not edit migration files merely because their historical content contains analyzer-related text; only source attributes are in scope.

- [ ] **Step 3: Update documentation**

In `Docs\01_ARQUITETURA.md`, remove the file-tree entry, package table entry, and Sonar-specific section from the quality configuration. State that built-in .NET analyzers and `CodeMetricsConfig.txt` remain active.

In `Docs\06_PLANO_DE_IMPLEMENTACAO.md`, remove `SonarLint.xml` and `SonarAnalyzer.CSharp` from the quality-check list while retaining `.editorconfig`, `CodeMetricsConfig.txt`, and the architecture test.

In `Docs\07_INSTRUCOES_PARA_O_AGENTE.md`, remove the instruction that specifically requires preserving SonarLint configuration; retain the general quality limits and the instruction not to weaken analyzer configuration.

In `Docs\FASE_2_IMPLEMENTATION_PLAN.md`, remove Sonar from the technology list.

- [ ] **Step 4: Run source/documentation checks**

```powershell
if (rg --glob "*.cs" "SuppressMessage.*S[0-9]{3}|S107|S138|S134|S104" src tests) { throw "Sonar references remain in source" }
if (rg "SonarAnalyzer|SonarLint|SonarLint.xml|S107|S138|S134|S104" Docs .editorconfig *.csproj src tests) { throw "Active Sonar references remain" }
if (-not (rg "CA1502|CA1506" .editorconfig src)) { throw "Built-in code metrics configuration was removed" }
```

Expected: the first two checks find no active references; the third confirms retained .NET metrics.

- [ ] **Step 5: Commit**

```powershell
git add -- src Docs .editorconfig
git commit -m "chore: remove Sonar suppressions and documentation"
```

### Task 3: Build and test the resulting configuration

**Files:**
- Create: `.superpowers\sdd\task-sonar-removal-report.md`
- Verify: `src\Questify.Domain\Questify.Domain.csproj`
- Verify: `src\Questify.Application\Questify.Application.csproj`
- Verify: `src\Questify.Infrastructure\Questify.Infrastructure.csproj`
- Verify: `src\Questify.API\Questify.API.csproj`
- Verify: `tests\Questify.UnitTests\Questify.UnitTests.csproj`
- Verify: `tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj`

**Interfaces:**
- Consumes: The project configuration and source/documentation changes from Tasks 1–2.
- Produces: Fresh build/test evidence that Sonar removal did not break compilation or behavior.

- [ ] **Step 1: Build all production projects**

```powershell
dotnet build .\src\Questify.Domain\Questify.Domain.csproj --no-restore
dotnet build .\src\Questify.Application\Questify.Application.csproj --no-restore
dotnet build .\src\Questify.Infrastructure\Questify.Infrastructure.csproj --no-restore
dotnet build .\src\Questify.API\Questify.API.csproj --no-restore
```

Expected: all four commands exit 0. Existing restore/feed limitations must be recorded rather than bypassed by changing package sources.

- [ ] **Step 2: Run unit tests**

```powershell
dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --no-build
```

Expected: all unit tests pass with zero failures.

- [ ] **Step 3: Run focused integration tests**

```powershell
dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --no-build --filter "FullyQualifiedName~GroupActivityTests|FullyQualifiedName~HistoryAndAgendaTests"
```

Expected: the focused Phase 7 suite passes; report any PostgreSQL schema setup limitation separately from assertion failures.

- [ ] **Step 4: Run repository checks**

```powershell
git diff --check
git status --short
```

Expected: no whitespace errors; unrelated pre-existing worktree changes remain unstaged.

- [ ] **Step 5: Commit validation evidence**

Record the exact build/test counts and any environment limitations in the task report, then commit only the report and directly related changes:

```powershell
git add -- .superpowers\sdd\task-sonar-removal-report.md
git commit -m "test: validate Sonar removal"
```
