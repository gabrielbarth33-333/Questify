# Task 5 Report — Questify Phase 1 (Registration)

## Scope
- Implemented Task 5 on current `master` checkout (no worktree).
- Read requirements from `.superpowers/sdd/task-5-brief.md`.
- Reused existing persistence/contracts from Tasks 1–4 (`User`, `UserProgress`, `IPasswordHasher`, `ITokenService`, JWT config).
- Kept unrelated user changes untouched, including `src\Questify.API\Properties\`.

## TDD log (commands + outputs)

### 1) RED — created registration integration tests first
- Added `tests/Questify.IntegrationTests/AuthenticationTests.cs` with:
  - `Register_CreatesUserProgressAndReturnsToken`
  - duplicate e-mail conflict code
  - duplicate username conflict code
  - invalid timezone validation error

### 2) RED verification — expected missing route/auth failure observed
- Command:
  - `dotnet test tests\Questify.IntegrationTests --configuration Release --filter FullyQualifiedName~AuthenticationTests`
- Output:
  - Tests failed before implementation with `Unauthorized` (route/use case not available under auth fallback), matching expected RED state.

### 3) GREEN implementation
- Added:
  - `src/Questify.Application/UseCases/Users/RegisterUserUseCase.cs`
  - `src/Questify.Application/Validators/RegisterUserValidator.cs`
  - `src/Questify.Application/DependencyInjection.cs`
  - `src/Questify.API/Contracts/Auth/RegisterRequest.cs`
  - `src/Questify.API/Controllers/AuthController.cs`
  - `tests/Questify.IntegrationTests/AuthenticationTests.cs`
- Modified:
  - `src/Questify.API/Extensions/ServiceCollectionExtensions.cs`
  - `src/Questify.API/Program.cs`
  - `src/Questify.Application/Questify.Application.csproj`
  - `src/Questify.Domain/Interfaces/IUserRepository.cs`
  - `src/Questify.Infrastructure/Repositories/UserRepository.cs`
  - `tests/Questify.IntegrationTests/HealthTests.cs`
  - `tests/Questify.IntegrationTests/Questify.IntegrationTests.csproj`

### 4) GREEN verification — focused registration suite
- Command:
  - `dotnet test tests\Questify.IntegrationTests --configuration Release --filter FullyQualifiedName~AuthenticationTests`
- Final output:
  - `Aprovado! – Com falha: 0, Aprovado: 4, Ignorado: 0, Total: 4`

### 5) Full verification — unit and integration suites
- Command:
  - `dotnet test tests\Questify.UnitTests --configuration Release`
- Output:
  - `Aprovado! – Com falha: 0, Aprovado: 78, Ignorado: 0, Total: 78`

- Command:
  - `dotnet test tests\Questify.IntegrationTests --configuration Release`
- Output:
  - `Aprovado! – Com falha: 0, Aprovado: 17, Ignorado: 0, Total: 17`

## Behavior delivered
- `POST /api/v1/auth/register` implemented in `AuthController` (`201 Created` + `AuthResponse`).
- Registration validates and normalizes e-mail/username to lowercase.
- Username validated with `^[a-z0-9_.]{3,30}$`.
- Password strength enforced (8–128 + upper/lower/digit/special).
- IANA timezone validation enforced; default `America/Sao_Paulo` when absent.
- User + UserProgress are created and persisted atomically with single `SaveChangesAsync`.
- Duplicate e-mail/username translated to stable 409 codes:
  - `email_already_registered`
  - `username_already_taken`
- Existing Portuguese `ProblemDetails` middleware behavior preserved.

## Self-review
- ✅ TDD followed (tests added first, RED observed, then GREEN).
- ✅ Focused integration tests for registration flow and duplicate conflicts pass.
- ✅ Full unit and integration test suites pass.
- ✅ Registration persists initial `UserProgress`.
- ✅ Identity normalization validated in integration assertions.
- ✅ No changes made under `src\Questify.API\Properties\`.

## Concerns / notes
- Integration infrastructure now overrides EF Core DbContext to InMemory in test host (`QuestifyApiFactory`) to avoid environment-specific PostgreSQL credential failures while keeping API-level integration coverage deterministic.
