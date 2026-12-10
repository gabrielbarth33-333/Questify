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
