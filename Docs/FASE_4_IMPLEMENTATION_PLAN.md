# Fase 4 — Conclusões, XP, nível, streak, histórico e agenda Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implementar o ciclo individual completo de gamificação: conclusão de ocorrências, XP transacional com teto diário, nível, streak, livro-razão, histórico e agenda.

**Architecture:** A conclusão será um caso de uso de aplicação fino, apoiado por colaboradores de domínio e repositórios explícitos. A operação de escrita ocorrerá em uma única transação EF Core, que relê e bloqueia a atividade do usuário com `FOR UPDATE` antes de revalidar status, recorrência e snapshots; o progresso também é carregado com bloqueio de linha. O índice único da ocorrência permanece a autoridade contra duplicidade, conflitos transacionais têm retentativa limitada e o evento `ActivityCompleted` será publicado somente após o commit por um dispatcher síncrono em processo. Leituras de ocorrências, histórico e agenda serão calculadas sob demanda, sem persistir ocorrências.

**Tech Stack:** .NET 8, C# 12, ASP.NET Core, EF Core 8, PostgreSQL/Npgsql, xUnit, Moq, Testcontainers, `TimeProvider`, Clean Architecture.

## Global Constraints

- XP, nível, streak e datas locais são calculados exclusivamente no backend.
- `Domain` não depende de EF Core, ASP.NET ou `Infrastructure`; `Application` não depende de `Infrastructure`/API.
- Não usar `DateTime.Now` ou `DateTime.UtcNow`; usar `TimeProvider`.
- A conclusão é uma única transação contendo conclusão, transação de XP e progresso.
- O índice único `(activity_id, user_id, occurrence_date)` é a autoridade contra duplicidade.
- Conflitos transacionais têm no máximo três tentativas; falha final usa `concurrency_conflict`. A conclusão usa bloqueio pessimista `FOR UPDATE` para revalidar a atividade dentro da transação, em vez de depender de `xmin` para essa janela.
- Conclusões com `xpAwarded = 0` são persistidas, atualizam streak e não criam `XpTransaction`.
- `totalXp` deve permanecer igual à soma das transações de XP.
- Datas de calendário usam `DateOnly`; timestamps persistidos são UTC.
- Enums persistidos usam texto, nunca números.
- Mensagens de usuário ficam em PT-BR; identificadores, JSON e banco permanecem em inglês.
- Métodos devem ter no máximo 30 linhas, até 3 parâmetros, complexidade até 9 e construtores com até 5 dependências.
- Não adicionar MediatR, AutoMapper, outbox, filas, jobs ou handlers de conquistas.
- Não aceitar XP, nível, streak ou valores calculados pelo cliente.
- Não expor atividades pessoais de outro usuário; recursos de terceiros respondem 404.
- Não excluir fisicamente conclusões ou transações.
- Commits devem usar Conventional Commits e incluir `phase-4`.

---

## Mapa de arquivos

### Criar

- `src/Questify.Domain/Entities/ActivityCompletion.cs` — entidade imutável após criação, com snapshots históricos.
- `src/Questify.Domain/Entities/XpTransaction.cs` — entrada append-only do livro-razão.
- `src/Questify.Domain/Events/ActivityCompleted.cs` — evento de conclusão confirmado.
- `src/Questify.Domain/Services/OccurrenceResolver.cs` — regras de ocorrência concluível e intervalo.
- `src/Questify.Application/Abstractions/ICompletionRepository.cs` — escrita e leituras de conclusão.
- `src/Questify.Application/Abstractions/IXpTransactionRepository.cs` — escrita e leituras do livro-razão.
- `src/Questify.Application/Abstractions/IProgressRepository.cs` — carregamento de progresso com concorrência.
- `src/Questify.Application/Abstractions/IEventDispatcher.cs` — publicação síncrona em processo.
- `src/Questify.Application/Abstractions/ICompletionQueries.cs` — projeções de conclusão.
- `src/Questify.Application/Abstractions/IXpTransactionQueries.cs` — projeções de transação.
- `src/Questify.Application/Abstractions/IAgendaQueries.cs` — projeções da agenda.
- `src/Questify.Application/DTOs/CompletionDtos.cs` — comandos, respostas e itens de leitura.
- `src/Questify.Application/DTOs/AgendaDtos.cs` — itens e status da agenda.
- `src/Questify.Application/UseCases/Activities/CompleteOccurrenceUseCase.cs` — orquestração da conclusão.
- `src/Questify.Application/UseCases/Activities/GetActivityOccurrencesUseCase.cs` — ocorrências calculadas.
- `src/Questify.Application/UseCases/Users/GetCompletionHistoryUseCase.cs` — histórico paginado.
- `src/Questify.Application/UseCases/Users/GetXpTransactionHistoryUseCase.cs` — histórico paginado de XP.
- `src/Questify.Application/UseCases/Users/GetAgendaUseCase.cs` — agenda calculada.
- `src/Questify.Infrastructure/Repositories/CompletionRepository.cs`
- `src/Questify.Infrastructure/Repositories/XpTransactionRepository.cs`
- `src/Questify.Infrastructure/Repositories/ProgressRepository.cs`
- `src/Questify.Infrastructure/Queries/CompletionQueries.cs`
- `src/Questify.Infrastructure/Queries/XpTransactionQueries.cs`
- `src/Questify.Infrastructure/Queries/AgendaQueries.cs`
- `src/Questify.Infrastructure/Events/InProcessEventDispatcher.cs`
- `src/Questify.Infrastructure/Data/Configurations/ActivityCompletionConfiguration.cs`
- `src/Questify.Infrastructure/Data/Configurations/XpTransactionConfiguration.cs`
- Generated migration under `src\Questify.Infrastructure\Data\Migrations\` from the `AddCompletionsAndXpTransactions` migration name.
- `tests/Questify.UnitTests/Domain/OccurrenceResolverTests.cs`
- `tests/Questify.UnitTests/Domain/ActivityCompletionTests.cs`
- `tests/Questify.UnitTests/Domain/XpTransactionTests.cs`
- `tests/Questify.UnitTests/Application/CompleteOccurrenceUseCaseTests.cs`
- `tests/Questify.UnitTests/Application/AgendaTests.cs`
- `tests/Questify.IntegrationTests/ActivityCompletionTests.cs`
- `tests/Questify.IntegrationTests/HistoryAndAgendaTests.cs`
- `Docs/RELATORIO_FASE_4.md`

### Modificar

- `src/Questify.Domain/Entities/UserProgress.cs` — garantir atualização de streak e XP no fluxo transacional existente.
- `src/Questify.Application/Abstractions/IActivityRepository.cs` — expor atividade própria para conclusão e consultas de atividade.
- `src/Questify.Application/UseCases/Activities/CompletionPreparation.cs` e `CompletionPersistence.cs` — preparar fora da transação e reler/revalidar a atividade sob bloqueio dentro da transação.
- `src/Questify.Infrastructure/Data/QuestifyDbContext.cs` — registrar os novos `DbSet`s.
- `src/Questify.Infrastructure/Data/UnitOfWork.cs` — preservar a transação e o mapeamento de conflito.
- `src/Questify.API/Controllers/ActivitiesController.cs` — endpoint de conclusão e ocorrências.
- `src/Questify.API/Controllers/UsersController.cs` — progresso real, históricos e agenda.
- `src/Questify.API/Contracts/Activities/ActivityContracts.cs` — contratos HTTP de conclusão e ocorrência.
- `src/Questify.API/Contracts/Users/UserContracts.cs` — contratos paginados e agenda.
- `src/Questify.API/Program.cs` ou extensão equivalente — registrar repositórios, queries, dispatcher e use cases.
- `Docs/02_MODELO_DE_DADOS.md`, `Docs/03_REGRAS_DE_DOMINIO.md`, `Docs/04_API.md`, `Docs/06_PLANO_DE_IMPLEMENTACAO.md`.

---

### Task 1: Criar entidades, contratos de persistência e migration

**Files:**
- Create: `src/Questify.Domain/Entities/ActivityCompletion.cs`
- Create: `src/Questify.Domain/Entities/XpTransaction.cs`
- Create: `src/Questify.Application/Abstractions/ICompletionRepository.cs`
- Create: `src/Questify.Application/Abstractions/IXpTransactionRepository.cs`
- Create: `src/Questify.Application/Abstractions/IProgressRepository.cs`
- Create: `src/Questify.Infrastructure/Data/Configurations/ActivityCompletionConfiguration.cs`
- Create: `src/Questify.Infrastructure/Data/Configurations/XpTransactionConfiguration.cs`
- Modify: `src/Questify.Infrastructure/Data/QuestifyDbContext.cs`
- Modify: `src/Questify.Application/Abstractions/IActivityRepository.cs`
- Test: `tests/Questify.UnitTests/Domain/ActivityCompletionTests.cs`
- Test: `tests/Questify.UnitTests/Domain/XpTransactionTests.cs`

**Interfaces:**
- `ActivityCompletion.Create(Guid activityId, Guid userId, DateOnly occurrenceDate, DateTimeOffset completedAt, DateOnly completedOnLocalDate, int xpAwarded, int? durationMinutesSnapshot, ActivityCategory categorySnapshot)`.
- `XpTransaction.CreateActivityCompletion(Guid userId, Guid completionId, int amount, DateTimeOffset occurredAt)`.
- `ICompletionRepository.AddAsync(ActivityCompletion, CancellationToken)`.
- `ICompletionRepository.ExistsAsync(Guid activityId, Guid userId, DateOnly occurrenceDate, CancellationToken)`.
- `ICompletionRepository.SumXpAwardedOnLocalDateAsync(Guid userId, DateOnly localDate, CancellationToken)`.
- `ICompletionRepository.CountAsync(CompletionHistoryFilter, CancellationToken)`.
- `ICompletionRepository.ListAsync(CompletionHistoryFilter, CancellationToken)`.
- `IXpTransactionRepository.AddAsync(XpTransaction, CancellationToken)`.
- `IXpTransactionRepository.CountAsync(XpTransactionHistoryFilter, CancellationToken)`.
- `IXpTransactionRepository.ListAsync(XpTransactionHistoryFilter, CancellationToken)`.
- `IProgressRepository.FindForUpdateAsync(Guid userId, CancellationToken)`.

- [x] **Step 1: Write failing entity tests**

```csharp
[Fact]
public void Create_WithZeroXp_PreservesCompletionWithoutCreatingTransaction()
{
    var completion = ActivityCompletion.Create(
        Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 12, 2),
        DateTimeOffset.Parse("2026-12-02T23:00:00Z"),
        new DateOnly(2026, 12, 2), 0, 30, ActivityCategory.Studies);

    Assert.Equal(0, completion.XpAwarded);
    Assert.Equal(ActivityCategory.Studies, completion.CategorySnapshot);
}

[Fact]
public void CreateActivityCompletion_RejectsNonPositiveAmount()
{
    Assert.Throws<ArgumentOutOfRangeException>(() =>
        XpTransaction.CreateActivityCompletion(
        Guid.NewGuid(), Guid.NewGuid(), 0,
        DateTimeOffset.Parse("2026-12-02T23:00:00Z")));
}
```

- [x] **Step 2: Run focused tests and verify failure**

Run: `dotnet test tests/Questify.UnitTests --filter "FullyQualifiedName~ActivityCompletionTests|FullyQualifiedName~XpTransactionTests" --no-restore`

Expected: FAIL because the new entities do not exist.

- [x] **Step 3: Implement entities with private constructors and invariant checks**

```csharp
public sealed class ActivityCompletion
{
    private ActivityCompletion() { }

    public Guid Id { get; private set; }
    public Guid ActivityId { get; private set; }
    public Guid UserId { get; private set; }
    public DateOnly OccurrenceDate { get; private set; }
    public DateTime CompletedAt { get; private set; }
    public DateOnly CompletedOnLocalDate { get; private set; }
    public int XpAwarded { get; private set; }
    public int? DurationMinutesSnapshot { get; private set; }
    public ActivityCategory CategorySnapshot { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public static ActivityCompletion Create(
        Guid activityId, Guid userId, DateOnly occurrenceDate,
        DateTimeOffset completedAt, DateOnly completedOnLocalDate,
        int xpAwarded, int? durationMinutesSnapshot,
        ActivityCategory categorySnapshot)
    {
        ValidateIds(activityId, userId);
        ArgumentOutOfRangeException.ThrowIfNegative(xpAwarded);
        if (durationMinutesSnapshot is < 1 or > 1440)
        {
            throw new ArgumentOutOfRangeException(nameof(durationMinutesSnapshot));
        }

        return new ActivityCompletion
        {
            Id = Guid.NewGuid(),
            ActivityId = activityId,
            UserId = userId,
            OccurrenceDate = occurrenceDate,
            CompletedAt = completedAt.UtcDateTime,
            CompletedOnLocalDate = completedOnLocalDate,
            XpAwarded = xpAwarded,
            DurationMinutesSnapshot = durationMinutesSnapshot,
            CategorySnapshot = categorySnapshot,
            CreatedAt = completedAt.UtcDateTime
        };
    }
}
```

- [x] **Step 4: Add EF mappings, DbSets, repositories and database constraints**

The mappings must use `date` for `DateOnly`, `timestamptz` for UTC timestamps, text enum conversion, a unique index on `(ActivityId, UserId, OccurrenceDate)`, indexes for local-date and completion-time queries, positive XP check constraints, and the partial unique source-completion index for `XpTransaction`.

- [x] **Step 5: Generate and inspect the migration**

Run:

```powershell
dotnet ef migrations add AddCompletionsAndXpTransactions `
  --project src/Questify.Infrastructure `
  --startup-project src/Questify.API `
  --output-dir Data/Migrations
```

Expected: migration creates `activity_completions`, `xp_transactions`, foreign keys, checks and indexes without altering existing phase 3 tables.

- [x] **Step 6: Run tests and commit**

Run: `dotnet test tests/Questify.UnitTests --no-restore`

Expected: all unit tests pass.

Commit:

```text
feat(phase-4): add completion and xp ledger persistence
```

---

### Task 2: Implement occurrence resolution and event infrastructure

**Files:**
- Create: `src/Questify.Domain/Services/OccurrenceResolver.cs`
- Create: `src/Questify.Domain/Events/ActivityCompleted.cs`
- Create: `src/Questify.Application/Abstractions/IEventDispatcher.cs`
- Create: `src/Questify.Infrastructure/Events/InProcessEventDispatcher.cs`
- Create: `tests/Questify.UnitTests/Domain/OccurrenceResolverTests.cs`
- Modify: `src/Questify.Domain/Services/RecurrenceStrategyResolver.cs` only if a shared strategy helper is required.

**Interfaces:**
- `OccurrenceResolver.ResolveForCompletion(Activity activity, DateOnly today) -> DateOnly`.
- `OccurrenceResolver.GetOccurrences(Activity activity, DateOnly from, DateOnly to) -> IReadOnlyList<DateOnly>`.
- `IEventDispatcher.PublishAsync<TEvent>(TEvent domainEvent, CancellationToken cancellationToken)`.
- `ActivityCompleted(Guid ActivityId, Guid UserId, Guid CompletionId, DateOnly OccurrenceDate, int XpAwarded, DateOnly CompletedOnLocalDate)`.

- [x] **Step 1: Write failing tests for all occurrence types**

```csharp
[Theory]
[InlineData(RecurrenceType.Daily)]
[InlineData(RecurrenceType.Weekly)]
[InlineData(RecurrenceType.Monthly)]
public void ResolveForCompletion_RequiresTodayToBeAnOccurrence(RecurrenceType type)
{
    var activity = ActivityFixtures.Create(type, new DateOnly(2026, 12, 2));
    var invalidDate = new DateOnly(2026, 12, 3);

    Assert.Throws<DomainException>(() =>
        OccurrenceResolver.ResolveForCompletion(activity, invalidDate));
}

[Fact]
public void ResolveForCompletion_AllowsUniqueActivityAfterStartDate()
{
    var activity = ActivityFixtures.Create(RecurrenceType.None, new DateOnly(2026, 12, 2));

    var occurrence = OccurrenceResolver.ResolveForCompletion(
        activity, new DateOnly(2026, 12, 5));

    Assert.Equal(new DateOnly(2026, 12, 2), occurrence);
}
```

- [x] **Step 2: Run focused tests and verify failure**

Run: `dotnet test tests/Questify.UnitTests --filter FullyQualifiedName~OccurrenceResolverTests --no-restore`

Expected: FAIL because the resolver is not implemented.

- [x] **Step 3: Implement the resolver by delegating to recurrence strategies**

The resolver must:

1. reject `today < StartDate`;
2. for `None`, return `StartDate` when `today >= StartDate`;
3. for recurring activities, require `IsOccurrenceOn(rule, today)`;
4. throw `DomainException("occurrence_not_available", "A ocorrência não está disponível nesta data.")` for invalid dates;
5. reject intervals where `from > to` or `to - from > 31 days`;
6. never write to the database.

- [x] **Step 4: Add the event record and dispatcher**

`InProcessEventDispatcher` must maintain a read-only list of registered handlers internally, publish synchronously in registration order, and surface handler exceptions. Phase 4 registers no external handlers; publishing a completion with no handlers is a successful no-op.

- [x] **Step 5: Run tests and commit**

Run: `dotnet test tests/Questify.UnitTests --no-restore`

Expected: all unit tests pass.

Commit:

```text
feat(phase-4): resolve occurrences and publish completion events
```

---

### Task 3: Implement the transactional completion use case

**Files:**
- Create: `src/Questify.Application/DTOs/CompletionDtos.cs`
- Create: `src/Questify.Application/UseCases/Activities/CompleteOccurrenceUseCase.cs`
- Create: `tests/Questify.UnitTests/Application/CompleteOccurrenceUseCaseTests.cs`
- Modify: `src/Questify.Application/Abstractions/IActivityRepository.cs`
- Modify: `src/Questify.Application/Abstractions/IUnitOfWork.cs` only if a result-returning transaction helper is required.
- Modify: `src/Questify.Domain/Entities/UserProgress.cs` only if the existing public methods cannot preserve the required invariants.

**Interfaces:**
- `record CompleteOccurrenceCommand(Guid ActivityId)`.
- `record CompletionResponse(Guid CompletionId, Guid ActivityId, DateOnly OccurrenceDate, DateTime CompletedAt, int XpAwarded, bool XpCappedByDailyLimit, long TotalXp, int Level, bool LeveledUp, int CurrentStreak)`.
- `Task<CompletionResponse> ExecuteAsync(CompleteOccurrenceCommand command, CancellationToken cancellationToken)`.
- `IActivityRepository.FindOwnedActiveByIdAsync(Guid ownerUserId, Guid activityId, CancellationToken)`.
- `IUserRepository.FindByIdAsync(Guid userId, CancellationToken)`.
- `ICompletionRepository.GetByOccurrenceAsync(Guid activityId, Guid userId, DateOnly occurrenceDate, CancellationToken)`.
- `ICompletionRepository.SumXpAwardedOnLocalDateAsync(Guid userId, DateOnly localDate, CancellationToken)`.

- [x] **Step 1: Write failing tests for the application flow**

```csharp
[Fact]
public async Task ExecuteAsync_AwardsXpUpdatesProgressAndPublishesEvent()
{
    var fixture = CompletionUseCaseFixture.ValidDailyActivity();

    var result = await fixture.UseCase.ExecuteAsync(
        new CompleteOccurrenceCommand(fixture.Activity.Id), CancellationToken.None);

    Assert.Equal(fixture.Activity.XpReward, result.XpAwarded);
    Assert.Equal(fixture.Activity.XpReward, fixture.Progress.TotalXp);
    Assert.Equal(1, fixture.Progress.CurrentStreak);
    fixture.Dispatcher.VerifyPublished<ActivityCompleted>();
}

[Fact]
public async Task ExecuteAsync_WhenDailyCapIsReached_PersistsZeroXpWithoutLedgerEntry()
{
    var fixture = CompletionUseCaseFixture.WithDailyXpUsed(500);

    var result = await fixture.UseCase.ExecuteAsync(
        new CompleteOccurrenceCommand(fixture.Activity.Id), CancellationToken.None);

    Assert.Equal(0, result.XpAwarded);
    Assert.True(result.XpCappedByDailyLimit);
    fixture.XpTransactions.Verify(x => x.AddAsync(
        It.IsAny<XpTransaction>(), It.IsAny<CancellationToken>()), Times.Never);
    Assert.Equal(1, fixture.Progress.CurrentStreak);
}
```

- [x] **Step 2: Run focused tests and verify failure**

Run: `dotnet test tests/Questify.UnitTests --filter FullyQualifiedName~CompleteOccurrenceUseCaseTests --no-restore`

Expected: FAIL because the use case and DTOs are not implemented.

- [x] **Step 3: Implement the use case as a thin orchestrator**

The implementation must:

1. authenticate and load the owner/user time zone;
2. resolve the local date using `TimeProvider.GetUtcNow()`;
3. load an active owned activity;
4. resolve the occurrence for today;
5. enter `IUnitOfWork.ExecuteInTransactionAsync`;
6. load progress for update;
7. check the unique occurrence and throw `ConflictException("occurrence_already_completed", "A ocorrência já foi concluída.")`;
8. compute `remaining = Math.Max(0, DailyXpCap - usedToday)` and `xpAwarded = Math.Min(activity.XpReward, remaining)`;
9. create the completion with duration/category snapshots;
10. create an `XpTransaction` only when `xpAwarded > 0`;
11. call `progress.AddXp(xpAwarded, now)` and `progress.RegisterActivityDay(localDate)`;
12. save, capture the result, and publish `ActivityCompleted` only after the transaction delegate completes.

The response must use the persisted completion snapshot and post-update progress, never request values.

- [x] **Step 4: Implement bounded transactional-concurrency retry**

Wrap the transaction in a loop with exactly three maximum attempts. Revalidate the owned activity under a PostgreSQL `FOR UPDATE` lock inside each transaction before resolving the occurrence and taking XP/category/duration snapshots. Retry only `concurrency_conflict`; do not retry validation, authorization, duplicate occurrence, cancellation or persistence errors with another code. If all attempts fail, rethrow the final `ConflictException("concurrency_conflict", "Não foi possível concluir a ocorrência devido a um conflito de concorrência.")`.

- [x] **Step 5: Add failure-side-effect tests**

Cover archived activity, missing/foreign activity, unavailable recurrence, duplicate completion, evaluator-independent behavior, transaction failure, and dispatcher failure. A dispatcher failure must surface as an operational exception after commit and must not remove the persisted completion or XP transaction.

- [x] **Step 6: Run tests and commit**

Run: `dotnet test tests/Questify.UnitTests --no-restore`

Expected: all unit tests pass.

Commit:

```text
feat(phase-4): complete activity occurrences transactionally
```

---

### Task 4: Expose completion and occurrence HTTP endpoints

**Files:**
- Create: `src/Questify.API/Contracts/Activities/CompletionContracts.cs`
- Modify: `src/Questify.API/Controllers/ActivitiesController.cs`
- Modify: `src/Questify.API/Program.cs` or the existing application registration extension.
- Create: `tests/Questify.IntegrationTests/ActivityCompletionTests.cs`

**Interfaces:**
- `POST /api/v1/activities/{id}/completions` with no request body, returning `201` and `CompletionResponse`.
- `GET /api/v1/activities/{id}/occurrences?from=yyyy-MM-dd&to=yyyy-MM-dd`, returning calculated occurrence items.
- `record OccurrenceResponse(DateOnly Date, bool IsCompleted)`.

- [x] **Step 1: Write failing HTTP tests**

```csharp
[Fact]
public async Task Complete_ReturnsCreatedAndUpdatesProgress()
{
    var client = await Fixture.CreateAuthenticatedClientWithActivityAsync();

    var response = await client.PostAsync(
        $"/api/v1/activities/{Fixture.ActivityId}/completions",
        content: null);

    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var body = await response.Content.ReadFromJsonAsync<CompletionResponse>();
    Assert.NotNull(body);
    Assert.True(body!.XpAwarded > 0);
}
```

- [x] **Step 2: Run the integration test and verify failure**

Run: `dotnet test tests/Questify.IntegrationTests --filter FullyQualifiedName~ActivityCompletionTests --no-restore`

Expected: FAIL with 404 because the routes are not registered.

- [x] **Step 3: Add controller actions and error metadata**

The completion action must not bind a body. It calls `CompleteOccurrenceUseCase.ExecuteAsync(new CompleteOccurrenceCommand(id), cancellationToken)` and returns `CreatedAtAction` or `Created`. Add response metadata for 201, 401, 404, 409 and 422. The occurrence action validates query dates and returns 400 with `invalid_date` for malformed dates and 400 with `invalid_occurrence_interval` for inverted or over-31-day intervals.

- [x] **Step 4: Register dependencies**

Register repositories, `TimeProvider`, use cases and `InProcessEventDispatcher` with the same lifetimes used by existing phase 3 services. Do not introduce service locator access from application code.

- [x] **Step 5: Add concurrency and authorization integration tests**

Test duplicate sequential requests, 20 simultaneous requests, archived activity, foreign activity, recurrence unavailable, time-zone midnight, daily cap with zero XP, and cancellation token propagation. Assert exactly one completion and one XP transaction after concurrent requests.

- [x] **Step 6: Run tests and commit**

Run:

```powershell
dotnet test tests/Questify.UnitTests --no-restore
dotnet test tests/Questify.IntegrationTests --filter FullyQualifiedName~ActivityCompletionTests --no-restore
```

Expected: all selected tests pass.

Commit:

```text
feat(phase-4): expose completion and occurrence endpoints
```

---

### Task 5: Implement real progress and occurrence read projections

**Files:**
- Create: `src/Questify.Application/UseCases/Activities/GetActivityOccurrencesUseCase.cs`
- Modify: `src/Questify.Application/UseCases/Users/GetCurrentUserProgressUseCase.cs`
- Modify: `src/Questify.Application/DTOs/UserDtos.cs`
- Modify: `src/Questify.API/Controllers/UsersController.cs`
- Create: `tests/Questify.UnitTests/Application/AgendaTests.cs` for date/status helpers used by the projections.

**Interfaces:**
- `record GetOccurrencesQuery(Guid ActivityId, DateOnly From, DateOnly To)`.
- `Task<IReadOnlyList<OccurrenceResponse>> ExecuteAsync(GetOccurrencesQuery query, CancellationToken cancellationToken)`.
- `UserProgressResponse` continues to expose `TotalXp`, `Level`, `XpIntoLevel`, `XpForNextLevel`, `ProgressPercent`, `CurrentStreak`, `LongestStreak`; values come from persisted progress and effective local streak.

- [x] **Step 1: Write failing tests for local dates and completion flags**

```csharp
[Fact]
public async Task GetOccurrences_UsesUserLocalDateAndMarksCompletedDates()
{
    var fixture = OccurrenceFixture.UserIn("Asia/Tokyo", "2026-12-01T15:30:00Z");

    var result = await fixture.UseCase.ExecuteAsync(
        new GetOccurrencesQuery(fixture.ActivityId,
            new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 3)),
        CancellationToken.None);

    Assert.Equal(new DateOnly(2026, 12, 2), result[0].Date);
    Assert.True(result[0].IsCompleted);
}
```

- [x] **Step 2: Implement occurrence projection**

Load only an owned activity, calculate dates through `OccurrenceResolver.GetOccurrences`, load completion keys for the interval, and map each date to `IsCompleted`. Do not insert or update occurrence rows.

- [x] **Step 3: Update progress projection**

Keep `LevelCalculator` and `EffectiveStreakCalculator` as the only calculation sources. Read `UserProgress`, derive current local date from the user time zone and `TimeProvider`, and return the actual persisted total XP and streak values.

- [x] **Step 4: Add integration tests**

Verify progress after completion, stale streak after a local-day gap, level boundaries, occurrence interval validation, and no database rows created by `GET /occurrences`.

- [x] **Step 5: Run tests and commit**

Run:

```powershell
dotnet test tests/Questify.UnitTests --no-restore
dotnet test tests/Questify.IntegrationTests --filter "FullyQualifiedName~ActivityCompletionTests|FullyQualifiedName~Progress" --no-restore
```

Expected: selected tests pass.

Commit:

```text
feat(phase-4): expose calculated occurrences and live progress
```

---

### Task 6: Implement paginated completion and XP histories

**Files:**
- Create: `src/Questify.Application/Abstractions/ICompletionQueries.cs`
- Create: `src/Questify.Application/Abstractions/IXpTransactionQueries.cs`
- Create: `src/Questify.Infrastructure/Queries/CompletionQueries.cs`
- Create: `src/Questify.Infrastructure/Queries/XpTransactionQueries.cs`
- Create: `src/Questify.Application/UseCases/Users/GetCompletionHistoryUseCase.cs`
- Create: `src/Questify.Application/UseCases/Users/GetXpTransactionHistoryUseCase.cs`
- Modify: `src/Questify.Application/DTOs/CompletionDtos.cs`
- Modify: `src/Questify.API/Controllers/UsersController.cs`
- Modify: `src/Questify.API/Contracts/Users/UserContracts.cs`
- Create: `tests/Questify.IntegrationTests/HistoryAndAgendaTests.cs`

**Interfaces:**
- `record PageRequest(int Page = 1, int PageSize = 20)`.
- `record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)`.
- `record CompletionHistoryFilter(Guid UserId, PageRequest Page, DateOnly? From, DateOnly? To, Guid? ActivityId)`.
- `record XpTransactionHistoryFilter(Guid UserId, PageRequest Page, DateOnly? From, DateOnly? To)`.
- `Task<PagedResult<CompletionHistoryItem>> ExecuteAsync(CompletionHistoryFilter filter, CancellationToken cancellationToken)`.
- `Task<PagedResult<XpTransactionHistoryItem>> ExecuteAsync(XpTransactionHistoryFilter filter, CancellationToken cancellationToken)`.

- [x] **Step 1: Write failing pagination tests**

```csharp
[Fact]
public async Task CompletionHistory_UsesNewestFirstAndClampsPageSize()
{
    var fixture = await Fixture.SeedCompletionsAsync(25);

    var result = await fixture.Client.GetFromJsonAsync<PagedResult<CompletionHistoryItem>>(
        "/api/v1/users/me/completions?page=2&pageSize=200");

    Assert.Equal(100, result!.PageSize);
    Assert.Equal(25, result.TotalCount);
    Assert.Equal(0, result.Items.Count);
}
```

- [x] **Step 2: Implement filter validation**

Require `page >= 1`, default page 1, default page size 20, maximum page size 100. Reject `from > to` with 400. Date filters use `completed_on_local_date`; transaction filters use the local date derived from `occurred_at` only if the contract explicitly requires it, otherwise compare the stored UTC occurrence interval consistently and document the choice in `Docs/04_API.md`.

- [x] **Step 3: Implement projections**

Project directly from EF Core into read DTOs. Completion history must include activity ID, occurrence date, completed timestamp, local date, XP awarded, duration snapshot and category snapshot. XP history must include transaction ID, type, amount, source completion ID and occurred timestamp. Both queries order newest first and return `items`, `page`, `pageSize`, `totalCount`.

- [x] **Step 4: Add HTTP contracts and routes**

Add:

```text
GET /api/v1/users/me/completions?page=1&pageSize=20&from=2026-12-01&to=2026-12-31&activityId=<guid>
GET /api/v1/users/me/xp-transactions?page=1&pageSize=20&from=2026-12-01&to=2026-12-31
```

Return 200, 400 and 401 metadata. Never expose another user's rows even when IDs are supplied.

- [x] **Step 5: Add integration tests for snapshots and invariants**

Complete an activity, edit its category/duration, then assert the historical completion retains the original snapshots. Assert the XP history amount equals the completion's awarded XP and `totalCount`/page boundaries are correct.

- [x] **Step 6: Run tests and commit**

Run:

```powershell
dotnet test tests/Questify.UnitTests --no-restore
dotnet test tests/Questify.IntegrationTests --filter FullyQualifiedName~HistoryAndAgendaTests --no-restore
```

Expected: selected tests pass.

Commit:

```text
feat(phase-4): add paginated completion and xp histories
```

---

### Task 7: Implement the personal agenda

**Files:**
- Create: `src/Questify.Application/DTOs/AgendaDtos.cs`
- Create: `src/Questify.Application/Abstractions/IAgendaQueries.cs`
- Create: `src/Questify.Infrastructure/Queries/AgendaQueries.cs`
- Create: `src/Questify.Application/UseCases/Users/GetAgendaUseCase.cs`
- Modify: `src/Questify.API/Controllers/UsersController.cs`
- Modify: `src/Questify.API/Contracts/Users/UserContracts.cs`
- Create: `tests/Questify.UnitTests/Application/AgendaTests.cs`
- Modify: `tests/Questify.IntegrationTests/HistoryAndAgendaTests.cs`

**Interfaces:**
- `enum AgendaStatus { Pending, Completed, Upcoming, Missed }`.
- `record AgendaItem(Guid ActivityId, string Title, DateOnly OccurrenceDate, AgendaStatus Status, int XpReward, ActivityCategory Category)`.
- `record AgendaQuery(DateOnly? From, DateOnly? To)`.
- `Task<IReadOnlyList<AgendaItem>> ExecuteAsync(AgendaQuery query, CancellationToken cancellationToken)`.

- [x] **Step 1: Write status matrix tests**

```csharp
[Theory]
[InlineData(-1, false, RecurrenceType.Daily, AgendaStatus.Missed)]
[InlineData(0, false, RecurrenceType.Daily, AgendaStatus.Pending)]
[InlineData(0, true, RecurrenceType.Daily, AgendaStatus.Completed)]
[InlineData(1, false, RecurrenceType.Daily, AgendaStatus.Upcoming)]
public void ResolveStatus_ReturnsExpectedStatus(
    int dayOffset, bool completed, RecurrenceType type, AgendaStatus expected)
{
    var status = AgendaStatusResolver.Resolve(
        dayOffset, completed, type, isUniqueAvailableToday: false);

    Assert.Equal(expected, status);
}
```

- [x] **Step 2: Implement date-range defaults and validation**

Default `from` to the user's local today and `to` to today plus six days. Reject ranges over 31 days and `from > to` with 400. Resolve the user's local today from `TimeProvider` and the stored time-zone ID.

- [x] **Step 3: Implement agenda projection**

Load active personal activities, calculate each activity's occurrences in the range, load completion keys in one query, and map statuses. For `None`, an available uncompleted activity is represented on today as `Pending`; it is not repeated on every later date. Sort by occurrence date, status, then title and activity ID for deterministic output.

- [x] **Step 4: Add the HTTP route**

Add:

```text
GET /api/v1/users/me/agenda?from=2026-12-02&to=2026-12-08
```

Return 200 with an array, 400 for invalid ranges, and 401 for unauthenticated callers.

- [x] **Step 5: Add integration coverage**

Verify all four statuses, default range, maximum range, unique pending activity on today, archived activities omitted, foreign activities omitted, and completed status based on the `(activity, user, occurrenceDate)` key.

- [x] **Step 6: Run tests and commit**

Run:

```powershell
dotnet test tests/Questify.UnitTests --no-restore
dotnet test tests/Questify.IntegrationTests --filter FullyQualifiedName~HistoryAndAgendaTests --no-restore
```

Expected: selected tests pass.

Commit:

```text
feat(phase-4): add personal agenda projections
```

---

### Task 8: Update documentation, run full validation and close the phase

**Files:**
- Modify: `Docs/02_MODELO_DE_DADOS.md`
- Modify: `Docs/03_REGRAS_DE_DOMINIO.md`
- Modify: `Docs/04_API.md`
- Modify: `Docs/06_PLANO_DE_IMPLEMENTACAO.md`
- Create: `Docs/RELATORIO_FASE_4.md`
- Modify: `.superpowers/sdd/progress.md`

- [x] **Step 1: Document the implemented schema**

Document both tables, checks, foreign keys, unique indexes, concurrency behavior, snapshots and the invariant `total_xp = SUM(xp_transactions.amount)`.

- [x] **Step 2: Document the implemented domain flow**

Document local-date resolution, occurrence windows, daily cap, zero-XP completions, streak updates, three-attempt retry and post-commit event publication.

- [x] **Step 3: Document every HTTP contract**

Add request/query parameters, successful payloads, pagination envelope, status values, error codes, status codes and examples for completion, occurrences, progress, histories and agenda.

- [x] **Step 4: Write the phase report**

`Docs/RELATORIO_FASE_4.md` must list delivered routes/classes, map each acceptance criterion to a test, list covered rules (`RN-02`, `RN-03`, `RN-05`, `RN-10`, `RN-22`, `RN-26`, `RN-27`, `RN-29`, `RN-36`, `RN-37`), record decisions/deviations and include exact validation commands.

- [x] **Step 5: Perform the plan self-review**

Search the plan and implementation for `TODO`, `TBD`, placeholder paths, inconsistent DTO names, unsatisfied endpoint metadata, missing cancellation tokens and any use of `DateTime.Now`/`DateTime.UtcNow`. Correct all findings before validation.

- [x] **Step 6: Run the complete validation set**

Run:

```powershell
dotnet restore
dotnet build --no-restore
dotnet test tests/Questify.UnitTests --no-restore
dotnet test tests/Questify.IntegrationTests --no-restore
dotnet ef migrations script --idempotent --no-build `
  --project src/Questify.Infrastructure `
  --startup-project src/Questify.API
```

Expected: build without warnings, all unit and integration tests pass, and the migration script contains both new tables and their constraints.

- [x] **Step 7: Commit the documentation and phase closure**

Commit:

```text
docs(phase-4): document completion, history and agenda delivery
```

Then update `.superpowers/sdd/progress.md` with the final commit, test counts and any explicitly accepted external limitation.

---

## Acceptance checklist

- [x] `POST /api/v1/activities/{id}/completions` returns 201 for a valid occurrence.
- [x] Duplicate sequential and concurrent completion attempts produce one completion and one XP transaction.
- [x] Daily cap persists zero-XP completions without ledger rows and still updates streak.
- [x] Archived, foreign and unavailable activities return the specified codes.
- [x] User local time zone determines today and the completion local date.
- [x] `total_xp` equals the sum of XP ledger amounts after every successful flow.
- [x] Historical snapshots remain unchanged after activity edits.
- [x] Occurrences are calculated without persisted occurrence rows.
- [x] Progress exposes real XP, level and effective streak.
- [x] Completion and XP histories support filters, deterministic newest-first ordering and page/pageSize limits.
- [x] Agenda exposes `Pending`, `Completed`, `Upcoming` and `Missed`, including unique pending activities on today.
- [x] Event publication occurs after commit and no outbox or asynchronous handler is introduced.
- [x] Documentation and phase report match the implemented contracts.
