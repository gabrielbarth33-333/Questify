# Relatório — Fase 4, Task 1

## Status

DONE_WITH_CONCERNS

## Commits

- `20b5ee2` — `feat(phase-4): add completion and xp domain contracts`
- `b3e273f` — `feat(phase-4): add completion and xp persistence migration`

## Arquivos implementados

### Domínio e contratos

- `src/Questify.Domain/Entities/ActivityCompletion.cs`
- `src/Questify.Domain/Entities/XpTransaction.cs`
- `src/Questify.Domain/ValueObjects/XpTransactionType.cs`
- `src/Questify.Application/Abstractions/HistoryFilters.cs`
- `src/Questify.Application/Abstractions/ICompletionRepository.cs`
- `src/Questify.Application/Abstractions/IXpTransactionRepository.cs`
- `src/Questify.Application/Abstractions/IProgressRepository.cs`
- `src/Questify.Application/Abstractions/IActivityRepository.cs`

### Persistência

- `src/Questify.Infrastructure/Data/Configurations/ActivityCompletionConfiguration.cs`
- `src/Questify.Infrastructure/Data/Configurations/XpTransactionConfiguration.cs`
- `src/Questify.Infrastructure/Data/QuestifyDbContext.cs`
- `src/Questify.Infrastructure/Repositories/ActivityRepository.cs`
- Migration `20261202204900_AddCompletionsAndXpTransactions`
- `QuestifyDbContextModelSnapshot.cs`

### Testes

- `tests/Questify.UnitTests/Domain/ActivityCompletionTests.cs`
- `tests/Questify.UnitTests/Domain/XpTransactionTests.cs`
- Ajuste em `QualityRulesTests.cs` para reconhecer as factories previstas no contrato.

## Decisões

- Timestamps recebidos como `DateTimeOffset` são persistidos usando `UtcDateTime`; não foi usado `DateTime.Now` nem `DateTime.UtcNow`.
- `ActivityCompletion` preserva snapshots de categoria, duração, XP, data da ocorrência e data local.
- XP zero é permitido na conclusão; transações exigem valor estritamente positivo.
- Enums são persistidos como texto.
- `DateOnly` usa `date` e timestamps usam `timestamp with time zone`.
- Foram adicionados índice único de ocorrência, índices de consulta por usuário/data e tempo, checks de integridade e índice único parcial para origem da transação.
- A consulta `FindOwnedActiveByIdAsync` foi adicionada ao contrato e à implementação do repositório, mantendo compatibilidade com fakes existentes via implementação padrão na interface.
- Os quatro relatórios pré-existentes modificados em `.superpowers/sdd/` foram preservados.

## Comandos executados e resultados

1. `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~ActivityCompletionTests|FullyQualifiedName~XpTransactionTests" --no-restore`
   - RED confirmado inicialmente por ausência das entidades.
   - GREEN: 4 testes aprovados.
2. `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore`
   - 474 testes aprovados, 0 falhas, 0 ignorados.
3. `dotnet ef migrations add AddCompletionsAndXpTransactions --project src\Questify.Infrastructure --startup-project src\Questify.API --output-dir Data\Migrations --no-build`
   - Migration gerada com as duas tabelas, FKs, checks e índices esperados.
4. `dotnet build src\Questify.API\Questify.API.csproj --no-restore`
   - Build concluído com 0 avisos e 0 erros.
5. `git diff --check`
   - Nenhum erro de whitespace no diff.

## Correção do finding da revisão

O índice parcial de conquistas foi corrigido para ser único por usuário e conquista:

- Configuração EF: `(user_id, source_achievement_id)` com filtro `source_achievement_id IS NOT NULL`.
- Migration `20261202204900_AddCompletionsAndXpTransactions`.
- Migration designer.
- `QuestifyDbContextModelSnapshot`.
- O índice único parcial de `source_completion_id` foi preservado.

Comandos adicionais:

1. `dotnet ef migrations remove --project src\Questify.Infrastructure --startup-project src\Questify.API --no-build`
   - Não concluiu porque o ambiente PostgreSQL rejeitou a autenticação do usuário `questify`.
2. Ajuste consistente dos artefatos EF, seguido de inspeção textual dos quatro arquivos.
3. `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~XpTransactionTests" --no-restore`
   - 2 testes aprovados, 0 falhas.
4. `dotnet build src\Questify.API\Questify.API.csproj --no-restore`
   - Build concluído com 0 avisos e 0 erros.

## Concerns

- A geração da migration exibiu a mensagem de fallback porque `Jwt:Secret` não estava configurado no ambiente de design-time. O comando concluiu com sucesso e a migration foi inspecionada.
- A regeneração automática via `dotnet ef migrations remove` ficou bloqueada por autenticação PostgreSQL; os artefatos gerados foram ajustados manualmente de forma consistente e compilados.
- `source_achievement_id` foi mantido como coluna e índice parcial para preservar o contrato do livro-razão, mas não recebeu FK porque a tabela de conquistas ainda não existe nesta fase.
- A migration não foi aplicada a um PostgreSQL real nesta task; a validação executada foi geração, inspeção, compilação e suíte unitária.
