# Fase 1 — Entrega 1: Autenticação Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implement user registration and login with atomic initial progress creation, secure PBKDF2 password storage, JWT authentication, persistence, rate limiting, and integration tests.

**Architecture:** Keep `User` and `UserProgress` in Domain, orchestration and contracts in Application, EF Core/authentication implementations in Infrastructure, and HTTP contracts/controllers in API. Registration creates both aggregates in one unit of work; login verifies a stored versioned hash and issues a validated HS256 token.

**Tech Stack:** .NET 8, ASP.NET Core Web API, EF Core 8, PostgreSQL/Npgsql, FluentValidation, JWT Bearer, xUnit, WebApplicationFactory, Docker SDK 8 for validation.

## Global Constraints

- `Domain` has no dependencies on Application, Infrastructure, API, EF Core, ASP.NET Core, or FluentValidation.
- User-facing documentation and messages are PT-BR; code identifiers, JSON fields, routes, and database names are English.
- Passwords are hashed with PBKDF2-HMAC-SHA256 using a random 16-byte salt, at least 600,000 iterations, and a 32-byte hash.
- JWT uses HS256 with `sub`, `email`, `jti`, `iat`, and `exp`; issuer, audience, signature, and expiration are validated.
- JWT secrets are read from configuration/environment and must be at least 32 bytes; no secret is committed.
- Registration creates `UserProgress` in the same transaction as `User`, initialized to level 1 and zero XP.
- Duplicate e-mail and username errors are HTTP 409 with stable codes; invalid credentials are HTTP 401 with a generic message.
- All asynchronous public methods receive `CancellationToken`; application use cases expose one public method and are registered as `Scoped`.
- Tests must pass for the existing Phase 0 suite; builds must remain warning-free.

---

### Task 1: Create user domain entities and application authentication contracts

**Files:**
- Create: `src/Questify.Domain/Entities/User.cs`
- Create: `src/Questify.Domain/Entities/UserProgress.cs`
- Create: `src/Questify.Domain/Interfaces/IUserRepository.cs`
- Create: `src/Questify.Application/Abstractions/IPasswordHasher.cs`
- Create: `src/Questify.Application/Abstractions/ITokenService.cs`
- Create: `src/Questify.Application/DTOs/AuthenticationDtos.cs`
- Create: `tests/Questify.UnitTests/Domain/UserTests.cs`
- Create: `tests/Questify.UnitTests/Domain/UserProgressTests.cs`
- Create: `tests/Questify.UnitTests/Application/AuthenticationContractTests.cs`

**Interfaces:**
- `User.Create(string email, string username, string displayName, string passwordHash, string timeZoneId, DateTimeOffset now) -> User`
- `UserProgress.Create(Guid userId, DateTimeOffset now) -> UserProgress`
- `Questify.Domain.Interfaces.IUserRepository.ExistsByEmailAsync(string email, CancellationToken cancellationToken) -> Task<bool>`
- `IUserRepository.ExistsByUsernameAsync(string username, CancellationToken cancellationToken) -> Task<bool>`
- `IUserRepository.FindByLoginAsync(string emailOrUsername, CancellationToken cancellationToken) -> Task<User?>`
- `IUserRepository.AddAsync(User user, CancellationToken cancellationToken) -> Task`
- `IPasswordHasher.Hash(string password) -> string`
- `IPasswordHasher.Verify(string password, string encodedHash) -> bool`
- `ITokenService.CreateToken(User user) -> TokenResult`
- `RegisterCommand`, `LoginCommand`, `TokenResult`, `UserAuthDto`, and `AuthResponse` are immutable records.

- [ ] **Step 1: Write failing domain tests**

```csharp
[Fact]
public void CreateUser_NormalizesIdentityAndCreatesInitialState()
{
    var now = new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
    var user = User.Create(
        "ANA@EXAMPLE.COM",
        "Ana.Silva",
        "Ana Silva",
        "v1.hash",
        "America/Sao_Paulo",
        now);

    Assert.Equal("ana@example.com", user.Email);
    Assert.Equal("ana.silva", user.Username);
    Assert.Equal(now, user.CreatedAt);
    Assert.Equal("America/Sao_Paulo", user.TimeZoneId);
}

[Fact]
public void CreateProgress_StartsAtLevelOneAndZeroXp()
{
    var progress = UserProgress.Create(Guid.NewGuid(), DateTimeOffset.UtcNow);

    Assert.Equal(0, progress.TotalXp);
    Assert.Equal(1, progress.Level);
    Assert.Equal(0, progress.CurrentStreak);
    Assert.Equal(0, progress.LongestStreak);
    Assert.Null(progress.LastActiveDate);
}
```

- [ ] **Step 2: Run the focused tests**

Run:

```powershell
dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~User
```

Expected: FAIL because the entities do not exist.

- [ ] **Step 3: Implement the entities and contracts**

Implement private setters, guarded constructors/factories, UTC timestamps, and
the exact signatures listed above. Normalize e-mail and username to lowercase
inside the domain factory; do not add EF or HTTP attributes.

- [ ] **Step 4: Run focused and existing unit tests**

Run:

```powershell
dotnet test tests\Questify.UnitTests --configuration Release
```

Expected: all existing tests plus the new entity tests pass.

- [ ] **Step 5: Commit**

```powershell
git add src\Questify.Domain src\Questify.Application tests\Questify.UnitTests
git commit -m "feat(phase-1): add user domain and auth contracts"
```

### Task 2: Add EF Core mappings, repository, and initial migration

**Files:**
- Create: `src/Questify.Infrastructure/Configurations/UserConfiguration.cs`
- Create: `src/Questify.Infrastructure/Configurations/UserProgressConfiguration.cs`
- Create: `src/Questify.Infrastructure/Repositories/UserRepository.cs`
- Modify: `src/Questify.Infrastructure/Data/QuestifyDbContext.cs`
- Modify: `src/Questify.Infrastructure/DependencyInjection.cs`
- Create: `src/Questify.Infrastructure/Data/Migrations/<timestamp>_CreateUsersAndProgress.cs`
- Create: `src/Questify.Infrastructure/Data/Migrations/QuestifyDbContextModelSnapshot.cs`
- Create: `tests/Questify.UnitTests/Infrastructure/UserMappingTests.cs`

**Interfaces:**
- `QuestifyDbContext.Users` and `QuestifyDbContext.UserProgresses` expose the two sets.
- `UserRepository` implements the Domain `IUserRepository`.
- Database columns follow `02_MODELO_DE_DADOS.md`: `users` and `user_progress`, snake_case, UUID keys, timestamps, checks, and unique normalized e-mail/username.

- [ ] **Step 1: Write failing mapping tests**

```csharp
[Fact]
public void Model_MapsUsersAndProgressWithRequiredConstraints()
{
    using var context = CreateContext();
    var user = context.Model.FindEntityType(typeof(User));
    var progress = context.Model.FindEntityType(typeof(UserProgress));

    Assert.Equal("users", user!.GetTableName());
    Assert.Equal("user_progress", progress!.GetTableName());
    Assert.NotNull(user.FindProperty(nameof(User.Email))!.GetMaxLength());
    Assert.NotNull(progress.FindProperty(nameof(UserProgress.TotalXp)));
}
```

- [ ] **Step 2: Run the mapping test and confirm failure**

Run:

```powershell
dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~UserMapping
```

Expected: FAIL because the sets/configurations are not registered.

- [ ] **Step 3: Implement mappings and repository**

Register configurations with `ApplyConfigurationsFromAssembly`, define the
one-to-one foreign key from `UserProgress.UserId` to `User.Id`, unique indexes
for normalized e-mail and username, check constraints for progress values, and
the case-insensitive repository lookup contract.

- [ ] **Step 4: Create and inspect the migration**

Run:

```powershell
dotnet ef migrations add CreateUsersAndProgress --project src\Questify.Infrastructure --startup-project src\Questify.API --configuration Release
dotnet ef migrations script --idempotent --project src\Questify.Infrastructure --startup-project src\Questify.API --configuration Release
```

Expected: migration creates only `users` and `user_progress`, with the required
keys, constraints, indexes, and no secret/default password values.

- [ ] **Step 5: Run tests and commit**

```powershell
dotnet test tests\Questify.UnitTests --configuration Release
git add src\Questify.Infrastructure tests\Questify.UnitTests
git commit -m "feat(phase-1): persist users and progress"
```

### Task 3: Implement and test the versioned PBKDF2 password hasher

**Files:**
- Create: `src/Questify.Infrastructure/Authentication/PasswordHasher.cs`
- Modify: `src/Questify.Infrastructure/DependencyInjection.cs`
- Create: `tests/Questify.UnitTests/Infrastructure/PasswordHasherTests.cs`

**Interfaces:**
- `PasswordHasher : IPasswordHasher`.
- Encoded format: `v1.<iterations>.<saltBase64>.<hashBase64>`.

- [ ] **Step 1: Write failing hasher tests**

```csharp
[Fact]
public void HashingSamePasswordTwiceProducesDifferentHashes()
{
    var hasher = new PasswordHasher();

    var first = hasher.Hash("senha-forte-123");
    var second = hasher.Hash("senha-forte-123");

    Assert.NotEqual(first, second);
    Assert.StartsWith("v1.", first, StringComparison.Ordinal);
    Assert.True(hasher.Verify("senha-forte-123", first));
    Assert.False(hasher.Verify("senha-errada", first));
}

[Theory]
[InlineData("")]
[InlineData("invalid")]
[InlineData("v1.bad")]
public void VerifyInvalidEncodedHashReturnsFalse(string encodedHash)
{
    Assert.False(new PasswordHasher().Verify("senha", encodedHash));
}
```

- [ ] **Step 2: Run the tests and confirm failure**

Run:

```powershell
dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~PasswordHasher
```

Expected: FAIL because `PasswordHasher` is not implemented.

- [ ] **Step 3: Implement minimal secure hasher**

Use `RandomNumberGenerator.Fill` for the salt, `Rfc2898DeriveBytes.Pbkdf2`
with HMAC-SHA256 and 600,000 iterations, and
`CryptographicOperations.FixedTimeEquals` for verification. Reject malformed,
unsupported-version, invalid-base64, and out-of-range iteration values by
returning `false` from `Verify`; never throw password contents.

- [ ] **Step 4: Run focused and full unit tests**

Expected: hasher tests pass and the existing 28-test suite remains green.

- [ ] **Step 5: Commit**

```powershell
git add src\Questify.Infrastructure tests\Questify.UnitTests
git commit -m "feat(phase-1): add versioned password hashing"
```

### Task 4: Implement JWT token service and authentication registration

**Files:**
- Create: `src/Questify.Infrastructure/Authentication/JwtTokenService.cs`
- Modify: `src/Questify.Infrastructure/DependencyInjection.cs`
- Modify: `src/Questify.API/Extensions/ServiceCollectionExtensions.cs`
- Modify: `src/Questify.API/Program.cs`
- Create: `tests/Questify.UnitTests/Infrastructure/JwtTokenServiceTests.cs`

**Interfaces:**
- `JwtTokenService : ITokenService`.
- `TokenResult(string AccessToken, DateTimeOffset ExpiresAt)`.

- [ ] **Step 1: Write failing JWT tests**

```csharp
[Fact]
public void CreateTokenContainsRequiredClaims()
{
    var user = CreateUser();
    var result = service.CreateToken(user);
    var token = new JwtSecurityTokenHandler().ReadJwtToken(result.AccessToken);

    Assert.Equal(user.Id.ToString(), token.Subject);
    Assert.Contains(token.Claims, claim => claim.Type == "email" && claim.Value == user.Email);
    Assert.Contains(token.Claims, claim => claim.Type == JwtRegisteredClaimNames.Jti);
    Assert.True(token.ValidTo > DateTime.UtcNow);
}
```

- [ ] **Step 2: Run focused tests and confirm failure**

```powershell
dotnet test tests\Questify.UnitTests --configuration Release --filter FullyQualifiedName~JwtTokenService
```

Expected: FAIL because the token service is not implemented.

- [ ] **Step 3: Implement service and DI**

Read `Jwt:Secret`, `Jwt:Issuer`, `Jwt:Audience`, and
`Auth:AccessTokenMinutes`; reject missing/short secrets during service
registration. Configure JWT bearer validation with issuer, audience, signing
key, lifetime, and `ClockSkew` at most one minute. Register `IPasswordHasher`,
`ITokenService`, and the Domain `IUserRepository`.

- [ ] **Step 4: Verify authentication middleware configuration**

Run the API test suite and confirm a token signed by the service is accepted by
the configured bearer handler while a missing or expired token returns 401.

- [ ] **Step 5: Commit**

```powershell
git add src\Questify.Infrastructure src\Questify.API tests\Questify.UnitTests
git commit -m "feat(phase-1): configure JWT authentication"
```

### Task 5: Implement registration use case, endpoint, and integration flow

**Files:**
- Create: `src/Questify.Application/UseCases/Users/RegisterUserUseCase.cs`
- Create: `src/Questify.Application/Validators/RegisterUserValidator.cs`
- Create: `src/Questify.API/Contracts/Auth/RegisterRequest.cs`
- Create: `src/Questify.API/Controllers/AuthController.cs`
- Modify: `src/Questify.Application/DependencyInjection.cs`
- Modify: `src/Questify.API/Extensions/ServiceCollectionExtensions.cs`
- Modify: `src/Questify.API/Extensions/ApplicationBuilderExtensions.cs`
- Modify: `tests/Questify.IntegrationTests/HealthTests.cs`
- Create: `tests/Questify.IntegrationTests/AuthenticationTests.cs`

**Interfaces:**
- `RegisterUserUseCase.ExecuteAsync(RegisterCommand command, CancellationToken cancellationToken) -> Task<AuthResponse>`.
- `POST /api/v1/auth/register` accepts `RegisterRequest` and returns `201 Created` with `AuthResponse`.

- [ ] **Step 1: Write failing integration tests**

```csharp
[Fact]
public async Task Register_CreatesUserProgressAndReturnsToken()
{
    var response = await client.PostAsJsonAsync("/api/v1/auth/register", ValidRegisterRequest());

    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var payload = await response.Content.ReadFromJsonAsync<AuthResponse>();
    Assert.NotNull(payload);
    Assert.NotEqual(Guid.Empty, payload.User.Id);
    Assert.NotEmpty(payload.AccessToken);
}

[Fact]
public async Task RegisterDuplicateEmail_ReturnsConflictCode()
{
    await client.PostAsJsonAsync("/api/v1/auth/register", ValidRegisterRequest());
    var response = await client.PostAsJsonAsync("/api/v1/auth/register", ValidRegisterRequest());

    Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    Assert.Equal("email_already_registered", await ReadProblemCode(response));
}
```

- [ ] **Step 2: Run the tests and confirm failure**

```powershell
dotnet test tests\Questify.IntegrationTests --configuration Release --filter FullyQualifiedName~AuthenticationTests
```

Expected: FAIL with 404 because the registration route does not exist.

- [ ] **Step 3: Implement validation, use case, and controller**

Normalize e-mail/username before repository checks, validate username with
`^[a-z0-9_.]{3,30}$`, validate password strength and IANA timezone, create
`User` and `UserProgress`, call one `SaveChangesAsync`, then return the token.
Translate unique constraint failures to the stable 409 codes and keep the
operation atomic.

- [ ] **Step 4: Run the registration integration tests**

Expected: registration, duplicate e-mail, duplicate username, invalid input,
and initial progress persistence pass.

- [ ] **Step 5: Commit**

```powershell
git add src\Questify.Application src\Questify.API tests\Questify.IntegrationTests
git commit -m "feat(phase-1): add user registration"
```

### Task 6: Implement login and the delivery gate

**Files:**
- Create: `src/Questify.Application/UseCases/Users/LoginUseCase.cs`
- Create: `src/Questify.Application/Validators/LoginValidator.cs`
- Modify: `src/Questify.API/Controllers/AuthController.cs`
- Create: `tests/Questify.IntegrationTests/LoginTests.cs`
- Modify: `README.md`
- Modify: `Docs/RELATORIO_FASE_0.md` only if the existing test counts or commands change

**Interfaces:**
- `LoginUseCase.ExecuteAsync(LoginCommand command, CancellationToken cancellationToken) -> Task<AuthResponse>`.
- `POST /api/v1/auth/login` returns `200 OK` with `AuthResponse`.

- [ ] **Step 1: Write failing login tests**

```csharp
[Fact]
public async Task LoginWithRegisteredCredentials_ReturnsJwtWithUserClaims()
{
    await RegisterAsync();
    var response = await client.PostAsJsonAsync("/api/v1/auth/login", new
    {
        emailOrUsername = "ana.silva",
        password = "Senha-forte-123!"
    });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var payload = await response.Content.ReadFromJsonAsync<AuthResponse>();
    var token = new JwtSecurityTokenHandler().ReadJwtToken(payload!.AccessToken);
    Assert.Equal(RegisteredUserId.ToString(), token.Subject);
    Assert.Contains(token.Claims, claim => claim.Type == "email");
}

[Fact]
public async Task LoginWithWrongPassword_ReturnsGenericUnauthorized()
{
    await RegisterAsync();
    var response = await client.PostAsJsonAsync("/api/v1/auth/login", new
    {
        emailOrUsername = "ana.silva",
        password = "senha-incorreta"
    });

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    Assert.Equal("Credenciais inválidas.", await ReadProblemDetail(response));
}
```

- [ ] **Step 2: Run login tests and confirm failure**

```powershell
dotnet test tests\Questify.IntegrationTests --configuration Release --filter FullyQualifiedName~LoginTests
```

Expected: FAIL because the login use case and route are not implemented.

- [ ] **Step 3: Implement login**

Look up by normalized e-mail or username, verify the stored hash, and throw the
same `UnauthorizedException("unauthorized", "Credenciais inválidas.")` for a
missing user or incorrect password. Never log the supplied password or reveal
which lookup failed. Validate the returned token with the same JWT validation
parameters configured in the API.

- [ ] **Step 4: Add auth rate-limit coverage and run the complete gate**

Run:

```powershell
dotnet build --configuration Release
dotnet test tests\Questify.UnitTests --configuration Release
dotnet test tests\Questify.IntegrationTests --configuration Release
docker compose config
```

Expected: build has zero warnings/errors; unit and integration suites pass;
Compose configuration is valid; repeated public auth requests eventually
return HTTP 429 with `Retry-After`.

- [ ] **Step 5: Update documentation and commit**

Document register/login commands and required environment variables in
`README.md`, then commit:

```powershell
git add src tests README.md
git commit -m "feat(phase-1): complete authentication delivery"
```

## Plan self-review

- Phase 1 design coverage: user/progress model, atomic registration, PBKDF2,
  JWT, validation, duplicate handling, protected authentication, rate limiting,
  migrations, and integration tests are covered by Tasks 1–6.
- Phase 2 profile/progress endpoints are intentionally excluded from this
  delivery and will receive a separate plan after authentication is accepted.
- No placeholder steps remain; all task interfaces and validation commands are
  explicit.
