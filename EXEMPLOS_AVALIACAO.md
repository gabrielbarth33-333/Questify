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

## Parte 3 — GoF (Strategy, Adapter e análise criacional)

### Evidência 1
- **Critério:** GoF comportamental (Strategy)
- **Objetivo:** identificar contrato, estratégias concretas e consumidor de recorrência
- **Arquivos:**
  - `src/Questify.Domain/Interfaces/IRecurrenceStrategy.cs`
  - `src/Questify.Domain/Services/OccurrenceResolver.cs`
  - `src/Questify.Domain/Services/RecurrenceStrategyResolver.cs`
- **Trecho destacado:**

```csharp
public interface IRecurrenceStrategy
{
    bool IsOccurrenceOn(RecurrenceRule rule, DateOnly occurrenceDate);
    IReadOnlyList<DateOnly> GetOccurrences(RecurrenceRule rule, DateOnly from, DateOnly endDate);
    decimal XpFactor(RecurrenceRule rule);
}
```

```csharp
return RecurrenceStrategyResolver
    .Resolve(activity.RecurrenceRule.Type)
    .GetOccurrences(activity.RecurrenceRule, from, to);
```

```csharp
type switch
{
    RecurrenceType.None => new NoneRecurrenceStrategy(),
    RecurrenceType.Daily => new DailyRecurrenceStrategy(),
    RecurrenceType.Weekly => new WeeklyRecurrenceStrategy(),
    RecurrenceType.Monthly => new MonthlyRecurrenceStrategy(),
    _ => throw new ArgumentOutOfRangeException(nameof(type)),
};
```

- **Explicação:** `IRecurrenceStrategy` define o algoritmo variável; classes concretas encapsulam regras de negócio por tipo de recorrência; `OccurrenceResolver` consome o contrato para calcular ocorrências sem conhecer detalhes internos de cada algoritmo.

### Evidência 2
- **Critério:** GoF estrutural (Adapter)
- **Objetivo:** evidenciar adaptação do protocolo Anthropic para a abstração da aplicação
- **Arquivos:**
  - `src/Questify.Application/Abstractions/IActivityEvaluator.cs`
  - `src/Questify.Infrastructure/AI/AnthropicActivityEvaluator.cs`
- **Trecho destacado:**

```csharp
public sealed class AnthropicActivityEvaluator : IActivityEvaluator
{
    public async Task<ActivityEvaluationResult> EvaluateAsync(
        ActivityEvaluationRequest request,
        CancellationToken cancellationToken)
    {
        var body = CreateRequestBody(request);
        return await EvaluateWithRetryAsync(body, cancellationToken);
    }
}
```

```csharp
request.Headers.TryAddWithoutValidation("x-api-key", options.ApiKey);
request.Headers.TryAddWithoutValidation("anthropic-version", AnthropicVersion);
return await httpClient.SendAsync(
    request,
    HttpCompletionOption.ResponseHeadersRead,
    cancellationToken);
```

```csharp
return AnthropicResponseParser.Parse(responseJson, options.Model);
```

- **Explicação:** o adapter transforma `ActivityEvaluationRequest` no payload esperado pela API externa (`CreateRequestBody`), encapsula detalhes HTTP e cabeçalhos específicos do provedor, aplica política de retry (`EvaluateWithRetryAsync`) e converte a resposta para `ActivityEvaluationResult` por parser dedicado.

### Evidência 3
- **Critério:** padrões criacionais (classificação rigorosa)
- **Objetivo:** classificar corretamente fábricas existentes sem superestimar GoF
- **Arquivos:**
  - `src/Questify.Infrastructure/Data/QuestifyDbContextFactory.cs`
  - `src/Questify.Domain/Services/RecurrenceStrategyResolver.cs`
- **Trecho destacado:**

```csharp
public sealed class QuestifyDbContextFactory : IDesignTimeDbContextFactory<QuestifyDbContext>
{
    public QuestifyDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<QuestifyDbContext>();
        optionsBuilder
            .UseNpgsql("Host=localhost;Database=questify;Username=questify;Password=test")
            .UseSnakeCaseNamingConvention();

        return new QuestifyDbContext(optionsBuilder.Options);
    }
}
```

```csharp
public static IRecurrenceStrategy Resolve(RecurrenceType type) =>
    type switch
    {
        RecurrenceType.None => new NoneRecurrenceStrategy(),
        RecurrenceType.Daily => new DailyRecurrenceStrategy(),
        RecurrenceType.Weekly => new WeeklyRecurrenceStrategy(),
        RecurrenceType.Monthly => new MonthlyRecurrenceStrategy(),
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };
```

- **Explicação:** `QuestifyDbContextFactory` é uma **design-time factory do EF Core** (contrato de framework para tooling/migrations), não uma implementação clássica de Factory Method GoF. `RecurrenceStrategyResolver` é um **Simple Factory/resolver** com `switch` e instanciação direta. **Conclusão explícita:** o repositório, no estado atual, não apresenta implementação clássica defensável de Factory Method, Abstract Factory, Builder, Prototype ou Singleton GoF.

### Evidência 4
- **Critério:** adaptável, integração e separação por camadas
- **Objetivo:** explicar como o design suporta novos provedores/algoritmos sem vazar integração externa para regras de domínio
- **Arquivos:**
  - `src/Questify.Application/Abstractions/IActivityEvaluator.cs`
  - `src/Questify.Infrastructure/DependencyInjection.cs`
  - `src/Questify.Infrastructure/AI/AnthropicActivityEvaluator.cs`
  - `src/Questify.Domain/Services/OccurrenceResolver.cs`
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
if (string.Equals(aiOptions.Provider, "Anthropic", StringComparison.OrdinalIgnoreCase))
{
    services.AddScoped<IActivityEvaluator>(provider =>
        provider.GetRequiredService<AnthropicActivityEvaluator>());
    return;
}

services.AddScoped<IActivityEvaluator, FakeActivityEvaluator>();
```

```csharp
return RecurrenceStrategyResolver
    .Resolve(activity.RecurrenceRule.Type)
    .GetOccurrences(activity.RecurrenceRule, from, to);
```

- **Explicação:** a integração com provedores externos fica confinada em Infrastructure (adapter + DI), enquanto Application depende só de `IActivityEvaluator` e Domain depende de contratos/estratégias de recorrência. Para novos provedores, adiciona-se outra implementação de `IActivityEvaluator` e sua composição em DI; para novos algoritmos de recorrência, adiciona-se nova estratégia e atualização do resolver. Isso mantém o sistema adaptável e evita acoplamento de código de terceiros nas camadas de Domain/Application.

## Matriz de rastreabilidade da rubrica (Avaliacao.md)

| Parte | Critério | Evidência | Mensagem para apresentação |
|---|---|---|---|
| 1 — Clean Code | Nomes significativos (classes, funções, parâmetros, variáveis e constantes alinhados ao domínio) | **Parte 1 — Evidências 1 e 4**<br>`src/Questify.Application/Services/ActivityEvaluationService.cs`<br>`src/Questify.Domain/Services/DailyRecurrenceStrategy.cs`<br>`src/Questify.Domain/Services/WeeklyRecurrenceStrategy.cs` | “Os nomes refletem o vocabulário de negócio e deixam clara a intenção sem precisar de comentários explicativos.” |
| 1 — Clean Code | Tamanho das funções (simples, pequenas e focadas em uma coisa) | **Parte 1 — Evidências 2 e 3**<br>`src/Questify.Domain/Services/OccurrenceResolver.cs`<br>`src/Questify.Domain/ValueObjects/RecurrenceRule.cs` | “Os métodos principais orquestram e delegam; cada bloco mantém responsabilidade local e previsível.” |
| 1 — Clean Code | Número de parâmetros por função (até 2) | **Parte 1 — Evidência 6**<br>`src/Questify.Domain/ValueObjects/RecurrenceRule.cs`<br>`src/Questify.Application/Services/ActivityEvaluationService.cs` | “Há aderência parcial: o projeto usa objetos de requisição para coesão, mas ainda existem assinaturas maiores em pontos específicos.” |
| 1 — Clean Code | Duplicação de código (evitar repetição por extração) | **Parte 1 — Evidência 5**<br>`src/Questify.Domain/Services/RecurrenceStrategyValidation.cs`<br>`src/Questify.Domain/Services/DailyRecurrenceStrategy.cs` | “A validação/iteração comum foi extraída para helper compartilhado, reduzindo duplicação entre estratégias.” |
| 1 — Clean Code | Estruturas condicionais e aninhamentos (evitar IFs desnecessários e aninhamento profundo) | **Parte 1 — Evidência 6**<br>`src/Questify.Domain/Services/OccurrenceResolver.cs` | “Predominam guard clauses e delegação para estratégias, com menor aninhamento e fluxo mais direto.” |
| 1 — Clean Code | Comentários (mínimos e apenas quando necessários) | **Parte 1 — Evidência 7**<br>`src/Questify.Application/Services/ActivityEvaluationService.cs` | “A legibilidade vem da estrutura e dos nomes; não depende de comentários extensos.” |
| 1 — Clean Code | Formatação (continuidade vertical, espaçamento, indentação) | **Parte 1 — Evidência 7**<br>`src/Questify.Domain/Services/OccurrenceResolver.cs`<br>`src/Questify.Domain/Services/WeeklyRecurrenceStrategy.cs` | “Os arquivos mantêm estilo consistente de indentação, espaçamento e separação visual de responsabilidades.” |
| 2 — SOLID | Interfaces e abstrações criadas | **Parte 2 — Evidências 2 e 4**<br>`src/Questify.Application/Abstractions/IActivityEvaluator.cs`<br>`src/Questify.Domain/Interfaces/IRecurrenceStrategy.cs` | “As abstrações definem contratos estáveis e permitem trocar implementações sem alterar os consumidores.” |
| 2 — SOLID | Classes com única responsabilidade (SRP) | **Parte 2 — Evidência 1**<br>`src/Questify.Application/Services/ActivityEvaluationService.cs`<br>`src/Questify.Application/Validators/IActivityEvaluationResultValidator.cs` | “A orquestração, a avaliação externa e a validação de resultado estão separadas em responsabilidades distintas.” |
| 2 — SOLID | Violação de princípio SOLID | **Parte 2 — Evidência 3 (limitação)**<br>`src/Questify.Domain/Services/RecurrenceStrategyResolver.cs` | “Não foi identificada violação crítica, mas há ponto de atenção de OCP no `switch` do resolver ao incluir novos tipos.” |
| 2 — SOLID | Aplicação correta de 2+ princípios com explicação clara | **Parte 2 — Evidências 1, 2 e 3**<br>`src/Questify.Application/Services/ActivityEvaluationService.cs`<br>`src/Questify.Infrastructure/DependencyInjection.cs`<br>`src/Questify.Domain/Interfaces/IRecurrenceStrategy.cs` | “O documento demonstra SRP, DIP e OCP com trechos destacados, objetivo do princípio e justificativa prática.” |
| 3 — GoF | Entendimento de quando/como aplicar padrões | **Parte 3 — Evidências 1, 2 e 3**<br>`src/Questify.Domain/Services/OccurrenceResolver.cs`<br>`src/Questify.Infrastructure/AI/AnthropicActivityEvaluator.cs` | “Os padrões foram usados em problemas concretos: variação de recorrência (Strategy) e integração externa (Adapter).” |
| 3 — GoF | Padrão criacional (ao menos um) com explicação | **Parte 3 — Evidência 3**<br>`src/Questify.Infrastructure/Data/QuestifyDbContextFactory.cs`<br>`src/Questify.Domain/Services/RecurrenceStrategyResolver.cs` | “Classificação honesta: há factory de framework (EF Core) e Simple Factory; não há GoF criacional clássico claramente implementado no estado atual.” |
| 3 — GoF | Padrão estrutural (ao menos um) com explicação | **Parte 3 — Evidência 2 (Adapter)**<br>`src/Questify.Infrastructure/AI/AnthropicActivityEvaluator.cs` | “`AnthropicActivityEvaluator` adapta contrato interno para protocolo da API externa e isola detalhes de integração.” |
| 3 — GoF | Padrão comportamental (ao menos um) com explicação | **Parte 3 — Evidência 1 (Strategy)**<br>`src/Questify.Domain/Interfaces/IRecurrenceStrategy.cs`<br>`src/Questify.Domain/Services/OccurrenceResolver.cs` | “A variação de algoritmo é tratada por polimorfismo de estratégias, sem condicional de negócio espalhada no consumidor.” |
| 3 — GoF | Interfaces, abstrações e classes concretas em conformidade com o padrão | **Parte 3 — Evidências 1 e 2**<br>`src/Questify.Domain/Interfaces/IRecurrenceStrategy.cs`<br>`src/Questify.Infrastructure/AI/AnthropicActivityEvaluator.cs` | “Cada padrão mostra contrato, implementação concreta e consumidor coerentes com a intenção do GoF selecionado.” |
| 4 — Código adaptável | Introdução de novas funcionalidades sem quebrar existentes | **Parte 3 — Evidência 4**<br>`src/Questify.Application/Abstractions/IActivityEvaluator.cs`<br>`src/Questify.Infrastructure/DependencyInjection.cs` | “Novos provedores podem ser adicionados atrás de `IActivityEvaluator`, preservando consumidores da aplicação.” |
| 4 — Código adaptável | Arquitetura em camadas preservada | **Parte 2 — Evidência 4**<br>`tests/Questify.UnitTests/Architecture/ProjectDependencyTests.cs` | “Os testes de arquitetura comprovam limites entre Domain, Application, Infrastructure e API.” |
| 4 — Código adaptável | Integração com APIs de terceiros | **Parte 3 — Evidência 2**<br>`src/Questify.Infrastructure/AI/AnthropicActivityEvaluator.cs` | “A integração externa fica encapsulada no adapter, com request/response e retry isolados em Infrastructure.” |
| 4 — Código adaptável | Polimorfismo para apoiar estratégias de negócio | **Parte 2 — Evidência 3 e Parte 3 — Evidência 1**<br>`src/Questify.Domain/Interfaces/IRecurrenceStrategy.cs`<br>`src/Questify.Domain/Services/RecurrenceStrategyResolver.cs` | “As regras de recorrência variam por estratégia concreta, mantendo a regra de negócio extensível por contrato.” |

## Orientação final de apresentação

1. **Abra com Clean Code (Parte 1):** nomes, foco dos métodos e redução de duplicação para estabelecer legibilidade/manutenibilidade.
2. **Conecte com SOLID (Parte 2):** mostre como abstrações (`IActivityEvaluator`, `IRecurrenceStrategy`) sustentam SRP e DIP.
3. **Demonstre GoF aplicado (Parte 3):** apresente **Strategy** (recorrência) e **Adapter** (Anthropic).
4. **Feche com honestidade técnica:** explique a limitação atual de padrão criacional GoF clássico e a classificação correta (factory de framework + Simple Factory).
5. **Finalize com a matriz:** percorra a tabela de rastreabilidade para provar, critério por critério, onde está cada evidência no código.
