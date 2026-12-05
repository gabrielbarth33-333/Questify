# Task 7 — Relatório documental da Fase 7

## Status

Concluído. A documentação pública foi alinhada ao design aprovado da Fase 7 e
ao comportamento implementado nas Tasks 1–6. Não houve alteração de runtime,
testes ou fechamento do ledger de progresso.

## Arquivos alterados

- `Docs/03_REGRAS_DE_DOMINIO.md`
  - Documentado o XOR entre atividade pessoal e atividade de grupo.
  - Atualizados visibilidade, conclusão independente, entrada tardia, agenda,
    fusos e mapeamentos de erro da Fase 7.
  - Mantidas conquistas e ranking como escopos futuros.
- `Docs/04_API.md`
  - Documentadas as cinco rotas aninhadas de atividades de grupo.
  - Documentado o uso da rota genérica de conclusão, projeção de conclusões,
    `scope`/`groupId` na agenda, status e erros HTTP.
  - Registrados os fusos do integrante, grupo e usuário da agenda.
- `Docs/06_PLANO_DE_IMPLEMENTACAO.md`
  - Fase 7 marcada como funcionalmente concluída na primeira entrega.
  - Critérios de aceite marcados e ligados aos testes existentes.
  - Adicionada checklist de rastreabilidade para autorização, visibilidade,
    XP, entrada tardia, fusos, agenda, limite, RN-35 e ausência de ranking/
    conquistas.
- `Docs/08_EVOLUCOES_FUTURAS.md`
  - Reforçado que Fases 5 e 8 permanecem futuras.
  - Explicitado que atividades de grupo não implicam ranking ou handlers de
    conquistas.
- `.superpowers/sdd/task-7-phase7-report.md`
  - Este relatório.

`RASTREABILIDADE.md` não existe neste checkout; por isso não foi criado nem
alterado. A matriz específica da Fase 7 foi registrada no plano macro.

## Consistency checks

- `git diff --check`: passou; nenhuma falha de whitespace.
- Busca por alegações de Fase 7 futura em `Docs`: nenhuma ocorrência
  documental; a única ocorrência residual está no exemplo de comando do plano
  detalhado, não em uma afirmação de status.
- Busca de rotas e contratos confirmou:
  - `POST/GET /groups/{groupId}/activities`;
  - `PUT/DELETE /groups/{groupId}/activities/{activityId}`;
  - `GET /groups/{groupId}/activities/{activityId}/completions`;
  - `POST /activities/{activityId}/completions`;
  - agenda com `scope` e `groupId`.
- A implementação foi conferida nas controllers, queries, DTOs, repositórios e
  testes de `GroupActivityTests`, `GroupActivityAccessTests`,
  `UpdateGroupActivityUseCaseTests`, `HistoryAndAgendaTests` e
  `CompleteOccurrenceUseCaseTests`.
- Não foram executados testes de runtime: esta tarefa altera somente
  documentação e o brief não solicita nova cobertura.

## Self-review

- Atividades pessoais permanecem com `GroupId = null` e proprietário pessoal;
  atividades de grupo usam `GroupId`, não proprietário pessoal, e preservam o
  criador líder.
- A documentação não atribui XP, conclusões, ranking ou conquistas ao grupo:
  cada integrante conclui individualmente e recebe seu próprio progresso.
- O integrante tardio não recebe histórico ou XP retroativo; somente acessa
  atividade ainda ativa enquanto a associação estiver ativa.
- O fuso do integrante foi separado do fuso do grupo: conclusão/“hoje” usa o
  integrante, alteração de recorrência/“amanhã” usa o grupo e agenda usa o
  usuário autenticado.
- Os códigos `403`, `404`, `409`, `422` e `503` foram mantidos conforme o
  design aprovado e o contrato existente.
- Alterações preexistentes em relatórios SDD, ledger e
  `src/Questify.API/Properties/launchSettings.json` foram preservadas.

## Concerns

- A validação integral da solution `.slnx` continua condicionada ao SDK/MSBuild
  disponível, conforme documentação anterior; não foi reaberta nesta tarefa.
- O arquivo de rastreabilidade global previsto no plano não está presente no
  checkout. A checklist foi mantida no plano macro sem inventar um artefato
  adicional.
- O plano detalhado `Docs/FASE_7_IMPLEMENTATION_PLAN.md` conserva instruções
  históricas de implementação e o comando de consistência; ele não foi
  alterado porque o brief restringe esta entrega aos documentos de domínio,
  API, plano macro, evoluções futuras e relatório.

## Original documentation commit

`e195ec0 docs: document group activities delivery scope`

## Fix report — Task 7 review findings

### Files changed

- `tests/Questify.IntegrationTests/GroupActivityTests.cs`
  - Added `Late_member_acceptance_does_not_backfill_completion_or_xp`, proving
    that accepting after a completed occurrence creates neither a retroactive
    completion nor XP.
- `Docs/02_MODELO_DE_DADOS.md`
  - Documented delivered Phase 7 ownership XOR, group foreign key and delete
    behavior, active-group index, and applicable state/recurrence constraints.

### Validation

- `dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter "FullyQualifiedName~Late_member_acceptance_does_not_backfill_completion_or_xp" --no-restore`
  - Passed: 1/1.
- `dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~CompleteOccurrenceUseCaseTests" --no-restore`
  - Passed: 14/14.
- `git diff --check`
  - Passed.

### Fix commit

`2b032a6b91a1fa73a41c4c647233a61b14aeb306`

### Concerns

Pre-existing worktree changes were not staged or modified.
