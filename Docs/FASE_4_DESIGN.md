# Fase 4 — Conclusões, XP, nível, streak, histórico e agenda

## Status

Design aprovado em conversa. A implementação ainda não foi iniciada.

## Objetivo

Completar o ciclo individual de gamificação: resolver ocorrências calculadas,
registrar conclusões, conceder XP de forma transacional, atualizar nível e
streak, manter o livro-razão de XP e expor histórico e agenda.

## Escopo aprovado

### Incluído

- Entidades `ActivityCompletion` e `XpTransaction`.
- Persistência PostgreSQL, constraints, índices e migration.
- Conclusão de atividades pessoais com XP, teto diário, nível e streak.
- Resolução de ocorrência no fuso horário do usuário.
- Retentativa de concorrência otimista e unicidade por ocorrência.
- Eventos de domínio síncronos em processo, sem handlers de conquistas.
- Ocorrências calculadas sob demanda.
- Agenda pessoal calculada sob demanda.
- Histórico paginado de conclusões e transações de XP.
- Progresso real em `GET /api/v1/users/me/progress`.
- Testes unitários, de aplicação e integração HTTP.

### Fora do escopo

- Atividades de grupo e conclusões de grupo.
- Conquistas e bônus de conquistas.
- Ranking.
- Outbox, filas, jobs ou processamento assíncrono.
- Notificações, refresh token, OAuth, restauração de atividades e demais
  evoluções descritas em `Docs\08_EVOLUCOES_FUTURAS.md`.

## Decisões de produto e API

- A Fase 4 será implementada em fatias verticais sequenciais.
- `POST /api/v1/activities/{id}/completions` não recebe body.
- O backend resolve automaticamente a ocorrência válida de hoje no fuso do
  usuário autenticado.
- Até três tentativas transacionais serão usadas para conflitos otimistas.
- O índice único `(activity_id, user_id, occurrence_date)` é a autoridade
  contra conclusões duplicadas.
- Histórico de conclusões e transações usará `page`/`pageSize`, com padrão 20
  e máximo 100, além de filtros de data local e atividade quando aplicável.
- O dispatcher de eventos será síncrono e em processo; não haverá outbox.
- `ActivityCompleted` será publicado depois do commit e não terá handlers de
  efeitos externos nesta fase.

## Arquitetura e fatias verticais

### Entrega 1 — Fundação de conclusão

Criar `ActivityCompletion` e `XpTransaction`, configurações EF, repositórios,
migration e contratos de leitura. Preparar o evento `ActivityCompleted` e o
dispatcher síncrono.

### Entrega 2 — Conclusão transacional

Implementar o caso de uso `CompleteOccurrence`. O caso de uso será um
orquestrador fino e delegará:

1. carregamento da atividade própria, ativa e visível;
2. resolução da ocorrência válida;
3. cálculo do XP concedido pelo teto diário;
4. construção da conclusão e da transação de XP;
5. atualização de `UserProgress`;
6. persistência atômica e publicação do evento após o commit.

O fluxo será:

1. autenticar o usuário;
2. obter a data local com `TimeProvider` e o fuso do usuário;
3. resolver a ocorrência de hoje;
4. iniciar a transação;
5. verificar/construir a conclusão;
6. calcular o XP restante do dia;
7. inserir conclusão;
8. inserir transação somente quando `xpAwarded > 0`;
9. atualizar XP, nível e streak;
10. salvar e confirmar;
11. publicar `ActivityCompleted`;
12. retornar o resumo da conclusão.

### Entrega 3 — Leituras e agenda

Implementar ocorrências, progresso real, histórico de conclusões, histórico
de transações e agenda pessoal. Nenhuma ocorrência será persistida.

## Regras de domínio e consistência

- Atividade recorrente só pode ser concluída se hoje for uma ocorrência válida.
- Atividade única pode ser concluída a partir de `StartDate`, usando
  `StartDate` como `occurrenceDate`.
- Atividade arquivada retorna `activity_archived`.
- Atividade inexistente ou de outro usuário retorna 404.
- Duplicidade retorna `occurrence_already_completed` com HTTP 409.
- Uma conclusão com `xpAwarded = 0` permanece registrada, conta para streak e
  não gera `XpTransaction`.
- O teto diário usa a soma de `xpAwarded` das conclusões do usuário na data
  local atual.
- `UserProgress.totalXp` é atualizado somente junto com a transação de XP.
- O XP histórico da conclusão não muda quando a atividade é editada depois.
- `totalXp` deve ser sempre igual à soma das transações de XP do usuário.
- Conflitos otimistas têm até três tentativas; conflito não resolvido retorna
  `concurrency_conflict`.
- O histórico é somente leitura e ordenado do mais recente para o mais antigo.

## Contratos HTTP

### `POST /api/v1/activities/{id}/completions`

Não recebe body. Retorna `201` com:

```json
{
  "completionId": "…",
  "activityId": "…",
  "occurrenceDate": "2026-12-02",
  "completedAt": "2026-12-02T20:30:00Z",
  "xpAwarded": 45,
  "xpCappedByDailyLimit": false,
  "totalXp": 345,
  "level": 3,
  "leveledUp": false,
  "currentStreak": 4
}
```

Erros principais: 401, 404, 409 (`occurrence_already_completed`,
`concurrency_conflict`), 422 (`occurrence_not_available`,
`activity_archived`).

### `GET /api/v1/activities/{id}/occurrences`

Query: `from` e `to` em `yyyy-MM-dd`; intervalo máximo de 31 dias. Retorna
ocorrências calculadas para a atividade pessoal, sem persistir registros.

### `GET /api/v1/users/me/progress`

Passa a retornar XP total, nível, progresso para o próximo nível, streak atual
efetivo e maior streak, usando o estado persistido e a data local atual.

### `GET /api/v1/users/me/completions`

Query: `page`, `pageSize`, `from`, `to` e `activityId`. Retorna envelope
`items`, `page`, `pageSize` e `totalCount`, ordenado por conclusão mais recente.

### `GET /api/v1/users/me/xp-transactions`

Query: `page`, `pageSize`, `from` e `to`. Retorna o livro-razão paginado,
ordenado pela transação mais recente.

### `GET /api/v1/users/me/agenda`

Query: `from` e `to`; padrão hoje até hoje + 6 dias; máximo de 31 dias.
Retorna status `Pending`, `Completed`, `Upcoming` e `Missed`. Atividades
únicas pendentes aparecem em hoje.

## Eventos

`ActivityCompleted` conterá o identificador da atividade, usuário, conclusão,
data da ocorrência, XP concedido e data local da conclusão. O dispatcher
publicará o evento depois do commit. Falha de publicação será tratada como
erro operacional da fase, sem desfazer a transação já confirmada; não haverá
efeitos externos dependentes desse evento até a Fase 5.

## Testes e critérios de aceite

### Domínio e aplicação

- resolução de ocorrência única, diária, semanal e mensal;
- rejeição de data passada/futura ou dia sem ocorrência;
- cálculo do teto diário e `xpAwarded = 0`;
- atualização de nível e streak;
- ausência de efeitos colaterais em falhas;
- até três tentativas de concorrência;
- invariância de `totalXp` em relação ao livro-razão.

### Integração HTTP

- conclusão válida retorna 201 e atualiza progresso;
- segunda conclusão retorna 409;
- 20 requisições simultâneas produzem uma conclusão e XP uma única vez;
- fuso do usuário altera corretamente a noção de hoje;
- atividade arquivada e atividade de outro usuário respeitam os códigos;
- teto diário registra conclusão sem transação de XP;
- histórico e transações respeitam paginação e filtros;
- agenda e ocorrências calculam os quatro status;
- edições posteriores não alteram snapshots históricos.

## Documentação a atualizar

- `Docs\02_MODELO_DE_DADOS.md`: tabelas, constraints, índices e migration.
- `Docs\03_REGRAS_DE_DOMINIO.md`: fluxo de conclusão, teto e agenda.
- `Docs\04_API.md`: endpoints, payloads, paginação e erros.
- `Docs\06_PLANO_DE_IMPLEMENTACAO.md`: critérios e status da Fase 4.
- `Docs\RELATORIO_FASE_4.md`: resumo final e comandos de validação.
