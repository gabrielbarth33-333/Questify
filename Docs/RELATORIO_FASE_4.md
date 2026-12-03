# Relatório da Fase 4 — Conclusões, XP, histórico e agenda

## Status

Concluída na branch atual. A implementação foi entregue pelas Tasks 1–7 e
esta Task 8 fecha a documentação, o ledger SDD e a validação final.

## Entregas

### Rotas

- `POST /api/v1/activities/{id}/completions`
- `GET /api/v1/activities/{id}/occurrences`
- `GET /api/v1/users/me/progress`
- `GET /api/v1/users/me/completions`
- `GET /api/v1/users/me/xp-transactions`
- `GET /api/v1/users/me/agenda`

As rotas são autenticadas, usam `CancellationToken` e retornam
`ProblemDetails` com `code` e `traceId` nos erros. A conclusão retorna 201;
ocorrências e agenda retornam arrays 200; históricos retornam o envelope
`items`, `page`, `pageSize` e `totalCount`.

### Classes e componentes principais

- Domínio: `ActivityCompletion`, `XpTransaction`, `OccurrenceResolver`,
  `ActivityCompleted`, `UserProgress`, `LevelCalculator` e
  `EffectiveStreakCalculator`.
- Aplicação: `CompleteOccurrenceUseCase`, `CompletionPreparation`,
  `CompletionPersistence`, `CompletionRetryService`,
  `GetActivityOccurrencesUseCase`, `GetCompletionHistoryUseCase`,
  `GetXpTransactionHistoryUseCase`, `GetAgendaUseCase`,
  `AgendaStatusResolver` e `InProcessEventDispatcher`.
- Infraestrutura: `ActivityCompletionConfiguration`,
  `XpTransactionConfiguration`, `CompletionRepository`,
  `ProgressRepository`, `XpTransactionRepository`,
  `CompletionQueries`, `XpTransactionQueries`, `AgendaQueries` e
  `UnitOfWorkConflictClassifier`.

## Critérios de aceite e evidências

| Critério | Evidência |
|---|---|
| Conclusão válida retorna 201 e atualiza progresso | `ActivityCompletionTests` e `CompleteOccurrenceUseCaseTests` |
| Duplicidade sequencial retorna 409 | `ActivityCompletionTests` |
| 20 chamadas concorrentes produzem uma conclusão e uma transação | `ActivityCompletionTests` |
| Teto diário registra conclusão com XP zero e mantém streak | `CompleteOccurrenceUseCaseTests` e `ActivityCompletionTests` |
| Arquivada retorna 409 `activity_archived`; conclusão de atividade estrangeira ou inexistente retorna 404 `not_found`; activity inexistente em occurrences retorna 404 `not_found` | `Complete_ArchivedActivity_ReturnsConflict`, `Complete_ForeignActivity_ReturnsNotFound`, `Complete_UnknownActivity_ReturnsNotFound` e `Occurrences_WhenActivityIsMissing_ReturnsNotFound`; `CompleteOccurrenceUseCaseTests` cobre os códigos internos |
| Hoje e `completedOnLocalDate` usam o fuso do usuário | `ActivityCompletionTests` e testes de virada com `FakeTimeProvider` |
| Progresso e ledger são atualizados atomicamente; a soma independente do ledger confirma `total_xp = SUM(xp_transactions.amount)` | `CompleteOccurrenceUseCaseTests` e `Complete_ProgressEndpointTotalXpMatchesLedgerAfterSequence` |
| Snapshots permanecem estáveis após edição | `HistoryAndAgendaTests` |
| Ocorrências são calculadas sem persistência; intervalo inválido retorna 400 com código específico, ausência retorna lista vazia e atividade invisível retorna 404 | `Occurrences_ReturnCompletedStatusAndRejectInvalidRanges`, `Occurrences_WhenNoOccurrenceExists_ReturnsEmptyList` e `Occurrences_WhenActivityIsMissing_ReturnsNotFound`; `OccurrenceResolverTests` cobre o domínio |
| Progresso expõe XP, nível e streak efetivo | `UserProfileTests` e `CurrentUserUseCaseTests` |
| Históricos têm filtros, paginação, ordenação e limites | `HistoryUseCaseTests` e `HistoryAndAgendaTests` |
| Agenda expõe `Pending`, `Completed`, `Upcoming` e `Missed`, incluindo única atrasada como `Pending` hoje após a correção da Task 7 | `HistoryAndAgendaTests`; `AgendaTests` cobre a matriz do resolvedor |
| Evento é publicado após commit, sem outbox | `EventDispatcherTests` e `CompleteOccurrenceUseCaseTests` |
| Rotas e payloads estão documentados | revisão manual contra controllers, contratos e testes HTTP; não é uma asserção automatizada |

## Regras cobertas

- **RN-02/RN-03:** conclusão válida e atualização do progresso.
- **RN-05:** unicidade por atividade, usuário e ocorrência.
- **RN-10:** XP vem de `activity.xp_reward`; não é recalculado na conclusão.
- **RN-22:** data local é resolvida no fuso do usuário.
- **RN-26:** janela de conclusão e resolução de ocorrência.
- **RN-27:** ocorrências perdidas aparecem na agenda sem penalidade.
- **RN-29:** teto diário, inclusive conclusões com XP zero.
- **RN-36:** atualização atômica de progresso e ledger, com recomputação
  independente da soma completa em
  `Complete_ProgressEndpointTotalXpMatchesLedgerAfterSequence`.
- **RN-37:** nível não diminui e streak efetivo expira na leitura.

## Decisões e desvios documentados

1. Filtros de XP usam limites do dia-calendário UTC de `occurred_at`. A
   transação não possui snapshot de data local; aplicar implicitamente o fuso
   do usuário seria ambíguo.
2. `pageSize` padrão é 20 e é limitado a 100. `page` e `pageSize` menores que
   1 retornam `invalid_pagination`; deslocamentos que excedem `Skip(int)`
   retornam página vazia com `totalCount`.
3. O teto diário vigente é 500 XP. XP zero não cria transação, mas persiste a
   conclusão e atualiza streak.
4. O evento `ActivityCompleted` é síncrono, em processo e publicado somente
   depois do commit. Não há outbox, fila ou handler de conquistas na Fase 4.
5. A Fase 4 entrega atividades pessoais. `group_id` permanece reservado no
   modelo; as consultas da agenda filtram atividades pessoais ativas.
6. A migração prepara `source_achievement_id` e seu índice parcial, mas não
   cria FK para `achievements`, que pertence a fase posterior.
7. O comando realmente executado foi `dotnet build --no-restore` na raiz e
   concluiu com sucesso (0 avisos, 0 erros). O SDK aceitou a solução no
   formato presente, portanto não houve fallback por projeto nem limitação de
   `.slnx` nesta execução.
8. A validade do script EF depende de um PostgreSQL acessível no ambiente de
   execução; a geração idempotente é validada pelo comando registrado abaixo.
9. A conclusão relê a atividade pertencente ao usuário sob bloqueio pessimista
   `FOR UPDATE` dentro da transação antes de revalidar status e recorrência e
   capturar XP, categoria e duração. Essa escolha evita usar o snapshot
   preparado fora da transação; `xmin` continua disponível para concorrência
   de alterações de atividades fora dessa janela.

## Validações executadas

Os comandos foram executados nesta ordem na raiz do repositório:

```powershell
dotnet restore
dotnet build --no-restore
dotnet test tests\Questify.UnitTests --no-restore
dotnet test tests\Questify.IntegrationTests --no-restore
dotnet ef migrations script --idempotent --no-build `
  --project src\Questify.Infrastructure `
  --startup-project src\Questify.API
git diff --check
```

Resultados e limitações da execução estão registrados em
`.superpowers/sdd/phase4-task-8-report.md`.
