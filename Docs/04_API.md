# 04 — Contrato da API

> Complementa `Questify_Especificacao.md`. Define endpoints, payloads, erros e convenções HTTP. Regras de autorização detalhadas na matriz de `03_REGRAS_DE_DOMINIO.md` (seção 10).

---

## 1. Convenções gerais

| Item | Padrão |
|---|---|
| Base path | `/api/v1` |
| Formato | JSON (`application/json`), propriedades em `camelCase` |
| Enums | Strings com o nome do enum (ex.: `"Studies"`, `"Weekly"`) |
| Datas de calendário | `yyyy-MM-dd` (ex.: `2026-11-20`) |
| Timestamps | ISO-8601 em UTC com `Z` (ex.: `2026-11-20T14:30:00Z`) |
| IDs | GUID |
| Dias da semana | `"Monday"`, `"Tuesday"`, … `"Sunday"` |
| Autenticação | `Authorization: Bearer <JWT>` (todos os endpoints, exceto os marcados como públicos) |
| Documentação | Swagger UI em `/swagger` (somente fora de produção) |
| Health check | `GET /health` (público, sem prefixo de versão) |

### Paginação

Query: `page` (padrão 1) e `pageSize` (padrão 20, máximo 100). Resposta:

```json
{
  "items": [],
  "page": 1,
  "pageSize": 20,
  "totalCount": 0
}
```

### Formato de erro (ProblemDetails, RFC 9457)

```json
{
  "type": "https://questify.local/errors/occurrence_already_completed",
  "title": "Ocorrência já concluída",
  "status": 409,
  "detail": "Você já concluiu esta atividade para a data 2026-11-20.",
  "code": "occurrence_already_completed",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01"
}
```

Erros de validação (400) adicionam `errors`: `{ "campo": ["mensagem", …] }`.

### Códigos de erro

| HTTP | `code` | Quando |
|---|---|---|
| 400 | `validation_error` | Entrada inválida (FluentValidation) |
| 401 | `unauthorized` | Token ausente/inválido/expirado ou credenciais incorretas |
| 403 | `forbidden` | Usuário autenticado, recurso visível, mas sem permissão (ex.: integrante tentando agir como líder) |
| 404 | `not_found` | Recurso inexistente **ou não visível ao usuário** |
| 409 | `email_already_registered` | E-mail já cadastrado |
| 409 | `username_already_taken` | Username já em uso |
| 409 | `occurrence_already_completed` | Conclusão duplicada (RN-05/18/21) |
| 409 | `already_member` | Alvo do convite já é integrante |
| 409 | `invitation_already_pending` | Já existe convite pendente para o usuário |
| 409 | `concurrency_conflict` | Conflito de concorrência não resolvido após as retentativas |
| 422 | `invalid_recurrence` | Regra de recorrência inválida |
| 422 | `occurrence_not_available` | Ocorrência fora da janela de conclusão |
| 422 | `activity_archived` | Atividade arquivada |
| 422 | `activity_limit_reached` | Limite de atividades ativas |
| 422 | `group_full` | Grupo atingiu `MaxMembersPerGroup` |
| 422 | `group_limit_reached` | Usuário atingiu `MaxGroupsPerUser` |
| 422 | `leader_cannot_leave` | Líder tentou sair do grupo |
| 422 | `cannot_remove_leader` | Tentativa de remover o líder |
| 422 | `invitation_not_pending` | Convite já respondido/cancelado |
| 422 | `invitation_expired` | Convite expirado |
| 429 | `rate_limit_exceeded` | Limite de requisições (com `Retry-After`) |
| 503 | `ai_evaluation_unavailable` | Avaliação por IA indisponível (nada foi criado/alterado) |
| 500 | `internal_error` | Erro inesperado |

### Idempotência e concorrência

Não há cabeçalho de idempotência. A unicidade é natural: concluir a mesma ocorrência duas vezes retorna 409 sem duplicar XP, inclusive em chamadas concorrentes.

---

## 2. Autenticação (públicos)

### `POST /api/v1/auth/register`

```json
{
  "email": "ana@exemplo.com",
  "username": "ana.silva",
  "displayName": "Ana Silva",
  "password": "uma-senha-forte",
  "timeZoneId": "America/Sao_Paulo"
}
```

`timeZoneId` opcional (padrão `America/Sao_Paulo`). **201** → `AuthResponse`. Erros: 400, 409 (`email_already_registered`, `username_already_taken`), 429.

### `POST /api/v1/auth/login`

```json
{ "emailOrUsername": "ana.silva", "password": "uma-senha-forte" }
```

**200** → `AuthResponse`. Erros: 400, 401 (mensagem genérica, sem revelar qual campo falhou), 429.

```json
{
  "accessToken": "eyJhbGciOi...",
  "expiresAt": "2026-11-20T15:30:00Z",
  "user": { "id": "…", "email": "ana@exemplo.com", "username": "ana.silva", "displayName": "Ana Silva", "timeZoneId": "America/Sao_Paulo" }
}
```

---

## 3. Usuário e progresso

| Método | Rota | Descrição | Sucesso |
|---|---|---|---|
| GET | `/users/me` | Perfil do usuário autenticado | 200 |
| PUT | `/users/me` | Atualiza `displayName` e `timeZoneId` | 200 |
| GET | `/users/me/progress` | Nível, XP e streak | 200 |
| GET | `/users/me/xp-transactions` | Livro-razão de XP (paginado, mais recentes primeiro) | 200 |
| GET | `/users/me/completions` | Histórico de conclusões (paginado). Filtros: `from`, `to` (datas locais), `activityId` | 200 |
| GET | `/users/me/achievements` | Todas as conquistas com status de desbloqueio | 200 |
| GET | `/users/me/agenda` | Agenda: pendentes, concluídas e próximas ocorrências. Query: `from`, `to` (padrão hoje..hoje+6; máx. 31 dias) | 200 |
| GET | `/users/me/invitations` | Convites pendentes (não expirados) recebidos | 200 |
| GET | `/achievements` | Catálogo de conquistas | 200 |

### `GET /users/me`

```json
{
  "id": "5c08689a-ec6f-4d4a-9df5-6dca5cb64818",
  "email": "ana@exemplo.com",
  "username": "ana.silva",
  "displayName": "Ana Silva",
  "timeZoneId": "America/Sao_Paulo"
}
```

Erros: `401` para ausência ou invalidade do token Bearer.

### `PUT /users/me`

Request:

```json
{
  "displayName": "Ana Silva",
  "timeZoneId": "America/Sao_Paulo"
}
```

Resposta `200`: mesmo payload de `GET /users/me`.

Erros: `400` para campos inválidos e `401` para ausência ou invalidade do token Bearer.

### `GET /users/me/progress`

```json
{
  "totalXp": 345,
  "level": 3,
  "xpIntoLevel": 45,
  "xpForNextLevel": 300,
  "progressPercent": 15.0,
  "currentStreak": 4,
  "longestStreak": 9
}
```

No nível 100: `xpForNextLevel` e `progressPercent` são `null`. `currentStreak` é o streak **efetivo** (seção 5 de `03`).
Erros: `401` para ausência ou invalidade do token Bearer.

### `GET /users/me/agenda`

```json
{
  "from": "2026-11-20",
  "to": "2026-11-22",
  "days": [
    {
      "date": "2026-11-20",
      "items": [
        {
          "activityId": "…",
          "title": "Estudar programação",
          "category": "Studies",
          "scope": "Personal",
          "groupId": null,
          "groupName": null,
          "xpReward": 36,
          "status": "Pending"
        },
        {
          "activityId": "…",
          "title": "Correr 5 km",
          "category": "Health",
          "scope": "Group",
          "groupId": "…",
          "groupName": "Turma da Corrida",
          "xpReward": 53,
          "status": "Completed"
        }
      ]
    }
  ]
}
```

`status`: `Pending`, `Completed`, `Upcoming`, `Missed` (regras em `03`, seção 4.4). `scope`: `Personal` ou `Group`.

### `GET /users/me/achievements`

```json
[
  { "code": "FIRST_STEP", "name": "Primeiro passo", "description": "Conclua sua primeira atividade.", "xpReward": 20, "unlocked": true, "unlockedAt": "2026-11-18T12:00:00Z" },
  { "code": "SOCIAL_3", "name": "Social", "description": "Participe de 3 grupos.", "xpReward": 50, "unlocked": false, "unlockedAt": null }
]
```

---

## 4. Atividades

### Corpo de criação/edição (`ActivityRequest`)

```json
{
  "title": "Estudar programação",
  "description": "Resolver exercícios de C# por uma hora, sem distrações.",
  "category": "Studies",
  "weight": 3,
  "difficulty": 3,
  "estimatedDurationMinutes": 60,
  "recurrence": {
    "type": "Weekly",
    "startDate": "2026-11-20",
    "endDate": null,
    "daysOfWeek": ["Monday", "Wednesday", "Friday"],
    "dayOfMonth": null
  }
}
```

`weight` e `difficulty` são os valores **desejados** pelo usuário. Não existe campo de XP no request (RN-04/06).

### Resposta (`ActivityResponse`)

```json
{
  "id": "…",
  "scope": "Personal",
  "groupId": null,
  "title": "Estudar programação",
  "description": "Resolver exercícios de C# por uma hora, sem distrações.",
  "category": "Studies",
  "weight": 3,
  "difficulty": 4,
  "estimatedDurationMinutes": 60,
  "xpReward": 42,
  "recurrence": { "type": "Weekly", "startDate": "2026-11-20", "endDate": null, "daysOfWeek": ["Monday", "Wednesday", "Friday"], "dayOfMonth": null },
  "status": "Active",
  "createdAt": "2026-11-20T14:30:00Z",
  "updatedAt": "2026-11-20T14:30:00Z",
  "evaluation": {
    "requestedWeight": 3,
    "requestedDifficulty": 3,
    "acceptedWeight": 3,
    "acceptedDifficulty": 4,
    "wasAdjusted": true,
    "justification": "A atividade exige concentração contínua e resolução de problemas; a dificuldade foi elevada de 3 para 4."
  }
}
```

`weight` e `difficulty` na raiz são os **aceitos**. O objeto `evaluation` é retornado em criação e em edições que dispararam nova avaliação; em `GET` e em edições sem reavaliação é `null` (o histórico fica em `/activities/{id}/evaluations`).

Exemplo de cálculo do `xpReward` acima: `10 × 3 × 1,75 × 0,80 = 42`.

### Endpoints

| Método | Rota | Descrição | Sucesso | Erros principais |
|---|---|---|---|---|
| POST | `/activities` | Cria atividade **pessoal** (dispara avaliação de IA) | 201 + `Location` | 400, 422 (`invalid_recurrence`, `activity_limit_reached`), 429, 503 |
| GET | `/activities` | Lista atividades pessoais (paginado). Filtros: `status` (padrão `Active`), `category` | 200 | — |
| GET | `/activities/{id}` | Detalhe de qualquer atividade visível (pessoal ou de grupo do qual é integrante) | 200 | 404 |
| PUT | `/activities/{id}` | Edita atividade **pessoal** (substituição completa) | 200 | 400, 404, 422, 429, 503 |
| POST | `/activities/{id}/archive` | Arquiva atividade **pessoal** | 204 | 404, 422 |
| GET | `/activities/{id}/evaluations` | Histórico de avaliações (mais recente primeiro) | 200 | 404 |
| GET | `/activities/{id}/occurrences` | Ocorrências calculadas e seus status. Query: `from`, `to` (máx. 62 dias; padrão: hoje−7..hoje+30) | 200 | 400, 404 |
| POST | `/activities/{id}/completions` | Conclui uma ocorrência (pessoal ou de grupo) | 201 | 404, 409, 422 |

> Edição e arquivamento de **atividades de grupo** usam as rotas de grupo (seção 6). Se o cliente chamar `PUT`/`archive` de `/activities/{id}` para uma atividade de grupo, responder **404** (rota errada para esse escopo).

### `POST /activities/{id}/completions`

Request (opcional):

```json
{ "occurrenceDate": "2026-11-20" }
```

- Recorrente: omitido = hoje (data local do usuário); se informado, deve ser igual a hoje.
- Única: omitido ou igual a `startDate`.

Resposta **201**:

```json
{
  "completionId": "…",
  "activityId": "…",
  "occurrenceDate": "2026-11-20",
  "completedAt": "2026-11-20T14:30:00Z",
  "xpAwarded": 42,
  "xpCappedByDailyLimit": false,
  "progress": {
    "totalXp": 387,
    "level": 3,
    "leveledUp": false,
    "currentStreak": 5
  },
  "newAchievements": [
    { "code": "DEDICATED_7", "name": "Dedicado", "xpReward": 70 }
  ]
}
```

Se uma conquista concede bônus, `progress.totalXp` e `level` já incluem o bônus.

### `GET /activities/{id}/occurrences`

```json
{
  "activityId": "…",
  "items": [
    { "date": "2026-11-18", "status": "Completed" },
    { "date": "2026-11-20", "status": "Pending" },
    { "date": "2026-11-23", "status": "Upcoming" }
  ]
}
```

Status por usuário autenticado (`Completed`, `Pending`, `Upcoming`, `Missed`).

---

## 5. Grupos, integrantes e convites

| Método | Rota | Descrição | Quem | Sucesso |
|---|---|---|---|---|
| POST | `/groups` | Cria grupo; criador vira líder | autenticado | 201 |
| GET | `/groups` | Grupos dos quais sou integrante (paginado) | autenticado | 200 |
| GET | `/groups/{id}` | Detalhe do grupo | integrante | 200 |
| PUT | `/groups/{id}` | Atualiza `name`, `description`, `timeZoneId` | líder | 200 |
| DELETE | `/groups/{id}` | **Arquiva** o grupo | líder | 204 |
| GET | `/groups/{id}/members` | Lista integrantes (papel, `joinedAt`) | integrante | 200 |
| DELETE | `/groups/{id}/members/{userId}` | Remove integrante | líder | 204 |
| POST | `/groups/{id}/leave` | Sai do grupo | integrante (não líder) | 204 |
| POST | `/groups/{id}/invitations` | Convida por `usernameOrEmail` | líder | 201 |
| GET | `/groups/{id}/invitations` | Convites pendentes do grupo | líder | 200 |
| DELETE | `/groups/{id}/invitations/{invitationId}` | Cancela convite pendente | líder | 204 |
| POST | `/invitations/{id}/accept` | Aceita convite recebido | convidado | 200 |
| POST | `/invitations/{id}/decline` | Recusa convite recebido | convidado | 204 |
| GET | `/groups/{id}/ranking` | Ranking (query `period=week\|month\|all`, padrão `week`) | integrante | 200 |

Exemplo de `POST /groups`:

```json
{ "name": "Turma da Corrida", "description": "Desafio entre amigos", "timeZoneId": "America/Sao_Paulo" }
```

`timeZoneId` opcional (padrão = fuso do criador). Convite: `{ "usernameOrEmail": "bruno.lima" }`. Se o alvo não existir → 404 (`not_found`); para o MVP isso é aceitável.

Aceitar convite retorna o grupo (`GroupResponse`) e a membresia criada.

### `GET /groups/{id}/ranking?period=week`

```json
{
  "groupId": "…",
  "period": "week",
  "periodStart": "2026-11-16T03:00:00Z",
  "periodEnd": "2026-11-23T03:00:00Z",
  "entries": [
    { "position": 1, "userId": "…", "displayName": "Ana Silva", "xp": 210, "completions": 7, "currentStreak": 5 },
    { "position": 2, "userId": "…", "displayName": "Bruno Lima", "xp": 180, "completions": 6, "currentStreak": 2 },
    { "position": 2, "userId": "…", "displayName": "Carla Souza", "xp": 180, "completions": 6, "currentStreak": 3 }
  ]
}
```

Nenhum título ou detalhe de atividade pessoal é exposto (RN-31).

---

## 6. Atividades de grupo

Usam o mesmo `ActivityRequest`/`ActivityResponse` (com `scope: "Group"` e `groupId` preenchido).

| Método | Rota | Descrição | Quem | Sucesso | Erros principais |
|---|---|---|---|---|---|
| POST | `/groups/{groupId}/activities` | Cria atividade de grupo (dispara avaliação de IA) | líder | 201 | 400, 403, 404, 422, 429, 503 |
| GET | `/groups/{groupId}/activities` | Lista atividades do grupo (paginado; filtro `status`, padrão `Active`) | integrante | 200 | 404 |
| PUT | `/groups/{groupId}/activities/{activityId}` | Edita atividade de grupo | líder | 200 | 400, 403, 404, 422, 429, 503 |
| POST | `/groups/{groupId}/activities/{activityId}/archive` | Arquiva atividade de grupo | líder | 204 | 403, 404 |
| GET | `/groups/{groupId}/activities/{activityId}/completions` | Conclusões por integrante (paginado; filtro `date`) | integrante | 200 | 404 |

Para **concluir** uma atividade de grupo, o integrante usa `POST /activities/{activityId}/completions` (seção 4).

### `GET /groups/{groupId}/activities/{activityId}/completions`

```json
{
  "items": [
    { "completionId": "…", "userId": "…", "displayName": "Ana Silva", "occurrenceDate": "2026-11-20", "completedAt": "2026-11-20T11:02:00Z", "xpAwarded": 53 },
    { "completionId": "…", "userId": "…", "displayName": "Bruno Lima", "occurrenceDate": "2026-11-20", "completedAt": "2026-11-20T13:40:00Z", "xpAwarded": 53 }
  ],
  "page": 1, "pageSize": 20, "totalCount": 2
}
```

Integrantes que não concluíram simplesmente não aparecem (sem penalidade, RN-16).

---

## 7. Limites de requisição (rate limiting)

| Política | Alvo | Limite padrão |
|---|---|---|
| `auth` | `POST /auth/register`, `POST /auth/login` | 10 requisições/minuto por IP |
| `ai-evaluation` | `POST /activities`, `PUT /activities/{id}`, `POST /groups/{id}/activities`, `PUT /groups/{id}/activities/{id}` | 20 requisições/hora por usuário |

Para `ai-evaluation`, a partição usa o identificador do usuário autenticado; se ele não estiver disponível (ou a requisição estiver sem autenticação), o fallback seguro é por IP.

Excedido → 429 com `Retry-After` e `code = rate_limit_exceeded`.

---

## 8. Cabeçalhos e segurança

- `Location` em respostas 201 que criam recurso endereçável (atividade, grupo, convite).
- Não retornar `passwordHash` nem qualquer dado sensível em nenhuma resposta.
- Respostas de erro 500 nunca incluem *stack trace* nem mensagens internas.
- `traceId` presente em todo `ProblemDetails`; o mesmo valor deve aparecer nos logs.
