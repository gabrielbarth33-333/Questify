# Fase 3 — Atividades pessoais e avaliação por IA — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implementar atividades pessoais com avaliação síncrona por Fake/Anthropic, cálculo de XP no backend, persistência do histórico de avaliações e CRUD protegido por usuário.

**Architecture:** A implementação seguirá fatias verticais sequenciais. O domínio fornecerá entidades e invariantes; Application orquestrará avaliação, hash, XP e transações; Infrastructure implementará EF Core, PostgreSQL e os dois avaliadores; API exporá os endpoints documentados. A avaliação sempre ocorrerá fora da transação e somente uma resposta validada permitirá persistir a atividade.

**Tech Stack:** .NET 8, ASP.NET Core Web API, EF Core 8, PostgreSQL/Npgsql, `HttpClientFactory`, `Microsoft.Extensions.Http.Resilience`, System.Text.Json, FluentValidation, xUnit, Moq e Testcontainers PostgreSQL.

## Global Constraints

- O projeto deve compilar com `.NET SDK 8.0.100` e `rollForward=latestFeature` conforme `global.json`.
- Todo o trabalho será feito diretamente no branch atual; não criar worktrees.
- Atividades desta fase são pessoais; atividades de grupo, conclusões, ocorrências e agenda ficam fora do escopo.
- O endpoint de ocorrências será implementado somente na Fase 4.
- A avaliação Anthropic será síncrona; o `FakeActivityEvaluator` será usado em Development e em todos os testes de integração.
- A atividade só pode ser persistida depois de uma avaliação válida.
- O cliente não pode informar XP; propriedades JSON desconhecidas devem retornar HTTP 400.
- O avaliador não recebe ID, e-mail, nome, recorrência ou outro dado pessoal.
- Falhas de IA não podem criar ou alterar atividade nem avaliação.
- `input_hash` usa SHA-256 hexadecimal minúsculo dos sete insumos normalizados definidos em `Docs\05_AVALIACAO_IA.md`.
- Hash igual não chama IA; alteração somente de recorrência recalcula XP sem IA; alteração de insumos relevantes cria nova avaliação.
- `Weight` e `Difficulty` aceitos permanecem entre `1` e `5`; `XpCalculator` continua sendo a única origem do XP.
- `ActivityEvaluation` é imutável; histórico nunca é sobrescrito.
- Atividade arquivada não pode ser editada nem reativada nesta fase.
- Chaves Anthropic nunca podem ser versionadas, logadas ou retornadas.
- Construtores de produção devem ter no máximo cinco parâmetros e métodos públicos de classes não-record devem respeitar as regras existentes de `QualityRulesTests`.
- Mensagens e documentação exibidas ao usuário permanecem em PT-BR; identificadores de código, JSON e banco permanecem em inglês.
- Warnings são tratados como erros e cada tarefa deve terminar com testes direcionados e commit isolado.

---

## Mapa de arquivos

### Domain

- Create: `src\Questify.Domain\Entities\Activity.cs` — entidade pessoal, estado e mutações.
- Create: `src\Questify.Domain\Entities\ActivityEvaluation.cs` — histórico imutável.
- Create: `src\Questify.Domain\ValueObjects\ActivityCategory.cs`.
- Create: `src\Questify.Domain\ValueObjects\ActivityStatus.cs`.
- Create: `src\Questify.Domain\ValueObjects\ActivityDraft.cs` — dados normalizados para criação/edição.
- Create: `src\Questify.Domain\ValueObjects\ActivityEvaluationDraft.cs` — dados validados para o histórico de avaliação.
- Create: `src\Questify.Domain\Services\ActivityInputHashCalculator.cs`.
- Create: `src\Questify.Domain\Services\RecurrenceBitmaskConverter.cs`.

### Application

- Create: `src\Questify.Application\Abstractions\IActivityEvaluator.cs`.
- Create: `src\Questify.Application\Abstractions\IActivityRepository.cs`.
- Create: `src\Questify.Application\DTOs\ActivityDtos.cs`.
- Create: `src\Questify.Application\DTOs\ActivityEvaluationDtos.cs`.
- Create: `src\Questify.Application\DTOs\ActivityRequests.cs`.
- Create: `src\Questify.Application\Validators\ActivityRequestValidator.cs`.
- Create: `src\Questify.Application\Validators\ActivityEvaluationResultValidator.cs`.
- Create: `src\Questify.Application\UseCases\Activities\CreateActivityUseCase.cs`.
- Create: `src\Questify.Application\UseCases\Activities\ListActivitiesUseCase.cs`.
- Create: `src\Questify.Application\UseCases\Activities\GetActivityUseCase.cs`.
- Create: `src\Questify.Application\UseCases\Activities\UpdateActivityUseCase.cs`.
- Create: `src\Questify.Application\UseCases\Activities\ArchiveActivityUseCase.cs`.
- Create: `src\Questify.Application\UseCases\Activities\GetActivityEvaluationsUseCase.cs`.
- Modify: `src\Questify.Application\DependencyInjection.cs`.

### Infrastructure

- Create: `src\Questify.Infrastructure\Configurations\ActivityConfiguration.cs`.
- Create: `src\Questify.Infrastructure\Configurations\ActivityEvaluationConfiguration.cs`.
- Create: `src\Questify.Infrastructure\Repositories\ActivityRepository.cs`.
- Create: `src\Questify.Infrastructure\AI\AiOptions.cs`.
- Create: `src\Questify.Infrastructure\AI\FakeActivityEvaluator.cs`.
- Create: `src\Questify.Infrastructure\AI\AnthropicActivityEvaluator.cs`.
- Create: `src\Questify.Infrastructure\AI\AnthropicResponseParser.cs`.
- Create: `src\Questify.Infrastructure\Data\Migrations\<timestamp>_CreateActivities.cs`.
- Modify: `src\Questify.Infrastructure\Data\QuestifyDbContext.cs`.
- Modify: `src\Questify.Infrastructure\Data\UnitOfWork.cs`.
- Modify: `src\Questify.Infrastructure\DependencyInjection.cs`.
- Modify: `src\Questify.Infrastructure\Questify.Infrastructure.csproj` only if a missing package is confirmed.

### API

- Create: `src\Questify.API\Contracts\Activities\ActivityRequest.cs`.
- Create: `src\Questify.API\Contracts\Activities\ActivityResponse.cs`.
- Create: `src\Questify.API\Contracts\Activities\ActivityEvaluationResponse.cs`.
- Create: `src\Questify.API\Controllers\ActivitiesController.cs`.
- Modify: `src\Questify.API\Extensions\ServiceCollectionExtensions.cs`.
- Modify: `src\Questify.API\Middleware\ExceptionHandlingMiddleware.cs` only if a new error mapping is required.

### Tests

- Create: `tests\Questify.UnitTests\Domain\ActivityTests.cs`.
- Create: `tests\Questify.UnitTests\Domain\ActivityEvaluationTests.cs`.
- Create: `tests\Questify.UnitTests\Domain\ActivityInputHashCalculatorTests.cs`.
- Create: `tests\Questify.UnitTests\Domain\RecurrenceBitmaskConverterTests.cs`.
- Create: `tests\Questify.UnitTests\Application\ActivityEvaluationValidatorTests.cs`.
- Create: `tests\Questify.UnitTests\Application\CreateActivityUseCaseTests.cs`.
- Create: `tests\Questify.UnitTests\Application\UpdateActivityUseCaseTests.cs`.
- Create: `tests\Questify.UnitTests\Infrastructure\ActivityMappingTests.cs`.
- Create: `tests\Questify.UnitTests\Infrastructure\FakeActivityEvaluatorTests.cs`.
- Create: `tests\Questify.UnitTests\Infrastructure\AnthropicActivityEvaluatorTests.cs`.
- Modify: `tests\Questify.UnitTests\Architecture\QualityRulesTests.cs` only for a narrowly documented required exception.
- Create: `tests\Questify.IntegrationTests\ActivityCreationTests.cs`.
- Create: `tests\Questify.IntegrationTests\ActivityManagementTests.cs`.
- Modify: `tests\Questify.IntegrationTests\TestAssemblyConfiguration.cs` only for shared test configuration.

---

### Task 1: Criar entidades e invariantes de atividade

**Files:**

- Create: `src\Questify.Domain\Entities\Activity.cs`
- Create: `src\Questify.Domain\Entities\ActivityEvaluation.cs`
- Create: `src\Questify.Domain\ValueObjects\ActivityCategory.cs`
- Create: `src\Questify.Domain\ValueObjects\ActivityStatus.cs`
- Create: `src\Questify.Domain\ValueObjects\ActivityDraft.cs`
- Modify: `src\Questify.Domain\ValueObjects\RecurrenceRule.cs` only if a domain contract exposed by the activity requires a non-breaking correction.
- Create: `tests\Questify.UnitTests\Domain\ActivityTests.cs`
- Create: `tests\Questify.UnitTests\Domain\ActivityEvaluationTests.cs`

**Interfaces:**

- Produces `Activity.Create(ActivityDraft draft, DateTimeOffset now) -> Activity`.
- Produces `Activity.Update(ActivityDraft draft, DateTimeOffset now) -> void`.
- Produces `Activity.Archive(DateTimeOffset now) -> void`.
- Produces `ActivityEvaluation.Create(ActivityEvaluationDraft draft, DateTimeOffset now) -> ActivityEvaluation`.
- `ActivityDraft` contains `Guid OwnerUserId`, `Guid CreatedByUserId`, `string Title`, `string? Description`, `ActivityCategory Category`, `Weight Weight`, `Difficulty Difficulty`, `int? EstimatedDurationMinutes`, `int XpReward`, `RecurrenceRule RecurrenceRule`.
- `ActivityEvaluationDraft` contains requested/accepted values, adjustment flag, justification, confidence, provider, model, criteria version, hash and calculated XP.

- [ ] **Step 1: Escrever testes de entidade e invariantes**

```csharp
[Fact]
public void Create_NormalizesTextAndStartsActive()
{
    var draft = ActivityDraftFactory.Create(
        title: "  Estudar C#  ",
        description: "  Uma hora  ",
        category: ActivityCategory.Studies,
        recurrence: CreateDailyRule());

    var activity = Activity.Create(draft, FixedNow);

    Assert.Equal("Estudar C#", activity.Title);
    Assert.Equal("Uma hora", activity.Description);
    Assert.Equal(ActivityStatus.Active, activity.Status);
    Assert.Null(activity.ArchivedAt);
    Assert.Equal(activity.OwnerUserId, activity.CreatedByUserId);
}
```

Adicionar testes para owner vazio, creator vazio, título entre 3 e 100
caracteres, descrição máxima de 1000, duração `null`/`1..1440`, XP `1..100`,
atualização de todos os campos editáveis, `Update` em arquivada lançando
`DomainException("activity_archived", ...)`, arquivamento idempotente e
tentativa de reativação inexistente.

- [ ] **Step 2: Escrever testes do histórico imutável**

```csharp
[Fact]
public void CreateEvaluation_PreservesRequestedAndAcceptedValues()
{
    var evaluation = ActivityEvaluation.Create(
        new ActivityEvaluationDraft(
            RequestedWeight: 3,
            RequestedDifficulty: 3,
            AcceptedWeight: 2,
            AcceptedDifficulty: 4,
            WasAdjusted: true,
            Justification: "A dificuldade foi ajustada.",
            Confidence: 0.9m,
            Provider: "Fake",
            ModelId: "fake-1",
            CriteriaVersion: "v1",
            InputHash: new string('a', 64),
            XpRewardCalculated: 42),
        FixedNow);

    Assert.True(evaluation.WasAdjusted);
    Assert.Equal(42, evaluation.XpRewardCalculated);
}
```

Adicionar testes para hash com exatamente 64 caracteres hexadecimais,
justificativa não vazia e até 500 caracteres, confiança `null`/`0..1`,
provider/model/version obrigatórios e valores `1..5`.

- [ ] **Step 3: Executar testes para confirmar a falha**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ActivityTests|FullyQualifiedName~ActivityEvaluationTests"
```

Expected: falha de compilação porque as entidades e drafts ainda não existem.

- [ ] **Step 4: Implementar as entidades**

Usar construtores privados para manter o formato compatível com EF Core.
`Activity.Create` deve validar o `ActivityDraft`, copiar os valores e definir
`CreatedAt`/`UpdatedAt` em UTC. `Activity.Update` deve preservar `Id`,
owner, creator e `CreatedAt`. `Archive` deve definir status, `ArchivedAt` e
`UpdatedAt`; uma segunda chamada não deve alterar o primeiro instante de
arquivamento.

`ActivityEvaluation` deve possuir apenas setters privados e não expor método
de mutação após `Create`.

- [ ] **Step 5: Executar testes direcionados e quality rules**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ActivityTests|FullyQualifiedName~ActivityEvaluationTests|FullyQualifiedName~QualityRulesTests"
```

Expected: todos passam sem warnings.

- [ ] **Step 6: Commitar**

```powershell
git add src\Questify.Domain tests\Questify.UnitTests\Domain\ActivityTests.cs tests\Questify.UnitTests\Domain\ActivityEvaluationTests.cs
git commit -m "feat: add activity domain entities"
```

---

### Task 2: Implementar hash e conversão de recorrência

**Files:**

- Create: `src\Questify.Domain\Services\ActivityInputHashCalculator.cs`
- Create: `src\Questify.Domain\Services\RecurrenceBitmaskConverter.cs`
- Create: `tests\Questify.UnitTests\Domain\ActivityInputHashCalculatorTests.cs`
- Create: `tests\Questify.UnitTests\Domain\RecurrenceBitmaskConverterTests.cs`

**Interfaces:**

- Produces `ActivityInputHashCalculator.Calculate(ActivityInputHashData data) -> string`.
- `ActivityInputHashData` contains title, description, category, duration,
  requested weight, requested difficulty and criteria version.
- Produces `RecurrenceBitmaskConverter.ToBitmask(ImmutableArray<DayOfWeek> days) -> short`.
- Produces `RecurrenceBitmaskConverter.FromBitmask(short mask) -> ImmutableArray<DayOfWeek>`.

- [ ] **Step 1: Escrever testes determinísticos de hash**

```csharp
[Fact]
public void Calculate_UsesNormalizedSevenLineInputAndLowercaseSha256()
{
    var first = ActivityInputHashCalculator.Calculate(
        new ActivityInputHashData("  Título ", " Desc ", ActivityCategory.Studies, 60, 3, 4, "v1"));
    var second = ActivityInputHashCalculator.Calculate(
        new ActivityInputHashData("Título", "Desc", ActivityCategory.Studies, 60, 3, 4, "v1"));

    Assert.Equal(64, first.Length);
    Assert.Matches("^[0-9a-f]{64}$", first);
    Assert.Equal(first, second);
}
```

Adicionar testes provando que cada um dos sete insumos altera o hash,
descrição/duração nulas viram campo vazio e a recorrência não participa.

- [ ] **Step 2: Escrever testes de bitmask**

```csharp
[Theory]
[InlineData(DayOfWeek.Monday, 1)]
[InlineData(DayOfWeek.Tuesday, 2)]
[InlineData(DayOfWeek.Sunday, 64)]
public void ToBitmask_UsesDocumentedBits(DayOfWeek day, short bit)
{
    Assert.Equal(bit, RecurrenceBitmaskConverter.ToBitmask([day]));
}
```

Adicionar testes para combinações, round-trip, máscara zero, bits fora de
`1..127` e dias indefinidos lançando `ArgumentOutOfRangeException`.

- [ ] **Step 3: Executar testes para confirmar a falha**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ActivityInputHashCalculatorTests|FullyQualifiedName~RecurrenceBitmaskConverterTests"
```

Expected: falha de compilação porque os serviços ainda não existem.

- [ ] **Step 4: Implementar hash e bitmask**

Normalizar texto com `Trim`, categoria com `Enum.GetName`, números em cultura
invariante e unir os sete campos com `\n`. Usar SHA-256 e `Convert.ToHexString`
convertido para lowercase. Nunca incluir recorrência no hash.

Mapear Monday→1, Tuesday→2, Wednesday→4, Thursday→8, Friday→16,
Saturday→32 e Sunday→64. Rejeitar máscaras inválidas antes de converter.

- [ ] **Step 5: Executar testes direcionados**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ActivityInputHashCalculatorTests|FullyQualifiedName~RecurrenceBitmaskConverterTests"
```

Expected: todos passam.

- [ ] **Step 6: Commitar**

```powershell
git add src\Questify.Domain\Services\ActivityInputHashCalculator.cs src\Questify.Domain\Services\RecurrenceBitmaskConverter.cs tests\Questify.UnitTests\Domain
git commit -m "feat: add activity input hashing and recurrence mapping"
```

---

### Task 3: Mapear atividades e criar migration

**Files:**

- Create: `src\Questify.Infrastructure\Configurations\ActivityConfiguration.cs`
- Create: `src\Questify.Infrastructure\Configurations\ActivityEvaluationConfiguration.cs`
- Create: `src\Questify.Infrastructure\Repositories\ActivityRepository.cs`
- Create: `src\Questify.Application\Abstractions\IActivityRepository.cs`
- Modify: `src\Questify.Infrastructure\Data\QuestifyDbContext.cs`
- Modify: `src\Questify.Infrastructure\Data\UnitOfWork.cs`
- Modify: `src\Questify.Infrastructure\DependencyInjection.cs`
- Create: `src\Questify.Infrastructure\Data\Migrations\<timestamp>_CreateActivities.cs`
- Create: `tests\Questify.UnitTests\Infrastructure\ActivityMappingTests.cs`

**Interfaces:**

- Produces `Task<int> CountActiveByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken)`.
- Produces `Task AddAsync(Activity activity, ActivityEvaluation evaluation, CancellationToken cancellationToken)`.
- Produces `Task<Activity?> FindOwnedByIdAsync(Guid ownerUserId, Guid activityId, CancellationToken cancellationToken)`.
- Produces `Task<IReadOnlyList<Activity>> ListOwnedAsync(Guid ownerUserId, ActivityStatus? status, ActivityCategory? category, CancellationToken cancellationToken)`.
- Produces `Task<IReadOnlyList<ActivityEvaluation>> ListEvaluationsAsync(Guid ownerUserId, Guid activityId, CancellationToken cancellationToken)`.
- Produces `Task<ActivityEvaluation?> FindLatestEvaluationAsync(Guid ownerUserId, Guid activityId, CancellationToken cancellationToken)`.
- Produces `Task AddEvaluationAsync(ActivityEvaluation evaluation, CancellationToken cancellationToken)`.
- Produces `Task SaveChangesAsync(CancellationToken cancellationToken)` through `IUnitOfWork`.
- `IUnitOfWork` additionally produces `Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)`.

- [ ] **Step 1: Escrever testes de mapping**

```csharp
[Fact]
public void ActivityMapping_UsesExpectedTableColumnsAndConstraints()
{
    using var context = CreateContext();
    var entity = context.Model.FindEntityType(typeof(Activity));

    Assert.Equal("activities", entity!.GetTableName());
    Assert.NotNull(entity.FindProperty(nameof(Activity.OwnerUserId)));
    Assert.NotNull(entity.FindIndex(
        entity.FindProperty(nameof(Activity.OwnerUserId))!,
        entity.FindProperty(nameof(Activity.Status))!));
}
```

Adicionar testes para `activity_evaluations`, enum como string, `xmin` como
concurrency token, bitmask `smallint`, índices de avaliações e todas as
constraints de dono/recorrência/XP.

- [ ] **Step 2: Executar testes para confirmar a falha**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ActivityMappingTests"
```

Expected: falha porque `Activity` ainda não está no model do DbContext.

- [ ] **Step 3: Implementar configurações e repository**

Mapear propriedades para snake_case, `ActivityCategory`, `ActivityStatus` e
`RecurrenceType` como strings, `Weight`/`Difficulty` como smallint,
`RecurrenceRule` para os quatro campos persistidos e `DaysOfWeek` pelo
bitmask. Configurar `xmin` com `.IsRowVersion().IsConcurrencyToken()`.

Adicionar `DbSet<Activity>` e `DbSet<ActivityEvaluation>`. O repository deve
filtrar sempre por owner, usar `AsNoTracking` nas consultas de leitura e
ordenar avaliações por `CreatedAt DESC`.

`ExecuteInTransactionAsync` deve iniciar transação, executar a ação, salvar
alterações, confirmar em sucesso e fazer rollback se a ação lançar exceção.
Não capturar exceções silenciosamente.

- [ ] **Step 4: Gerar e inspecionar migration**

```powershell
dotnet ef migrations add CreateActivities --project src\Questify.Infrastructure --startup-project src\Questify.API --configuration Release --output-dir Data\Migrations --namespace Questify.Infrastructure.Data.Migrations
dotnet ef migrations script --idempotent --project src\Questify.Infrastructure --startup-project src\Questify.API --configuration Release
```

Confirmar no script: tabelas, FKs, `CHECK`s, `xmin`, índices, owner único
por XOR, consistência da recorrência e ausência de dados default sensíveis.

- [ ] **Step 5: Executar mapping e suíte unitária**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ActivityMappingTests|FullyQualifiedName~DbContextTests|FullyQualifiedName~QualityRulesTests"
```

Expected: todos passam.

- [ ] **Step 6: Commitar**

```powershell
git add src\Questify.Application\Abstractions\IActivityRepository.cs src\Questify.Infrastructure tests\Questify.UnitTests\Infrastructure\ActivityMappingTests.cs
git commit -m "feat: persist personal activities"
```

---

### Task 4: Implementar contrato e Fake evaluator

**Files:**

- Create: `src\Questify.Application\Abstractions\IActivityEvaluator.cs`
- Create: `src\Questify.Application\DTOs\ActivityEvaluationDtos.cs`
- Create: `src\Questify.Application\Validators\ActivityEvaluationResultValidator.cs`
- Create: `src\Questify.Infrastructure\AI\FakeActivityEvaluator.cs`
- Modify: `src\Questify.Application\DependencyInjection.cs`
- Modify: `src\Questify.Infrastructure\DependencyInjection.cs`
- Create: `tests\Questify.UnitTests\Application\ActivityEvaluationValidatorTests.cs`
- Create: `tests\Questify.UnitTests\Infrastructure\FakeActivityEvaluatorTests.cs`

**Interfaces:**

```csharp
public interface IActivityEvaluator
{
    Task<ActivityEvaluationResult> EvaluateAsync(
        ActivityEvaluationRequest request,
        CancellationToken cancellationToken);
}

public sealed record ActivityEvaluationRequest(
    string Title,
    string? Description,
    ActivityCategory Category,
    int? EstimatedDurationMinutes,
    int RequestedWeight,
    int RequestedDifficulty);

public sealed record ActivityEvaluationResult(
    int RecommendedWeight,
    int RecommendedDifficulty,
    string Justification,
    decimal? Confidence,
    string Provider,
    string ModelId,
    string CriteriaVersion);
```

- [ ] **Step 1: Escrever testes do Fake**

```csharp
[Fact]
public async Task EvaluateAsync_AdjustMarkerChangesValues()
{
    var result = await evaluator.EvaluateAsync(
        Request(title: "Treino [[ajustar]]", weight: 3, difficulty: 3),
        CancellationToken.None);

    Assert.Equal(2, result.RecommendedWeight);
    Assert.Equal(4, result.RecommendedDifficulty);
    Assert.True(result.Confidence == 1m);
}
```

Adicionar casos para título normal, `[[falha]]`, limites 1/5, provider Fake,
model `fake-1`, criteria `v1` e cancellation.

- [ ] **Step 2: Escrever testes do validator**

Cobrir resposta válida, peso/dificuldade `0`/`6`, justificativa vazia,
confidence fora de `0..1`, provider/model/version vazios e truncamento de
justificativa acima de 500 caracteres.

- [ ] **Step 3: Executar testes para confirmar a falha**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~FakeActivityEvaluatorTests|FullyQualifiedName~ActivityEvaluationValidatorTests"
```

Expected: falha de compilação porque o contrato e o Fake ainda não existem.

- [ ] **Step 4: Implementar contrato, validator e Fake**

O Fake deve lançar `ExternalServiceUnavailableException` com código
`ai_evaluation_unavailable` para `[[falha]]`, aplicar as transformações
determinísticas para `[[ajustar]]` e preservar os pedidos no caso normal.
O validator deve retornar um resultado normalizado ou lançar a exceção de
indisponibilidade, sem deixar valores inválidos chegarem ao domínio.

- [ ] **Step 5: Executar testes direcionados**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~FakeActivityEvaluatorTests|FullyQualifiedName~ActivityEvaluationValidatorTests"
```

Expected: todos passam.

- [ ] **Step 6: Commitar**

```powershell
git add src\Questify.Application src\Questify.Infrastructure\AI tests\Questify.UnitTests\Application\ActivityEvaluationValidatorTests.cs tests\Questify.UnitTests\Infrastructure\FakeActivityEvaluatorTests.cs
git commit -m "feat: add activity evaluator contract and fake provider"
```

---

### Task 5: Implementar Anthropic evaluator e configuração

**Files:**

- Create: `src\Questify.Infrastructure\AI\AiOptions.cs`
- Create: `src\Questify.Infrastructure\AI\AnthropicActivityEvaluator.cs`
- Create: `src\Questify.Infrastructure\AI\AnthropicResponseParser.cs`
- Modify: `src\Questify.Infrastructure\DependencyInjection.cs`
- Modify: `src\Questify.Infrastructure\Questify.Infrastructure.csproj` only if the resilience package is missing.
- Create: `tests\Questify.UnitTests\Infrastructure\AnthropicActivityEvaluatorTests.cs`

**Interfaces:**

- Produces `AiOptions.Provider`, `ApiKey`, `Model`, `BaseUrl`, `TimeoutSeconds`, `MaxRetries`, `MaxTokens`.
- Produces `AnthropicActivityEvaluator : IActivityEvaluator`.
- Produces parser behavior that maps valid Anthropic message content into `ActivityEvaluationResult`.

- [ ] **Step 1: Confirmar contrato atual do provedor**

Antes de escrever o cliente, consultar as documentações oficiais:

- `https://platform.claude.com/docs/en/build-with-claude/structured-outputs`
- `https://docs.claude.com/en/api/overview`

Confirmar o envelope `POST /v1/messages`, headers, bloco `content`, `stop_reason`,
`output_config.format.type = "json_schema"` e o suporte do modelo configurado.
Se o envelope tiver mudado, registrar a alteração em
`Docs\05_AVALIACAO_IA.md` e manter os testes baseados no contrato confirmado.

- [ ] **Step 2: Escrever testes de contrato com handler falso**

```csharp
[Fact]
public async Task EvaluateAsync_SendsStructuredSchemaWithoutPersonalData()
{
    var handler = new StubHttpMessageHandler(
        HttpStatusCode.OK,
        AnthropicResponseJson(weight: 3, difficulty: 4));
    var evaluator = CreateEvaluator(handler);

    var result = await evaluator.EvaluateAsync(
        new ActivityEvaluationRequest(
            "Estudar C#",
            "Uma hora",
            ActivityCategory.Studies,
            60,
            3,
            3),
        CancellationToken.None);

    Assert.Equal(4, result.RecommendedDifficulty);
    Assert.Contains("\"type\":\"json_schema\"", handler.LastRequestBody);
    Assert.DoesNotContain("user-id", handler.LastRequestBody);
    Assert.DoesNotContain("email", handler.LastRequestBody);
}
```

Adicionar testes para JSON malformado, content ausente, campos ausentes,
valores 0/6/3.5/string, justificativa vazia e grande, confidence fora da
faixa, 401 sem retry, 429 seguido de sucesso, 500 persistente, timeout,
cancellation e headers sem expor a chave em mensagens.

- [ ] **Step 3: Executar testes para confirmar a falha**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~AnthropicActivityEvaluatorTests"
```

Expected: falha de compilação porque o cliente Anthropic ainda não existe.

- [ ] **Step 4: Implementar configuração e cliente**

Validar no startup: provider é `Fake` ou `Anthropic`; quando Anthropic, chave,
modelo, base URL, timeout, retry e max tokens devem ser válidos. Registrar
`AiOptions` e `IActivityEvaluator` por provider.

Usar `IHttpClientFactory` com base URL configurável. Enviar headers
`x-api-key`, `anthropic-version: 2023-06-01` e `content-type`. Usar timeout
configurado e uma única retentativa para rede, timeout, 429, 5xx e resposta
JSON inválida. Não repetir 401/403. Converter qualquer falha definitiva em
`ExternalServiceUnavailableException("ai_evaluation_unavailable", ...)`.

O parser deve validar o JSON antes de construir o resultado, descartar
confidence fora da faixa, remover caracteres de controle da justificativa e
limitar a 500 caracteres.

- [ ] **Step 5: Executar contrato e quality rules**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~AnthropicActivityEvaluatorTests|FullyQualifiedName~QualityRulesTests"
```

Expected: todos passam sem warnings.

- [ ] **Step 6: Commitar**

```powershell
git add src\Questify.Infrastructure\AI src\Questify.Infrastructure\DependencyInjection.cs tests\Questify.UnitTests\Infrastructure\AnthropicActivityEvaluatorTests.cs Docs\05_AVALIACAO_IA.md
git commit -m "feat: add Anthropic activity evaluator"
```

---

### Task 6: Implementar criação de atividade

**Files:**

- Create: `src\Questify.Application\DTOs\ActivityRequests.cs`
- Create: `src\Questify.Application\DTOs\ActivityDtos.cs`
- Create: `src\Questify.Application\Validators\ActivityRequestValidator.cs`
- Create: `src\Questify.Application\UseCases\Activities\CreateActivityUseCase.cs`
- Modify: `src\Questify.Application\DependencyInjection.cs`
- Create: `tests\Questify.UnitTests\Application\CreateActivityUseCaseTests.cs`

**Interfaces:**

- Produces `CreateActivityCommand` with title, description, category, duration, desired weight/difficulty and recurrence input.
- Produces `CreateActivityUseCase.ExecuteAsync(CreateActivityCommand command, CancellationToken cancellationToken) -> ActivityResponse`.
- Consumes `ICurrentUser`, `IActivityRepository`, `IActivityEvaluator`, `IUnitOfWork`, `TimeProvider`, `ActivityInputHashCalculator` and `XpCalculator`.

- [ ] **Step 1: Escrever testes de criação**

```csharp
[Fact]
public async Task ExecuteAsync_UsesAcceptedEvaluationValuesAndPersistsOneEvaluation()
{
    evaluator
        .Setup(x => x.EvaluateAsync(It.IsAny<ActivityEvaluationRequest>(), It.IsAny<CancellationToken>()))
        .ReturnsAsync(new ActivityEvaluationResult(2, 4, "Ajustado.", 0.9m, "Fake", "fake-1", "v1"));

    var response = await useCase.ExecuteAsync(CreateCommand(weight: 3, difficulty: 3), CancellationToken.None);

    Assert.Equal(2, response.Weight);
    Assert.Equal(4, response.Difficulty);
    Assert.True(response.Evaluation!.WasAdjusted);
    evaluator.VerifyAll();
    repository.Verify(x => x.AddAsync(It.IsAny<Activity>(), It.IsAny<ActivityEvaluation>(), It.IsAny<CancellationToken>()), Times.Once);
}
```

Adicionar testes para XP calculado pelo domínio, falha do avaliador sem
`AddAsync`, limite ativo atingido antes da IA, request inválido, hash
normalizado, owner/creator atual e transação única.

- [ ] **Step 2: Escrever teste de campos e persistência**

Garantir que o command não tenha propriedade `XpReward`, que a resposta
retorne `evaluation`, que `CreatedAt`/`UpdatedAt` sejam UTC e que o valor
persistido seja o aceito, não o solicitado.

- [ ] **Step 3: Executar testes para confirmar a falha**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~CreateActivityUseCaseTests"
```

Expected: falha de compilação porque o caso de uso e contratos ainda não existem.

- [ ] **Step 4: Implementar o caso de uso**

Validar o command com FluentValidation, contar atividades `Active`, calcular
hash, chamar o avaliador fora da transação, validar/normalizar a resposta,
criar `Weight`/`Difficulty`, calcular XP e construir as duas entidades.
Persistir ambas pela transação do `IUnitOfWork`. Em qualquer falha externa,
não chamar persistência. A resposta deve conter avaliação somente na criação.

- [ ] **Step 5: Executar criação e suíte Application**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~CreateActivityUseCaseTests|FullyQualifiedName~Application"
```

Expected: todos passam.

- [ ] **Step 6: Commitar**

```powershell
git add src\Questify.Application tests\Questify.UnitTests\Application\CreateActivityUseCaseTests.cs
git commit -m "feat: add activity creation use case"
```

---

### Task 7: Expor criação e configurar contrato HTTP

**Files:**

- Create: `src\Questify.API\Contracts\Activities\ActivityRequest.cs`
- Create: `src\Questify.API\Contracts\Activities\ActivityResponse.cs`
- Create: `src\Questify.API\Contracts\Activities\ActivityEvaluationResponse.cs`
- Create: `src\Questify.API\Controllers\ActivitiesController.cs`
- Modify: `src\Questify.API\Extensions\ServiceCollectionExtensions.cs`
- Modify: `src\Questify.API\Middleware\ExceptionHandlingMiddleware.cs` only if needed for exact AI ProblemDetails.
- Create: `tests\Questify.IntegrationTests\ActivityCreationTests.cs`

**Interfaces:**

- Produces `POST /api/v1/activities -> 201 Created`.
- Produces `ActivityRequest` with `Title`, `Description`, `Category`, `Weight`, `Difficulty`, `EstimatedDurationMinutes`, `Recurrence`.
- Produces `ActivityResponse` with accepted values, XP, recurrence, status, timestamps and nullable evaluation.

- [ ] **Step 1: Escrever testes HTTP de criação**

```csharp
[Fact]
public async Task CreateActivity_Returns201LocationAcceptedValuesEvaluationAndXp()
{
    var client = await CreateAuthenticatedClientAsync();

    var response = await client.PostAsJsonAsync(
        "/api/v1/activities",
        CreateRequest(title: "Estudar C#"));

    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    Assert.NotNull(response.Headers.Location);
    var body = await response.Content.ReadFromJsonAsync<ActivityResponse>();
    Assert.NotNull(body);
    Assert.NotNull(body!.Evaluation);
    Assert.InRange(body.XpReward, 6, 100);
}
```

Adicionar testes para request inválido, campo `xpReward` extra com 400,
`[[falha]]` com 503 e banco sem atividade/avaliação, `[[ajustar]]` com
`wasAdjusted`, limite 422, rate limit 429 e usuário não autenticado 401.

- [ ] **Step 2: Executar testes para confirmar a falha**

```powershell
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ActivityCreationTests"
```

Expected: falha com 404 porque `ActivitiesController` ainda não existe.

- [ ] **Step 3: Configurar desserialização estrita**

Configurar `AddControllers().AddJsonOptions` com
`JsonUnmappedMemberHandling.Disallow`. O contrato de erro deve manter
`ProblemDetails` e responder 400 para propriedades desconhecidas, sem aceitar
XP ou campos internos.

- [ ] **Step 4: Implementar controller e rate limit**

Adicionar `ActivitiesController` com `[Authorize]`, rota
`api/v1/activities`, injeção apenas do caso de uso e
`[EnableRateLimiting(ServiceCollectionExtensions.AiEvaluationRateLimitPolicy)]`
no POST. Usar `CreatedAtAction` com `Location` para o recurso criado.

Atualizar a mensagem de rejeição do rate limiter para ser genérica
(`"Limite de requisições excedido."`) ou específica por política, sem afirmar
que toda rejeição é autenticação.

- [ ] **Step 5: Executar integração de criação**

```powershell
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ActivityCreationTests"
```

Expected: todos os cenários passam com PostgreSQL/Testcontainers.

- [ ] **Step 6: Commitar**

```powershell
git add src\Questify.API tests\Questify.IntegrationTests\ActivityCreationTests.cs
git commit -m "feat: expose activity creation endpoint"
```

---

### Task 8: Implementar gerenciamento e histórico

**Files:**

- Create: `src\Questify.Application\UseCases\Activities\ListActivitiesUseCase.cs`
- Create: `src\Questify.Application\UseCases\Activities\GetActivityUseCase.cs`
- Create: `src\Questify.Application\UseCases\Activities\UpdateActivityUseCase.cs`
- Create: `src\Questify.Application\UseCases\Activities\ArchiveActivityUseCase.cs`
- Create: `src\Questify.Application\UseCases\Activities\GetActivityEvaluationsUseCase.cs`
- Modify: `src\Questify.Application\DependencyInjection.cs`
- Modify: `src\Questify.API\Controllers\ActivitiesController.cs`
- Create: `tests\Questify.UnitTests\Application\UpdateActivityUseCaseTests.cs`
- Create: `tests\Questify.IntegrationTests\ActivityManagementTests.cs`

**Interfaces:**

- Produces `GET /api/v1/activities`.
- Produces `GET /api/v1/activities/{id}`.
- Produces `PUT /api/v1/activities/{id}`.
- Produces `POST /api/v1/activities/{id}/archive`.
- Produces `GET /api/v1/activities/{id}/evaluations`.
- `UpdateActivityUseCase.ExecuteAsync(Guid activityId, UpdateActivityCommand command, CancellationToken cancellationToken) -> ActivityResponse`.
- `ArchiveActivityUseCase.ExecuteAsync(Guid activityId, CancellationToken cancellationToken) -> void`.

- [ ] **Step 1: Escrever testes de edição e reavaliação**

```csharp
[Fact]
public async Task UpdateOnlyRecurrence_RecalculatesXpWithoutCallingEvaluator()
{
    var command = UpdateCommand(
        title: existing.Title,
        description: existing.Description,
        category: existing.Category,
        weight: 3,
        difficulty: 3,
        recurrence: CreateWeeklyRule());

    await useCase.ExecuteAsync(existing.Id, command, CancellationToken.None);

    evaluator.Verify(x => x.EvaluateAsync(It.IsAny<ActivityEvaluationRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    repository.Verify(x => x.AddEvaluationAsync(It.IsAny<ActivityEvaluation>(), It.IsAny<CancellationToken>()), Times.Never);
}
```

Adicionar testes para hash igual sem IA, título alterado com nova avaliação,
falha da nova avaliação sem mutar a entidade, edição arquivada 422, outro
usuário 404, recorrência com início ajustado para `max(informada, amanhã)`,
histórico preservado e mudança de categoria/duração/peso/dificuldade.

- [ ] **Step 2: Escrever testes de consultas e arquivamento**

Cobrir status `Active` padrão, filtro `Archived`, categoria, detalhe de
atividade própria, histórico mais recente primeiro, arquivamento 204,
repetição de arquivamento e isolamento por owner.

- [ ] **Step 3: Executar testes para confirmar a falha**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~UpdateActivityUseCaseTests"
```

Expected: falha porque os casos de uso de gerenciamento ainda não existem.

- [ ] **Step 4: Implementar casos de uso**

Cada consulta deve filtrar por usuário no repository. A atualização deve
carregar a avaliação vigente, recalcular o hash com os valores solicitados e
escolher exatamente um caminho: nova IA para hash diferente, recalcular XP
sem IA para mudança exclusiva de recorrência ou persistência simples quando
não houver mudança relevante.

Para mudança de recorrência, ajustar `StartDate` para o maior entre a data
informada e amanhã obtido por `LocalDateCalculator` no fuso do usuário.
Não alterar avaliações ou conclusões históricas.

- [ ] **Step 5: Implementar rotas e executar testes HTTP**

Adicionar actions ao controller com respostas `200`, `204`, `400`, `404`,
`422`, `429` e `503` conforme o contrato. Nunca retornar `evaluation` em GET
ou edição sem nova avaliação; histórico deve ser consultado pela rota própria.

```powershell
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ActivityManagementTests"
```

Expected: todos os cenários de gerenciamento passam.

- [ ] **Step 6: Commitar**

```powershell
git add src\Questify.Application src\Questify.API\Controllers\ActivitiesController.cs tests\Questify.UnitTests\Application\UpdateActivityUseCaseTests.cs tests\Questify.IntegrationTests\ActivityManagementTests.cs
git commit -m "feat: add activity management endpoints"
```

---

### Task 9: Validar a Fase 3 e atualizar documentação

Status: parcial; a suíte unitária e os builds dos projetos passaram, mas a
integração ainda tem duas falhas conhecidas e a validação da migration ficou
bloqueada por limitação ambiental. Os resultados estão registrados em
`.superpowers\sdd\phase3-task-9-report.md`; portanto, não há aceitação integral
da Fase 3 neste ambiente.

**Files:**

- Modify: `Docs\04_API.md`.
- Modify: `Docs\05_AVALIACAO_IA.md` only if the verified Anthropic envelope differs.
- Modify: `Docs\FASE_3_IMPLEMENTATION_PLAN.md` to mark completed steps.
- Create: `.superpowers\sdd\phase3-final-review.md` as a local review artifact.

- [x] **Step 1: Executar toda a suíte unitária — PASS**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore
```

Expected: todos passam, sem testes ignorados.

- [~] **Step 2: Executar integração com PostgreSQL — PARCIAL**

Executado com PostgreSQL/Testcontainers: 52 aprovados, 2 falhas conhecidas e
0 ignorados. A suíte não atingiu o resultado esperado de aprovação integral.

```powershell
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --configuration Release --no-restore
```

Expected: todos os testes de autenticação, perfil e atividades passam; Docker
Desktop deve estar disponível para Testcontainers.

- [x] **Step 3: Compilar projetos afetados — PASS**

```powershell
dotnet build src\Questify.Domain\Questify.Domain.csproj --configuration Release --no-restore
dotnet build src\Questify.Application\Questify.Application.csproj --configuration Release --no-restore
dotnet build src\Questify.Infrastructure\Questify.Infrastructure.csproj --configuration Release --no-restore
dotnet build src\Questify.API\Questify.API.csproj --configuration Release --no-restore
dotnet build tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore
dotnet build tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --configuration Release --no-restore
```

Expected: zero errors e zero warnings.

- [~] **Step 4: Validar migration e higiene — PARCIAL/BLOQUEADO**

A geração do script idempotente ficou bloqueada pela indisponibilidade do feed
privado durante `NU1900`; `git diff --check` passou. A higiene do diff foi
validada, mas a validação da migration não foi concluída.

```powershell
dotnet ef migrations script --idempotent --project src\Questify.Infrastructure --startup-project src\Questify.API --configuration Release
git diff --check
git status --short
```

Confirmar que nenhum segredo, chave, `bin`, `obj` ou arquivo fora do escopo
foi incluído.

- [x] **Step 5: Fazer revisão ampla da Fase 3 — REGISTRADA COM LIMITAÇÕES**

Registrar em `.superpowers\sdd\phase3-final-review.md` os resultados de:

- invariantes de atividade e avaliação;
- owner isolation e autorização;
- atomicidade e ausência de persistência em falha de IA;
- hash/reavaliação;
- contratos Fake/Anthropic e privacidade;
- rate limit, limite de atividades e campos desconhecidos;
- migration, `xmin`, índices e constraints;
- cobertura dos critérios de aceite.

- [x] **Step 6: Atualizar documentação e marcar o plano — PASS**

Atualizar `Docs\04_API.md` somente com contratos implementados, atualizar
`Docs\05_AVALIACAO_IA.md` com qualquer diferença confirmada no provedor,
marcar os passos executados neste plano e registrar os números reais dos
testes no ledger SDD.

- [x] **Step 7: Commitar validação — PASS**

```powershell
git add Docs\04_API.md Docs\05_AVALIACAO_IA.md Docs\FASE_3_IMPLEMENTATION_PLAN.md .superpowers\sdd\phase3-final-review.md
git commit -m "docs: validate phase 3 activities delivery"
```

---

## Self-review do plano

### Cobertura do design

- Entidades, value objects, constraints e migrations: Tasks 1–3.
- Hash e reavaliação: Tasks 2, 6 e 8.
- `IActivityEvaluator`, Fake e validação: Task 4.
- Anthropic, structured output, retry, timeout e privacidade: Task 5.
- Criação síncrona, atomicidade e limite: Tasks 6–7.
- Listagem, detalhe, edição, arquivamento e histórico: Task 8.
- Campos extras, rate limit e ProblemDetails: Task 7.
- Testes unitários, contrato, integração e validação final: Tasks 1–9.
- Documentação da API e do provedor: Task 9.

### Consistência de interfaces

- `ActivityDraft` é consumido por `Activity.Create` e `Activity.Update`.
- `ActivityEvaluationResult` é produzido por ambos os avaliadores e validado
  antes de ser usado pelos casos de uso.
- `ActivityInputHashCalculator` usa a mesma ordem de campos na criação e edição.
- `IActivityRepository` filtra owner em todas as consultas de usuário.
- `IUnitOfWork.ExecuteInTransactionAsync` é usado somente para persistência
  após avaliação externa bem-sucedida.
- `ActivityResponse.Evaluation` é preenchido somente em criação ou quando uma
  nova avaliação foi executada.

### Escopo

- A Fase 3 não implementa conclusões, ocorrências, agenda, grupos,
  conquistas ou transações de XP.
- Nenhum endpoint de `/completions` ou `/occurrences` aparece neste plano.
- O XP da atividade é apenas o valor calculado e persistido; somar XP ao
  usuário permanece responsabilidade da Fase 4.
