# 03 — Regras de Domínio

> Complementa `Questify_Especificacao.md`. Define rubricas, fórmulas, algoritmos e fluxos. Estes valores são a **fonte única da verdade** para cálculos; testes unitários devem usar as tabelas de exemplo abaixo.

---

## 1. Escalas de peso e dificuldade (D-01)

Ambos são inteiros de **1 a 5**. A rubrica abaixo é usada pela IA (ver `05_AVALIACAO_IA.md`, `criteria_version = v1`) e serve de referência para o usuário.

**Peso = esforço total estimado** (tempo + carga de trabalho para realizar uma ocorrência).

| Peso | Significado | Referência |
|---|---|---|
| 1 | Muito leve | Poucos minutos, quase sem esforço (ex.: beber um copo de água, arrumar a cama) |
| 2 | Leve | ~10 a 30 minutos (ex.: ler 10 páginas, caminhada curta) |
| 3 | Moderado | ~30 a 60 minutos (ex.: estudar 1 hora, treino leve) |
| 4 | Pesado | ~1 a 2 horas ou esforço intenso (ex.: treino puxado, faxina completa) |
| 5 | Muito pesado | Mais de 2 horas ou esforço muito intenso (ex.: maratona de estudo, mudança) |

**Dificuldade = exigência/complexidade** da atividade, independentemente do tempo.

| Dificuldade | Significado | Referência |
|---|---|---|
| 1 | Trivial | Não exige preparo nem concentração |
| 2 | Fácil | Exige pouca atenção ou disciplina |
| 3 | Moderada | Exige concentração ou esforço consistente |
| 4 | Difícil | Exige habilidade, resistência ou forte disciplina |
| 5 | Muito difícil | Desafio elevado, alto desgaste físico ou mental |

A **importância pessoal** da atividade não entra na avaliação (é subjetiva).

## 2. Cálculo de XP (D-02)

### Fórmula

```text
XP = round( BaseXp × Peso × MultiplicadorDificuldade(Dificuldade) × FatorRecorrência(Regra) )
```

- `BaseXp` = 10 (`Gamification:BaseXp`).
- Aritmética em **`decimal`** (nunca `double`/`float`).
- Arredondamento: `Math.Round(valor, 0, MidpointRounding.AwayFromZero)`.

### Multiplicador de dificuldade

| Dificuldade | 1 | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|
| Multiplicador | 1,00 | 1,25 | 1,50 | 1,75 | 2,00 |

### Fator de recorrência

| Regra | Fator |
|---|---|
| Única (`None`) | 1,00 |
| Mensal (`Monthly`) | 1,00 |
| Semanal com 1 dia por semana | 0,90 |
| Semanal com 2 ou 3 dias por semana | 0,80 |
| Semanal com 4 a 6 dias por semana | 0,70 |
| Diária (`Daily`) ou semanal com 7 dias | 0,60 |

### Propriedades garantidas

- `6 ≤ XP ≤ 100` para qualquer entrada válida (teste de propriedade sobre todas as combinações).
- XP aumenta (não diminui) com o peso e com a dificuldade, mantidos os demais fatores.

### Exemplos (usar como casos de teste)

| # | Peso | Dif. | Recorrência | Cálculo | XP |
|---|---|---|---|---|---|
| 1 | 1 | 1 | Diária | 10×1×1,00×0,60 = 6,0 | **6** |
| 2 | 1 | 2 | Diária | 10×1×1,25×0,60 = 7,5 | **8** |
| 3 | 3 | 3 | Única | 10×3×1,50×1,00 = 45 | **45** |
| 4 | 3 | 2 | Semanal (2 dias) | 10×3×1,25×0,80 = 30 | **30** |
| 5 | 2 | 4 | Semanal (1 dia) | 10×2×1,75×0,90 = 31,5 | **32** |
| 6 | 4 | 3 | Diária | 10×4×1,50×0,60 = 36 | **36** |
| 7 | 5 | 5 | Única | 10×5×2,00×1,00 = 100 | **100** |
| 8 | 5 | 5 | Mensal | 10×5×2,00×1,00 = 100 | **100** |
| 9 | 2 | 1 | Semanal (5 dias) | 10×2×1,00×0,70 = 14 | **14** |
| 10 | 4 | 5 | Semanal (7 dias) | 10×4×2,00×0,60 = 48 | **48** |
| 11 | 3 | 4 | Mensal | 10×3×1,75×1,00 = 52,5 | **53** |

### Quando o XP é (re)calculado

- **Na criação** da atividade, após a avaliação da IA.
- **Na edição**, se houve nova avaliação (RN-35) ou se mudou somente a recorrência (recalcula sem IA).
- **Nunca** a cada conclusão (RN-10). O valor fica em `activities.xp_reward`.
- Cada conclusão copia o valor concedido para `activity_completions.xp_awarded`; edições posteriores não o alteram (RN-11).

### Teto diário (D-20, RN-29)

```text
usadoHoje  = SUM(xp_awarded) das conclusões do usuário com completed_on_local_date = hoje(local)
restante   = max(0, DailyXpCap − usadoHoje)
xpConcedido = min(xp_reward da atividade, restante)
```

- Se `xpConcedido = 0`: a conclusão é registrada (conta para histórico, streak e conquistas), não gera transação de XP, e a resposta indica `xpCappedByDailyLimit = true`.
- O teto não se aplica a bônus de conquistas.
- Na implementação da Fase 4, `DailyXpCap = 500`.

## 3. Níveis (D-03)

```text
XpAcumuladoParaNivel(N) = 50 × N × (N − 1)        // N de 1 a 100
Nivel(totalXp)          = maior N ∈ [1,100] tal que XpAcumuladoParaNivel(N) ≤ totalXp
```

| Nível | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|---|
| XP acumulado necessário | 0 | 100 | 300 | 600 | 1.000 | 1.500 | 2.100 | 2.800 | 3.600 | 4.500 |

Nível 100 exige 495.000 XP (nível máximo).

**Progresso até o próximo nível:**

```text
xpNoNivel        = totalXp − XpAcumuladoParaNivel(nivel)
xpParaProximo    = XpAcumuladoParaNivel(nivel+1) − XpAcumuladoParaNivel(nivel)   // null no nível 100
percentual       = xpNoNivel / xpParaProximo                                      // null no nível 100
```

**Implementação:** usar `long` e busca/iteração simples (ou fórmula fechada com verificação de fronteira) — evitar `double` no limite. Casos de teste de fronteira: `totalXp` = 0, 99, 100, 299, 300, 4.499, 4.500, 495.000, 1.000.000 (nível permanece 100).

XP nunca diminui e o nível nunca cai (RN-37). A subida de nível é detectada comparando o nível antes e depois de adicionar XP (`leveledUp`).

## 4. Recorrência (D-06, D-07, D-15)

### 4.1 Regra (`RecurrenceRule` — value object imutável)

| Campo | Regras |
|---|---|
| `Type` | `None`, `Daily`, `Weekly`, `Monthly` |
| `StartDate` | Data local de início (obrigatória). Na criação: ≥ hoje (data local do usuário); padrão = hoje |
| `EndDate` | Opcional; ≥ `StartDate`; **proibida** para `None` |
| `DaysOfWeek` | Obrigatório e não vazio apenas para `Weekly`; sem repetidos; proibido nos demais |
| `DayOfMonth` | Obrigatório (1–31) apenas para `Monthly`; proibido nos demais |

Violação de qualquer regra → `DomainException` (código `invalid_recurrence`).

### 4.2 Ocorrência = data de calendário

Não há horário: uma ocorrência é uma **data**. Ocorrências não são persistidas; são calculadas por `IRecurrenceStrategy.IsOccurrenceOn(rule, date)`:

| Tipo | A data D é ocorrência quando |
|---|---|
| `None` | `D == StartDate` |
| `Daily` | `StartDate ≤ D ≤ EndDate (se houver)` |
| `Weekly` | idem, e `D.DayOfWeek ∈ DaysOfWeek` |
| `Monthly` | idem, e `D.Day == min(DayOfMonth, DiasNoMês(D))` — ex.: dia 31 em fevereiro vira dia 28/29; dia 30 em fevereiro, idem |

Uma `IRecurrenceStrategy` também expõe `GetOccurrences(rule, from, to)` (intervalo máximo de 62 dias) e `XpFactor(rule)`.

### 4.3 Janela de conclusão (RN-26)

Seja `hoje` = data local do **usuário que conclui** (RN-22).

| Tipo | Pode concluir quando | `occurrence_date` gravada |
|---|---|---|
| Recorrente (`Daily`/`Weekly`/`Monthly`) | `hoje` é ocorrência **e** `occurrenceDate == hoje` | `hoje` |
| Única (`None`) | `hoje ≥ StartDate` e ainda não concluída | `StartDate` |

- Concluir ocorrência de outro dia (passado ou futuro) → `DomainException` `occurrence_not_available`.
- Atividade arquivada → `activity_archived`; na API de conclusão, o conflito é
  exposto como HTTP 409.
- Atividade ausente ou não pertencente ao usuário → HTTP 404 com
  `code = not_found`.
- Segunda tentativa para a mesma chave → `ConflictException` `occurrence_already_completed` (HTTP 409), garantida pelo índice único (também sob concorrência).

### 4.4 Agenda (pendentes e próximas ocorrências)

Para cada data D do intervalo e cada atividade **ativa** visível ao usuário
(pessoal do usuário ou de grupo ativo do qual ele é integrante) com ocorrência
em D:

| Status | Condição |
|---|---|
| `Completed` | existe conclusão `(activity, user, D)` |
| `Pending` | `D == hoje`, sem conclusão (para `None`: `StartDate ≤ hoje` e sem conclusão — aparece em `hoje` e permanece até concluir/arquivar) |
| `Upcoming` | `D > hoje` |
| `Missed` | `D < hoje`, recorrente, sem conclusão (apenas informativo, sem penalidade — RN-27) |

Intervalo padrão da agenda: hoje..hoje+6; máximo 31 dias. Atividades únicas
pendentes e atrasadas aparecem **sempre em `hoje`** com status `Pending`, após
a correção de agenda da Task 7.

### 4.5 Alterar a recorrência (RN-28)

- Se a nova regra for **igual** à atual (tipo, dias, dia do mês, data final), nada muda.
- Se diferir: a nova regra passa a valer com `StartDate = max(StartDate informada, amanhã (data local do editor))`. Datas anteriores deixam de ser ocorrências na agenda, mas **conclusões passadas permanecem** (RN-12).
- O XP é recalculado com o novo fator de recorrência, mantendo peso/dificuldade aceitos (sem IA — RN-35).
- Em atividade de grupo, "amanhã" é calculado no fuso do **grupo**; "hoje" na conclusão continua sendo o do integrante (RN-22).

## 5. Streak (D-13)

Estado em `user_progress`: `current_streak`, `longest_streak`, `last_active_date`.

**Ao registrar conclusão com `completed_on_local_date = d`:**

```text
if last_active_date != null and d < last_active_date:  return          // ignora (ex.: mudança de fuso)
if last_active_date == d:                               // já contou hoje
    return
if last_active_date == d − 1 dia:  current_streak += 1
else:                               current_streak = 1
longest_streak   = max(longest_streak, current_streak)
last_active_date = d
```

**Na leitura**, o streak efetivo é calculado com a data local atual do usuário:

```text
if last_active_date == null or last_active_date < hoje − 1:  streakEfetivo = 0
else:                                                        streakEfetivo = current_streak
```

Qualquer conclusão (inclusive com `xp_awarded = 0`) conta para o streak. O dia é sempre a data local do usuário no momento da conclusão.

## 6. Ranking de grupo (futuro)

Ranking não faz parte da primeira entrega. A Fase 8 permanece futura; a
existência de atividades de grupo na Fase 7 não cria pontuação, consulta ou
endpoint de ranking.

### Períodos

Calculados no fuso do **grupo** (`groups.time_zone_id`):

| `period` | Intervalo `[início, fim)` |
|---|---|
| `week` | segunda-feira 00:00 até a segunda seguinte 00:00 (semana corrente) |
| `month` | dia 1 do mês corrente 00:00 até dia 1 do mês seguinte 00:00 |
| `all` | desde sempre (limitado pelo `joined_at` de cada integrante) |

O resultado informa `periodStart` e `periodEnd` (UTC) para transparência.

### Pontuação

Para cada integrante atual do grupo, considerando conclusões com `completed_at` no intervalo **e** `completed_at ≥ joined_at` do integrante:

- `xp` = soma de `xp_awarded` (apenas conclusões; **sem** bônus de conquistas).
- `completions` = quantidade de conclusões.
- `currentStreak` = streak efetivo do integrante (informativo, não pontua).
- Contam conclusões de atividades pessoais **e** de grupo (qualquer grupo), pois o ranking mede o desempenho geral do integrante; o ranking expõe só agregados — nunca títulos de atividades pessoais (RN-31).

### Ordenação e desempate

1. `xp` decrescente.
2. `completions` decrescente.
3. Momento da última conclusão do período **crescente** (quem atingiu a pontuação primeiro); integrantes sem conclusão têm valor nulo.
4. `displayName` em ordem alfabética (apenas para ordenar a exibição).

`position` segue a regra de "ranking de competição": integrantes com `xp`, `completions` e momento da última conclusão **idênticos** (inclusive quem não pontuou) compartilham a mesma posição (1, 2, 2, 4…).

## 7. Conquistas (futuro)

Conquistas não fazem parte da implementação da Fase 6 e permanecem reservadas
para uma fase futura.

Catálogo fixo (seed em `02_MODELO_DE_DADOS.md`). Cada conquista é uma
implementação de `IAchievementCriterion` com os eventos que a disparam. A
verificação dentro da mesma transação pertence à Fase 5; a Fase 4 apenas
publica `ActivityCompleted` depois do commit e não executa handlers de
conquistas.

| `code` | Evento que dispara | Critério | Bônus |
|---|---|---|---|
| `FIRST_STEP` | `ActivityCompleted` | Total de conclusões do usuário ≥ 1 | 20 XP |
| `DEDICATED_7` | `ActivityCompleted` | `current_streak ≥ 7` (após atualizar o streak) | 70 XP |
| `STUDIOUS_10H` | `ActivityCompleted` | Soma de `duration_minutes_snapshot` das conclusões com `category_snapshot = 'Studies'` ≥ 600 (conclusões sem duração somam 0) | 100 XP |
| `SOCIAL_3` | `GroupMemberJoined` | Usuário é integrante de ≥ 3 grupos não arquivados (líder conta; ao criar o grupo, o líder dispara o evento) | 50 XP |
| `CONSISTENT_30` | `ActivityCompleted` | Total de conclusões do usuário ≥ 30 | 150 XP |

Ao desbloquear: insere `user_achievements`, insere `xp_transactions` (`AchievementReward`) e soma o bônus ao `user_progress` (pode subir de nível). Bônus **não** conta no ranking (RN-30) nem sofre teto diário. Conquistas **não** disparam outras conquistas no MVP (os critérios não dependem de XP/nível).

## 8. Fluxos principais

### 8.1 Criar atividade (pessoal ou de grupo)

1. Autenticar; para atividade de grupo, verificar que o usuário é o **líder** (senão 403; não integrante → 404).
2. Validar entrada (FluentValidation) e a `RecurrenceRule`.
3. Verificar limites (`MaxActiveActivitiesPerUser` / `PerGroup`) → `activity_limit_reached` (422).
4. Chamar `IActivityEvaluator` **fora da transação de banco** (RN-34: se falhar, parar com 503; nada é persistido).
5. Validar a resposta da IA; construir `Weight`/`Difficulty` aceitos.
6. Calcular XP (seção 2).
7. Em **uma transação**: inserir `activities` + `activity_evaluations`.
8. Responder 201 com a atividade e o objeto `evaluation` (valores pedidos × aceitos, `wasAdjusted`, justificativa).

### 8.2 Editar atividade

1. Autorizar (dono da atividade pessoal, ou líder para atividade de grupo). Atividade arquivada não pode ser editada (`activity_archived`).
2. Calcular `input_hash` dos insumos novos e comparar com o da avaliação vigente.
3. Se mudou **título, descrição, categoria, duração, peso desejado ou dificuldade desejada** (hash diferente): nova avaliação pela IA (mesmo fluxo de 8.1, passos 4–7, gravando nova linha em `activity_evaluations`).
4. Senão, se mudou **só a recorrência**: recalcular XP deterministicamente (sem IA, sem nova linha de avaliação).
5. Demais casos (nada relevante): apenas persistir.
6. Conclusões existentes nunca são alteradas.

### 8.3 Concluir ocorrência

1. Carregar a atividade (visível ao usuário: dono, ou integrante do grupo dono) → senão 404.
2. Verificar `Active` (`activity_archived`).
3. Obter `hoje` local do usuário via `TimeProvider` + `users.time_zone_id`.
4. Resolver e validar a ocorrência (seção 4.3).
5. Calcular `xpConcedido` com teto diário (seção 2).
6. **Uma única transação:**
   1. Inserir `activity_completions` (índice único → 409 em duplicidade).
   2. Se `xpConcedido > 0`: inserir `xp_transactions`.
   3. Atualizar `user_progress`: somar XP, recalcular nível, atualizar streak (seção 5).
7. Confirmar a transação e somente então publicar `ActivityCompleted` no
   dispatcher síncrono em processo.
8. Em conflito de concorrência, repetir a unidade transacional até 3 vezes.
   A violação do índice único de ocorrência retorna
   `occurrence_already_completed` e não é repetida como conflito otimista.
9. Falha de publicação acontece depois do commit e não desfaz a conclusão já
   persistida. Não há outbox, fila ou handler externo nesta fase.
10. Responder 201 com XP concedido, progresso atualizado (`level`,
    `leveledUp`, streak). `newAchievements` não existe nesta fase.

### 8.4 Convites e participação

1. Líder envia convite por `usernameOrEmail` (usuário precisa existir) → cria `Pending` com validade de 7 dias.
2. Rejeitar se: o alvo já é integrante (`already_member`), já existe convite pendente (`invitation_already_pending`), grupo cheio (`group_full`), grupo arquivado.
3. Convidado aceita: convite deve estar `Pending` e não expirado; verificar `MaxGroupsPerUser` (`group_limit_reached`) e `MaxMembersPerGroup`; criar `group_members` (`Member`) e publicar `GroupMemberJoined` somente após o commit.
4. Recusar: status `Declined`. Líder pode cancelar: `Cancelled`.
5. Convite expirado: aceitar/recusar retorna `invitation_expired` (422).

### 8.5 Remoção e saída

- Líder remove outro integrante → apaga a linha de `group_members`; XP e conclusões do removido permanecem.
- Integrante comum pode sair (`leave`). O **líder não pode sair** (`leader_cannot_leave`, 422) — pode arquivar o grupo.
- Arquivar grupo: define `archived_at`; o grupo some das listagens e responde 404.

Atividades de grupo são próprias da Fase 7: ficam armazenadas uma única vez,
com `GroupId` preenchido, `OwnerUserId = null` e `CreatedByUserId` igual ao
líder que as criou. Atividades pessoais usam `GroupId = null` e
`OwnerUserId` igual ao usuário; exatamente um dos dois escopos deve existir.
O evento `GroupMemberJoined` continua sem handler de recompensa nesta fase.

### 8.6 Implementação entregue na Fase 4

- `ActivityCompletion` e `XpTransaction` são persistidos na mesma unidade
  transacional que atualiza `UserProgress`.
- `completed_on_local_date` é calculada com `TimeProvider.GetUtcNow()` e o
  `time_zone_id` do usuário; o mesmo instante UTC é usado em conclusão,
  transação, progresso e evento.
- A atividade única usa `StartDate` como `occurrence_date` e pode ser
  concluída a partir dessa data; recorrentes exigem que hoje seja uma
  ocorrência.
- Conclusões com XP zero permanecem no histórico e atualizam streak, mas não
  criam linha em `xp_transactions`.
- Histórico de conclusões filtra por `completed_on_local_date`. Histórico de
  XP filtra por limites do dia-calendário UTC de `occurred_at`, pois não há
  snapshot de data local na transação.
- A agenda e as ocorrências são projeções calculadas sob demanda; nenhuma
  ocorrência é persistida. A agenda inclui atividades pessoais e atividades de
  grupos ativos visíveis ao usuário, identificando `scope` (`Personal` ou
  `Group`) e `groupId` quando aplicável.

### 8.7 Regras entregues na Fase 7

- Criar, editar e arquivar atividade de grupo exige liderança ativa; integrante
  comum recebe `403 forbidden` e usuário não integrante recebe `404 not_found`.
- Listar atividade ou conclusões exige associação ativa ao grupo. Grupo ou
  atividade arquivados, associação removida e combinação de grupo/atividade
  incompatível resultam em `404 not_found`.
- A conclusão usa a rota genérica e é independente por
  `(activity_id, user_id, occurrence_date)`: cada integrante recebe seu próprio
  XP, nível, teto diário, streak e histórico. A entrada tardia não cria
  conclusões nem XP retroativos; ela permite apenas atividades ainda ativas.
- “Hoje” e a ocorrência da conclusão usam o fuso do integrante. A nova data
  mínima ao alterar recorrência (“amanhã”) usa o fuso do grupo. Timestamps são
  persistidos em UTC; a agenda resolve datas e status no fuso do usuário
  autenticado.
- As respostas de conclusão seguem `201`; duplicidade retorna `409
  occurrence_already_completed`, atividade arquivada retorna `409
  activity_archived` e ocorrência inválida retorna `422
  occurrence_not_available`. Criação/edição usam `422
  activity_limit_reached` no limite e `503 ai_evaluation_unavailable` quando a
  avaliação falha; edição arquivada retorna `422 activity_archived`.

## 9. Validações de entrada (resumo)

| Campo | Regra |
|---|---|
| `email` | formato válido, ≤ 254, único (comparação case-insensitive) |
| `username` | `^[a-z0-9_.]{3,30}$` (normalizado para minúsculas), único |
| `password` | 8 a 128 caracteres |
| `displayName` | 2 a 60 caracteres (após *trim*) |
| `timeZoneId` | apenas ID IANA reconhecido pelo runtime (`TimeZoneIdValidator.IsValid`) |
| `title` | 3 a 100 caracteres (após *trim*) |
| `description` | até 1000 caracteres |
| `category` | valor do enum |
| `weight`, `difficulty` | inteiros 1–5 |
| `estimatedDurationMinutes` | opcional, 1–1440 |
| `recurrence` | conforme seção 4.1 |
| `group.name` | 3 a 60 caracteres; `description` até 500 |

## 10. Matriz de autorização

Legenda: ✔ permitido · ✘ negado (403) · 404 = recurso tratado como inexistente.

| Ação | Dono (atividade pessoal) | Outro usuário | Líder do grupo | Integrante | Não integrante |
|---|---|---|---|---|---|
| Ver/editar/arquivar/concluir atividade **pessoal** | ✔ | 404 | — | — | — |
| Criar atividade de grupo | — | — | ✔ | ✘ | 404 |
| Editar/arquivar atividade de grupo | — | — | ✔ | ✘ | 404 |
| Ver/concluir atividade de grupo | — | — | ✔ | ✔ | 404 |
| Ver conclusões por integrante de atividade de grupo | — | — | ✔ | ✔ | 404 |
| Ver grupo, integrantes, ranking | — | — | ✔ | ✔ | 404 |
| Editar/arquivar grupo | — | — | ✔ | ✘ | 404 |
| Convidar / listar / cancelar convites do grupo | — | — | ✔ | ✘ | 404 |
| Remover integrante | — | — | ✔ (exceto a si mesmo) | ✘ | 404 |
| Sair do grupo | — | — | ✘ (`leader_cannot_leave`) | ✔ | 404 |
| Aceitar/recusar convite | — | 404 (se não é o convidado) | — | — | — |

## 11. Testes obrigatórios das regras

| Regra | Teste mínimo |
|---|---|
| RN-04/05/10 | XP vem do backend; duplicidade impedida; XP não recalcula na conclusão |
| RN-24 | Violação do dono único falha no domínio e no banco |
| RN-26/27/28 | Janela de conclusão; edição de recorrência vale de amanhã; conclusões preservadas |
| RN-29 | Teto diário: conclusão registrada com 0 XP |
| RN-30/31 | Ranking sem bônus de conquista; sem vazar atividades pessoais |
| RN-34/35 | IA indisponível não cria; edição só de recorrência não chama IA; mesmo hash não reavalia |
| RN-36/37 | Invariante `total_xp = SUM(transações)`; nível não cai |
| Bordas de tempo | Virada de dia, fusos distintos, horário de verão, 29/02, dia 31 em meses curtos, semana iniciando na segunda |
