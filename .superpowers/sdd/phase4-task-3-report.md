# Relatório — Fase 4, Task 3

## Status

DONE_WITH_CONCERNS

## Commits

- `9288555` — `feat(phase-4): complete activity occurrences transactionally`
- `docs(phase-4): record task 3 implementation report`

O trailer exigido foi incluído no commit de implementação:
`Co-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>`.

## Arquivos implementados

- `src/Questify.Application/DTOs/CompletionDtos.cs`
  - Adiciona `CompleteOccurrenceCommand` e `CompletionResponse`.
- `src/Questify.Application/UseCases/Activities/CompleteOccurrenceUseCase.cs`
  - Orquestra autenticação, timezone, data local, atividade ativa própria e ocorrência.
  - Executa a conclusão, cálculo do daily cap, progresso, streak, snapshot e ledger dentro de `IUnitOfWork.ExecuteInTransactionAsync`.
  - Não cria `XpTransaction` para XP zero.
  - Publica `ActivityCompleted` somente após a conclusão do delegate transacional.
  - Implementa até três tentativas, repetindo apenas `concurrency_conflict`.
  - Usa um agregado explícito de dependências para respeitar a regra arquitetural de no máximo cinco dependências por construtor.
- `src/Questify.Application/Abstractions/ICompletionRepository.cs`
  - Expõe `GetByOccurrenceAsync` para consultar a ocorrência única dentro da transação.
- `tests/Questify.UnitTests/Application/CompleteOccurrenceUseCaseTests.cs`
  - Cobre fluxo válido, daily cap/XP zero, duplicidade, atividade arquivada, atividade ausente/estrangeira, ocorrência indisponível, falha transacional, retry de concorrência, conflito após três tentativas e falha do dispatcher após commit.

Os quatro relatórios pré-existentes modificados em `.superpowers/sdd/` não foram adicionados nem alterados por esta implementação.

## Decisões e invariantes

- O usuário autenticado é carregado antes da resolução da data local; a data usa `TimeProvider.GetUtcNow()` e `LocalDateCalculator` com o timezone persistido.
- Atividades ausentes, arquivadas ou pertencentes a outro usuário resultam em `activity_not_found`.
- A ocorrência é consultada dentro da transação e duplicidade retorna `occurrence_already_completed` sem writes posteriores.
- O daily cap é `500`; `remaining = Math.Max(0, DailyXpCap - usedToday)` e `xpAwarded = Math.Min(activity.XpReward, remaining)`.
- A conclusão sempre é persistida, inclusive com XP zero; o ledger só recebe transação quando `xpAwarded > 0`.
- O progresso recebe `AddXp` e `RegisterActivityDay` dentro da mesma unidade transacional. A resposta usa o snapshot persistido da conclusão e o resultado pós-atualização do progresso.
- A publicação ocorre fora do delegate, depois que `ExecuteInTransactionAsync` retorna. Falha de publicação é operacional e não desfaz a conclusão/ledger já commitados.
- Somente `ConflictException` com código `concurrency_conflict` é repetida, com máximo de três tentativas. O terceiro conflito retorna a mensagem estável exigida.
- `IUnitOfWork` não precisou de helper de retorno; o resultado é capturado localmente e só usado depois do commit.

## TDD e comandos executados

1. RED — teste focado criado antes da implementação:

```powershell
dotnet test tests\Questify.UnitTests --filter FullyQualifiedName~CompleteOccurrenceUseCaseTests --no-restore
```

Resultado inicial: falha de compilação esperada porque `CompleteOccurrenceUseCase` ainda não existia.

2. GREEN — teste focado:

```powershell
dotnet test tests\Questify.UnitTests --filter FullyQualifiedName~CompleteOccurrenceUseCaseTests --no-restore
```

Resultado: 11 aprovados, 0 falhas, 0 ignorados.

3. Suíte unitária:

```powershell
dotnet test tests\Questify.UnitTests --no-restore
```

Resultado final: 498 aprovados, 0 falhas, 0 ignorados.

4. Build aplicável:

```powershell
dotnet build src\Questify.API\Questify.API.csproj --no-restore
```

Resultado: build concluído com 0 avisos e 0 erros.

5. Self-review:

```powershell
git diff --check
```

Resultado: nenhuma falha de whitespace. A revisão cobriu concorrência, daily cap, XP zero, streak, snapshots e publicação após commit.

## Concerns

- As implementações concretas de `ICompletionRepository`, `IProgressRepository` e `IXpTransactionRepository` permanecem fora do escopo desta task, conforme a separação com a Task 4/infraestrutura existente; o use case está preparado para esses contratos.
- Não foram adicionados endpoints nem registro de rota, conforme solicitado.
- A validação executada é unitária e de build; não houve execução contra PostgreSQL real nesta task.


## Correções após revisão da Task 3

A revisão identificou cinco findings; todos foram corrigidos sem implementar endpoints:

1. **Estado rastreado em retry** — `UnitOfWork` agora faz rollback e `ChangeTracker.Clear()` em conflitos de concorrência e falhas transacionais. Cada tentativa da camada `CompletionRetryService` chama novamente `CompletionPersistence`, que recarrega o progresso no contexto limpo.
2. **Corrida no índice único** — `UnitOfWorkConflictClassifier` identifica `23505` no índice `ix_activity_completions_activity_id_user_id_occurrence_date`; `UnitOfWork` traduz a exceção para `occurrence_already_completed`, sem cair no retry de `concurrency_conflict`. Foi adicionado teste específico para o índice e para índices diferentes.
3. **Relógio único** — `CompletionClock` captura um único `DateTimeOffset` e calcula a data local a partir desse valor. O mesmo timestamp alimenta conclusão, ledger, progresso e evento; há teste verificando uma leitura.
4. **Atividade arquivada** — a preparação consulta atividade própria sem filtrar status, preserva `activity_not_found` para ausente/estrangeira e retorna `ConflictException` com `activity_archived` para arquivada.
5. **Limites arquiteturais** — o use case foi separado em `CompletionPreparation`, `CompletionClock`, `CompletionPersistence` e `CompletionRetryService`. O construtor principal tem três dependências; colaboradores têm no máximo quatro dependências reais; métodos públicos/privados permanecem dentro dos limites de parâmetros e tamanho sem agregador artificial de oito serviços.

## Validação corretiva

```powershell
dotnet test tests\Questify.UnitTests --filter FullyQualifiedName~CompleteOccurrenceUseCaseTests --no-restore
```

Resultado: 13 aprovados, 0 falhas.

```powershell
dotnet test tests\Questify.UnitTests --filter FullyQualifiedName~UnitOfWorkConflictClassifierTests --no-restore
```

Resultado: 2 aprovados, 0 falhas.

```powershell
dotnet test tests\Questify.UnitTests --no-restore
```

Resultado: 502 aprovados, 0 falhas, 0 ignorados.

```powershell
dotnet build src\Questify.API\Questify.API.csproj --no-restore
git diff --check
```

Resultado: build com 0 avisos/erros e nenhuma falha de whitespace.

Commits corretivos:

- `d7ee310` — `fix(phase-4): harden completion concurrency handling`
- `9a4c3b9` — `fix(phase-4): translate occurrence uniqueness conflicts`

## Validação adicional do invariante de XP

Foi adicionado `Complete_ProgressEndpointTotalXpMatchesLedgerAfterSequence` em
`tests/Questify.IntegrationTests/ActivityCompletionTests.cs`. O teste usa o
`FakeTimeProvider` da `QuestifyApiFactory`, cria três atividades para o mesmo
usuário, conclui cada ocorrência via HTTP, soma diretamente no PostgreSQL os
lançamentos de `xp_transactions` do usuário e compara o resultado com
`GET /api/v1/users/me/progress.totalXp`. Nenhum código de produção foi alterado.

Comandos e resultados:

```powershell
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj `
  --filter "FullyQualifiedName~ActivityCompletionTests.Complete_ProgressEndpointTotalXpMatchesLedgerAfterSequence" `
  --no-restore
```

Resultado: 1 aprovado, 0 falhas.

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore
```

Resultado: 512 aprovados, 0 falhas, 0 ignorados.

```powershell
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --no-restore
```

Resultado: 77 aprovados, 0 falhas, 0 ignorados.

```powershell
dotnet build src\Questify.API\Questify.API.csproj --no-restore
git diff --check
```

Resultado: build com 0 avisos/erros e nenhuma falha de whitespace.

Concern adicional: nenhum. O teste usa autenticação direta da fixture para não
consumir o limite de registro da API e permanece isolado no banco resetado por
teste.
