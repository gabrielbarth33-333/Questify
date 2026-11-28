# Task 3 Report — Questify Phase 1

## Scope
- Implement Task 3 on `master` using Task 2 DI baseline (commit `8f06fcc`).
- Deliver a versioned PBKDF2-HMAC-SHA256 password hasher.
- Follow TDD (failing test first, then minimal implementation).
- Avoid unrelated changes (including `src\Questify.API\Properties\`).

## Commands Executed and Outputs

1) Read requirements
```powershell
view C:\Users\gabriel\source\repos\26E4_3\.superpowers\sdd\task-3-brief.md
```
Result: Confirmed required files, format `v1.<iterations>.<saltBase64>.<hashBase64>`, and test/build expectations.

2) Baseline repository check
```powershell
git --no-pager status --short
```
Output included pre-existing untracked files under `.superpowers\sdd\*` and `src/Questify.API/Properties/`.

3) RED: add failing tests first
- Created `tests\Questify.UnitTests\Infrastructure\PasswordHasherTests.cs` with:
  - `HashingSamePasswordTwiceProducesDifferentHashes`
  - `VerifyInvalidEncodedHashReturnsFalse` (malformed/version/invalid base64/out-of-range iterations)

4) RED verification (expected failure)
```powershell
dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~PasswordHasher
```
Key output:
```text
error CS0234: O nome de tipo ou namespace "Authentication" não existe no namespace "Questify.Infrastructure"
```
Status: **FAIL as expected** (hasher not implemented).

5) Implement minimal hasher + DI registration
- Added `src\Questify.Infrastructure\Authentication\PasswordHasher.cs`
  - Salt: `RandomNumberGenerator.Fill`
  - KDF: `Rfc2898DeriveBytes.Pbkdf2` with SHA256, 600000 iterations
  - Format: `v1.<iterations>.<saltBase64>.<hashBase64>`
  - Verify: parse/validate input; reject malformed/unsupported/base64/range problems with `false`
  - Compare: `CryptographicOperations.FixedTimeEquals`
- Updated `src\Questify.Infrastructure\DependencyInjection.cs`
  - `services.AddScoped<IPasswordHasher, PasswordHasher>();`

6) First GREEN attempt (failed on analyzer)
```powershell
dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~PasswordHasher
```
Key output:
```text
error CA1502: 'Verify' tem uma complexidade ciclomática de '10'
```
Action: Refactored parsing into helper `TryParseEncodedHash` (behavior unchanged).

7) GREEN verification (focused)
```powershell
dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~PasswordHasher
```
Output:
```text
Aprovado! – Com falha: 0, Aprovado: 11, Ignorado: 0, Total: 11
```

8) Full unit suite
```powershell
dotnet test tests\Questify.UnitTests --configuration Release
```
Output:
```text
Aprovado! – Com falha: 0, Aprovado: 70, Ignorado: 0, Total: 70
```

## Files Changed (Task 3)
- `src\Questify.Infrastructure\Authentication\PasswordHasher.cs` (new)
- `src\Questify.Infrastructure\DependencyInjection.cs` (modified)
- `tests\Questify.UnitTests\Infrastructure\PasswordHasherTests.cs` (new)
- `.superpowers\sdd\task-3-report.md` (this report)

## Self-Review
- Requirements coverage:
  - ✅ Versioned encoded hash format implemented.
  - ✅ PBKDF2-HMAC-SHA256 with 600k iterations implemented.
  - ✅ Secure salt generation and fixed-time verification compare used.
  - ✅ Invalid format/version/base64/iteration values return `false`.
  - ✅ DI registration added and persistence-related behavior unchanged.
- TDD evidence:
  - ✅ Test written first and observed failing.
  - ✅ Minimal implementation added.
  - ✅ Focused + full unit tests pass.

## Concerns / Notes
- Iteration range validation currently enforces `100000..1000000`; this intentionally includes 600000 and rejects weak/extreme values.
- Future algorithm/metadata changes should use a new format version (e.g., `v2`) instead of loosening `v1`.

## Task 3 Review Findings Fix (2026-11-28)

### Changes Applied
- Updated `src\Questify.Infrastructure\Authentication\PasswordHasher.cs`:
  - `TryDecodeBase64` now requires an expected decoded length and rejects anything else.
  - Salt decode must be exactly `16` bytes.
  - Hash decode must be exactly `32` bytes.
- Updated `tests\Questify.UnitTests\Infrastructure\PasswordHasherTests.cs`:
  - Added strict check that encoded iteration segment is exactly `600000`.
  - Added malformed-length cases for salt (`14`, `17` bytes) and hash (`29`, `30` bytes).

### Validation Commands and Exact Results
1. Focused PasswordHasher tests
```powershell
dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~PasswordHasher
```
```text
Aprovado!  – Com falha:     0, Aprovado:    15, Ignorado:     0, Total:    15, Duração: 239 ms - Questify.UnitTests.dll (net8.0)
```

2. Full unit test suite
```powershell
dotnet test tests\Questify.UnitTests --configuration Release
```
```text
Aprovado!  – Com falha:     0, Aprovado:    74, Ignorado:     0, Total:    74, Duração: 380 ms - Questify.UnitTests.dll (net8.0)
```

### Self-Review (Fix Pass)
- ✅ Review finding addressed: decoded salt/hash lengths are now exact (`16`/`32`) instead of non-empty.
- ✅ Regression coverage added for malformed decoded lengths and fixed iteration segment check (`600000`).
- ✅ Behavior preserved for valid hashes and invalid format handling (`false` for malformed inputs).
- ✅ Focused and full test runs are green after the fix.
