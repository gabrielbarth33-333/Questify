# Fase 2 — Núcleo de Domínio

## Status

Design aprovado em conversa. A implementação ainda não foi iniciada.

## Objetivo

Consolidar no `Questify.Domain` as regras puras de recorrência, XP, nível,
streak e data local que serão reutilizadas pelas fases de atividades e
conclusões.

Esta fase não terá banco de dados, endpoints HTTP, EF Core, dependências de
infraestrutura ou relógio global. Todas as regras serão determinísticas e
testáveis por testes unitários.

## Escopo e divisão

A fase será executada como um design único, dividido em três subentregas
sequenciais:

1. Value objects e recorrência.
2. XP e progresso.
3. Datas locais e integração do domínio.

### Fora do escopo

- Entidade `Activity` e persistência de atividades.
- Avaliação por IA.
- Conclusão de ocorrências.
- Transações de XP.
- Agenda, histórico e endpoints HTTP.
- Migrações de banco.
- Conquistas, grupos e ranking.

## Decisões de arquitetura

### Value objects

Criar value objects imutáveis:

- `Weight`, aceitando somente valores inteiros de `1` a `5`.
- `Difficulty`, aceitando somente valores inteiros de `1` a `5`.
- `RecurrenceRule`, validando todas as combinações de tipo, datas e parâmetros.

`Weight` e `Difficulty` rejeitarão valores fora de `1..5` com exceção de
argumento de domínio. `RecurrenceRule` rejeitará violações de sua regra com
`DomainException` e o código `invalid_recurrence`. Os value objects não terão
atributos de ASP.NET Core, EF Core ou serialização HTTP.

### RecurrenceRule

`RecurrenceRule.Create` receberá explicitamente:

```text
type, startDate, endDate, daysOfWeek, dayOfMonth, today
```

`today` representa a data local do chamador e torna a validação determinística.
`StartDate` deve ser hoje ou futura. `EndDate`, quando informado, deve ser
maior ou igual a `StartDate` e não pode ser usado com `None`.

Regras por tipo:

- `None`: não aceita `EndDate`, `DaysOfWeek` ou `DayOfMonth`.
- `Daily`: aceita somente `StartDate` e `EndDate` opcional.
- `Weekly`: exige pelo menos um dia da semana, sem duplicatas.
- `Monthly`: exige `DayOfMonth` entre `1` e `31`.

`DaysOfWeek` será armazenado em uma coleção imutável ordenada, como
`ImmutableArray<DayOfWeek>`. A ordem será canônica para igualdade e para
reutilização do valor em hashes.

### Estratégias de recorrência

Criar `IRecurrenceStrategy` com:

```csharp
bool IsOccurrenceOn(RecurrenceRule rule, DateOnly date);
IReadOnlyList<DateOnly> GetOccurrences(
    RecurrenceRule rule,
    DateOnly from,
    DateOnly to);
decimal XpFactor(RecurrenceRule rule);
```

Haverá uma estratégia para cada tipo: `None`, `Daily`, `Weekly` e `Monthly`.
`GetOccurrences` aceitará somente intervalo inclusivo de no máximo 62 dias e
rejeitará intervalo invertido ou maior que o limite.

As regras de ocorrência serão:

- `None`: somente `StartDate`.
- `Daily`: todos os dias entre início e fim.
- `Weekly`: dias configurados entre início e fim.
- `Monthly`: o dia configurado ou o último dia do mês quando o mês não possuir
  esse dia; por exemplo, dia 31 vira 28/29 em fevereiro.

Os fatores de XP serão:

| Regra | Fator |
|---|---:|
| `None` | `1,00` |
| `Monthly` | `1,00` |
| `Weekly` com 1 dia | `0,90` |
| `Weekly` com 2 ou 3 dias | `0,80` |
| `Weekly` com 4 a 6 dias | `0,70` |
| `Daily` ou `Weekly` com 7 dias | `0,60` |

### XP e progresso

`XpCalculator` receberá `Weight`, `Difficulty` e `RecurrenceRule`, obtendo o
fator pela estratégia de recorrência correspondente. O cálculo usará `decimal`
e `MidpointRounding.AwayFromZero`:

```text
XP = round(
  BaseXp × Weight × DifficultyMultiplier × RecurrenceFactor
)
```

`BaseXp` será `10`. O resultado será um inteiro entre `6` e `100`.

O `LevelCalculator` criado na Entrega 2 será consolidado como a implementação
canônica da fórmula de nível. O cálculo continuará usando `long`, nível máximo
100 e percentual arredondado para duas casas decimais.

`UserProgress` receberá:

```csharp
AddXp(int amount, DateTimeOffset now) -> ProgressUpdateResult
RegisterActivityDay(DateOnly activityDate) -> void
```

`AddXp` rejeitará XP negativo, nunca reduzirá XP/nível e retornará um
`ProgressUpdateResult` imutável com `PreviousLevel`, `CurrentLevel` e
`LeveledUp`. `RegisterActivityDay` seguirá a regra de streak:

- data anterior à última atividade: ignorar;
- mesma data: não alterar;
- data consecutiva: incrementar;
- qualquer outra data válida: reiniciar em `1`;
- atualizar `LongestStreak` e `LastActiveDate`.

### Datas locais

Criar um utilitário puro para converter o instante UTC atual em data local:

```csharp
DateOnly GetDate(TimeProvider timeProvider, string timeZoneId);
```

O utilitário tentará resolver o identificador diretamente e usará conversão
IANA/Windows quando necessário, seguindo o comportamento de validação já
existente no projeto. Falhas de timezone serão explícitas, sem fallback
silencioso.

## Organização das subentregas

### Subentrega 1 — Value objects e recorrência

Implementar `Weight`, `Difficulty`, `RecurrenceRule`, `IRecurrenceStrategy` e
as quatro estratégias. Cobrir todas as invariantes, ocorrência, intervalos,
meses curtos, ano bissexto e fatores de XP.

### Subentrega 2 — XP e progresso

Implementar ou consolidar `XpCalculator`, `LevelCalculator` e os métodos de
`UserProgress`. Cobrir os 11 exemplos de XP, propriedades de faixa e
monotonicidade, fronteiras de nível e transições de streak.

### Subentrega 3 — Datas locais e integração

Implementar o utilitário de data local, integrar os cálculos ao domínio sem
dependências externas e cobrir fusos São Paulo, Tóquio, Auckland e Nova York,
incluindo virada de dia e horário de verão.

## Testes e critérios de aceite

Todos os testes desta fase serão unitários:

- Os 11 exemplos de XP passam com arredondamento `AwayFromZero`.
- Para todas as combinações válidas, `6 <= XP <= 100`.
- XP cresce com peso e dificuldade quando os demais fatores permanecem iguais.
- Os casos de fronteira de nível definidos na documentação passam.
- O nível máximo 100 permanece estável para XP acima de 495.000.
- Todas as combinações válidas e inválidas de recorrência são cobertas.
- Ocorrências semanais, mensais, únicas e diárias respeitam datas e limites.
- O streak trata continuidade, quebra, repetição e datas anteriores.
- A data local é correta em fusos distintos, virada de dia e horário de verão.
- O projeto mantém a regra arquitetural de construtores com no máximo cinco
  dependências e métodos de produção com responsabilidade coesa.
- `dotnet test` da suíte unitária passa sem testes ignorados ou falhos.
