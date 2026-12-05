# 06 — Plano de Implementação

> Complementa `Questify_Especificacao.md`. Define a ordem de construção, entregas e critérios de aceite por fase.
> **Regra:** só avance para a fase seguinte quando **todos** os critérios de aceite da fase atual estiverem cumpridos e os testes passando.

---

## Visão geral

| Fase | Tema | Depende de | RN cobertas |
|---|---|---|---|
| 0 | Fundação do projeto | — | — |
| 1 | Usuários e autenticação | 0 | — |
| 2 | Núcleo de domínio (XP, níveis, recorrência, streak) | 0 | RN-04, RN-10, RN-21, RN-25, RN-26, RN-28, RN-36, RN-37 |
| 3 | Atividades pessoais + avaliação por IA | 1, 2 | RN-01, RN-06 a RN-09, RN-11, RN-12, RN-24, RN-33 a RN-35 |
| 4 | Conclusões, XP, nível, streak, histórico e agenda | 3 | RN-02, RN-03, RN-05, RN-10, RN-22, RN-26, RN-27, RN-29, RN-36, RN-37 |
| 5 | Conquistas | 4 | RN-23 |
| 6 | Grupos, integrantes e convites | 1 | RN-13, RN-20, RN-32 |
| 7 | Atividades de grupo | 3, 4, 6 | RN-14 a RN-18 |
| 8 | Ranking | 4, 6 | RN-19, RN-30, RN-31 |
| 9 | Endurecimento e entrega | todas | todas |

As fases 2 e 6 não dependem de IA nem de atividades e podem ser feitas em paralelo com outras, mas a ordem numérica é a recomendada para um único executor.

## Escopo da primeira entrega

A primeira entrega será reduzida às fases já concluídas e às fases sociais
necessárias para a entrega inicial:

- **Incluídas:** Fases 0, 1, 2, 3, 4, 6, 7 e 9.
- **Adiada:** Fase 5 (Conquistas).
- **Adiada:** Fase 8 (Ranking).

As Fases 5 e 8 permanecem especificadas neste documento para implementação
futura, mas não bloqueiam a conclusão da primeira entrega. A Fase 9 deve
validar somente as regras, endpoints e critérios pertencentes ao escopo
incluído.

---

## Fase 0 — Fundação

**Objetivo:** esqueleto compilável, executável em Docker, com padrões transversais prontos.

**Entregas**

- Solução e projetos conforme `01_ARQUITETURA.md` (incluindo `global.json`, `Directory.Build.props`, referências corretas entre projetos).
- `Dockerfile` e `docker-compose.yml` (PostgreSQL + API), `.env.example`, `.gitignore`.
- `Program.cs` com: Swagger (fora de produção), `GET /health`, autenticação JWT configurada (sem endpoints ainda), rate limiter, CORS, middleware global de exceções → `ProblemDetails` com `code` e `traceId`, `TimeProvider` registrado.
- `QuestifyDbContext` vazio + `IUnitOfWork` + migração inicial (pode estar vazia).
- Hierarquia de exceções (`Domain`/`Application`) e mapeamento para HTTP.
- Projetos de teste com um teste de exemplo cada; teste de arquitetura (regra de dependência).
- Verificação de qualidade de código (`01_ARQUITETURA.md`, seção 10.1): `.editorconfig`, `CodeMetricsConfig.txt`, `SonarLint.xml`, pacote `SonarAnalyzer.CSharp` nos projetos de `src/` e teste de arquitetura de qualidade (≤ 5 dependências no construtor, ≤ 3 parâmetros por método).
- `README.md` com instruções de execução.

**Critérios de aceite**

- [ ] `dotnet build` sem warnings (warnings são erros).
- [ ] `dotnet test` passa (unitários sem Docker).
- [ ] `docker compose up` sobe `db` e `api`; `GET /health` retorna 200.
- [ ] Uma exceção de teste lançada em um endpoint temporário retorna `ProblemDetails` com `code` e `traceId`.
- [ ] Teste de arquitetura falha se Domain referenciar EF Core/ASP.NET.
- [ ] Um código de amostra **temporário** violando cada limite (método com 31 linhas, 4 parâmetros, complexidade 10, `if` aninhado, construtor com 6 dependências, classe com mais de 300 linhas) faz o build ou o teste de arquitetura **falhar**; o mesmo código no limite (30 linhas, 3 parâmetros, complexidade 9, 1 nível, 5 dependências, 300 linhas) **passa**. Remover as amostras ao final.

---

## Fase 1 — Usuários e autenticação

**Objetivo:** cadastro, login e perfil.

**Entregas**

- Entidades `User` e `UserProgress` (criada junto com o usuário), repositórios, configurações EF, migração.
- `PasswordHasher` (PBKDF2, formato versionado) e `JwtTokenService`.
- Endpoints: `POST /auth/register`, `POST /auth/login`, `GET /users/me`, `PUT /users/me`, `GET /users/me/progress` (zerado).
- Validadores FluentValidation (regras na seção 9 de `03`).
- Rate limit `auth`.
- Interface `ICurrentUser` implementada na API.

**Critérios de aceite**

- [ ] Registro cria usuário e `user_progress` (nível 1, 0 XP) na mesma transação.
- [ ] E-mail/username duplicados (case-insensitive) → 409 com `code` correto.
- [ ] Login com credenciais erradas → 401 com mensagem genérica; senha **nunca** em logs ou respostas.
- [ ] Endpoint protegido sem token → 401; token expirado → 401.
- [ ] `timeZoneId` inválido → 400.
- [ ] Testes unitários do hasher (hash diferente para mesma senha; verificação correta e incorreta) e de integração do fluxo registro → login → `GET /users/me`.

---

## Fase 2 — Núcleo de domínio

**Objetivo:** regras puras, 100% testáveis sem banco ou HTTP.

**Entregas** (todas em `Questify.Domain`, sem I/O)

- Value objects: `RecurrenceRule` (com `Create` validando invariantes), `Weight`, `Difficulty` (1–5).
- `IRecurrenceStrategy` + 4 implementações (`IsOccurrenceOn`, `GetOccurrences`, `XpFactor`).
- `XpCalculator` (decimal, arredondamento `AwayFromZero`) e `LevelCalculator`.
- `UserProgress` com `AddXp` (nível, `leveledUp`) e `RegisterActivityDay` (streak) + cálculo de streak efetivo na leitura.
- Utilitário de "data local" (`TimeProvider` + `TimeZoneInfo` → `DateOnly`).

**Critérios de aceite**

- [ ] Os 11 exemplos da tabela de XP (`03`, seção 2) passam como testes parametrizados.
- [ ] Teste de propriedade: para todas as combinações válidas, `6 ≤ XP ≤ 100` e monotonicidade em peso/dificuldade.
- [ ] Níveis: todos os casos de fronteira listados em `03`, seção 3, passam; nível máximo 100.
- [ ] Recorrência: testes para diária, semanal (cada dia, múltiplos dias), mensal (dia 31 em meses de 28/29/30/31 dias, 29/02 em ano bissexto), data final, atividade única; `RecurrenceRule.Create` rejeita todas as combinações inválidas.
- [ ] Streak: sequência contínua, quebra, mesmo dia repetido, data anterior à última (ignorada), leitura com `last_active_date` antigo → 0.
- [ ] Data local: virada de dia em fusos distintos (ex.: `America/Sao_Paulo`, `Asia/Tokyo`, `Pacific/Auckland`) e horário de verão (ex.: `America/New_York`).

---

## Fase 3 — Atividades pessoais e avaliação por IA

**Objetivo:** criar/editar/arquivar atividades pessoais com XP validado.

**Entregas**

- Entidades `Activity` (dono polimórfico: usuário **ou** grupo; nesta fase só usuário) e `ActivityEvaluation`; migração com todas as constraints de `02`.
- `IActivityEvaluator` + `FakeActivityEvaluator` + `AnthropicActivityEvaluator` (conforme `05_AVALIACAO_IA.md`) e configuração `Ai:*`.
- Casos de uso: criar, editar (com lógica de hash/reavaliação — `03`, seção 8.2), arquivar, obter, listar, histórico de avaliações.
- Endpoints de `/activities` (exceto `completions`, `occurrences` — que ficam para a Fase 4; `occurrences` pode ser entregue aqui se preferir).
- Rate limit `ai-evaluation`; limite `MaxActiveActivitiesPerUser`.

**Critérios de aceite**

- [ ] Criar atividade devolve `evaluation` (pedido × aceito, `wasAdjusted`, justificativa) e `xpReward` conforme a fórmula.
- [ ] Nenhum campo de XP é aceito no request (campos extras ignorados/rejeitados; XP sempre do backend).
- [ ] Título com `[[falha]]` → 503, e **nenhuma** linha em `activities`/`activity_evaluations`.
- [ ] Título com `[[ajustar]]` → `wasAdjusted = true`; XP coerente com valores aceitos.
- [ ] Editar só a recorrência → XP recalculado, avaliador **não** chamado; editar sem mudar insumos (mesmo hash) → avaliador **não** chamado; editar título → nova linha em `activity_evaluations`.
- [ ] Mudança de recorrência aplica `StartDate = max(informada, amanhã)` (RN-28).
- [ ] Atividade arquivada não pode ser editada (422); outro usuário recebe 404 em todas as rotas.
- [ ] Constraints do banco: dono duplo/ausente rejeitado; recorrência inconsistente rejeitada.
- [ ] Testes de contrato do `AnthropicActivityEvaluator` (lista em `05`, seção 13) passando, sem acesso à rede.
- [ ] Limite de atividades ativas (422 `activity_limit_reached`) e rate limit (429) funcionando.

---

## Fase 4 — Conclusões, XP, nível, streak, histórico e agenda

**Objetivo:** o ciclo completo de gamificação individual.

**Status:** concluída no commit `f93bf79` (Tasks 1–7); a documentação e a
validação final são fechadas pela Task 8.

**Entregas**

- Entidades `ActivityCompletion` e `XpTransaction`; migração.
- Caso de uso `CompleteOccurrence` (fluxo 8.3 de `03`): resolução de ocorrência, teto diário, transação única, revalidação pessimista da atividade com `FOR UPDATE` e retentativa limitada em conflitos transacionais.
- Para respeitar os limites de `01_ARQUITETURA.md`, seção 10.1 (≤ 5 dependências, método ≤ 30 linhas), o caso de uso é um **sumário** que delega a colaboradores coesos, por exemplo: acesso à atividade visível e ativa, resolução da ocorrência (usando um relógio local do usuário), registro da conclusão (conclusão + XP + progresso + eventos) e retentativa por concorrência.
- Eventos de domínio e dispatcher em processo (sem handlers de conquista ainda; só a infraestrutura).
- Endpoints: `POST /activities/{id}/completions`, `GET /activities/{id}/occurrences`, `GET /users/me/progress` (real), `GET /users/me/xp-transactions`, `GET /users/me/completions`, `GET /users/me/agenda`.
- Queries de leitura (`IAgendaQueries`, `ICompletionHistoryQueries`).

**Critérios de aceite**

- [x] Concluir ocorrência de hoje concede `xp_reward`, atualiza `total_xp`, nível, streak e grava transação.
- [x] Segunda conclusão da mesma ocorrência → 409 `occurrence_already_completed`; **20 requisições concorrentes** idênticas resultam em exatamente 1 conclusão e XP concedido uma vez.
- [x] Recorrente: concluir data passada/futura → 422 `occurrence_not_available`; dia sem ocorrência → 422.
- [x] Única: pode concluir a qualquer momento a partir de `StartDate`; só uma vez.
- [x] Atividade arquivada → 409 `activity_archived`; atividade de outro usuário ou ausente → 404 `not_found`.
- [x] Teto diário: ao atingir `DailyXpCap`, a conclusão é registrada com 0 XP, sem transação, `xpCappedByDailyLimit = true`; streak ainda conta.
- [x] "Hoje" usa o fuso do usuário (teste com `FakeTimeProvider` cruzando a virada de dia).
- [x] Invariante: após sequência variada de conclusões, `total_xp = SUM(xp_transactions.amount)` (cobertura unitária da unidade transacional e teste HTTP/integrado `Complete_ProgressEndpointTotalXpMatchesLedgerAfterSequence`).
- [x] Editar a atividade depois não altera `xp_awarded` de conclusões anteriores.
- [x] Agenda e `occurrences` mostram `Pending`/`Completed`/`Upcoming`/`Missed` corretamente; únicas atrasadas aparecem hoje como `Pending` após a correção da Task 7.
- [x] Histórico paginado e filtrável por data local e atividade.

**Evidências:** `CompleteOccurrenceUseCaseTests`, `ActivityCompletionTests`,
`HistoryUseCaseTests`, `HistoryAndAgendaTests`, `AgendaTests`,
`OccurrenceResolverTests` e `EventDispatcherTests`.

---

## Fase 5 — Conquistas

**Objetivo:** conquistas fixas verificadas por eventos.

**Status:** adiada para uma implementação futura; não faz parte da primeira
entrega. A infraestrutura de eventos permanece preparada para essa evolução.

**Entregas**

- Entidades `Achievement`, `UserAchievement`; seed das 5 conquistas (GUIDs fixos).
- `IAchievementCriterion` + 5 implementações; handlers de `ActivityCompleted` (e `GroupMemberJoined`, já preparado para a Fase 6).
- Concessão de bônus (transação `AchievementReward`, atualização de progresso, possível subida de nível).
- Endpoints: `GET /achievements`, `GET /users/me/achievements`; `newAchievements` na resposta de conclusão.

**Critérios de aceite**

- [ ] `FIRST_STEP` na primeira conclusão; `CONSISTENT_30` na 30ª; `DEDICATED_7` ao atingir streak 7; `STUDIOUS_10H` ao somar 600 min em `Studies` (conclusões sem duração somam 0).
- [ ] Conquista concedida uma única vez (PK composta; teste concorrente).
- [ ] Bônus aparece no livro-razão e em `total_xp`; invariante `total_xp = SUM(transações)` mantida.
- [ ] Bônus de conquista **não** sofre o teto diário.
- [ ] Adicionar uma conquista nova exige apenas nova classe de critério + seed (sem alterar o caso de uso de conclusão) — demonstrado por um teste/exemplo.

---

## Fase 6 — Grupos, integrantes e convites

**Objetivo:** estrutura social do grupo.

**Status:** funcionalmente concluída na Task 9, com validação unitária, de
integração e da API aprovada. A validação da solution completa permanece
bloqueada neste ambiente porque o SDK/MSBuild disponível não suporta o formato
`.slnx`; portanto, a solution completa não foi declarada como validada.
Fases 5 e 8 permanecem adiadas.

**Entregas**

- Entidades `Group`, `GroupMember`, `GroupInvitation`; migração.
- Casos de uso: criar, obter, listar, atualizar, arquivar, listar integrantes, remover, sair, convidar, listar/cancelar convites, aceitar, recusar, listar convites recebidos.
- Evento `GroupMemberJoined` (também disparado para o líder na criação), publicado após o commit e sem handler de recompensa nesta fase.
- Limites `MaxMembersPerGroup`, `MaxGroupsPerUser`, expiração de 7 dias (calculada na leitura).

**Critérios de aceite**

- [x] Criar grupo torna o criador **líder e integrante**; índice único garante um líder por grupo.
- [x] Matriz de autorização de `03`, seção 10, coberta por testes de integração (líder/integrante/não integrante/outro usuário).
- [x] Convidar: alvo inexistente → 404; já integrante → 409; convite pendente duplicado → 409; grupo cheio → 422.
- [x] Aceitar: convite expirado → 422 `invitation_expired`; já respondido → 422 `invitation_not_pending`; só o convidado pode aceitar/recusar (outros recebem 404).
- [x] Líder não pode sair (422 `leader_cannot_leave`) nem ser removido (422 `cannot_remove_leader`); integrante sai normalmente.
- [x] Remover integrante não altera XP/conclusões dele.
- [x] Grupo arquivado responde 404 e some das listagens.
- [x] `GroupMemberJoined` é publicado somente após o commit; não há handler de conquistas nesta fase.

---

## Fase 7 — Atividades de grupo

**Status:** funcionalmente concluída na primeira entrega, conforme
`Docs/FASE_7_DESIGN.md` e a implementação entregue nas Tasks 1–6. A
validação final e o fechamento do ledger permanecem fora desta atualização
documental. Fases 5 e 8 continuam futuras.

**Objetivo:** atividades do líder concluídas individualmente.

**Entregas**

- Reuso de `Activity` com `group_id`; casos de uso criar/editar/arquivar/listar de atividade de grupo (mesmo fluxo de IA e XP).
- Autorização: criar/editar/arquivar só o líder; ver/concluir qualquer integrante.
- `GET /groups/{groupId}/activities/{activityId}/completions`.
- Agenda passa a incluir atividades de grupo (`scope = Group`).
- `POST /activities/{id}/completions` passa a aceitar atividade de grupo para integrantes.
- Limite `MaxActiveActivitiesPerGroup`.

**Critérios de aceite**

- [x] Integrante comum criando atividade de grupo → 403; não integrante → 404 (`GroupActivityTests`, `GroupActivityAccessTests`).
- [x] Dois integrantes concluem a mesma ocorrência: cada um recebe XP próprio; um não altera o progresso do outro (RN-16; `GroupActivityTests`).
- [x] Mesmo integrante concluindo duas vezes a mesma ocorrência → 409 (RN-18; `GroupActivityTests`).
- [x] Quem não concluiu não é penalizado (nenhum registro/efeito; `GroupActivityTests`).
- [x] Listagem de conclusões identifica cada integrante separadamente (RN-17; `GroupActivityTests`).
- [x] Ex-integrante não consegue ver nem concluir a atividade (404; `GroupActivityTests`).
- [x] "Hoje" na conclusão usa o fuso do **integrante**; "amanhã" na edição de recorrência usa o fuso do **grupo** (`GroupActivityTests`, `UpdateGroupActivityUseCaseTests`).
- [x] Atividade de grupo editada passa por reavaliação conforme RN-35 (`UpdateGroupActivityUseCaseTests`, `GroupActivityTests`).

### Checklist de rastreabilidade da Fase 7

| Requisito | Evidência implementada |
|---|---|
| Gestão somente pelo líder | `GroupActivityTests` e `GroupActivityAccessTests` |
| Visibilidade somente para integrante ativo | `GroupActivityAccessTests` e cenários de integração em `GroupActivityTests` |
| Conclusão/XP independentes | `GroupActivityTests`, `CompleteOccurrenceUseCaseTests` |
| Entrada tardia sem XP retroativo | cenários de integração de associação/visibilidade em `GroupActivityTests` |
| Fuso do grupo versus fuso do integrante | `GroupActivityTests`, `UpdateGroupActivityUseCaseTests`, `LocalDateCalculatorTests` |
| Agenda combinada | `HistoryAndAgendaTests`, `GroupActivityTests` |
| Limite de atividades ativas | `GroupActivityTests` (`activity_limit_reached`) |
| Reavaliação RN-35 | `UpdateGroupActivityUseCaseTests`, `GroupActivityTests` |
| Sem conquistas/ranking | ausência de handlers/endpoints; Fases 5 e 8 permanecem futuras |

---

## Fase 8 — Ranking

**Objetivo:** competição entre integrantes.

**Status:** adiada para uma implementação futura; não faz parte da primeira
entrega. Os grupos continuam sem ranking até a implementação desta fase.

**Entregas**

- `IRankingQueries` com projeção eficiente (agregação no banco).
- `GET /groups/{id}/ranking?period=week|month|all`.

**Critérios de aceite**

- [ ] Períodos calculados no fuso do **grupo** (teste com grupo em fuso diferente do usuário).
- [ ] Ordenação e desempate exatamente como em `03`, seção 6, incluindo posições compartilhadas.
- [ ] Bônus de conquistas **não** entram no ranking (RN-30).
- [ ] Conclusões anteriores ao `joined_at` do integrante não contam (RN-30).
- [ ] Ex-integrantes não aparecem; novos aparecem com 0 XP.
- [ ] Nenhuma informação de atividade pessoal é exposta (RN-31) — teste que inspeciona o JSON.
- [ ] Consulta com 30 integrantes e volume razoável de conclusões responde em tempo interativo (verificar plano de execução/índices).

---

## Fase 9 — Endurecimento e entrega

**Entregas**

- Revisão de segurança: todos os endpoints com `[Authorize]` exceto os públicos; nenhum dado sensível em respostas/logs; falha na inicialização se `Jwt:Secret` fraco ou ausente (e se `Ai:ApiKey` ausente com provedor `Anthropic`).
- Fluxos de integração ponta a ponta (lista mínima em `01_ARQUITETURA.md`, seção 11).
- Matriz de rastreabilidade `RN → teste` (arquivo `docs/RASTREABILIDADE.md` gerado/mantido).
- Swagger com tipos de resposta e códigos de erro (`[ProducesResponseType]`) e esquema Bearer; sem comentários XML (a documentação narrativa fica em `04_API.md`).
- `README.md` final, `Dockerfile` otimizado, `docker-compose.yml` validado a partir de um clone limpo.
- Pipeline de CI opcional (build + testes unitários; integração se houver Docker no runner).

**Critérios de aceite**

- [ ] Clone limpo → `docker compose up` → API funcional e migrações aplicadas; seeds de conquistas ficam fora da primeira entrega.
- [ ] `dotnet test` verde (unitários + integração).
- [ ] Toda RN do escopo da primeira entrega tem ao menos um teste referenciado em `RASTREABILIDADE.md`; RN-23 e RN-19/RN-30 relacionadas ao ranking ficam para as Fases 5 e 8.
- [ ] Nenhum `TODO` crítico ou decisão pendente aberta em `DECISOES_PENDENTES.md` sem resolução registrada.
- [ ] Revisão final: nenhuma violação da regra de dependência; nenhum `DateTime.UtcNow` direto; nenhum segredo versionado.
- [ ] Limites de qualidade (`01`, seção 10.1) respeitados em todo o `src/`: build limpo com os analisadores em `error`, teste de arquitetura de qualidade verde, nenhuma supressão sem `Justification`, nenhum código comentado.

---

## Definição de pronto (vale para toda fase)

1. Código compila sem warnings; testes da fase e das anteriores passam.
2. Cada regra implementada tem teste que cita o `RN-xx`.
3. Migração criada e aplicável do zero.
4. Endpoints documentados no Swagger e aderentes a `04_API.md`.
5. Sem lógica de negócio em controllers; Domain sem dependências externas; limites de qualidade de código respeitados (`01_ARQUITETURA.md`, seção 10.1).
6. Relatório curto da fase (ver `07_INSTRUCOES_PARA_O_AGENTE.md`, seção 7).
