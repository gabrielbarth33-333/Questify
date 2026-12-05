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

## Branch-level review fix — completion revocation race

`CompletionPersistence` now acquires the activity's group advisory lock inside
the completion transaction before reloading and revalidating the activity.
Personal activities do not acquire a group lock. This serializes completion
with membership removal and group archival, so a transaction that observes a
member removal or archival rejects before writing completion, XP, or progress.

Added integration coverage:

- `Completion_waits_for_membership_removal_and_is_rejected_without_side_effects`

Validation:

- `dotnet test .\tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~CompleteOccurrenceUseCaseTests" --no-restore`
  - Passed: 14/14.
- `dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter "FullyQualifiedName~Completion_waits_for_membership_removal_and_is_rejected_without_side_effects" --no-restore`
  - Passed: 1/1.
- `dotnet test .\tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter "FullyQualifiedName~Questify.IntegrationTests.GroupActivityTests" --no-restore`
  - Passed: 25/25.
- `git diff --check`
  - Passed.

### Fix commit

`2b032a6b91a1fa73a41c4c647233a61b14aeb306`

### Concerns

Pre-existing worktree changes were not staged or modified.

### Review correction — final verification

The original documentation commit reference was corrected from `efd4e7b` to
the actual ancestor `e195ec0`. The schema documentation now states that
`recurrence_days_of_week` is `NOT NULL`, uses bitmask `0–127`, and uses `0`
for no recurrence days; the existing recurrence constraints remain documented.

Focused command:

```powershell
$ErrorActionPreference = 'Stop'; $doc = Get-Content -Raw 'Docs\02_MODELO_DE_DADOS.md'; $migration = Get-Content -Raw 'src\Questify.Infrastructure\Data\Migrations\20261202004641_CreateActivities.cs'; $report = Get-Content -Raw '.superpowers\sdd\task-7-phase7-report.md'; if ($doc -match 'recurrence_days_of_week' -and $doc -match 'NOT NULL' -and $doc -match 'bitmask 0') { 'PASS: documentation states NOT NULL and zero means no recurrence days' } else { throw 'FAIL: documentation mismatch' }; if ($migration -match 'recurrence_days_of_week = table.Column<short>') { 'PASS: migration declares recurrence_days_of_week NOT NULL' } else { throw 'FAIL: migration mismatch' }; if ($doc -match 'recurrence_days_of_week = 0' -and $doc -match 'recurrence_days_of_week BETWEEN 1 AND 127') { 'PASS: recurrence constraints preserved' } else { throw 'FAIL: recurrence constraints missing' }; if ($report -match 'e195ec0 docs: document group activities delivery scope') { 'PASS: report points to ancestor e195ec0' } else { throw 'FAIL: report ancestor mismatch' }; git diff --check; if ($LASTEXITCODE -eq 0) { 'PASS: git diff --check' } else { throw 'FAIL: git diff --check' }
```

Output:

```text
PASS: documentation states NOT NULL and zero means no recurrence days
PASS: migration declares recurrence_days_of_week NOT NULL
PASS: recurrence constraints preserved
PASS: report points to ancestor e195ec0
PASS: git diff --check
```

Additional correction commit: `57bfb93ff6ef75f6633e9eda0be4e73cd2bf9160`.

### Review correction — group-activity completion status

The group-activity completion section in `Docs/04_API.md` now distinguishes
non-visible resources (`404 not_found`) from archived activity completion
(`409 activity_archived`), matching `Docs/FASE_7_DESIGN.md` and the API error
table. No other documented contract was changed.

Focused validation command:

```powershell
$ErrorActionPreference = 'Stop'; $api = Get-Content -Raw -Encoding UTF8 'Docs\04_API.md'; $design = Get-Content -Raw -Encoding UTF8 'Docs\FASE_7_DESIGN.md'; if ($api -match 'recursos não visíveis respondem `404 not_found`' -and $api -match 'conclusão responde `409 activity_archived`' -and $design -match '\| 404 \| `not_found` \| grupo, atividade ou associação não visível \|' -and $design -match '\| 409 \| `activity_archived` \| conclusão de atividade arquivada \|') { 'PASS: group-activity completion visibility and archived status match design' } else { throw 'FAIL: group-activity completion status mismatch' }; git diff --check; if ($LASTEXITCODE -eq 0) { 'PASS: git diff --check' } else { throw 'FAIL: git diff --check' }
```

Output:

```text
PASS: group-activity completion visibility and archived status match design
PASS: git diff --check
```
