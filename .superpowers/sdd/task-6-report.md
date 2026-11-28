# Task 6 Report — Questify Phase 1 Login

## Scope delivered
- Added login flow end-to-end (`POST /api/v1/auth/login`) with validator, use case, API contract, and controller wiring.
- Added login integration tests (success, wrong password, missing user parity, auth rate-limit with `Retry-After`).
- Kept `AuthResponse` contract unchanged.
- Updated docs (`README.md`) with register/login commands and required auth env vars.

## TDD evidence (RED → GREEN)

### 1) RED: wrote failing tests first
- Created: `tests/Questify.IntegrationTests/LoginTests.cs`

### 2) RED verification command
```powershell
dotnet test tests\Questify.IntegrationTests --configuration Release --filter FullyQualifiedName~LoginTests
```
Result (expected fail): `Com falha: 4, Aprovado: 0`
- `LoginWithRegisteredCredentials...` expected `200`, got `401`
- ProblemDetails parsing failed on empty body (pre-login-route behavior)
- Rate-limit test failed pre-implementation expectations

### 3) GREEN implementation
- Created `src/Questify.Application/Validators/LoginValidator.cs`
- Created `src/Questify.Application/UseCases/Users/LoginUseCase.cs`
- Created `src/Questify.API/Contracts/Auth/LoginRequest.cs`
- Updated `src/Questify.Application/DependencyInjection.cs` (register `LoginUseCase`)
- Updated `src/Questify.API/Controllers/AuthController.cs` (new `/login` action)
- Updated `src/Questify.API/Extensions/ServiceCollectionExtensions.cs` to emit `Retry-After` on 429

### 4) GREEN verification command
```powershell
dotnet test tests\Questify.IntegrationTests --configuration Release --filter FullyQualifiedName~LoginTests
```
Final result: `Com falha: 0, Aprovado: 4`

## Focused suites
### Focused unit
```powershell
dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~Authentication
```
Result: `Com falha: 0, Aprovado: 3`

### Focused integration
```powershell
dotnet test tests\Questify.IntegrationTests --configuration Release --filter FullyQualifiedName~LoginTests
```
Result: `Com falha: 0, Aprovado: 4`

## Full delivery gate (requested)
### Build
```powershell
dotnet build --configuration Release
```
Result: `Compilação com êxito. 0 Aviso(s), 0 Erro(s)`

### Unit tests (full)
```powershell
dotnet test tests\Questify.UnitTests --configuration Release
```
Result: `Com falha: 0, Aprovado: 78`

### Integration tests (full)
```powershell
dotnet test tests\Questify.IntegrationTests --configuration Release
```
Result: `Com falha: 0, Aprovado: 23`

### Compose validation
```powershell
docker compose config
```
Result: command succeeded (exit code 0), compose rendered; warnings indicate unset env vars in local shell defaults.

## Files changed
- `src/Questify.Application/Validators/LoginValidator.cs` (new)
- `src/Questify.Application/UseCases/Users/LoginUseCase.cs` (new)
- `src/Questify.Application/DependencyInjection.cs`
- `src/Questify.API/Contracts/Auth/LoginRequest.cs` (new)
- `src/Questify.API/Controllers/AuthController.cs`
- `src/Questify.API/Extensions/ServiceCollectionExtensions.cs`
- `tests/Questify.IntegrationTests/LoginTests.cs` (new)
- `README.md`
- `Docs/RELATORIO_FASE_0.md` (test totals updated)

## Self-review
- ✅ Missing user and wrong password both map to identical generic `401` ProblemDetails (`code/title/detail/type` parity).
- ✅ No password logging added and no user-enumeration detail exposed.
- ✅ JWT from login is validated in integration test using API-equivalent validation parameters.
- ✅ Auth rate-limit behavior now includes `Retry-After` header when returning `429`.
- ✅ No changes were made under `src\Questify.API\Properties\`.

## Concerns / notes
- `docker compose config` warns for unset env vars when `.env` is not populated in the current shell; this is expected in validation-only execution and did not fail the command.

## Task 6 review finding fix (rate-limit ProblemDetails)

### Root cause and contract alignment
- Root cause: `OnRateLimitRejected` only set `Retry-After`; it did not emit RFC 9457 `application/problem+json` body.
- Updated `ServiceCollectionExtensions` rejection handler to return 429 ProblemDetails with:
  - `type`: `https://questify.local/errors/rate_limit_exceeded`
  - `title`: `Limite de requisições excedido`
  - `detail`: `Muitas tentativas de autenticação. Tente novamente em instantes.`
  - `status`: `429`
  - `code`: `rate_limit_exceeded`
  - `traceId`: correlation trace id (from context item or `TraceIdentifier`)
- Preserved existing behavior: still returns `Retry-After` and 429 for auth throttling.

### TDD evidence (review fix)

#### RED (failing assertion added first)
Command:
```powershell
dotnet test tests\Questify.IntegrationTests --configuration Release --filter FullyQualifiedName~LoginTests
```
Result:
- `Com falha: 1, Aprovado: 3`
- Failure:
  - `Assert.StartsWith() Failure: String start does not match`
  - `String: null`
  - `Expected start: "application/problem+json"`

#### GREEN (implementation + re-run)
Command:
```powershell
dotnet test tests\Questify.IntegrationTests --configuration Release --filter FullyQualifiedName~LoginTests
```
Result:
- `Com falha: 0, Aprovado: 4`

### Required verification after fix

#### Full unit suite
Command:
```powershell
dotnet test tests\Questify.UnitTests --configuration Release
```
Result:
- `Com falha: 0, Aprovado: 78`

#### Full integration suite
Command:
```powershell
dotnet test tests\Questify.IntegrationTests --configuration Release
```
Result:
- `Com falha: 0, Aprovado: 23`

### Self-review (review fix)
- ✅ Auth throttling now returns RFC 9457 JSON ProblemDetails with expected contract fields (`type/title/status/detail/code/traceId`).
- ✅ `Retry-After` header behavior remains intact.
- ✅ `application/problem+json` content type asserted in integration test.
- ✅ Rate-limit response `traceId` is correlated and matches response header `traceId`.
