# 02 — Modelo de Dados

> Complementa `Questify_Especificacao.md`. Define tabelas, colunas, constraints, índices, enums e seeds para PostgreSQL.
> Nomes de tabelas/colunas em `snake_case`. Entidades C# em `PascalCase` (mapeamento via `EFCore.NamingConventions`).

---

## 1. Convenções

- **Chaves primárias:** `uuid` gerado na aplicação (`Guid.CreateVersion7()` disponível no .NET 9; no .NET 8 usar `Guid.NewGuid()`).
- **Timestamps:** `timestamptz`, sempre UTC.
- **Datas de calendário:** `date` (`DateOnly`) — ocorrência e data local.
- **Enums:** `varchar` armazenando o nome do enum; valores aceitos são
  validados no domínio/Application. Não há `CHECK` genérico para enums.
- **Concorrência otimista:** `activities` usa `xmin` como token de concorrência.
  `activity_completions` e `xp_transactions` não têm token próprio; a
  unicidade da ocorrência é garantida pelo índice único e conflitos de unidade
  de trabalho são classificados pela infraestrutura.
- **Sem exclusão física** de atividades, conclusões ou transações de XP (RN-33).
- O PostgreSQL reforça as FKs, chaves primárias/compostas e índices únicos
  (inclusive parciais) declarados abaixo. Regras de nome, papel/status e
  limites são validadas no domínio/Application; só os `CHECK` explicitamente
  mapeados nas configurações de infraestrutura existem no banco.

## 2. Diagrama

```mermaid
erDiagram
  users ||--|| user_progress : has
  users ||--o{ activities : owns
  activities ||--o{ activity_evaluations : evaluated_by
  activities ||--o{ activity_completions : has
  users ||--o{ activity_completions : performs
  users ||--o{ xp_transactions : earns
  activity_completions ||--o| xp_transactions : generates
  groups ||--o{ group_members : has
  users ||--o{ group_members : joins
  groups ||--o{ group_invitations : issues
  users ||--o{ group_invitations : receives
  achievements ||--o{ user_achievements : unlocked_as
  users ||--o{ user_achievements : unlocks
```

## 3. Enums

| Enum | Valores |
|---|---|
| `ActivityCategory` | `None`, `Studies`, `Health`, `Work`, `Personal`, `Leisure`, `Other` |
| `RecurrenceType` | `None`, `Daily`, `Weekly`, `Monthly` |
| `ActivityStatus` | `Active`, `Archived` |
| `GroupRole` | `Leader`, `Member` |
| `InvitationStatus` | `Pending`, `Accepted`, `Declined`, `Cancelled` |
| `XpTransactionType` | `ActivityCompletion`, `AchievementReward` |

Rótulos PT-BR de categoria (para documentação/UI futura): Estudos, Saúde, Trabalho, Casa, Finanças, Pessoal, Social, Lazer, Outros.

> `Expired` **não** é um status persistido de convite: um convite `Pending` com `expires_at` no passado é tratado como expirado na leitura (sem job em segundo plano).

`DaysOfWeek` é persistido como **bitmask** (`smallint`): Segunda=1, Terça=2, Quarta=4, Quinta=8, Sexta=16, Sábado=32, Domingo=64. Na API é um array de nomes (`"Monday"`…).

## 4. Tabelas

### 4.1 `users`

| Coluna | Tipo | Regras |
|---|---|---|
| `id` | uuid | PK |
| `email` | varchar(254) | NOT NULL, **UNIQUE**, armazenado em minúsculas |
| `username` | varchar(30) | NOT NULL, **UNIQUE**, armazenado em minúsculas, `CHECK (username ~ '^[a-z0-9_.]{3,30}$')` |
| `display_name` | varchar(60) | NOT NULL |
| `password_hash` | varchar(200) | NOT NULL |
| `time_zone_id` | varchar(64) | NOT NULL, default `'America/Sao_Paulo'` (somente ID IANA reconhecido pelo runtime e validado na aplicação) |
| `created_at` | timestamptz | NOT NULL |
| `updated_at` | timestamptz | NOT NULL |

### 4.2 `user_progress` 🔒

Criada junto com o usuário (1:1).

| Coluna | Tipo | Regras |
|---|---|---|
| `user_id` | uuid | PK, FK → `users(id)` |
| `total_xp` | bigint | NOT NULL, default 0, `CHECK (total_xp >= 0)` |
| `level` | int | NOT NULL, default 1, `CHECK (level BETWEEN 1 AND 100)` |
| `current_streak` | int | NOT NULL, default 0, `CHECK (current_streak >= 0)` |
| `longest_streak` | int | NOT NULL, default 0, `CHECK (longest_streak >= current_streak)` |
| `last_active_date` | date | NULL — última data local com conclusão |
| `updated_at` | timestamptz | NOT NULL |

### 4.3 `activities` 🔒

| Coluna | Tipo | Regras |
|---|---|---|
| `id` | uuid | PK |
| `owner_user_id` | uuid | NULL, FK → `users(id)`; preenchido somente em atividade pessoal |
| `group_id` | uuid | NULL, FK → `groups(id)` com `ON DELETE RESTRICT`; preenchido somente em atividade de grupo |
| `created_by_user_id` | uuid | NOT NULL, FK → `users(id)` (auditoria; em atividade de grupo é o líder) |
| `title` | varchar(100) | NOT NULL, `CHECK (char_length(trim(title)) >= 3)` |
| `description` | varchar(1000) | NULL |
| `category` | varchar(20) | NOT NULL, CHECK em `ActivityCategory` |
| `weight` | smallint | NOT NULL, `CHECK (weight BETWEEN 1 AND 5)` — **valor aceito** |
| `difficulty` | smallint | NOT NULL, `CHECK (difficulty BETWEEN 1 AND 5)` — **valor aceito** |
| `estimated_duration_minutes` | int | NULL, `CHECK (estimated_duration_minutes BETWEEN 1 AND 1440)` |
| `xp_reward` | int | NOT NULL, `CHECK (xp_reward BETWEEN 1 AND 100)` |
| `recurrence_type` | varchar(10) | NOT NULL, CHECK em `RecurrenceType` |
| `recurrence_days_of_week` | smallint | NOT NULL, bitmask 0–127; `0` representa ausência de dias de recorrência |
| `recurrence_day_of_month` | smallint | NULL, `CHECK (… BETWEEN 1 AND 31)` |
| `recurrence_start_date` | date | NOT NULL |
| `recurrence_end_date` | date | NULL, `CHECK (recurrence_end_date >= recurrence_start_date)` |
| `status` | varchar(10) | NOT NULL, default `'Active'` |
| `created_at` | timestamptz | NOT NULL |
| `updated_at` | timestamptz | NOT NULL |
| `archived_at` | timestamptz | NULL (preenchido quando `status = 'Archived'`) |

**Escopo e constraints da Fase 7:**

`activities` suporta os dois escopos entregues. Atividades pessoais têm
`owner_user_id` e `group_id = NULL`; atividades de grupo têm `group_id` e
`owner_user_id = NULL`. Em ambos os casos, `created_by_user_id` identifica
quem criou o registro; para atividades de grupo, a aplicação exige que seja o
líder do grupo. A restrição de integridade impede que os dois donos sejam
preenchidos ou que ambos fiquem vazios:

```sql
CHECK ((owner_user_id IS NOT NULL) <> (group_id IS NOT NULL))
```

`group_id` referencia `groups(id)` com exclusão restrita, e o índice
`(group_id, status)` sustenta a consulta das atividades ativas do grupo.
Também permanecem as constraints de recorrência e de estado:

```sql
CHECK (
  (recurrence_type = 'Weekly'  AND recurrence_days_of_week BETWEEN 1 AND 127 AND recurrence_day_of_month IS NULL) OR
  (recurrence_type = 'Monthly' AND recurrence_day_of_month BETWEEN 1 AND 31 AND recurrence_days_of_week = 0) OR
  (recurrence_type IN ('None','Daily') AND recurrence_days_of_week = 0 AND recurrence_day_of_month IS NULL)
)

CHECK (recurrence_type <> 'None' OR recurrence_end_date IS NULL)

CHECK (
  (status = 'Archived' AND archived_at IS NOT NULL) OR
  (status <> 'Archived' AND archived_at IS NULL)
)
```

**Índices:** `(owner_user_id, status)` para atividades pessoais e
`(group_id, status)` para atividades de grupo. A migração vigente permite
`owner_user_id` nulo, adiciona a FK de `group_id` para `groups(id)` e mantém
ambas as relações com `ON DELETE RESTRICT`.

### 4.4 `activity_evaluations`

Histórico das avaliações. A mais recente (por `created_at`) é a vigente. Imutável após criada.

| Coluna | Tipo | Regras |
|---|---|---|
| `id` | uuid | PK |
| `activity_id` | uuid | NOT NULL, FK → `activities(id)` |
| `requested_weight` | smallint | NOT NULL, 1–5 |
| `requested_difficulty` | smallint | NOT NULL, 1–5 |
| `accepted_weight` | smallint | NOT NULL, 1–5 |
| `accepted_difficulty` | smallint | NOT NULL, 1–5 |
| `was_adjusted` | boolean | NOT NULL — `true` se aceito ≠ solicitado |
| `justification` | varchar(500) | NOT NULL |
| `confidence` | numeric(3,2) | NULL, `CHECK (confidence BETWEEN 0 AND 1)` |
| `provider` | varchar(30) | NOT NULL (`Anthropic`, `Fake`) |
| `model_id` | varchar(100) | NOT NULL |
| `criteria_version` | varchar(20) | NOT NULL (ex.: `v1`) — versão da rubrica/prompt |
| `input_hash` | char(64) | NOT NULL — SHA-256 dos insumos normalizados (ver `05_AVALIACAO_IA.md`) |
| `xp_reward_calculated` | int | NOT NULL — XP resultante na época |
| `created_at` | timestamptz | NOT NULL |

**Índice:** `(activity_id, created_at DESC)`.

### 4.5 `activity_completions`

| Coluna | Tipo | Regras |
|---|---|---|
| `id` | uuid | PK |
| `activity_id` | uuid | NOT NULL, FK → `activities(id)` |
| `user_id` | uuid | NOT NULL, FK → `users(id)` |
| `occurrence_date` | date | NOT NULL — data da ocorrência concluída (para atividade única, é a data inicial) |
| `completed_at` | timestamptz | NOT NULL (UTC) |
| `completed_on_local_date` | date | NOT NULL — data local do usuário no momento da conclusão |
| `xp_awarded` | int | NOT NULL, `CHECK (xp_awarded >= 0)` — pode ser 0 se o teto diário foi atingido |
| `duration_minutes_snapshot` | int | NULL — cópia de `estimated_duration_minutes` na época |
| `category_snapshot` | varchar(20) | NOT NULL — cópia da categoria na época |
| `created_at` | timestamptz | NOT NULL |

**Índice único (RN-05, RN-18, RN-21):**

```sql
UNIQUE (activity_id, user_id, occurrence_date)
```

**Outros índices:** `(user_id, completed_on_local_date)`, `(user_id, completed_at)`, `(activity_id, occurrence_date)`.

Os *snapshots* garantem que o histórico e as conquistas não mudem se a atividade for editada depois.

### 4.6 `xp_transactions`

Livro-razão de XP (append-only).

| Coluna | Tipo | Regras |
|---|---|---|
| `id` | uuid | PK |
| `user_id` | uuid | NOT NULL, FK → `users(id)` |
| `type` | varchar(20) | NOT NULL, CHECK em `XpTransactionType` |
| `amount` | int | NOT NULL, `CHECK (amount > 0)` |
| `source_completion_id` | uuid | NULL, FK → `activity_completions(id)` |
| `source_achievement_id` | uuid | NULL, FK → `achievements(id)` |
| `occurred_at` | timestamptz | NOT NULL |

```sql
CHECK (
  (type = 'ActivityCompletion' AND source_completion_id IS NOT NULL AND source_achievement_id IS NULL) OR
  (type = 'AchievementReward'  AND source_achievement_id IS NOT NULL AND source_completion_id IS NULL)
)
UNIQUE (source_completion_id) WHERE source_completion_id IS NOT NULL
UNIQUE (user_id, source_achievement_id) WHERE source_achievement_id IS NOT NULL
```

**Índice:** `(user_id, occurred_at DESC)`.

Conclusão com `xp_awarded = 0` **não** gera transação. Invariante (RN-36): `user_progress.total_xp = SUM(xp_transactions.amount)` por usuário.

Na migração da Fase 4, `source_completion_id` possui FK para
`activity_completions` e índice único parcial. `source_achievement_id` e seu
índice único parcial `(user_id, source_achievement_id)` já estão preparados,
mas não têm FK porque a tabela `achievements` ainda pertence a uma fase
posterior. O tipo `AchievementReward` também não é produzido nesta fase.

### 4.7 `groups`

| Coluna | Tipo | Regras |
|---|---|---|
| `id` | uuid | PK |
| `name` | varchar(60) | NOT NULL; comprimento e normalização validados no domínio |
| `description` | varchar(500) | NULL |
| `time_zone_id` | varchar(100) | NOT NULL — ID IANA ou Windows reconhecido pelo runtime, validado/conversível na aplicação |
| `created_at` | timestamptz | NOT NULL |
| `updated_at` | timestamptz | NOT NULL |
| `archived_at` | timestamptz | NULL — grupo arquivado fica inacessível |

### 4.8 `group_members`

| Coluna | Tipo | Regras |
|---|---|---|
| `group_id` | uuid | FK → `groups(id)` |
| `user_id` | uuid | FK → `users(id)` |
| `role` | varchar(10) | NOT NULL; papel validado no domínio |
| `joined_at` | timestamptz | NOT NULL |

**PK:** `(group_id, user_id)`.
**Índice único parcial (RN-13, D-18):** `UNIQUE (group_id) WHERE role = 'Leader'` — um líder por grupo.
**Índice:** `(user_id)`.

A remoção de integrante apaga a linha. XP já ganho permanece (as conclusões e transações não dependem da membresia). A migração final removeu o campo transitório `removed_at`; reentrada ocorre por novo convite.

### 4.9 `group_invitations`

| Coluna | Tipo | Regras |
|---|---|---|
| `id` | uuid | PK |
| `group_id` | uuid | NOT NULL, FK → `groups(id)` |
| `invited_user_id` | uuid | NOT NULL, FK → `users(id)` |
| `invited_by_user_id` | uuid | NOT NULL, FK → `users(id)` |
| `status` | varchar(10) | NOT NULL, default `'Pending'`; transições validadas no domínio |
| `created_at` | timestamptz | NOT NULL |
| `expires_at` | timestamptz | NOT NULL (`created_at` + `InvitationExpirationDays`) |
| `responded_at` | timestamptz | NULL |

**Índice único parcial:** `UNIQUE (group_id, invited_user_id) WHERE status = 'Pending'`.
**Índice:** `(invited_user_id, status)`.

### 4.10 `achievements` (catálogo, via seed)

| Coluna | Tipo | Regras |
|---|---|---|
| `id` | uuid | PK (GUIDs **fixos** no seed) |
| `code` | varchar(50) | NOT NULL, **UNIQUE** — chave estável usada pelo código |
| `name` | varchar(80) | NOT NULL |
| `description` | varchar(300) | NOT NULL |
| `xp_reward` | int | NOT NULL, `CHECK (xp_reward >= 0)` |

### 4.11 `user_achievements`

| Coluna | Tipo | Regras |
|---|---|---|
| `user_id` | uuid | FK → `users(id)` |
| `achievement_id` | uuid | FK → `achievements(id)` |
| `unlocked_at` | timestamptz | NOT NULL |

**PK:** `(user_id, achievement_id)` — garante RN-23 (uma vez por usuário).

## 5. Seed de conquistas

Inserido por migração (`HasData`) com GUIDs fixos e determinísticos.

| `code` | `name` | `description` | `xp_reward` |
|---|---|---|---|
| `FIRST_STEP` | Primeiro passo | Conclua sua primeira atividade. | 20 |
| `DEDICATED_7` | Dedicado | Conclua atividades em 7 dias consecutivos. | 70 |
| `STUDIOUS_10H` | Estudioso | Acumule 10 horas em atividades da categoria Estudos. | 100 |
| `SOCIAL_3` | Social | Participe de 3 grupos. | 50 |
| `CONSISTENT_30` | Consistente | Conclua 30 ocorrências de atividades. | 150 |

Critérios formais em `03_REGRAS_DE_DOMINIO.md`.

## 6. Consultas críticas (referência para os índices)

1. **Agenda do usuário:** atividades ativas pessoais (`owner_user_id`), cruzadas com conclusões do intervalo por `(activity_id, user_id, occurrence_date)`.
2. **Histórico de conclusões:** `activity_completions` por `user_id` ordenado por `completed_at DESC`, paginado.
3. **Grupos do usuário:** `group_members` por `user_id`, filtrando grupos não arquivados.
4. **Limites diários:** `SUM(xp_awarded)` por `(user_id, completed_on_local_date)` (usa o índice correspondente).

## 7. Migrações e integridade

- Migração inicial cria todas as tabelas, constraints, índices e o seed.
- Teste de integração obrigatório: tentar inserir duas conclusões com a mesma chave `(activity_id, user_id, occurrence_date)` deve falhar no banco; tentar inserir atividade com os dois donos (ou nenhum) deve falhar.
- Teste de invariante: após uma sequência de conclusões e conquistas, `total_xp` = soma das transações.

### Persistência da Fase 6

As migrações `20261203214400_AddGroupsAndInvitations` e
`20261203220732_RemoveGroupMemberSoftDeleteFinal` criam `groups`,
`group_members` e `group_invitations`, seus relacionamentos e índices. A
criação do grupo e do integrante líder ocorre na mesma unidade transacional.
Não há coluna de exclusão lógica em `group_members`; remoção e saída apagam a
associação. O vencimento de convite não é persistido como estado separado:
`Pending` com `expires_at` no passado é tratado como expirado na aplicação.
