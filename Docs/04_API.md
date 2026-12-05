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
| 409 (conclusão), 422 (edição) | `activity_archived` | Atividade arquivada |
| 422 | `activity_limit_reached` | Limite de atividades ativas |
| 422 | `group_full` | Grupo atingiu `MaxMembersPerGroup` |
| 422 | `group_limit_reached` | Usuário atingiu `MaxGroupsPerUser` |
| 422 | `leader_cannot_leave` | Líder tentou sair do grupo |
| 422 | `cannot_remove_leader` | Tentativa de remover o líder |
| 422 | `invitation_not_pending` | Convite já respondido/cancelado |
| 422 | `invitation_expired` | Convite expirado |
| 400 | `invalid_date` | Parâmetro de data não está em `yyyy-MM-dd` |
| 400 | `invalid_date_range` | `from` é posterior a `to` |
| 400 | `invalid_pagination` | `page` ou `pageSize` menor que 1 |
| 400 | `invalid_occurrence_interval` | Intervalo de ocorrências invertido ou acima do limite |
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

`timeZoneId` opcional (padrão `America/Sao_Paulo`) e, para usuários, deve ser
um ID IANA reconhecido por `TimeZoneIdValidator.IsValid`. **201** →
`AuthResponse`. Erros: 400, 409 (`email_already_registered`,
`username_already_taken`), 429.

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

`timeZoneId` deve ser um ID IANA reconhecido por
`TimeZoneIdValidator.IsValid`.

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

### Históricos paginados

| Método | Rota | Filtros | Sucesso | Erros |
|---|---|---|---|---|
| GET | `/users/me/completions` | `page`, `pageSize`, `from`, `to`, `activityId` | 200 | 400, 401 |
| GET | `/users/me/xp-transactions` | `page`, `pageSize`, `from`, `to` | 200 | 400, 401 |

As páginas começam em `1`; `pageSize` padrão é `20` e valores acima de `100`
são limitados a `100`. Os resultados são ordenados do mais recente para o
mais antigo e sempre filtrados pelo usuário autenticado. `from` e `to` usam
`yyyy-MM-dd` e intervalos invertidos retornam `400`.

No histórico de conclusões, os filtros de data usam `completedOnLocalDate`.
No histórico de XP, os filtros usam o dia-calendário UTC de `occurredAt`;
isso mantém a comparação consistente com o timestamp armazenado, sem aplicar
o fuso horário do usuário.

O envelope de ambas as respostas é:

```json
{
  "items": [
    {
      "completionId": "…",
      "activityId": "…",
      "occurrenceDate": "2026-12-02",
      "completedAt": "2026-12-02T20:30:00Z",
      "completedOnLocalDate": "2026-12-02",
      "xpAwarded": 45,
      "durationMinutesSnapshot": 60,
      "categorySnapshot": "Studies"
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1
}
```

O item de `/xp-transactions` contém `transactionId`, `type`
(`ActivityCompletion` ou `AchievementReward`), `amount`,
`sourceCompletionId` (nulo quando aplicável) e `occurredAt`. A ordenação é
`completedAt`/`occurredAt` decrescente, com o GUID como desempate
decrescente. `page` inicia em 1; `pageSize` padrão é 20, é limitado a 100
quando maior que 100 e retorna 400 quando menor que 1. Páginas além do
deslocamento suportado retornam `items: []` sem erro.

### `GET /users/me/agenda`

Query opcional:

| Parâmetro | Formato | Padrão | Regra |
|---|---|---|---|
| `from` | `yyyy-MM-dd` | hoje no fuso do usuário | inclusivo |
| `to` | `yyyy-MM-dd` | hoje + 6 dias | inclusivo; diferença máxima de 31 dias |

Resposta `200` é um array calculado sob demanda:

```json
[
  {
    "activityId": "5c08689a-ec6f-4d4a-9df5-6dca5cb64818",
    "title": "Estudar programação",
    "occurrenceDate": "2026-12-02",
    "status": "Pending",
    "xpReward": 42,
    "category": "Studies",
    "scope": "Personal",
    "groupId": null
  }
]
```

`status` é `Pending`, `Completed`, `Upcoming` ou `Missed`. A agenda inclui
atividades pessoais `Active` do usuário autenticado e atividades de grupos
`Active` pertencentes a grupos ativos dos quais ele é integrante. `scope` é
`Personal` ou `Group`; atividades de grupo também retornam `groupId`. A agenda
usa o fuso do usuário autenticado para determinar o dia e o status e não
persiste ocorrências. Uma atividade única cuja `StartDate` já passou e ainda
não foi concluída é projetada em hoje como `Pending`. Erros: 400
(`invalid_date`, `invalid_date_range`), 401.

### `GET /users/me/completions` e `GET /users/me/xp-transactions`

Essas rotas são autenticadas e sempre restringem os resultados ao usuário do
token. Os filtros de conclusões são `page`, `pageSize`, `from`, `to` e
`activityId`; os de XP são `page`, `pageSize`, `from` e `to`. Datas são
inclusivas conforme a semântica descrita acima. Erros: 400
(`invalid_date`, `invalid_date_range`, `invalid_pagination`) e 401.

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
| GET | `/activities` | Lista atividades pessoais em array. Filtros: `status` (padrão `Active`), `category` | 200 | — |
| GET | `/activities/{id}` | Detalhe de atividade pessoal do usuário autenticado | 200 | 404 |
| PUT | `/activities/{id}` | Edita atividade **pessoal** (substituição completa) | 200 | 400, 404, 422, 429, 503 |
| POST | `/activities/{id}/archive` | Arquiva atividade **pessoal** | 204 | 400, 401, 404 |
| GET | `/activities/{id}/evaluations` | Histórico de avaliações (mais recente primeiro) | 200 | 400, 404 |
| POST | `/activities/{id}/completions` | Conclui a ocorrência válida de hoje | 201 | 401, 404, 409, 422 |
| GET | `/activities/{id}/occurrences` | Calcula ocorrências no intervalo | 200 | 400, 401, 404 |

### `POST /activities/{id}/completions`

Não recebe body. O backend usa o instante do `TimeProvider` e o fuso do
usuário autenticado para resolver a ocorrência de hoje. Em uma única
transação registra a conclusão, o ledger quando `xpAwarded > 0`, o progresso e
o streak; o evento `ActivityCompleted` é publicado depois do commit.

Resposta `201`:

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

Erros: 401 (`unauthorized`), 404 (`not_found`) para atividade ausente ou
estrangeira, 409 (`occurrence_already_completed`, `concurrency_conflict`,
`activity_archived`) e 422 (`occurrence_not_available`). O teto diário vigente
é 500 XP; quando o restante é zero, a resposta contém `xpAwarded: 0` e
`xpCappedByDailyLimit: true`, mas a conclusão e o streak são persistidos.

### `GET /activities/{id}/occurrences`

Query obrigatória: `from` e `to` em `yyyy-MM-dd`. `from` não pode ser posterior
a `to` e a diferença entre as datas não pode exceder 31 dias. A resposta é
um array, não cria linhas no banco e contém:

```json
[
  { "date": "2026-12-02", "isCompleted": true },
  { "date": "2026-12-03", "isCompleted": false }
]
```

Se nenhuma ocorrência existir no intervalo, a resposta é `200` com uma lista
vazia. Erros: 400 (`invalid_date`, `invalid_occurrence_interval`), 401 e
404 (`not_found`) para atividade ausente ou estrangeira. Este endpoint não
retorna `occurrence_not_available`.

Atividades de grupo usam esta mesma rota de conclusão. O backend aceita a
atividade quando ela está ativa, o grupo está ativo e o usuário é integrante
ativo; recursos não visíveis respondem `404 not_found` sem revelar o recurso.
Se a atividade estiver arquivada, a conclusão responde `409 activity_archived`.
`occurrenceDate`, `completedOnLocalDate`, XP, teto diário, nível e streak são
resolvidos independentemente para o usuário autenticado, usando o fuso dele.

---

## 5. Grupos, integrantes e convites

Todas as rotas abaixo exigem `Authorization: Bearer <JWT>`.

### Corpo de grupo

```json
{
  "name": "Equipe Alpha",
  "description": "Grupo privado",
  "timeZoneId": "America/Sao_Paulo"
}
```

`name` aceita 3–60 caracteres, `description` até 500 e `timeZoneId` deve ser
um fuso válido. O mesmo corpo é usado em `POST /groups` e `PUT /groups/{id}`.

### Rotas

| Método | Rota | Sucesso | Erros principais |
|---|---|---|---|
| POST | `/groups` | 201 + `Location` + `GroupResponse` | 400, 401, 422 (`group_limit_reached`) |
| GET | `/groups` | 200 + `GroupResponse[]` | 401 |
| GET | `/groups/{id}` | 200 + `GroupResponse` | 401, 404 |
| PUT | `/groups/{id}` | 200 + `GroupResponse` | 400, 401, 403, 404, 409, 422 |
| POST | `/groups/{id}/archive` | 204 | 401, 403, 404 |
| GET | `/groups/{id}/members` | 200 + `GroupMemberResponse[]` | 401, 403, 404 |
| DELETE | `/groups/{id}/members/{userId}` | 204 | 401, 403, 404, 409, 422 |
| POST | `/groups/{id}/leave` | 204 | 401, 403, 404, 409, 422 |
| POST | `/groups/{id}/invitations` | 204 | 400, 401, 403, 404, 409, 422 |
| GET | `/groups/{id}/invitations` | 200 + `GroupInvitationResponse[]` | 401, 403, 404 |
| POST | `/groups/{id}/invitations/{invitationId}/cancel` | 204 | 401, 403, 404 |
| GET | `/users/me/invitations` | 200 + `GroupInvitationResponse[]` | 401 |
| POST | `/users/me/invitations/{invitationId}/accept` | 204 | 401, 404, 409, 422 |
| POST | `/users/me/invitations/{invitationId}/decline` | 204 | 401, 404, 409, 422 |

O corpo de `POST /groups/{id}/invitations` é:

```json
{ "usernameOrEmail": "ana.silva" }
```

`GroupResponse` contém `id`, `name`, `description`, `timeZoneId`,
`leaderUserId`, `createdAt` e `updatedAt`. `GroupMemberResponse` contém
`userId`, `username`, `displayName`, `role` e `joinedAt`. Convites contêm
`id`, `groupId`, `groupName`, `invitedUserId`, `invitedUsername`, `status`,
`createdAt`, `expiresAt` e `respondedAt`.

O criador torna-se líder e integrante na mesma transação. Convites expiram
sete dias após `createdAt`; `Pending` expirado é reportado como
`invitation_expired` ao responder. Grupo arquivado e recursos não visíveis
respondem `404 not_found`. A criação é limitada por `MaxGroupsPerUser = 10`;
a participação por `MaxMembersPerGroup = 30`.

### Atividades de grupo

As atividades de grupo reutilizam `ActivityRequest` e o mesmo formato de
`ActivityResponse`, com `scope = "Group"` e `groupId` preenchido. O cliente
não envia XP; peso e dificuldade são avaliados pelo backend.

| Método | Rota | Descrição | Sucesso | Erros principais |
|---|---|---|---|---|
| POST | `/groups/{groupId}/activities` | Líder cria atividade de grupo | 201 + `ActivityResponse` | 400, 403, 404, 422 (`activity_limit_reached`), 429, 503 (`ai_evaluation_unavailable`) |
| GET | `/groups/{groupId}/activities` | Integrante ativo lista atividades ativas do grupo | 200 | 401, 404 |
| PUT | `/groups/{groupId}/activities/{activityId}` | Líder edita atividade de grupo | 200 | 400, 403, 404, 422 (`activity_archived`), 429, 503 |
| DELETE | `/groups/{groupId}/activities/{activityId}` | Líder arquiva atividade de grupo | 204 | 401, 403, 404 |
| GET | `/groups/{groupId}/activities/{activityId}/completions` | Integrante autorizado consulta conclusões individualizadas | 200 + `GroupCompletionResponse[]` | 401, 404 |

Usuário autenticado que não é integrante recebe `404 not_found`; integrante
sem liderança recebe `403 forbidden` nas operações de gestão. Grupo ou
atividade arquivados, membro removido e atividade incompatível com
`groupId` também retornam `404`. A lista de conclusões contém
`completionId`, `userId`, `displayName`, `occurrenceDate`, `completedAt` em
UTC e `xpAwarded`, sem expor usuários fora da autorização do grupo.

Alterar somente a recorrência recalcula XP sem nova avaliação; quando a
recorrência muda, `StartDate` usa o dia seguinte no fuso do grupo. Conclusões
anteriores preservam seus snapshots de XP. Um integrante que entra depois da
criação vê e pode concluir somente atividades de grupo ainda ativas; não
recebe histórico, conclusão ou XP retroativo.

Os códigos específicos de atividades de grupo seguem o contrato geral:
`403 forbidden`, `404 not_found`, `409 occurrence_already_completed` ou
`activity_archived` na conclusão, `422 activity_archived`,
`occurrence_not_available` ou `activity_limit_reached` conforme a operação,
e `503 ai_evaluation_unavailable` quando a avaliação não está disponível.

---

## 6. Limites de requisição (rate limiting)

| Política | Alvo | Limite padrão |
|---|---|---|
| `auth` | `POST /auth/register`, `POST /auth/login` | 10 requisições/minuto por IP |
| `ai-evaluation` | `POST /activities`, `PUT /activities/{id}` | 20 requisições/hora por usuário |

Para `ai-evaluation`, a partição usa o identificador do usuário autenticado; se ele não estiver disponível (ou a requisição estiver sem autenticação), o fallback seguro é por IP.

Excedido → 429 com `Retry-After` e `code = rate_limit_exceeded`.

---

## 7. Cabeçalhos e segurança

- `Location` em respostas 201 que criam uma atividade.
- Não retornar `passwordHash` nem qualquer dado sensível em nenhuma resposta.
- Respostas de erro 500 nunca incluem *stack trace* nem mensagens internas.
- `traceId` presente em todo `ProblemDetails`; o mesmo valor deve aparecer nos logs.
