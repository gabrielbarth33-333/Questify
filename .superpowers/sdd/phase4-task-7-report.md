# Phase 4 — Task 7: Personal agenda

## Status

Implementação concluída na branch atual, preservando os quatro relatórios SDD pré-existentes modificados.

## Implementação

- Adicionados `AgendaStatus`, `AgendaItem`, `AgendaQuery` e o resolvedor da matriz de status.
- Adicionada a abstração `IAgendaQueries` e a consulta de infraestrutura:
  - considera somente atividades ativas do usuário autenticado;
  - reutiliza `OccurrenceResolver` e as estratégias de recorrência existentes;
  - não persiste ocorrências;
  - carrega as conclusões do intervalo em uma única consulta;
  - usa a chave `(activityId, userId, occurrenceDate)`;
  - ordena por data, status, título e ID.
- Adicionado `GetAgendaUseCase` com:
  - autenticação;
  - data local baseada em `TimeProvider` e no fuso armazenado do usuário;
  - intervalo padrão de hoje até hoje + 6 dias;
  - limite de 31 dias e validação de intervalo invertido.
- Adicionado `GET /api/v1/users/me/agenda`.
- Preservados os endpoints existentes de perfil, progresso e históricos por meio de um facade de consultas do usuário.
- Adicionados testes unitários da matriz de status e cobertura de integração para statuses, default/máximo, atividade única pendente, atividades arquivadas/estrangeiras, autenticação e conclusão por ocorrência.

## Validação

- `dotnet test tests\Questify.UnitTests --no-restore`
  - 512 aprovados.
- `dotnet test tests\Questify.IntegrationTests --filter FullyQualifiedName~HistoryAndAgendaTests --no-restore`
  - 8 aprovados.
- `dotnet test tests\Questify.IntegrationTests --no-restore`
  - 73 aprovados.
- `dotnet build --no-restore --no-incremental`
  - build concluído sem warnings ou erros.
- `git diff --check`
  - sem erros de whitespace.

## Self-review e concerns

- O resolvedor recebe o contexto completo da matriz de status, incluindo o tipo de recorrência e o sinal de disponibilidade única; a projeção usa `OccurrenceResolver` para garantir que atividades únicas só tenham uma ocorrência.
- O endpoint retorna `400` para datas inválidas, intervalo invertido ou intervalo acima do limite, `401` para chamadas não autenticadas e `200` com array para consultas válidas.
- Não foram identificados concerns funcionais pendentes.

## Correção posterior — atividade única atrasada

Foi corrigido o gap identificado na revisão da Task 8: uma atividade `None` ativa,
com `StartDate` anterior ao hoje local e ainda sem conclusão, agora é projetada
como `Pending` na data de hoje. A conclusão continua usando a chave da ocorrência
original (`activityId`, usuário e `StartDate`); depois de concluída, a projeção
de hoje deixa de retornar a atividade. Atividades recorrentes não tiveram suas
regras alteradas e nenhuma ocorrência é persistida.

O teste de integração `Agenda_ProjectsStatusesAndFiltersActivities` cobre a
atividade única atrasada antes e depois da conclusão, usando o
`FakeTimeProvider` da fábrica.
