# EXEMPLOS_AVALIACAO

## Contexto
Este documento é um apoio de apresentação baseado **somente** no código já existente do repositório, sem criação de exemplos fictícios e sem alteração de código de produção/testes.

## Convenção de evidência
Cada evidência segue o formato:
- **Critério**
- **Objetivo**
- **Arquivo**
- **Trecho destacado**
- **Explicação**

## Parte 1 — Clean Code

### Evidência 1
- **Critério:** nomes significativos
- **Objetivo:** mostrar nomenclatura alinhada ao domínio
- **Arquivo:** `src/Questify.Application/Services/ActivityEvaluationService.cs`
- **Trecho destacado:**

```csharp
public async Task<ActivityEvaluationResult> EvaluateAsync(
    ActivityEvaluationRequest request,
    CancellationToken cancellationToken)
{
    var evaluated = await evaluator.EvaluateAsync(request, cancellationToken);
    return validator.ValidateAndNormalize(evaluated);
}
```

- **Explicação:** `ActivityEvaluationService`, `EvaluateAsync`, `ActivityEvaluationRequest` e `ValidateAndNormalize` comunicam intenção de negócio sem nomes genéricos.

### Evidência 2
- **Critério:** funções pequenas e focadas em uma responsabilidade
- **Objetivo:** evidenciar orquestração enxuta com delegação
- **Arquivo:** `src/Questify.Domain/Services/OccurrenceResolver.cs`
- **Trecho destacado:**

```csharp
public static IReadOnlyList<DateOnly> GetOccurrences(
    Activity activity,
    DateOnly from,
    DateOnly to)
{
    ArgumentNullException.ThrowIfNull(activity);
    ValidateInterval(from, to);

    return RecurrenceStrategyResolver
        .Resolve(activity.RecurrenceRule.Type)
        .GetOccurrences(activity.RecurrenceRule, from, to);
}
```

- **Explicação:** o método valida pré-condições e delega o cálculo para a estratégia adequada, sem misturar persistência, UI ou integração externa.

### Evidência 3
- **Critério:** funções pequenas e foco + nomes de domínio
- **Objetivo:** mostrar criação validada de regra de recorrência
- **Arquivo:** `src/Questify.Domain/ValueObjects/RecurrenceRule.cs`
- **Trecho destacado:**

```csharp
public static RecurrenceRule Create(
    RecurrenceType type,
    DateOnly startDate,
    DateOnly? endDate,
    IEnumerable<DayOfWeek>? daysOfWeek,
    int? dayOfMonth,
    DateOnly today)
{
    ValidateType(type);
    ValidateDates(startDate, endDate, today);
    var inputDays = daysOfWeek?.ToArray() ?? [];
    ValidateTypeParameters(type, endDate, inputDays, dayOfMonth);
    ValidateDays(type, inputDays);
    ValidateDayOfMonth(type, dayOfMonth);
    return new RecurrenceRule(type, startDate, endDate, NormalizeDays(inputDays), dayOfMonth);
}
```

- **Explicação:** `Create` centraliza invariantes do value object e delega validações para métodos específicos, reduzindo responsabilidade de cada trecho interno.

### Evidência 4
- **Critério:** uso de constantes com significado
- **Objetivo:** evitar números mágicos e explicitar regra de negócio
- **Arquivos:**
  - `src/Questify.Domain/Services/DailyRecurrenceStrategy.cs`
  - `src/Questify.Domain/Services/WeeklyRecurrenceStrategy.cs`
- **Trecho destacado:**

```csharp
private const decimal XpFactorValue = 0.60m;

private const decimal OncePerWeekXpFactor = 0.90m;
private const decimal UpToThreeDaysXpFactor = 0.80m;
private const decimal UpToSixDaysXpFactor = 0.70m;
private const decimal EveryDayXpFactor = 0.60m;
```

- **Explicação:** os nomes das constantes tornam explícito o significado dos fatores de XP por frequência de recorrência.

### Evidência 5
- **Critério:** duplicação de código
- **Objetivo:** mostrar extração de lógica comum para reutilização
- **Arquivo:** `src/Questify.Domain/Services/DailyRecurrenceStrategy.cs`
- **Trecho destacado:**

```csharp
public IReadOnlyList<DateOnly> GetOccurrences(RecurrenceRule rule, DateOnly from, DateOnly endDate)
{
    RecurrenceStrategyValidation.RequireType(rule, RecurrenceType.Daily);
    return RecurrenceStrategyValidation.GetOccurrences(from, endDate, occurrenceDate => IsOccurrenceOn(rule, occurrenceDate));
}
```

- **Explicação:** a estratégia diária delega validação de tipo e iteração de ocorrências ao helper compartilhado (`RecurrenceStrategyValidation`), reaproveitamento também usado pelas demais estratégias de recorrência para evitar repetição.

### Evidência 6
- **Critério:** estruturas condicionais, aninhamento e parâmetros
- **Objetivo:** evidenciar fluxo com guard clauses e registrar limitação observada
- **Arquivos:**
  - `src/Questify.Domain/Services/OccurrenceResolver.cs`
  - `src/Questify.Application/Services/ActivityEvaluationService.cs`
  - `src/Questify.Domain/ValueObjects/RecurrenceRule.cs`
- **Trecho destacado:**

```csharp
if (today < rule.StartDate)
{
    throw OccurrenceUnavailable();
}

if (rule.Type == ValueObjects.RecurrenceType.None)
{
    return rule.StartDate;
}
```

- **Explicação:** há preferência por saídas antecipadas e delegação (menos aninhamento profundo). Sobre **parâmetros**: a rubrica indica até dois como diretriz, mas o código atual também usa assinaturas maiores (ex.: `RecurrenceRule.Create(...)`). Em contrapartida, o projeto já usa objetos coesos para reduzir acoplamento em serviços (ex.: `ActivityEvaluationRequest`).

### Evidência 7
- **Critério:** comentários e formatação
- **Objetivo:** mostrar legibilidade sem comentários excessivos
- **Arquivos:**
  - `src/Questify.Application/Services/ActivityEvaluationService.cs`
  - `src/Questify.Domain/Services/OccurrenceResolver.cs`
  - `src/Questify.Domain/Services/WeeklyRecurrenceStrategy.cs`
- **Trecho destacado:**

```csharp
public sealed class ActivityEvaluationService(
    IActivityEvaluator evaluator,
    IActivityEvaluationResultValidator validator) : IActivityEvaluationService
{
    ...
}
```

- **Explicação:** os trechos usam continuidade vertical, indentação consistente e espaçamento regular. Não há comentários redundantes; a intenção é transmitida pelos nomes e pela estrutura.

## Parte 2 — SOLID

### Evidência 1
- **Critério:** SRP (Single Responsibility Principle)
- **Objetivo:** separar orquestração de avaliação, normalização e integração externa
- **Arquivos:**
  - `src/Questify.Application/Services/ActivityEvaluationService.cs`
  - `src/Questify.Application/Validators/IActivityEvaluationResultValidator.cs`
- **Trecho destacado:**

```csharp
public sealed class ActivityEvaluationService(
    IActivityEvaluator evaluator,
    IActivityEvaluationResultValidator validator) : IActivityEvaluationService
{
    public async Task<ActivityEvaluationResult> EvaluateAsync(
        ActivityEvaluationRequest request,
        CancellationToken cancellationToken)
    {
        var evaluated = await evaluator.EvaluateAsync(request, cancellationToken);
        return validator.ValidateAndNormalize(evaluated);
    }
}
```

```csharp
public interface IActivityEvaluationResultValidator
{
    ActivityEvaluationResult ValidateAndNormalize(ActivityEvaluationResult result);
}
```

- **Explicação:** `ActivityEvaluationService` mantém uma responsabilidade de orquestração. A responsabilidade de avaliação fica no `IActivityEvaluator` e a responsabilidade de validação/normalização fica no `IActivityEvaluationResultValidator`.

### Evidência 2
- **Critério:** DIP (Dependency Inversion Principle)
- **Objetivo:** comprovar dependência em abstração e composição de implementação na infraestrutura
- **Arquivos:**
  - `src/Questify.Application/Abstractions/IActivityEvaluator.cs`
  - `src/Questify.Infrastructure/DependencyInjection.cs`
- **Trecho destacado:**

```csharp
public interface IActivityEvaluator
{
    Task<ActivityEvaluationResult> EvaluateAsync(
        ActivityEvaluationRequest request,
        CancellationToken cancellationToken);
}
```

```csharp
private static void ConfigureActivityEvaluator(IServiceCollection services, AiOptions aiOptions)
{
    if (string.Equals(aiOptions.Provider, "Anthropic", StringComparison.OrdinalIgnoreCase))
    {
        services.AddHttpClient<AnthropicActivityEvaluator>((provider, client) =>
        {
            client.BaseAddress = new Uri(provider.GetRequiredService<AiOptions>().BaseUrl);
            client.Timeout = Timeout.InfiniteTimeSpan;
        });
        services.AddScoped<IActivityEvaluator>(provider =>
            provider.GetRequiredService<AnthropicActivityEvaluator>());
        return;
    }

    services.AddScoped<IActivityEvaluator, FakeActivityEvaluator>();
}
```

- **Explicação:** a camada de aplicação depende da interface (`abstração`) `IActivityEvaluator`. A infraestrutura decide a implementação concreta (`AnthropicActivityEvaluator` ou `FakeActivityEvaluator`) sem alterar o serviço de aplicação.

### Evidência 3
- **Critério:** OCP (Open/Closed Principle) + polimorfismo
- **Objetivo:** demonstrar variação de algoritmo por contrato estável
- **Arquivos:**
  - `src/Questify.Domain/Interfaces/IRecurrenceStrategy.cs`
  - `src/Questify.Domain/Services/OccurrenceResolver.cs`
- **Trecho destacado:**

```csharp
public interface IRecurrenceStrategy
{
    bool IsOccurrenceOn(RecurrenceRule rule, DateOnly occurrenceDate);

    IReadOnlyList<DateOnly> GetOccurrences(
        RecurrenceRule rule,
        DateOnly from,
        DateOnly endDate);

    decimal XpFactor(RecurrenceRule rule);
}
```

```csharp
return RecurrenceStrategyResolver
    .Resolve(activity.RecurrenceRule.Type)
    .GetOccurrences(activity.RecurrenceRule, from, to);
```

- **Explicação:** o consumidor (`OccurrenceResolver`) usa o contrato `IRecurrenceStrategy` e não precisa conhecer a estratégia concreta, permitindo extensão por novas estratégias com comportamento polimórfico.
- **limitação explícita:** o `RecurrenceStrategyResolver` (`src/Questify.Domain/Services/RecurrenceStrategyResolver.cs`) ainda é um ponto de modificação: ao introduzir um novo valor no enum de recorrência, o switch do resolver precisa ser atualizado.

### Evidência 4
- **Critério:** interfaces, responsabilidade e evidência arquitetural
- **Objetivo:** confirmar direção de dependências entre camadas e mapear responsabilidades
- **Arquivo:** `tests/Questify.UnitTests/Architecture/ProjectDependencyTests.cs`
- **Trecho destacado:**

```csharp
Assert.DoesNotContain("Questify.Application", names);
Assert.DoesNotContain("Questify.Infrastructure", names);
Assert.DoesNotContain("Questify.API", names);
```

```csharp
Assert.Contains("Questify.Domain", names);
Assert.DoesNotContain("Questify.Infrastructure", names);
Assert.DoesNotContain("Questify.API", names);
```

```csharp
Assert.Contains("Questify.Application", names);
Assert.Contains("Questify.Domain", names);
Assert.DoesNotContain("Questify.API", names);
```

- **Explicação:** os testes de arquitetura reforçam a direção esperada: Domain sem dependência de Application/Infrastructure/API, Application dependendo de Domain, e Infrastructure dependendo de Application + Domain.

#### Matriz curta de responsabilidade

| Tipo | Papel principal | Evidência |
|---|---|---|
| `IActivityEvaluator` (interface) | contrato para avaliação de atividade | `src/Questify.Application/Abstractions/IActivityEvaluator.cs` |
| `IActivityEvaluationResultValidator` (interface) | contrato de validação e normalização | `src/Questify.Application/Validators/IActivityEvaluationResultValidator.cs` |
| `IRecurrenceStrategy` (interface) | contrato polimórfico para recorrência | `src/Questify.Domain/Interfaces/IRecurrenceStrategy.cs` |
| `ActivityEvaluationService` | orquestração de avaliação + validação | `src/Questify.Application/Services/ActivityEvaluationService.cs` |
| `OccurrenceResolver` | seleção/delegação de estratégia para calendário | `src/Questify.Domain/Services/OccurrenceResolver.cs` |
| `InfrastructureServiceCollectionExtensions` | composição e ligação interface→implementação | `src/Questify.Infrastructure/DependencyInjection.cs` |
