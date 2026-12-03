# Task 8 — Fechamento da Fase 4

## Status

Concluída. O contrato de occurrences foi harmonizado no controller e no
middleware, os testes foram atualizados, e a documentação foi alinhada ao
comportamento implementado pelas Tasks 1–7, preservando os quatro relatórios
SDD pré-existentes já modificados.

## Arquivos atualizados

Inventário dos arquivos diretamente editados pela Task 8; não representa o
diff completo entre `f93bf79` e `HEAD`.

- `Docs/02_MODELO_DE_DADOS.md`
- `Docs/03_REGRAS_DE_DOMINIO.md`
- `Docs/04_API.md`
- `Docs/FASE_4_IMPLEMENTATION_PLAN.md`
- `Docs/06_PLANO_DE_IMPLEMENTACAO.md`
- `Docs/RELATORIO_FASE_4.md`
- `.superpowers/sdd/progress.md`
- `.superpowers/sdd/phase4-task-8-report.md`
- `src/Questify.API/Controllers/ActivitiesController.cs`
- `src/Questify.API/Middleware/ExceptionHandlingMiddleware.cs`
- `tests/Questify.IntegrationTests/ActivityCompletionTests.cs`

O relatório de fase registra rotas, classes, critérios de aceite mapeados a
testes, RN-02/RN-03/RN-05/RN-10/RN-22/RN-26/RN-27/RN-29/RN-36/RN-37,
decisões, desvios e os comandos reais.

Após a revisão, os contratos foram ajustados para refletir o comportamento
observado nos testes: conclusão de atividade arquivada retorna HTTP 409
(`activity_archived`), atividade ausente ou estrangeira retorna HTTP 404
(`not_found`), e `GET /activities/{id}/occurrences` retorna lista vazia quando
não há ocorrência. Os códigos documentados para validação desse endpoint são
`invalid_date` e `invalid_occurrence_interval`; `occurrence_not_available` não
é retornado por ele. A agenda documenta também que uma única atrasada aparece
hoje como `Pending`.

## Self-review

- Não há `DateTime.Now` ou `DateTime.UtcNow` em `src`.
- Não há `TODO`, `TBD` ou placeholder acionável em `src` nem nos documentos
  atualizados.
- Os contratos usam os DTOs implementados: `CompletionResponse`,
  `OccurrenceResponse`, `PagedResult<T>` e `AgendaItem`.
- As rotas de conclusão, ocorrências, progresso, históricos e agenda possuem
  metadados `ProducesResponseType` compatíveis com o comportamento observado.
- Os endpoints propagam `CancellationToken` para os casos de uso e consultas.
- `GET /activities/{id}/occurrences` valida datas no controller e intervalos no
  caso de uso, preservando `invalid_date`/`invalid_occurrence_interval` como
  erros HTTP 400; o middleware preserva os códigos específicos das
  `ValidationException`.
- A documentação registra a decisão de filtros de XP em UTC, limite diário de
  500 XP, `pageSize` máximo de 100, paginação segura, retry de até três
  tentativas e publicação pós-commit.

## Validações, na ordem solicitada

1. `dotnet restore` — sucesso; todos os projetos atualizados para restauração.
2. `dotnet build --no-restore` — sucesso; 0 avisos, 0 erros.
3. `dotnet test tests\Questify.UnitTests --no-restore` — 512 aprovados,
   0 falhas, 0 ignorados.
4. `dotnet test tests\Questify.IntegrationTests --no-restore` — 77 aprovados,
   0 falhas, 0 ignorados.
5. `dotnet ef migrations script --idempotent --no-build
   --project src\Questify.Infrastructure
   --startup-project src\Questify.API` — sucesso; o script contém
   `activity_completions`, `xp_transactions`, FKs, checks e índices únicos.
6. `git diff --check` — sucesso, sem erros de whitespace.

## Registro da correção de rastreabilidade

- Esclarecido que `Arquivos atualizados` lista somente os arquivos diretamente
  editados pela Task 8, e não o diff completo `f93bf79..HEAD`.
- `git diff --check` — sucesso, sem erros de whitespace.
- `git rev-parse --short HEAD` — `9373b4e` confirmado como o HEAD anterior a
  esta correção documental.

## Limitações e concerns

- O comando EF exibiu o aviso de design-time
  `Jwt:Secret must be configured with at least 32 bytes` ao tentar carregar
  os serviços da aplicação; continuou pelo fallback do contexto e gerou o
  script idempotente completo. Nenhum segredo foi adicionado.
- PostgreSQL não foi alterado pela Task 8; a evidência desta etapa é a
  geração do script e as suítes de teste já executadas no ambiente.
- A Fase 4 permanece deliberadamente pessoal: grupos, conquistas, ranking e
  outbox continuam fora do escopo.

## Commits

- `130e279` — `docs(phase-4): correct task 8 traceability report`
- `9373b4e` — `docs(phase-4): finalize ledger coverage records`
- `4825280` — `docs(phase-4): document completion, history and agenda delivery`
- `207edc5` — `docs(phase-4): record task 8 validation ledger`
- `a856d85` — `fix(phase-4): project overdue unique agenda items`
- `c33329e` — `docs(phase-4): correct task 8 contracts and evidence`
- `6cd7f63` — `fix(phase-4): align occurrence error contract`
- `10a8004` — `fix: validate occurrence intervals as bad requests`
- `a2b7ce3` — `test: cover missing completion activity`
- `c65fe34` — `docs(phase-4): close final task 8 findings`
- `2ed5bfd` — `test(phase-4): verify XP ledger progress invariant`
- `b09c672` — `test(phase-4): close ledger invariant documentation`
- `6c5d53c` — `docs(phase-4): finalize ledger coverage records`
