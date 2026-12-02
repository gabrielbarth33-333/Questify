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
| POST | `/activities/{id}/archive` | Arquiva atividade **pessoal** | 204 | 404, 422 |
| GET | `/activities/{id}/evaluations` | Histórico de avaliações (mais recente primeiro) | 200 | 400, 404 |

> Nesta fase, as rotas de ocorrência e conclusão ainda não fazem parte do contrato
> disponível. Elas serão especificadas quando a funcionalidade correspondente for
> implementada.

Atividades de grupo e suas rotas permanecem fora do escopo desta fase.

---

## 5. Limites de requisição (rate limiting)

| Política | Alvo | Limite padrão |
|---|---|---|
| `auth` | `POST /auth/register`, `POST /auth/login` | 10 requisições/minuto por IP |
| `ai-evaluation` | `POST /activities`, `PUT /activities/{id}` | 20 requisições/hora por usuário |

Para `ai-evaluation`, a partição usa o identificador do usuário autenticado; se ele não estiver disponível (ou a requisição estiver sem autenticação), o fallback seguro é por IP.

Excedido → 429 com `Retry-After` e `code = rate_limit_exceeded`.

---

## 6. Cabeçalhos e segurança

- `Location` em respostas 201 que criam uma atividade.
- Não retornar `passwordHash` nem qualquer dado sensível em nenhuma resposta.
- Respostas de erro 500 nunca incluem *stack trace* nem mensagens internas.
- `traceId` presente em todo `ProblemDetails`; o mesmo valor deve aparecer nos logs.
