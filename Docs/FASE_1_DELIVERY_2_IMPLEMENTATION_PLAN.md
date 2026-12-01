# Fase 1 — Entrega 2: Perfil e Progresso — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implementar `GET/PUT /api/v1/users/me` e `GET /api/v1/users/me/progress`, incluindo os calculadores de nível e streak efetivo definidos no domínio.

**Architecture:** A lógica de nível e streak ficará em serviços puros do Domain. A Application orquestrará autenticação, leitura/alteração do usuário, resolução da data local e mapeamento para DTOs. A Infrastructure fornecerá consultas rastreadas do usuário autenticado e a API exporá um `UsersController` separado do controller de autenticação.

**Tech Stack:** .NET 8, ASP.NET Core Web API, EF Core/Npgsql, PostgreSQL, xUnit, `WebApplicationFactory` e Testcontainers PostgreSQL.

## Global Constraints

- O projeto deve compilar com o SDK exigido por `global.json`: `.NET SDK 8.0.100` com `rollForward=latestFeature`.
- Todo o trabalho será feito diretamente no branch atual; não criar worktrees.
- A dependência deve permanecer `API -> Application -> Domain` e `API -> Infrastructure -> Application/Domain`; o Domain não pode depender de ASP.NET Core ou EF Core.
- Os testes de integração devem usar PostgreSQL/Testcontainers; não usar EF Core InMemory.
- `UserProgress.TotalXp` deve permanecer `long` e ser persistido como `bigint`.
- O alvo das operações é sempre o usuário autenticado resolvido por `ICurrentUser`; não aceitar `userId` vindo da requisição.
- `displayName` e `timeZoneId` são os únicos campos editáveis nesta entrega.
- `timeZoneId` deve aceitar identificadores IANA válidos, preservando a compatibilidade de resolução já existente no projeto.
- O nível máximo é 100; no nível 100 `xpForNextLevel` e `progressPercent` são `null`.
- `progressPercent` é serializado em escala de `0` a `100`, não como fração entre `0` e `1`.
- Erros HTTP devem usar o pipeline existente de `ProblemDetails`, sem expor exceções internas.
- Cada tarefa termina com testes direcionados e um commit isolado.

---

## Mapa de arquivos

### Domain

- Create: `src\Questify.Domain\Services\LevelCalculationResult.cs` — resultado imutável do cálculo de nível.
- Create: `src\Questify.Domain\Services\LevelCalculator.cs` — limiares, nível e progresso de XP.
- Create: `src\Questify.Domain\Services\EffectiveStreakCalculator.cs` — regra de streak efetivo na leitura.
- Modify: `src\Questify.Domain\Entities\User.cs` — método para alterar somente o perfil permitido.
- Create: `tests\Questify.UnitTests\Domain\LevelCalculatorTests.cs`.
- Create: `tests\Questify.UnitTests\Domain\EffectiveStreakCalculatorTests.cs`.
- Modify: `tests\Questify.UnitTests\Domain\UserTests.cs`.

### Application

- Create: `src\Questify.Application\DTOs\UserDtos.cs` — comando e respostas de perfil/progresso.
- Create: `src\Questify.Application\Validators\UpdateUserProfileValidator.cs`.
- Create: `src\Questify.Application\Validators\TimeZoneIdValidator.cs`.
- Create: `src\Questify.Application\UseCases\Users\GetCurrentUserProfileUseCase.cs`.
- Create: `src\Questify.Application\UseCases\Users\UpdateCurrentUserProfileUseCase.cs`.
- Create: `src\Questify.Application\UseCases\Users\GetCurrentUserProgressUseCase.cs`.
- Modify: `src\Questify.Application\Validators\RegisterUserValidator.cs` — reutilizar a validação de timezone.
- Modify: `src\Questify.Application\DependencyInjection.cs` — registrar os três casos de uso.
- Create: `tests\Questify.UnitTests\Application\UpdateUserProfileValidatorTests.cs`.
- Create: `tests\Questify.UnitTests\Application\CurrentUserUseCaseTests.cs`.

### Domain contract e Infrastructure

- Modify: `src\Questify.Domain\Interfaces\IUserRepository.cs` — consultas por usuário e progresso.
- Modify: `src\Questify.Infrastructure\Repositories\UserRepository.cs` — implementação das consultas.
- Create: `tests\Questify.IntegrationTests\UserProfileTests.cs` — perfil, progresso, autorização e isolamento.

### API e documentação

- Create: `src\Questify.API\Contracts\Users\UpdateUserProfileRequest.cs`.
- Create: `src\Questify.API\Controllers\UsersController.cs`.
- Modify: `Docs\04_API.md` — registrar os payloads, respostas e erros efetivamente implementados.

---

### Task 1: Criar calculadores de domínio e mutação segura do perfil

**Files:**

- Create: `src\Questify.Domain\Services\LevelCalculationResult.cs`
- Create: `src\Questify.Domain\Services\LevelCalculator.cs`
- Create: `src\Questify.Domain\Services\EffectiveStreakCalculator.cs`
- Modify: `src\Questify.Domain\Entities\User.cs`
- Test: `tests\Questify.UnitTests\Domain\LevelCalculatorTests.cs`
- Test: `tests\Questify.UnitTests\Domain\EffectiveStreakCalculatorTests.cs`
- Test: `tests\Questify.UnitTests\Domain\UserTests.cs`

**Interfaces:**

- Produces `LevelCalculator.Calculate(long totalXp) -> LevelCalculationResult`.
- Produces `EffectiveStreakCalculator.Calculate(int currentStreak, DateOnly? lastActiveDate, DateOnly today) -> int`.
- Produces `User.UpdateProfile(string displayName, string timeZoneId, DateTimeOffset now) -> void`.

- [ ] **Step 1: Escrever os testes de nível que definem o contrato**

Criar casos para os limiares canônicos da seção 3 de `Docs\03_REGRAS_DE_DOMINIO.md`:

```csharp
[Theory]
[InlineData(0L, 1, 0L, 100L, 0)]
[InlineData(99L, 1, 99L, 100L, 99)]
[InlineData(100L, 2, 0L, 200L, 0)]
[InlineData(299L, 2, 199L, 200L, 99.5)]
[InlineData(300L, 3, 0L, 300L, 0)]
[InlineData(4499L, 9, 899L, 900L, 99.8888888888888889)]
[InlineData(4500L, 10, 0L, 1000L, 0)]
[InlineData(495000L, 100, 0L, null, null)]
[InlineData(1000000L, 100, 505000L, null, null)]
public void Calculate_ReturnsCanonicalLevelProgress(
    long totalXp,
    int expectedLevel,
    long expectedXpIntoLevel,
    long? expectedXpForNextLevel,
    decimal? expectedPercent)
{
    var result = LevelCalculator.Calculate(totalXp);

    Assert.Equal(expectedLevel, result.Level);
    Assert.Equal(expectedXpIntoLevel, result.XpIntoLevel);
    Assert.Equal(expectedXpForNextLevel, result.XpForNextLevel);
    Assert.Equal(expectedPercent, result.ProgressPercent);
}
```

O teste deve aceitar a precisão definida pelo contrato do resultado, usando
`Assert.Equal(expected, actual)` para valores `decimal` calculados com a mesma
escala definida na implementação. Adicionar também:

```csharp
[Fact]
public void Calculate_RejectsNegativeXp()
{
    var exception = Assert.Throws<ArgumentOutOfRangeException>(
        () => LevelCalculator.Calculate(-1L));

    Assert.Equal("totalXp", exception.ParamName);
}
```

- [ ] **Step 2: Executar os testes de domínio para confirmar a falha**

Run:

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~LevelCalculatorTests" --no-restore
```

Expected: FAIL porque `LevelCalculator` e `LevelCalculationResult` ainda não existem.

- [ ] **Step 3: Implementar o resultado e o calculador de nível**

Usar a fórmula de limiar `50L * level * (level - 1)`, que produz os valores
documentados (`0`, `100`, `300`, `600`, ..., `495000`), sem usar `double`:

```csharp
namespace Questify.Domain.Services;

public sealed record LevelCalculationResult(
    int Level,
    long XpIntoLevel,
    long? XpForNextLevel,
    decimal? ProgressPercent);
```

```csharp
namespace Questify.Domain.Services;

public static class LevelCalculator
{
    public const int MaxLevel = 100;

    public static LevelCalculationResult Calculate(long totalXp)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(totalXp);

        var level = 1;
        while (level < MaxLevel && XpRequiredForLevel(level + 1) <= totalXp)
        {
            level++;
        }

        var currentLevelXp = XpRequiredForLevel(level);
        var xpIntoLevel = totalXp - currentLevelXp;

        if (level == MaxLevel)
        {
            return new LevelCalculationResult(level, xpIntoLevel, null, null);
        }

        var nextLevelXp = XpRequiredForLevel(level + 1);
        var xpForNextLevel = nextLevelXp - currentLevelXp;
        var progressPercent = decimal.Round(
            (decimal)xpIntoLevel * 100m / xpForNextLevel,
            2,
            MidpointRounding.ToEven);

        return new LevelCalculationResult(
            level,
            xpIntoLevel,
            xpForNextLevel,
            progressPercent);
    }

    private static long XpRequiredForLevel(int level) =>
        50L * level * (level - 1);
}
```

- [ ] **Step 4: Escrever os testes do streak efetivo**

```csharp
[Theory]
[InlineData(4, "2026-11-28", "2026-11-28", 4)]
[InlineData(4, "2026-11-27", "2026-11-28", 4)]
[InlineData(4, "2026-11-26", "2026-11-28", 0)]
[InlineData(4, null, "2026-11-28", 0)]
public void Calculate_ReturnsEffectiveStreak(
    int currentStreak,
    string? lastActiveDate,
    string today,
    int expected)
{
    var lastDate = lastActiveDate is null
        ? null
        : DateOnly.Parse(lastActiveDate);

    var result = EffectiveStreakCalculator.Calculate(
        currentStreak,
        lastDate,
        DateOnly.Parse(today));

    Assert.Equal(expected, result);
}
```

Adicionar testes para `currentStreak` negativo e para uma data futura, que devem
ser rejeitados com `ArgumentOutOfRangeException`.

- [ ] **Step 5: Implementar o calculador de streak**

```csharp
namespace Questify.Domain.Services;

public static class EffectiveStreakCalculator
{
    public static int Calculate(
        int currentStreak,
        DateOnly? lastActiveDate,
        DateOnly today)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(currentStreak);

        if (lastActiveDate is null)
        {
            return 0;
        }

        if (lastActiveDate > today)
        {
            throw new ArgumentOutOfRangeException(nameof(lastActiveDate));
        }

        return lastActiveDate.Value < today.AddDays(-1)
            ? 0
            : currentStreak;
    }
}
```

- [ ] **Step 6: Adicionar teste e método de atualização de perfil**

O método deve validar novamente os invariantes no Domain, aparar os campos
editáveis e atualizar `UpdatedAt` em UTC:

```csharp
public void UpdateProfile(
    string displayName,
    string timeZoneId,
    DateTimeOffset now)
{
    ValidateRequired(displayName, nameof(displayName), "Display name is required.");
    ValidateRequired(timeZoneId, nameof(timeZoneId), "Time zone is required.");

    var normalizedDisplayName = displayName.Trim();
    if (normalizedDisplayName.Length is < 2 or > 60)
    {
        throw new ArgumentException("Display name format is invalid.", nameof(displayName));
    }

    ValidateTimeZoneId(timeZoneId);

    DisplayName = normalizedDisplayName;
    TimeZoneId = timeZoneId.Trim();
    UpdatedAt = now.UtcDateTime;
}
```

Testar atualização, trim, `UpdatedAt` em UTC e rejeição de nome/fuso inválido.

- [ ] **Step 7: Executar a suíte unitária direcionada**

Run:

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~Domain" --no-restore
```

Expected: todos os testes de entidades, calculadores e invariantes existentes passam.

- [ ] **Step 8: Commitar a tarefa**

```powershell
git add src\Questify.Domain tests\Questify.UnitTests\Domain
git commit -m "feat: add profile progress domain calculations"
```

---

### Task 2: Criar DTOs, validação e casos de uso

**Files:**

- Create: `src\Questify.Application\DTOs\UserDtos.cs`
- Create: `src\Questify.Application\Validators\TimeZoneIdValidator.cs`
- Create: `src\Questify.Application\Validators\UpdateUserProfileValidator.cs`
- Create: `src\Questify.Application\UseCases\Users\GetCurrentUserProfileUseCase.cs`
- Create: `src\Questify.Application\UseCases\Users\UpdateCurrentUserProfileUseCase.cs`
- Create: `src\Questify.Application\UseCases\Users\GetCurrentUserProgressUseCase.cs`
- Modify: `src\Questify.Application\Validators\RegisterUserValidator.cs`
- Modify: `src\Questify.Application\DependencyInjection.cs`
- Modify: `src\Questify.Domain\Interfaces\IUserRepository.cs` — adicionar as consultas por usuário usadas pelos casos de uso.
- Modify: `src\Questify.Infrastructure\Repositories\UserRepository.cs` — implementar as consultas rastreadas.
- Test: `tests\Questify.UnitTests\Application\UpdateUserProfileValidatorTests.cs`
- Test: `tests\Questify.UnitTests\Application\CurrentUserUseCaseTests.cs`

**Interfaces:**

- Consumes `ICurrentUser.UserId`, `IUserRepository.FindByIdAsync`, `IUserRepository.FindProgressByUserIdAsync`, `IUnitOfWork.SaveChangesAsync`, `TimeProvider` e `LevelCalculator`.
- Produces `UpdateUserProfileCommand`, `UserProfileResponse`, `UserProgressResponse` e três métodos `ExecuteAsync(..., CancellationToken)`.

- [ ] **Step 1: Definir os DTOs**

Criar os contratos:

```csharp
namespace Questify.Application.DTOs;

public sealed record UpdateUserProfileCommand(
    string DisplayName,
    string TimeZoneId);

public sealed record UserProfileResponse(
    Guid Id,
    string Email,
    string Username,
    string DisplayName,
    string TimeZoneId);

public sealed record UserProgressResponse(
    long TotalXp,
    int Level,
    long XpIntoLevel,
    long? XpForNextLevel,
    decimal? ProgressPercent,
    int CurrentStreak,
    int LongestStreak);
```

- [ ] **Step 2: Escrever testes do validator**

Cobrir trim, nome entre 2 e 60 caracteres, fuso vazio, fuso IANA válido e
fuso inválido. O validator deve lançar a exceção de aplicação existente:

```csharp
[Fact]
public void ValidateAndNormalize_TrimsEditableFields()
{
    var result = UpdateUserProfileValidator.ValidateAndNormalize(
        new UpdateUserProfileCommand("  Ana Silva  ", " America/Sao_Paulo "));

    Assert.Equal("Ana Silva", result.DisplayName);
    Assert.Equal("America/Sao_Paulo", result.TimeZoneId);
}
```

- [ ] **Step 3: Extrair a validação compartilhada de timezone**

Criar `TimeZoneIdValidator.IsValid(string)` com a lógica cross-platform já
usada por `RegisterUserValidator`: aceitar IANA conhecida e conversão IANA →
Windows quando disponível, capturando somente `TimeZoneNotFoundException` e
`InvalidTimeZoneException`. Substituir a implementação privada duplicada do
validator de registro e manter os testes de registro passando.

- [ ] **Step 4: Implementar o validator de perfil**

```csharp
public static UpdateUserProfileCommand ValidateAndNormalize(
    UpdateUserProfileCommand command)
{
    ArgumentNullException.ThrowIfNull(command);

    var displayName = command.DisplayName?.Trim() ?? string.Empty;
    var timeZoneId = command.TimeZoneId?.Trim() ?? string.Empty;

    if (displayName.Length is < 2 or > 60)
    {
        throw new ValidationException(
            "validation_error",
            "Nome de exibição deve ter entre 2 e 60 caracteres.");
    }

    if (!TimeZoneIdValidator.IsValid(timeZoneId))
    {
        throw new ValidationException("validation_error", "Time zone inválido.");
    }

    return command with
    {
        DisplayName = displayName,
        TimeZoneId = timeZoneId
    };
}
```

- [ ] **Step 5: Escrever testes dos casos de uso com repositório fake**

Criar fakes locais nos testes para verificar:

1. contexto não autenticado lança `UnauthorizedException`;
2. `User` ausente lança `NotFoundException` com `user_not_found`;
3. progresso ausente lança `NotFoundException` com `progress_not_found`;
4. perfil mapeia exatamente os cinco campos;
5. update chama `User.UpdateProfile`, salva uma vez e preserva e-mail,
   username e senha;
6. progresso usa a data local derivada do timezone e os resultados dos
   calculadores.

- [ ] **Step 6: Implementar os casos de uso**

As assinaturas públicas devem ser:

```csharp
public Task<UserProfileResponse> ExecuteAsync(CancellationToken cancellationToken);
public Task<UserProfileResponse> ExecuteAsync(
    UpdateUserProfileCommand command,
    CancellationToken cancellationToken);
public Task<UserProgressResponse> ExecuteAsync(CancellationToken cancellationToken);
```

Cada caso deve verificar:

```csharp
if (!_currentUser.IsAuthenticated || _currentUser.UserId == Guid.Empty)
{
    throw new UnauthorizedException(
        "unauthorized",
        "Autenticação obrigatória.");
}
```

O caso de progresso deve converter `_timeProvider.GetUtcNow()` para o fuso do
usuário, obter `DateOnly` da data local e chamar:

```csharp
var level = LevelCalculator.Calculate(progress.TotalXp);
var currentStreak = EffectiveStreakCalculator.Calculate(
    progress.CurrentStreak,
    progress.LastActiveDate,
    localDate);
```

O caso de update deve validar o comando antes de carregar o usuário, atualizar
o agregado e chamar `_unitOfWork.SaveChangesAsync(cancellationToken)` uma vez.

- [ ] **Step 7: Registrar os casos de uso**

Adicionar ao método `AddApplication`:

```csharp
services.AddScoped<GetCurrentUserProfileUseCase>();
services.AddScoped<UpdateCurrentUserProfileUseCase>();
services.AddScoped<GetCurrentUserProgressUseCase>();
```

- [ ] **Step 8: Executar os testes da Application**

Run:

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~Application" --no-restore
```

Expected: testes de validator e casos de uso passam, além dos testes existentes de autenticação.

- [ ] **Step 9: Commitar a tarefa**

```powershell
git add src\Questify.Application tests\Questify.UnitTests\Application
git commit -m "feat: add profile and progress use cases"
```

---

### Task 3: Estender persistência para perfil e progresso

> **Decisão de execução:** esta tarefa cria os testes HTTP de validação da
> persistência antes do controller. Eles podem falhar com `404` até a Task 4;
> serão reexecutados após a implementação dos endpoints.

**Files:**

- Test: `tests\Questify.IntegrationTests\UserProfileTests.cs`

**Interfaces:**

- Produces `Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken)`.
- Produces `Task<UserProgress?> FindProgressByUserIdAsync(Guid userId, CancellationToken cancellationToken)`.
- As consultas de usuário devem retornar entidades rastreadas para permitir `User.UpdateProfile` seguido de `SaveChangesAsync`.

- [ ] **Step 1: Adicionar testes de persistência através da API**

Os testes usarão o banco real da `QuestifyApiFactory` e verificarão que:

```csharp
var before = await GetProfileAsync(client, token);
var response = await client.PutAsJsonAsync(
    "/api/v1/users/me",
    new { displayName = "Novo Nome", timeZoneId = "America/New_York" });

Assert.Equal(HttpStatusCode.OK, response.StatusCode);

var after = await GetProfileAsync(client, token);
Assert.Equal("Novo Nome", after.DisplayName);
Assert.Equal("America/New_York", after.TimeZoneId);
Assert.Equal(before.Email, after.Email);
Assert.Equal(before.Username, after.Username);
```

Adicionar um segundo usuário e confirmar que o token do primeiro nunca lê nem
altera o perfil do segundo.

- [ ] **Step 2: Executar os testes para confirmar a falha**

Run:

```powershell
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter "FullyQualifiedName~UserProfileTests" --no-restore
```

Expected: falha de compilação ou `404`, pois os métodos do repositório e os endpoints ainda não existem.

- [ ] **Step 3: Validar o contrato de persistência já criado na Task 2**

Confirmar que a Task 2 adicionou ao contrato:

```csharp
Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken);

Task<UserProgress?> FindProgressByUserIdAsync(
    Guid userId,
    CancellationToken cancellationToken);
```

- [ ] **Step 4: Validar as consultas rastreadas no `UserRepository`**

Confirmar que a Task 2 implementou:

```csharp
public Task<User?> FindByIdAsync(
    Guid userId,
    CancellationToken cancellationToken)
{
    return dbContext.Users.SingleOrDefaultAsync(
        user => user.Id == userId,
        cancellationToken);
}

public Task<UserProgress?> FindProgressByUserIdAsync(
    Guid userId,
    CancellationToken cancellationToken)
{
    return dbContext.UserProgresses.SingleOrDefaultAsync(
        progress => progress.UserId == userId,
        cancellationToken);
}
```

Não usar `AsNoTracking` em `FindByIdAsync`, pois o update depende do rastreamento
do agregado. Não adicionar migração: as tabelas e colunas necessárias já
existem na migração da Entrega 1.

- [ ] **Step 5: Executar build e testes de persistência**

Run:

```powershell
dotnet build 26E4_3.slnx --configuration Release --no-restore
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter "FullyQualifiedName~AuthenticationTests" --no-restore
```

Expected: build sem erros e testes de autenticação existentes continuam passando.

- [ ] **Step 6: Commitar a tarefa**

```powershell
git add src\Questify.Domain\Interfaces\IUserRepository.cs src\Questify.Infrastructure\Repositories\UserRepository.cs
git commit -m "feat: add user profile persistence queries"
```

---

### Task 4: Expor os endpoints de usuário

**Files:**

- Create: `src\Questify.API\Contracts\Users\UpdateUserProfileRequest.cs`
- Create: `src\Questify.API\Controllers\UsersController.cs`
- Modify: `Docs\04_API.md`

**Interfaces:**

- Consumes os três casos de uso da Task 2.
- Produces:
  - `GET /api/v1/users/me -> 200 UserProfileResponse`;
  - `PUT /api/v1/users/me -> 200 UserProfileResponse`;
  - `GET /api/v1/users/me/progress -> 200 UserProgressResponse`.

- [ ] **Step 1: Criar o request HTTP**

```csharp
namespace Questify.API.Contracts.Users;

public sealed record UpdateUserProfileRequest(
    string? DisplayName,
    string? TimeZoneId);
```

- [ ] **Step 2: Criar o controller**

Implementar:

```csharp
[ApiController]
[Route("api/v1/users")]
[Authorize]
public sealed class UsersController(
    GetCurrentUserProfileUseCase getProfile,
    UpdateCurrentUserProfileUseCase updateProfile,
    GetCurrentUserProgressUseCase getProgress) : ControllerBase
{
    [HttpGet("me")]
    [ProducesResponseType(typeof(UserProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserProfileResponse>> GetMe(
        CancellationToken cancellationToken)
    {
        return Ok(await getProfile.ExecuteAsync(cancellationToken));
    }

    [HttpPut("me")]
    [ProducesResponseType(typeof(UserProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserProfileResponse>> UpdateMe(
        [FromBody] UpdateUserProfileRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var command = new UpdateUserProfileCommand(
            request.DisplayName ?? string.Empty,
            request.TimeZoneId ?? string.Empty);

        return Ok(await updateProfile.ExecuteAsync(command, cancellationToken));
    }

    [HttpGet("me/progress")]
    [ProducesResponseType(typeof(UserProgressResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserProgressResponse>> GetProgress(
        CancellationToken cancellationToken)
    {
        return Ok(await getProgress.ExecuteAsync(cancellationToken));
    }
}
```

O controller não deve capturar exceções de aplicação; o middleware global já
converte `ValidationException`, `UnauthorizedException` e `NotFoundException`.

- [ ] **Step 3: Atualizar a documentação de API**

Em `Docs\04_API.md`, documentar os payloads:

```json
{
  "displayName": "Ana Silva",
  "timeZoneId": "America/Sao_Paulo"
}
```

```json
{
  "totalXp": 345,
  "level": 3,
  "xpIntoLevel": 45,
  "xpForNextLevel": 300,
  "progressPercent": 15.0,
  "currentStreak": 4,
  "longestStreak": 9
}
```

Registrar também `400` para campos inválidos e `401` para ausência ou
invalidade do Bearer token.

- [ ] **Step 4: Executar build da API**

Run:

```powershell
dotnet build 26E4_3.slnx --configuration Release --no-restore
```

Expected: build Release sem erros e o Swagger de desenvolvimento inclui as três rotas.

- [ ] **Step 5: Commitar a tarefa**

```powershell
git add src\Questify.API Docs\04_API.md
git commit -m "feat: expose user profile and progress endpoints"
```

---

### Task 5: Cobrir os fluxos HTTP com PostgreSQL

**Files:**

- Create: `tests\Questify.IntegrationTests\UserProfileTests.cs`
- Modify: `tests\Questify.IntegrationTests\HealthTests.cs` only if a shared helper for token/profile requests is extracted.

**Interfaces:**

- Consumes `QuestifyApiFactory`, registro existente e JWT Bearer.
- Produces testes de contrato para perfil, progresso, autorização, validação e isolamento.

- [ ] **Step 1: Criar helpers de registro, autenticação e leitura**

Usar `HttpClient`, `PostAsJsonAsync`, `ReadFromJsonAsync<T>` e o mesmo banco
resetado por `IAsyncLifetime` usado em `AuthenticationTests` e `LoginTests`:

```csharp
private static void SetBearer(HttpClient client, string accessToken) =>
    client.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue("Bearer", accessToken);
```

- [ ] **Step 2: Testar leitura inicial do perfil**

Registrar um usuário, chamar `GET /api/v1/users/me` autenticado e confirmar:

- status `200`;
- `id`, e-mail, username, display name e timezone iguais ao cadastro;
- nenhum campo de senha ou token na resposta.

- [ ] **Step 3: Testar atualização e campos protegidos**

Chamar `PUT /api/v1/users/me` com nome e timezone válidos, reler o perfil e
confirmar a alteração. Tentar incluir `email`, `username`, `passwordHash` e
`id` no JSON e confirmar que esses campos não são alterados nem retornados.

- [ ] **Step 4: Testar validação e autorização**

Cobrir:

```csharp
[Theory]
[InlineData("", "America/Sao_Paulo")]
[InlineData("A", "America/Sao_Paulo")]
[InlineData("Nome válido", "Invalid/Zone")]
public async Task UpdateProfile_WithInvalidPayload_ReturnsBadRequest(
    string displayName,
    string timeZoneId)
{
    using var client = _factory.CreateClient();
    var token = await RegisterAndGetTokenAsync(client);
    SetBearer(client, token);

    var response = await client.PutAsJsonAsync(
        "/api/v1/users/me",
        new { displayName, timeZoneId });

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
}
```

Também confirmar `401` para os três endpoints sem header Authorization.

- [ ] **Step 5: Testar progresso inicial e cálculos**

Após o registro, `GET /api/v1/users/me/progress` deve retornar:

```json
{
  "totalXp": 0,
  "level": 1,
  "xpIntoLevel": 0,
  "xpForNextLevel": 100,
  "progressPercent": 0,
  "currentStreak": 0,
  "longestStreak": 0
}
```

Para validar fronteiras de forma determinística, atualizar diretamente as
linhas `user_progress` dentro de um escopo da factory, chamar o endpoint e
verificar nível 2, nível 100 e streak expirado. O teste deve usar os IDs do
usuário criado e não um `userId` recebido do cliente.

- [ ] **Step 6: Testar isolamento entre usuários**

Criar dois usuários, autenticar cada cliente com o próprio token, alterar o
perfil do primeiro e confirmar que o segundo permanece inalterado. O primeiro
também não pode consultar o progresso do segundo por qualquer variação de rota
ou payload.

- [ ] **Step 7: Executar a suíte de integração**

Run:

```powershell
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --no-restore
```

Expected: todos os testes de autenticação, login e perfil/progresso passam.

- [ ] **Step 8: Commitar a tarefa**

```powershell
git add tests\Questify.IntegrationTests
git commit -m "test: cover user profile and progress flows"
```

---

### Task 6: Validar a entrega e fechar documentação

**Files:**

- Modify: `Docs\FASE_1_DELIVERY_2_DESIGN.md` somente se a implementação exigir registrar uma decisão já aprovada.
- Modify: `Docs\FASE_1_DELIVERY_2_IMPLEMENTATION_PLAN.md` para marcar os passos concluídos durante a execução.

- [x] **Step 1: Executar todos os testes unitários**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore
```

Expected: todos os testes unitários passam.

- [x] **Step 2: Executar todos os testes de integração**

```powershell
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --configuration Release --no-restore
```

Expected: todos os testes de integração passam com PostgreSQL/Testcontainers.

- [x] **Step 3: Executar build e validações de infraestrutura**

```powershell
dotnet build 26E4_3.slnx --configuration Release --no-restore
docker compose config
git diff --check
```

Expected: build sem erros, configuração Docker válida e nenhum erro de whitespace.

- Observação da execução: `26E4_3.slnx` não foi aceito pelo SDK atual (`MSB4068`).
  Os seis projetos foram compilados individualmente em `Release` sem erros;
  `docker compose config` e `git diff --check` também passaram.

- [x] **Step 4: Revisar o diff**

```powershell
git status --short
git diff be7176c..HEAD --stat
git diff be7176c..HEAD -- src\Questify.Domain src\Questify.Application src\Questify.Infrastructure src\Questify.API tests Docs
```

Confirmar que:

- nenhuma migração foi criada;
- nenhum segredo ou arquivo `bin/obj` foi adicionado;
- não houve alteração não relacionada;
- os endpoints usam somente o usuário autenticado;
- `progressPercent` e timezone seguem o contrato.

- [x] **Step 5: Marcar o todo da entrega como concluído**

Após todos os testes passarem, atualizar o todo `phase-1-delivery-2` para
`done` com a evidência dos comandos executados. Não marcar como concluído
antes da validação final.

---

## Self-review do plano

### Cobertura da especificação

- Perfil `GET`: Task 4, validado na Task 5.
- Perfil `PUT`: Tasks 1, 2, 3, 4 e 5.
- Progresso `GET`: Tasks 1, 2, 3, 4 e 5.
- Nível, XP e nível máximo: Task 1.
- Streak efetivo e timezone: Tasks 1, 2 e 5.
- Autorização e isolamento: Tasks 2, 4 e 5.
- PostgreSQL sem migração: Task 3.
- ProblemDetails e códigos HTTP: Task 4 e Task 5.
- Testes unitários, integração, build e documentação: Tasks 1, 2, 5 e 6.

### Consistência de tipos

- `UserProgress.TotalXp`, `LevelCalculationResult.XpIntoLevel` e
  `UserProgressResponse.TotalXp/XpIntoLevel/XpForNextLevel` usam `long`.
- `ProgressPercent` é `decimal?` em domínio e resposta.
- `currentStreak` e `longestStreak` permanecem `int`.
- Os três casos de uso retornam os DTOs definidos em `UserDtos.cs`.
- O repositório retorna `User`/`UserProgress` existentes e não cria um modelo
  paralelo de persistência.

### Verificações de escopo

- Não há criação de conclusão, XP, conquista, ranking ou agenda.
- Não há migração ou alteração de schema.
- Não há worktree nem mudança de branch implícita.
- O cálculo de nível usa apenas a regra canônica e não duplica lógica na API.
