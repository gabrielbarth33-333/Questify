# Task 4 Report — Questify Phase 1

## Scope and assumptions
- Read requirements from `.superpowers/sdd/task-4-brief.md`.
- Implemented on current `master` checkout (no worktree).
- Kept existing unrelated user changes untouched, including `src/Questify.API/Properties/`.

## TDD execution log (commands + outputs)

1) **RED: added failing JWT tests first**
- Added `tests/Questify.UnitTests/Infrastructure/JwtTokenServiceTests.cs` referencing `JwtTokenService` and registration/config expectations.

2) **RED verification (focused run)**
- Command:
  - `dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~JwtTokenService`
- First output (test harness fix needed):
  - `error CS0535 ... TestHostEnvironment ... não implementa ... ContentRootFileProvider`
- Fixed test host env implementation.
- Re-ran same command.
- Expected failing reason observed:
  - `error CS0246: ... "JwtTokenService" não pode ser encontrado`

3) **GREEN: implemented minimal production code**
- Added `src/Questify.Infrastructure/Authentication/JwtTokenService.cs`
  - `JwtTokenService : ITokenService`
  - Required claims emitted: `sub`, `email`, `jti` (plus `ClaimTypes.NameIdentifier`).
  - Expiration computed from `Auth:AccessTokenMinutes`.
  - Added `JwtTokenConfiguration.FromConfiguration(...)` validation for:
    - `Jwt:Secret` exists and has at least 32 bytes
    - `Jwt:Issuer` exists
    - `Jwt:Audience` exists
    - `Auth:AccessTokenMinutes` > 0
- Updated `src/Questify.Infrastructure/DependencyInjection.cs`
  - JWT config now validated during infrastructure service registration.
  - Registered `ITokenService` while preserving Task 3 registrations (`IPasswordHasher`, `IUserRepository`).
- Updated `src/Questify.API/Extensions/ServiceCollectionExtensions.cs`
  - Reused `JwtTokenConfiguration.FromConfiguration(...)`.
  - Kept explicit JWT bearer validation settings (issuer, audience, signing key, lifetime, `ClockSkew = 1 minute`).
- Updated `src/Questify.Infrastructure/Questify.Infrastructure.csproj`
  - Added `System.IdentityModel.Tokens.Jwt`.

4) **GREEN verification (focused run)**
- Command:
  - `dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~JwtTokenService`
- Output:
  - `Aprovado! ... Aprovado: 4, Com falha: 0`

5) **Full unit verification**
- Command:
  - `dotnet test tests\Questify.UnitTests --configuration Release`
- Output:
  - `Aprovado! ... Total: 78, Com falha: 0`

## Files changed
- `src/Questify.Infrastructure/Authentication/JwtTokenService.cs` (new)
- `src/Questify.Infrastructure/DependencyInjection.cs`
- `src/Questify.Infrastructure/Questify.Infrastructure.csproj`
- `src/Questify.API/Extensions/ServiceCollectionExtensions.cs`
- `tests/Questify.UnitTests/Infrastructure/JwtTokenServiceTests.cs` (new)

## Requirement coverage self-review
- ✅ Added failing JWT tests before implementation.
- ✅ Observed RED failure due missing `JwtTokenService`.
- ✅ Implemented `JwtTokenService : ITokenService`.
- ✅ Missing/short JWT secrets fail during registration.
- ✅ Required token claims verified in tests (`sub`, `email`, `jti`).
- ✅ Required JWT bearer validation settings verified in tests.
- ✅ Focused and full unit tests completed and passing.
- ✅ Unrelated user changes were not touched.

## Concerns / follow-up notes
- No blockers for Task 4 scope.
- Integration auth-response checks for protected endpoints (401 missing/expired token) were not added because this checkout currently exposes only anonymous `health` endpoint; unit-level bearer configuration was validated instead.

## Task 4 review-fix update (JWT iat)

### Change made
- Updated `src/Questify.Infrastructure/Authentication/JwtTokenService.cs` to include required JWT `iat` claim using the token issue time from `TimeProvider`:
  - `new Claim(JwtRegisteredClaimNames.Iat, EpochTime.GetIntDate(issuedAt.UtcDateTime).ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64)`
- Updated `tests/Questify.UnitTests/Infrastructure/JwtTokenServiceTests.cs` with focused assertion that `iat` equals the expected issued-at unix timestamp.

### Focused JwtTokenService tests (exact result)
- Command:
  - `dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~JwtTokenService`
- Output:
  - `Aprovado!  – Com falha:     0, Aprovado:     4, Ignorado:     0, Total:     4, Duração: 136 ms - Questify.UnitTests.dll (net8.0)`

### Full unit suite (exact result)
- Command:
  - `dotnet test tests\Questify.UnitTests --configuration Release`
- Output:
  - `Aprovado!  – Com falha:     0, Aprovado:    78, Ignorado:     0, Total:    78, Duração: 325 ms - Questify.UnitTests.dll (net8.0)`

### Self-review
- ✅ JWT token now explicitly carries `iat` claim.
- ✅ `iat` value is tied to the exact issued-at instant from `TimeProvider` (deterministic in tests).
- ✅ Focused unit test verifies `iat` timestamp correctness (not just presence).
- ✅ Focused and full unit test commands pass in `Release` configuration.
- ✅ Changes are isolated to JwtTokenService/tests and task report only.
