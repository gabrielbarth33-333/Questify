# Phase 1 final fix report

Date: 2026-11-28

## Scope completed

1. `UserProgress.TotalXp` changed to `long` in domain and aligned tests.
2. PasswordHasher v1 verification now rejects iterations below `600000`.
3. `ai-evaluation` policy aligned to 20 requests/hour and safe IP fallback behavior; docs aligned.

## Files changed

- `src/Questify.Domain/Entities/UserProgress.cs`
- `tests/Questify.UnitTests/Domain/UserProgressTests.cs`
- `src/Questify.Infrastructure/Authentication/PasswordHasher.cs`
- `tests/Questify.UnitTests/Infrastructure/PasswordHasherTests.cs`
- `src/Questify.API/Extensions/ServiceCollectionExtensions.cs`
- `tests/Questify.IntegrationTests/HealthTests.cs`
- `Docs/04_API.md`

## Fix details

### 1) TotalXp bigint/long consistency

- Updated domain property: `public long TotalXp { get; private set; }`.
- Kept EF mapping/migrations/snapshot consistent with PostgreSQL `bigint` (`long` already present in migration/model snapshot).
- Added regression test asserting `UserProgress.TotalXp` type is `long`.
- Verified no int contract remains for `TotalXp`:
  - `rg "int\\s+TotalXp|Assert\\.Equal\\(0,\\s*progress\\.TotalXp\\)|total_xp\\s*=\\s*table\\.Column<int>" src tests`
  - Result: `No matches found.`

### 2) PasswordHasher iteration floor

- Changed `MinIterations` from `100_000` to `Iterations` (`600_000`).
- Preserved malformed-input behavior and existing checks.
- Added regression input with valid salt/hash lengths but `599999` iterations; verification returns `false`.

### 3) ai-evaluation policy and partitioning

- Updated `ai-evaluation` limiter:
  - `PermitLimit = 20`
  - `Window = TimeSpan.FromHours(1)`
- Updated partition resolver:
  - authenticated with identifier claim/name => `user:<id>`
  - authenticated without identifier => IP fallback
  - unauthenticated => IP fallback
- Updated `Docs/04_API.md` to document safe IP fallback.
- Added regression tests:
  - authenticated user without identifier falls back to IP
  - policy enforces 20 acquisitions per hour for one user partition (21st rejected)

## Validation commands and exact results

### Focused unit regressions

Command:
```powershell
dotnet test tests\Questify.UnitTests --configuration Release --filter "FullyQualifiedName~UserProgressTests|FullyQualifiedName~PasswordHasherTests"
```
Result:
```text
Aprovado!  – Com falha:     0, Aprovado:    19, Ignorado:     0, Total:    19, Duração: 236 ms - Questify.UnitTests.dll (net8.0)
```

### Focused integration regressions

Command:
```powershell
dotnet test tests\Questify.IntegrationTests --configuration Release --filter "FullyQualifiedName~AiEvaluationPartition|FullyQualifiedName~AiEvaluationRateLimitPolicy"
```
Result:
```text
Aprovado!  – Com falha:     0, Aprovado:     4, Ignorado:     0, Total:     4, Duração: 27 ms - Questify.IntegrationTests.dll (net8.0)
```

### Full unit suite

Command:
```powershell
dotnet test tests\Questify.UnitTests --configuration Release
```
Result:
```text
Aprovado!  – Com falha:     0, Aprovado:    80, Ignorado:     0, Total:    80, Duração: 339 ms - Questify.UnitTests.dll (net8.0)
```

### Full integration suite

Command:
```powershell
dotnet test tests\Questify.IntegrationTests --configuration Release
```
Result:
```text
Aprovado!  – Com falha:     0, Aprovado:    25, Ignorado:     0, Total:    25, Duração: 4 s - Questify.IntegrationTests.dll (net8.0)
```

### Release build

Command:
```powershell
dotnet build --configuration Release
```
Result:
```text
Compilação com êxito.
    0 Aviso(s)
    0 Erro(s)
```

### Config check

Command:
```powershell
docker compose config
```
Result:
```text
Succeeded (exit code 0). Compose rendered; environment-variable warnings shown for unset local shell variables.
```

## Self-review

- ✅ `TotalXp` domain type now matches PostgreSQL `bigint` (`long`) and tests guard against regression.
- ✅ No `int`-based `TotalXp` contract remains in source/tests.
- ✅ Password verification now rejects weak `< 600000` iteration hashes while keeping malformed-input safety behavior.
- ✅ ai-evaluation limiter is now `20/hour` and partitioning follows user-first with documented safe IP fallback.
- ✅ Focused and full validation suites passed in Release.
- ✅ No changes were made under `src\Questify.API\Properties\`.
