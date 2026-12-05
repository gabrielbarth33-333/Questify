# Fase 2 — Núcleo de Domínio — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implementar no `Questify.Domain` as regras puras de value objects, recorrência, XP, nível, progresso, streak e data local definidas em `Docs\FASE_2_DESIGN.md`.

**Architecture:** A fase será dividida em seis tarefas sequenciais dentro do Domain: value objects, regra de recorrência, estratégias de ocorrência, cálculo de XP, mutação de `UserProgress` e datas locais. As estratégias e calculadores serão puros, receberão todas as entradas explicitamente e não dependerão de banco, HTTP, EF Core ou relógio global.

**Tech Stack:** .NET 8, C#, `DateOnly`, `TimeProvider`, `System.Collections.Immutable`, xUnit e analisadores .NET integrados.

## Global Constraints

- O projeto deve compilar com `.NET SDK 8.0.100` e `rollForward=latestFeature` conforme `global.json`.
- Todo o trabalho será feito diretamente no branch atual; não criar worktrees.
- A dependência deve permanecer `API -> Application -> Domain` e `API -> Infrastructure -> Application/Domain`; esta fase altera somente Domain e testes unitários.
- O domínio não pode depender de ASP.NET Core, EF Core, Npgsql, banco de dados ou serviços externos.
- Todas as regras devem ser determinísticas; não usar `DateTime.Now`, `DateTime.UtcNow` ou estado global.
- `Weight` e `Difficulty` aceitam somente valores inteiros de `1` a `5`.
- `RecurrenceRule.Create` recebe `today` explicitamente e rejeita `StartDate` anterior a `today`.
- Violações de `RecurrenceRule` lançam `DomainException` com código `invalid_recurrence`.
- `DaysOfWeek` é armazenado como coleção imutável ordenada, sem duplicatas.
- `GetOccurrences` aceita intervalo inclusivo de no máximo `62` dias.
- O cálculo de XP usa `decimal` e `MidpointRounding.AwayFromZero`; não usar `double` ou `float`.
- O XP calculado permanece entre `6` e `100`, inclusive.
- O nível máximo é `100`; no nível máximo não existe próximo nível.
- `progressPercent` permanece arredondado para duas casas decimais.
- `UserProgress.TotalXp` continua sendo `long`.
- A suíte unitária deve passar sem testes ignorados ou falhos.
- Construtores de produção devem ter no máximo cinco parâmetros e métodos públicos de classes não-record devem ter no máximo três parâmetros, conforme `QualityRulesTests`.
- Cada tarefa termina com teste direcionado e commit isolado.

---

## Mapa de arquivos

### Value objects e regras

- Create: `src\Questify.Domain\ValueObjects\Weight.cs` — valor imutável de peso `1..5`.
- Create: `src\Questify.Domain\ValueObjects\Difficulty.cs` — valor imutável de dificuldade `1..5`.
- Create: `src\Questify.Domain\ValueObjects\RecurrenceType.cs` — enum `None`, `Daily`, `Weekly`, `Monthly`.
- Create: `src\Questify.Domain\ValueObjects\RecurrenceRule.cs` — regra imutável e invariantes.
- Create: `src\Questify.Domain\Interfaces\IRecurrenceStrategy.cs`.
- Create: `src\Questify.Domain\Services\RecurrenceStrategyResolver.cs`.

### Estratégias e cálculos

- Create: `src\Questify.Domain\Services\NoneRecurrenceStrategy.cs`.
- Create: `src\Questify.Domain\Services\DailyRecurrenceStrategy.cs`.
- Create: `src\Questify.Domain\Services\WeeklyRecurrenceStrategy.cs`.
- Create: `src\Questify.Domain\Services\MonthlyRecurrenceStrategy.cs`.
- Create: `src\Questify.Domain\Services\XpCalculator.cs`.
- Modify: `src\Questify.Domain\Services\LevelCalculator.cs` — consolidar o cálculo canônico já existente.
- Modify: `src\Questify.Domain\Services\LevelCalculationResult.cs` somente se a consolidação exigir contrato explícito.
- Create: `src\Questify.Domain\Services\ProgressUpdateResult.cs`.
- Modify: `src\Questify.Domain\Entities\UserProgress.cs`.
- Create: `src\Questify.Domain\Services\LocalDateCalculator.cs`.

### Testes

- Create: `tests\Questify.UnitTests\Domain\ValueObjects\WeightTests.cs`.
- Create: `tests\Questify.UnitTests\Domain\ValueObjects\DifficultyTests.cs`.
- Create: `tests\Questify.UnitTests\Domain\ValueObjects\RecurrenceRuleTests.cs`.
- Create: `tests\Questify.UnitTests\Domain\RecurrenceStrategyTests.cs`.
- Create: `tests\Questify.UnitTests\Domain\XpCalculatorTests.cs`.
- Modify: `tests\Questify.UnitTests\Domain\LevelCalculatorTests.cs`.
- Modify: `tests\Questify.UnitTests\Domain\UserProgressTests.cs`.
- Create: `tests\Questify.UnitTests\Domain\LocalDateCalculatorTests.cs`.

---

### Task 1: Criar value objects básicos

**Files:**

- Create: `src\Questify.Domain\ValueObjects\Weight.cs`
- Create: `src\Questify.Domain\ValueObjects\Difficulty.cs`
- Create: `tests\Questify.UnitTests\Domain\ValueObjects\WeightTests.cs`
- Create: `tests\Questify.UnitTests\Domain\ValueObjects\DifficultyTests.cs`

**Interfaces:**

- Produces `Weight.Create(int value) -> Weight`.
- Produces `Difficulty.Create(int value) -> Difficulty`.
- Cada value object expõe `int Value { get; }`, igualdade por valor e conversão explícita para `int`.

- [x] **Step 1: Escrever os testes de fábrica e igualdade**

```csharp
[Theory]
[InlineData(1)]
[InlineData(3)]
[InlineData(5)]
public void CreateWeight_AcceptsValuesFromOneToFive(int value)
{
    var weight = Weight.Create(value);

    Assert.Equal(value, weight.Value);
    Assert.Equal(weight, Weight.Create(value));
}

[Theory]
[InlineData(0)]
[InlineData(6)]
public void CreateWeight_RejectsValuesOutsideRange(int value)
{
    var exception = Assert.Throws<ArgumentOutOfRangeException>(
        () => Weight.Create(value));

    Assert.Equal("value", exception.ParamName);
}
```

Duplicar os mesmos casos para `Difficulty`. Adicionar testes para valores iguais
serem iguais e valores diferentes não serem iguais.

- [x] **Step 2: Executar os testes para confirmar a falha**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ValueObjects"
```

Expected: falha de compilação porque `Weight` e `Difficulty` ainda não existem.

- [x] **Step 3: Implementar os value objects**

```csharp
namespace Questify.Domain.ValueObjects;

public readonly record struct Weight
{
    private Weight(int value) => Value = value;

    public int Value { get; }

    public static Weight Create(int value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 5);
        return new Weight(value);
    }

    public static explicit operator int(Weight weight) => weight.Value;
}
```

Implementar `Difficulty` com a mesma forma e nome de tipo correspondente.
Não adicionar construtor público que permita criar valor inválido.

- [x] **Step 4: Executar os testes direcionados**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ValueObjects"
```

Expected: todos os testes de `Weight` e `Difficulty` passam.

- [x] **Step 5: Commitar**

```powershell
git add src\Questify.Domain\ValueObjects tests\Questify.UnitTests\Domain\ValueObjects
git commit -m "feat: add weight and difficulty value objects"
```

---

### Task 2: Implementar `RecurrenceRule` e suas invariantes

**Files:**

- Create: `src\Questify.Domain\ValueObjects\RecurrenceType.cs`
- Create: `src\Questify.Domain\ValueObjects\RecurrenceRule.cs`
- Test: `tests\Questify.UnitTests\Domain\ValueObjects\RecurrenceRuleTests.cs`

**Interfaces:**

- Produces `RecurrenceRule.Create(RecurrenceType type, DateOnly startDate, DateOnly? endDate, IEnumerable<DayOfWeek>? daysOfWeek, int? dayOfMonth, DateOnly today) -> RecurrenceRule`.
- Exposes `RecurrenceType Type`, `DateOnly StartDate`, `DateOnly? EndDate`, `ImmutableArray<DayOfWeek> DaysOfWeek`, `int? DayOfMonth`.
- `RecurrenceRule` é imutável e sua igualdade considera todos os campos normalizados.

- [x] **Step 1: Escrever testes de criação válida**

```csharp
[Fact]
public void CreateDaily_DefaultsToEmptyDaysAndNoDayOfMonth()
{
    var rule = RecurrenceRule.Create(
        RecurrenceType.Daily,
        new DateOnly(2026, 12, 1),
        null,
        null,
        null,
        new DateOnly(2026, 12, 1));

    Assert.Equal(RecurrenceType.Daily, rule.Type);
    Assert.Equal(new DateOnly(2026, 12, 1), rule.StartDate);
    Assert.Empty(rule.DaysOfWeek);
    Assert.Null(rule.DayOfMonth);
}

[Fact]
public void CreateWeekly_SortsAndDeduplicatesOnlyAfterRejectingDuplicates()
{
    var rule = RecurrenceRule.Create(
        RecurrenceType.Weekly,
        new DateOnly(2026, 12, 1),
        null,
        [DayOfWeek.Friday, DayOfWeek.Monday],
        null,
        new DateOnly(2026, 12, 1));

    Assert.Equal([DayOfWeek.Monday, DayOfWeek.Friday], rule.DaysOfWeek);
}
```

O nome do teste deve deixar claro que duplicatas não são aceitas; a entrada
válida acima não contém duplicatas.

- [x] **Step 2: Escrever testes de todas as violações**

Cobrir:

```csharp
[Theory]
[InlineData(RecurrenceType.None, false, false, false)]
[InlineData(RecurrenceType.Daily, true, true, false)]
[InlineData(RecurrenceType.Weekly, false, false, true)]
[InlineData(RecurrenceType.Monthly, false, false, false)]
public void Create_RejectsParametersNotAllowedByType(
    RecurrenceType type,
    bool hasEndDate,
    bool hasDayOfMonth,
    bool hasDaysOfWeek)
{
    var exception = Assert.Throws<DomainException>(() =>
        RecurrenceRule.Create(
            type,
            new DateOnly(2026, 12, 1),
            hasEndDate ? new DateOnly(2026, 12, 2) : null,
            hasDaysOfWeek ? [DayOfWeek.Monday] : null,
            hasDayOfMonth ? 15 : null,
            new DateOnly(2026, 12, 1)));

    Assert.Equal("invalid_recurrence", exception.Code);
}
```

Adicionar casos para `StartDate < today`, `EndDate < StartDate`, `Weekly` sem
dias, `Weekly` com duplicatas, `Monthly` sem dia, dia menor que `1` ou maior
que `31`, tipo inválido e parâmetros proibidos nos demais tipos.

- [x] **Step 3: Executar os testes para confirmar a falha**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~RecurrenceRuleTests"
```

Expected: falha de compilação porque `RecurrenceRule` e `RecurrenceType` ainda não existem.

- [x] **Step 4: Implementar a regra imutável**

Usar `ImmutableArray<DayOfWeek>` e normalizar a entrada em uma cópia ordenada.
Antes de construir a coleção, comparar a quantidade original com a quantidade
distinta e lançar `DomainException("invalid_recurrence", ...)` em duplicidade.
Para entradas nulas nos tipos que não usam dias, armazenar
`ImmutableArray<DayOfWeek>.Empty`.

Os validadores devem ser aplicados nesta ordem:

1. `type` pertence ao enum;
2. `startDate >= today`;
3. `endDate` é válido e coerente;
4. parâmetros permitidos pelo tipo;
5. dias semanais não vazios e sem repetição;
6. dia mensal entre `1` e `31`.

- [x] **Step 5: Executar testes direcionados e a regra de exceção**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~RecurrenceRuleTests|FullyQualifiedName~ExceptionContractTests"
```

Expected: todos os testes de recorrência e contrato de `DomainException` passam.

- [x] **Step 6: Commitar**

```powershell
git add src\Questify.Domain\ValueObjects\RecurrenceType.cs src\Questify.Domain\ValueObjects\RecurrenceRule.cs tests\Questify.UnitTests\Domain\ValueObjects\RecurrenceRuleTests.cs
git commit -m "feat: add recurrence rule value object"
```

---

### Task 3: Implementar estratégias de ocorrência

**Files:**

- Create: `src\Questify.Domain\Interfaces\IRecurrenceStrategy.cs`
- Create: `src\Questify.Domain\Services\NoneRecurrenceStrategy.cs`
- Create: `src\Questify.Domain\Services\DailyRecurrenceStrategy.cs`
- Create: `src\Questify.Domain\Services\WeeklyRecurrenceStrategy.cs`
- Create: `src\Questify.Domain\Services\MonthlyRecurrenceStrategy.cs`
- Create: `src\Questify.Domain\Services\RecurrenceStrategyResolver.cs`
- Create: `tests\Questify.UnitTests\Domain\RecurrenceStrategyTests.cs`

**Interfaces:**

- Produces `IRecurrenceStrategy.IsOccurrenceOn(RecurrenceRule rule, DateOnly date) -> bool`.
- Produces `IRecurrenceStrategy.GetOccurrences(RecurrenceRule rule, DateOnly from, DateOnly to) -> IReadOnlyList<DateOnly>`.
- Produces `IRecurrenceStrategy.XpFactor(RecurrenceRule rule) -> decimal`.
- Produces `RecurrenceStrategyResolver.Resolve(RecurrenceType type) -> IRecurrenceStrategy`.

- [x] **Step 1: Escrever testes de ocorrência**

Cobrir `None`, `Daily`, `Weekly` e `Monthly`:

```csharp
[Theory]
[InlineData(2026, 12, 1, true)]
[InlineData(2026, 12, 2, false)]
public void NoneStrategy_OnlyMatchesStartDate(
    int year,
    int month,
    int day,
    bool expected)
{
    var rule = CreateNoneRule(new DateOnly(2026, 12, 1));

    Assert.Equal(
        expected,
        new NoneRecurrenceStrategy().IsOccurrenceOn(rule, new DateOnly(year, month, day)));
}
```

Adicionar testes para:

- diária com e sem `EndDate`;
- semanal com um, vários e sete dias;
- mensal nos dias 28, 29, 30 e 31 em meses com diferentes quantidades de dias;
- 29 de fevereiro em ano bissexto;
- datas antes do início e depois do fim;
- `GetOccurrences` inclusivo nos dois extremos;
- intervalo invertido e intervalo maior que 62 dias lançando
  `ArgumentOutOfRangeException`;
- fatores `1.00`, `0.90`, `0.80`, `0.70` e `0.60`;
- resolver o tipo correto e rejeitar enum inválido.

- [x] **Step 2: Executar os testes para confirmar a falha**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~RecurrenceStrategyTests"
```

Expected: falha de compilação porque as estratégias e o resolver ainda não existem.

- [x] **Step 3: Implementar o contrato e as estratégias**

```csharp
public interface IRecurrenceStrategy
{
    bool IsOccurrenceOn(RecurrenceRule rule, DateOnly date);

    IReadOnlyList<DateOnly> GetOccurrences(
        RecurrenceRule rule,
        DateOnly from,
        DateOnly to);

    decimal XpFactor(RecurrenceRule rule);
}
```

Cada implementação deve verificar que recebeu uma regra do próprio tipo e
lançar `ArgumentException` se o tipo não corresponder. O helper compartilhado
de intervalo deve:

```csharp
if (from > to)
{
    throw new ArgumentOutOfRangeException(nameof(from));
}

if (to.DayNumber - from.DayNumber + 1 > 62)
{
    throw new ArgumentOutOfRangeException(nameof(to));
}
```

`MonthlyRecurrenceStrategy` calculará:

```csharp
var lastDay = DateTime.DaysInMonth(date.Year, date.Month);
var expectedDay = Math.Min(rule.DayOfMonth!.Value, lastDay);
return date.Day == expectedDay;
```

O resolver será uma classe estática com `Resolve(RecurrenceType type)` e
retornará uma instância sem estado da estratégia correspondente.

- [x] **Step 4: Executar todos os testes de recorrência**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~Recurrence"
```

Expected: testes de `RecurrenceRule` e de todas as estratégias passam.

- [x] **Step 5: Commitar**

```powershell
git add src\Questify.Domain\Interfaces\IRecurrenceStrategy.cs src\Questify.Domain\Services tests\Questify.UnitTests\Domain\RecurrenceStrategyTests.cs
git commit -m "feat: add recurrence strategies"
```

---

### Task 4: Implementar cálculo de XP e consolidar nível

**Files:**

- Create: `src\Questify.Domain\Services\XpCalculator.cs`
- Modify: `src\Questify.Domain\Services\LevelCalculator.cs`
- Test: `tests\Questify.UnitTests\Domain\XpCalculatorTests.cs`
- Modify: `tests\Questify.UnitTests\Domain\LevelCalculatorTests.cs`

**Interfaces:**

- Produces `XpCalculator.Calculate(Weight weight, Difficulty difficulty, RecurrenceRule rule) -> int`.
- `LevelCalculator.Calculate(long totalXp) -> LevelCalculationResult` continua sendo a API canônica.

- [x] **Step 1: Escrever os 11 testes de XP**

```csharp
[Theory]
[InlineData(1, 1, RecurrenceType.Daily, 6)]
[InlineData(1, 2, RecurrenceType.Daily, 8)]
[InlineData(3, 3, RecurrenceType.None, 45)]
[InlineData(3, 2, RecurrenceType.Weekly, 30)]
[InlineData(2, 4, RecurrenceType.Weekly, 32)]
[InlineData(4, 3, RecurrenceType.Daily, 36)]
[InlineData(5, 5, RecurrenceType.None, 100)]
[InlineData(5, 5, RecurrenceType.Monthly, 100)]
[InlineData(2, 1, RecurrenceType.Weekly, 14)]
[InlineData(4, 5, RecurrenceType.Weekly, 48)]
[InlineData(3, 4, RecurrenceType.Monthly, 53)]
public void Calculate_ReturnsDocumentedXp(
    int weight,
    int difficulty,
    RecurrenceType type,
    int expected)
{
    var result = XpCalculator.Calculate(
        Weight.Create(weight),
        Difficulty.Create(difficulty),
        CreateRule(type));

    Assert.Equal(expected, result);
}
```

Para os casos semanais, `CreateRule` deve criar a quantidade de dias
correspondente ao fator do exemplo. Adicionar teste específico de
`MidpointRounding.AwayFromZero` para `7.5 -> 8` e `52.5 -> 53`.

- [x] **Step 2: Escrever testes de propriedades**

Criar testes parametrizados que enumerem `weight = 1..5`, `difficulty = 1..5`
e todas as categorias de fator semanal:

```csharp
[Fact]
public void Calculate_AlwaysStaysBetweenSixAndOneHundred()
{
    foreach (var weight in Enumerable.Range(1, 5))
    foreach (var difficulty in Enumerable.Range(1, 5))
    foreach (var rule in ValidRulesWithAllFactors())
    {
        var xp = XpCalculator.Calculate(
            Weight.Create(weight),
            Difficulty.Create(difficulty),
            rule);

        Assert.InRange(xp, 6, 100);
    }
}
```

Adicionar testes de monotonicidade: mantendo dificuldade/regra, aumentar peso
não reduz XP; mantendo peso/regra, aumentar dificuldade não reduz XP.

- [x] **Step 3: Executar os testes para confirmar a falha**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~XpCalculatorTests"
```

Expected: falha de compilação porque `XpCalculator` ainda não existe.

- [x] **Step 4: Implementar o cálculo**

```csharp
namespace Questify.Domain.Services;

public static class XpCalculator
{
    private const decimal BaseXp = 10m;

    public static int Calculate(
        Weight weight,
        Difficulty difficulty,
        RecurrenceRule rule)
    {
        var difficultyMultiplier = difficulty.Value switch
        {
            1 => 1.00m,
            2 => 1.25m,
            3 => 1.50m,
            4 => 1.75m,
            5 => 2.00m,
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
        };

        var factor = RecurrenceStrategyResolver
            .Resolve(rule.Type)
            .XpFactor(rule);

        var rawXp = BaseXp * weight.Value * difficultyMultiplier * factor;
        return decimal.ToInt32(decimal.Round(
            rawXp,
            0,
            MidpointRounding.AwayFromZero));
    }
}
```

Consolidar `LevelCalculator` para manter `long`, nível máximo 100 e
`progressPercent` com duas casas. Os testes devem cobrir XP `0`, `99`, `100`,
`299`, `300`, `4_499`, `4_500`, `495_000` e `1_000_000`.

- [x] **Step 5: Executar XP, nível e quality rules**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~XpCalculatorTests|FullyQualifiedName~LevelCalculatorTests|FullyQualifiedName~QualityRulesTests"
```

Expected: todos os testes passam.

- [x] **Step 6: Commitar**

```powershell
git add src\Questify.Domain\Services tests\Questify.UnitTests\Domain
git commit -m "feat: add xp calculator and domain level rules"
```

---

### Task 5: Evoluir `UserProgress` com XP e streak

**Files:**

- Create: `src\Questify.Domain\Services\ProgressUpdateResult.cs`
- Modify: `src\Questify.Domain\Entities\UserProgress.cs`
- Test: `tests\Questify.UnitTests\Domain\UserProgressTests.cs`

**Interfaces:**

- Produces `UserProgress.AddXp(int amount, DateTimeOffset now) -> ProgressUpdateResult`.
- Produces `UserProgress.RegisterActivityDay(DateOnly activityDate) -> void`.
- Produces `ProgressUpdateResult(long PreviousTotalXp, long CurrentTotalXp, int PreviousLevel, int CurrentLevel, bool LeveledUp)`.

- [x] **Step 1: Escrever testes de `AddXp`**

```csharp
[Fact]
public void AddXp_UpdatesTotalXpLevelAndReportsLevelUp()
{
    var progress = UserProgress.Create(
        Guid.NewGuid(),
        new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));

    var result = progress.AddXp(100, DateTimeOffset.UtcNow);

    Assert.Equal(0L, result.PreviousTotalXp);
    Assert.Equal(100L, result.CurrentTotalXp);
    Assert.Equal(1, result.PreviousLevel);
    Assert.Equal(2, result.CurrentLevel);
    Assert.True(result.LeveledUp);
    Assert.Equal(2, progress.Level);
}
```

Adicionar casos para XP zero, XP negativo, vários incrementos, overflow de
`long`, nível máximo sem queda e `UpdatedAt` em UTC.

- [x] **Step 2: Escrever testes de `RegisterActivityDay`**

Cobrir:

```csharp
[Fact]
public void RegisterActivityDay_ConsecutiveDaysIncrementCurrentAndLongest()
{
    var progress = CreateProgressWithReflection(
        currentStreak: 1,
        longestStreak: 1,
        lastActiveDate: new DateOnly(2026, 12, 1));

    progress.RegisterActivityDay(new DateOnly(2026, 12, 2));

    Assert.Equal(2, progress.CurrentStreak);
    Assert.Equal(2, progress.LongestStreak);
    Assert.Equal(new DateOnly(2026, 12, 2), progress.LastActiveDate);
}
```

Adicionar casos para mesma data, data anterior ignorada, quebra reiniciando
em `1`, atualização de maior streak e primeira atividade sem data anterior.

- [x] **Step 3: Executar os testes para confirmar a falha**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~UserProgressTests"
```

Expected: falha de compilação porque os métodos e `ProgressUpdateResult` ainda não existem.

- [x] **Step 4: Implementar `ProgressUpdateResult` e os métodos**

```csharp
namespace Questify.Domain.Services;

public sealed record ProgressUpdateResult(
    long PreviousTotalXp,
    long CurrentTotalXp,
    int PreviousLevel,
    int CurrentLevel,
    bool LeveledUp);
```

`AddXp` deve:

1. rejeitar `amount < 0`;
2. rejeitar overflow antes de somar;
3. guardar total/nível anteriores;
4. somar XP;
5. recalcular nível com `LevelCalculator`;
6. atualizar `Level` e `UpdatedAt`;
7. retornar `ProgressUpdateResult`.

`RegisterActivityDay` deve ignorar datas menores que `LastActiveDate`, ignorar
repetição da mesma data, incrementar somente quando a data for exatamente um
dia depois e reiniciar em `1` nos demais casos. Atualizar
`LongestStreak = Math.Max(LongestStreak, CurrentStreak)`.

- [x] **Step 5: Executar a suíte de domínio**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~Domain"
```

Expected: todos os testes de domínio passam.

- [x] **Step 6: Commitar**

```powershell
git add src\Questify.Domain\Entities\UserProgress.cs src\Questify.Domain\Services\ProgressUpdateResult.cs tests\Questify.UnitTests\Domain\UserProgressTests.cs
git commit -m "feat: add xp and streak progression to user progress"
```

---

### Task 6: Implementar cálculo determinístico de data local

**Files:**

- Create: `src\Questify.Domain\Services\LocalDateCalculator.cs`
- Create: `tests\Questify.UnitTests\Domain\LocalDateCalculatorTests.cs`

**Interfaces:**

- Produces `LocalDateCalculator.GetDate(TimeProvider timeProvider, string timeZoneId) -> DateOnly`.

- [x] **Step 1: Escrever testes com `FakeTimeProvider`**

```csharp
[Fact]
public void GetDate_UsesUserTimezoneAcrossUtcDayBoundary()
{
    var provider = new FakeTimeProvider(
        new DateTimeOffset(2026, 12, 1, 1, 0, 0, TimeSpan.Zero));

    var date = LocalDateCalculator.GetDate(provider, "America/Sao_Paulo");

    Assert.Equal(new DateOnly(2026, 11, 30), date);
}
```

Adicionar testes para `America/Sao_Paulo`, `Asia/Tokyo` e
`Pacific/Auckland`, virada de dia em sentidos opostos, `America/New_York` no
horário de verão e identificador inválido.

- [x] **Step 2: Executar os testes para confirmar a falha**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~LocalDateCalculatorTests"
```

Expected: falha de compilação porque `LocalDateCalculator` ainda não existe.

- [x] **Step 3: Implementar resolução de timezone e data local**

```csharp
public static DateOnly GetDate(TimeProvider timeProvider, string timeZoneId)
{
    ArgumentNullException.ThrowIfNull(timeProvider);

    if (string.IsNullOrWhiteSpace(timeZoneId))
    {
        throw new ArgumentException("Time zone is required.", nameof(timeZoneId));
    }

    var timeZone = ResolveTimeZone(timeZoneId.Trim());
    var localNow = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), timeZone);
    return DateOnly.FromDateTime(localNow.DateTime);
}
```

`ResolveTimeZone` deve tentar o identificador original, depois conversão IANA →
Windows e Windows → IANA, capturando somente `TimeZoneNotFoundException` e
`InvalidTimeZoneException`. Se nenhuma resolução funcionar, lançar
`ArgumentException` com `timeZoneId`.

- [x] **Step 4: Executar testes de data e domínio**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~LocalDateCalculatorTests|FullyQualifiedName~Domain"
```

Expected: todos os testes passam.

- [x] **Step 5: Commitar**

```powershell
git add src\Questify.Domain\Services\LocalDateCalculator.cs tests\Questify.UnitTests\Domain\LocalDateCalculatorTests.cs
git commit -m "feat: add deterministic local date calculator"
```

---

### Task 7: Validar a Fase 2 e atualizar documentação

**Files:**

- Modify: `Docs\FASE_2_DESIGN.md` somente para registrar decisões aprovadas durante a execução.
- Modify: `Docs\FASE_2_IMPLEMENTATION_PLAN.md` para marcar os passos concluídos.

- [x] **Step 1: Executar toda a suíte unitária em Release**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore
```

Expected: todos os testes passam.

- [x] **Step 2: Compilar os projetos**

```powershell
dotnet build src\Questify.Domain\Questify.Domain.csproj --configuration Release --no-restore
dotnet build tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore
```

Expected: compilação sem erros ou avisos.

- [x] **Step 3: Validar higiene do diff**

```powershell
git diff --check
git status --short
```

Confirmar que somente Domain, testes unitários e os documentos da Fase 2 foram
alterados; nenhuma migração, dependência externa, segredo, `bin` ou `obj` foi
adicionado.

- [x] **Step 4: Executar revisão ampla**

Criar um pacote de revisão desde o commit `57c5249` até `HEAD` e revisar:

- invariantes dos value objects;
- datas e limites de recorrência;
- cálculo decimal e arredondamento;
- mutações de `UserProgress`;
- fusos e horário de verão;
- quality rules e ausência de dependências externas.

- [x] **Step 5: Marcar o todo da Fase 2 como concluído**

Após todos os testes e a revisão ampla passarem, atualizar o todo
`phase-2-domain-core` para `done` com os números reais de testes e commits.

---

## Self-review do plano

### Cobertura da especificação

- Value objects `Weight` e `Difficulty`: Task 1.
- `RecurrenceRule` e `RecurrenceType`: Task 2.
- Invariantes de recorrência e `invalid_recurrence`: Task 2.
- Ocorrências, intervalos e fatores: Task 3.
- XP decimal, arredondamento e propriedades: Task 4.
- Nível máximo e percentual: Task 4.
- `UserProgress.AddXp` e `RegisterActivityDay`: Task 5.
- Streak efetivo existente preservado: Task 5 e Task 6.
- Data local, fusos e horário de verão: Task 6.
- Suíte, build, quality rules e revisão: Task 7.

### Consistência de tipos e assinaturas

- `Weight.Value` e `Difficulty.Value` são `int`.
- `RecurrenceRule.StartDate`, `EndDate` e ocorrências usam `DateOnly`.
- `XpFactor` usa `decimal`; `XpCalculator.Calculate` retorna `int`.
- XP persistido permanece `long`; `ProgressUpdateResult` usa `long` para totais.
- `LevelCalculationResult.ProgressPercent` permanece `decimal?`.
- `ProgressUpdateResult` possui cinco parâmetros e respeita a quality rule.
- `TimeProvider` é recebido explicitamente em `LocalDateCalculator`.

### Escopo

- Não há Application, API, Infrastructure ou migração nesta fase.
- Não há avaliação de IA, atividade ou conclusão.
- Não há estado global, relógio implícito ou fallback silencioso.
