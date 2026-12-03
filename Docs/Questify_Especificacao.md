# Questify — Especificação do Projeto

> **Versão:** 1.0 (consolidada a partir da especificação inicial)
> **Status:** pronta para implementação
> **Tipo:** projeto acadêmico
> **Formato:** API REST
> **Stack:** C# / .NET 8, ASP.NET Core Web API, EF Core, PostgreSQL
> **Arquitetura:** Clean Architecture
> **Objetivo:** organizar atividades do dia a dia com mecânicas de gamificação e competição saudável entre usuários.

---

## 0. Como usar este conjunto de documentos

Esta especificação é dividida em um arquivo principal (este) e documentos de apoio. O arquivo principal define **o quê** e **por quê**; os de apoio definem **como**, com detalhe suficiente para implementação.

| Ordem | Arquivo | Conteúdo |
|---|---|---|
| 1 | `Questify_Especificacao.md` (este) | Visão, escopo, regras de negócio (RN), decisões tomadas, limites |
| 2 | `docs/01_ARQUITETURA.md` | Camadas, projetos, pacotes, padrões, convenções técnicas |
| 3 | `docs/02_MODELO_DE_DADOS.md` | Tabelas, colunas, constraints, índices, enums, seeds |
| 4 | `docs/03_REGRAS_DE_DOMINIO.md` | Fórmula de XP, níveis, recorrência, streak, ranking, conquistas, fluxos |
| 5 | `docs/04_API.md` | Endpoints, contratos JSON, erros, autorização |
| 6 | `docs/05_AVALIACAO_IA.md` | Contrato do avaliador, prompt, schema, validação, fallback, segurança |
| 7 | `docs/06_PLANO_DE_IMPLEMENTACAO.md` | Fases, entregas e critérios de aceite |
| 8 | `docs/07_INSTRUCOES_PARA_O_AGENTE.md` | Regras de trabalho, convenções, como rodar, definição de pronto |
| — | `docs/08_EVOLUCOES_FUTURAS.md` | Backlog de evoluções **fora do MVP** (informativo; não implementar) |

### Convenções

- **IDs de rastreabilidade:** regras de negócio são `RN-xx`; decisões são `D-xx`. Testes devem referenciar o ID da regra que cobrem (ex.: nome ou comentário `RN-05`).
- **Idioma:** documentação e mensagens exibidas ao usuário em PT-BR; identificadores de código, nomes de endpoints, campos JSON e tabelas em inglês.
- **Precedência em caso de conflito:** regras (`RN`) deste arquivo > `03_REGRAS_DE_DOMINIO.md` (cálculos) > `02_MODELO_DE_DADOS.md` (schema) > `04_API.md` (contrato HTTP) > demais. Se encontrar uma contradição, **não escolha silenciosamente**: registre em `docs/DECISOES_PENDENTES.md` (ver `07_INSTRUCOES_PARA_O_AGENTE.md`).

---

## 1. Visão do produto

O **Questify** é uma API para gerenciamento de atividades pessoais com gamificação. Usuários cadastram atividades do cotidiano, configuram sua recorrência, registram conclusões e ganham experiência (XP), evoluindo de nível e desbloqueando conquistas.

Usuários também podem criar **grupos** e convidar outros usuários. No MVP, grupos funcionam como espaços de **disputa e comparação de progresso**. As atividades continuam individuais: cada participante tem suas próprias atividades e conclusões, e o desempenho é comparado por rankings. O líder do grupo pode ainda publicar **atividades de grupo**, opcionais, que cada integrante conclui individualmente.

### Objetivos

- Ajudar usuários a organizar atividades e hábitos do dia a dia.
- Incentivar a consistência por meio de XP, níveis e conquistas.
- Permitir que amigos ou colegas formem grupos.
- Criar competição saudável entre participantes.
- Demonstrar Clean Code, princípios SOLID e padrões de projeto em uma aplicação .NET.

### Diretriz

Priorizar uma API bem estruturada, regras claras, consistência de dados e facilidade de evolução. A gamificação deve incentivar a participação sem comprometer a confiabilidade: **XP, conclusões, níveis e rankings são calculados e validados exclusivamente no backend**. O escopo cresce gradualmente (ver `06_PLANO_DE_IMPLEMENTACAO.md`). A avaliação por IA é isolada por abstração, permitindo testes, troca de provedor e evolução independente das regras de XP.

---

## 2. Glossário

| Termo | Definição |
|---|---|
| **Atividade** (*Activity*) | Definição do que o usuário quer fazer: título, categoria, peso, dificuldade, recorrência e XP. Pertence a **um usuário** (pessoal) **ou** a **um grupo** (atividade de grupo). |
| **Ocorrência** (*Occurrence*) | Uma data específica em que a atividade está disponível, calculada pela regra de recorrência. **Não é persistida** (D-15). |
| **Conclusão** (*Completion*) | Registro de que um usuário concluiu uma ocorrência. É o que se persiste. |
| **XP** | Pontos de experiência concedidos por conclusão ou conquista. Nunca diminui. |
| **Peso** | Esforço total estimado da atividade, escala 1–5 (rubrica em `03_REGRAS_DE_DOMINIO.md`). |
| **Dificuldade** | Exigência/complexidade da atividade, escala 1–5 (rubrica idem). |
| **Avaliação** (*Evaluation*) | Resultado da análise da IA sobre peso e dificuldade informados, com valores aceitos e justificativa. |
| **Líder** | Usuário criador do grupo e único administrador no MVP. |
| **Integrante** (*Member*) | Qualquer usuário que pertence a um grupo, incluindo o líder. |
| **Data local** | Data do calendário no fuso horário do usuário (ou do grupo, no caso do ranking). |
| **Streak** | Sequência de dias consecutivos com pelo menos uma conclusão. |

---

## 3. Conceitos principais

### 3.1 Usuário
Pessoa cadastrada. Possui atividades pessoais, progresso (XP, nível, streak), conquistas e participação em grupos. Cada usuário tem um fuso horário (IANA) que define o que é "hoje" para ele.

### 3.2 Atividade
Algo que o usuário deseja realizar, por exemplo: estudar programação por uma hora, fazer exercícios, ler 20 páginas, organizar o quarto, praticar um idioma.

Campos conceituais: título, descrição, categoria, peso, dificuldade, duração estimada (opcional), recorrência e XP. O usuário **informa** peso e dificuldade desejados; a IA os avalia; o backend adota os valores validados e calcula o XP, que fica **permanente** para aquela configuração.

### 3.3 Ocorrência e conclusão
A definição da atividade é separada de cada vez que é realizada. Uma atividade recorrente tem várias ocorrências ao longo do tempo; cada **conclusão** registra atividade, usuário, ocorrência, data/hora e XP concedido. Isso mantém histórico e impede XP duplicado.

### 3.4 Grupo
Espaço criado por um usuário para reunir participantes e comparar desempenho. O criador é o líder. O líder convida; convidados aceitam ou recusam; o grupo tem ranking.

### 3.5 Atividade de grupo
Criada exclusivamente pelo líder e disponibilizada a todos os integrantes. É **opcional** (não concluir não gera falha nem penalidade) e a conclusão é **individual**: a conclusão de um integrante não altera o progresso dos demais, e o XP é concedido a quem concluiu.

### 3.6 Avaliação de atividades por IA
Fluxo de criação/edição relevante:

1. O usuário informa título, descrição, categoria, peso desejado, dificuldade desejada e recorrência.
2. O backend envia os dados relevantes (sem dados pessoais) ao avaliador de IA.
3. A IA retorna valores recomendados de peso e dificuldade e uma justificativa.
4. O backend valida a resposta (formato, faixas, consistência) e adota **automaticamente** os valores recomendados, sem pedir aprovação do usuário.
5. O backend calcula o XP com base nos valores aceitos e na recorrência, persiste e informa ao usuário o que foi ajustado e por quê.

A IA é **avaliadora, não autoridade**: não concede XP. Recorrência é tratada por regras determinísticas do backend e não é enviada para inferência. O XP não é recalculado a cada conclusão; alterações relevantes posteriores podem exigir nova avaliação, sem alterar XP já concedido. Detalhes em `docs/05_AVALIACAO_IA.md`.

### 3.7 Recorrência
Configurada pelo usuário ao criar/editar a atividade. Tipos no MVP: **única, diária, semanal (dias da semana) e mensal (dia do mês)**. Detalhes e algoritmos em `docs/03_REGRAS_DE_DOMINIO.md`.

---

## 4. Escopo do MVP

> **Nota de entrega:** para a primeira entrega desta implementação, o escopo
> foi reduzido às Fases 0–4, 6, 7 e 9. Conquistas (Fase 5) e ranking (Fase 8)
> permanecem especificados como trabalho futuro em
> `docs/08_EVOLUCOES_FUTURAS.md` e não bloqueiam essa primeira entrega.

### Incluído

- Cadastro e autenticação de usuários (JWT).
- Perfil com XP, nível e streak.
- CRUD de atividades individuais (sem exclusão física; arquivamento).
- Recorrência configurável (única, diária, semanal, mensal).
- Avaliação de peso e dificuldade por IA, com correção automática pelo backend.
- Registro de conclusões, histórico, agenda (pendentes e próximas ocorrências).
- Concessão de XP, histórico de transações de XP, sistema de níveis.
- Conquistas predefinidas.
- Grupos, convites e gerenciamento de participantes.
- Atividades de grupo (criadas pelo líder, concluídas individualmente).
- Ranking por grupo (semanal, mensal e total).
- Testes unitários das regras de negócio e testes de integração dos fluxos principais.

### Fora do MVP (evoluções)

> Detalhamento, priorização e desenhos preliminares em `docs/08_EVOLUCOES_FUTURAS.md`. **Nada desta lista deve ser implementado no MVP.**

- Login com Google (OAuth/OIDC), verificação de e-mail e recuperação de senha.
- Atividades coletivas com meta compartilhada e desafios coletivos.
- Notificações (e-mail/push).
- Recompensas personalizadas e conquistas criadas por usuários.
- Ranking global, temporadas e ligas.
- Interface web ou mobile.
- Integrações com calendários.
- Refresh token e logout server-side.
- Transferência de liderança de grupo; múltiplos administradores.
- Restaurar (desarquivar) atividade.
- Grupos públicos e convite por link/código.

---

## 5. Regras de negócio

> Cada regra tem um ID para rastreabilidade. Regras **RN-01 a RN-23** vêm da especificação inicial (reescritas para maior precisão); **RN-24 em diante** são novas.

### Atividades e XP

- **RN-01** Uma atividade pessoal pertence a exatamente um usuário; um usuário pode ter várias.
- **RN-02** Uma atividade possui várias conclusões ao longo do tempo.
- **RN-03** Toda conclusão identifica o usuário que a realizou.
- **RN-04** O XP é calculado exclusivamente pelo backend. O cliente nunca informa XP.
- **RN-05** Uma mesma ocorrência não concede XP mais de uma vez ao mesmo usuário (garantido por índice único no banco).
- **RN-06** O usuário informa peso e dificuldade desejados, mas não escolhe XP.
- **RN-07** A IA avalia a coerência de peso e dificuldade com título e descrição.
- **RN-08** Quando necessário, a IA recomenda valores corrigidos; o backend valida e os aplica automaticamente, sem confirmação do usuário.
- **RN-09** A IA não concede XP nem substitui regras de negócio; o backend decide e calcula a recompensa com base nos valores aceitos e na recorrência.
- **RN-10** O XP definido é permanente para aquela configuração da atividade e não é recalculado a cada conclusão.
- **RN-11** Alterações relevantes posteriores podem exigir nova avaliação para ocorrências futuras, mas nunca alteram XP já concedido.
- **RN-12** Alterar título, descrição ou recorrência não apaga o histórico de conclusões.

### Grupos

- **RN-13** Cada grupo tem um líder e integrantes; o líder também é integrante.
- **RN-14** Somente o líder cria atividades de grupo.
- **RN-15** Atividades de grupo ficam disponíveis a todos os integrantes.
- **RN-16** A conclusão de atividade de grupo é opcional e individual; a conclusão de um integrante não conclui para os demais.
- **RN-17** O histórico de conclusões de atividade de grupo identifica cada integrante separadamente.
- **RN-18** Uma mesma ocorrência de atividade de grupo não concede XP mais de uma vez ao mesmo integrante.
- **RN-19** O ranking de grupo considera o desempenho dos integrantes conforme critérios definidos em `03_REGRAS_DE_DOMINIO.md`.
- **RN-20** Convites e participação respeitam as permissões do usuário (matriz em `04_API.md`).

### Recorrência

- **RN-21** As regras de recorrência impedem conclusões duplicadas para a mesma ocorrência e usuário.
- **RN-22** O fuso horário usado para decidir "hoje" é sempre o do usuário que consulta ou conclui.
- **RN-23** Conquistas são verificadas após eventos relevantes e concedidas uma única vez por usuário.

### Novas regras (consolidadas nas decisões)

- **RN-24** Toda atividade tem **exatamente um dono**: um usuário **ou** um grupo (nunca ambos, nunca nenhum).
- **RN-25** Ocorrências são **calculadas** a partir da regra de recorrência; apenas conclusões são persistidas (D-15).
- **RN-26** Ocorrência de atividade recorrente só pode ser concluída **no próprio dia** (data local do usuário); não há conclusão retroativa nem antecipada. Atividade **única** permanece pendente a partir da data inicial até ser concluída ou arquivada (D-07).
- **RN-27** Ocorrência recorrente não concluída simplesmente expira, sem penalidade e sem registro.
- **RN-28** Alterar a recorrência de uma atividade vale **a partir do dia seguinte** (data local); conclusões passadas permanecem intactas.
- **RN-29** Há um teto diário de XP de atividades por usuário (`Gamification:DailyXpCap`). Acima dele a conclusão é registrada, mas concede 0 XP (D-20).
- **RN-30** O ranking considera apenas XP de **conclusões** (não bônus de conquistas) obtido **enquanto o usuário era integrante** do grupo.
- **RN-31** Privacidade: integrantes de um grupo **não** veem as atividades pessoais uns dos outros; o ranking expõe apenas agregados (XP, quantidade de conclusões, streak).
- **RN-32** O líder não pode sair do grupo; pode arquivá-lo. Remoção de integrante preserva o XP já ganho por ele.
- **RN-33** Atividade arquivada não gera novas ocorrências nem pode ser concluída; o histórico é preservado. Não há exclusão física de atividades.
- **RN-34** Se a avaliação por IA não puder ser concluída, a atividade **não é criada nem atualizada** (nunca existe atividade com XP não validado).
- **RN-35** Nova avaliação por IA só ocorre quando mudam título, descrição, categoria, duração estimada, peso desejado ou dificuldade desejada. Mudança apenas de recorrência recalcula o XP de forma determinística, sem chamar a IA.
- **RN-36** O XP total de um usuário é sempre igual à soma das suas transações de XP (invariante de integridade).
- **RN-37** XP nunca é removido e nível nunca diminui.

---

## 6. Decisões tomadas

As questões em aberto da especificação inicial foram resolvidas abaixo. Mudar qualquer decisão exige atualizar os documentos de apoio correspondentes.

| ID | Tema | Decisão | Detalhe em |
|---|---|---|---|
| D-01 | Escalas de peso e dificuldade | Inteiros de 1 a 5, com rubrica definida | `03` |
| D-02 | Fórmula de XP | `10 × peso × mult(dificuldade) × fator(recorrência)`, arredondado; faixa resultante 6–100 | `03` |
| D-03 | Níveis | XP acumulado para o nível N = `50·N·(N−1)`; nível máximo 100 | `03` |
| D-04 | Ranking | Semanal, mensal e total, por XP de conclusões; desempate determinístico | `03` |
| D-05 | Provedor de IA e fallback | API do Claude (Anthropic) com saída estruturada, atrás de `IActivityEvaluator`; falha → HTTP 503 e nada é criado | `05` |
| D-06 | Recorrência no MVP | Única, diária, semanal (dias escolhidos), mensal (dia fixo do mês) | `03` |
| D-07 | Atividades atrasadas | Recorrentes: só no próprio dia, sem retroativo. Únicas: ficam pendentes até concluir/arquivar | `03` |
| D-08 | Visibilidade de grupo | Apenas privado, entrada somente por convite | `04` |
| D-09 | Convite | Por nome de usuário ou e-mail de usuário já cadastrado; expira em 7 dias | `04` |
| D-10 | Atividades de grupo pelo líder | Pode criar, editar e arquivar; sem exclusão física | `04` |
| D-11 | Remoção de integrante | Líder pode remover; XP já ganho permanece | `04` |
| D-12 | Conquistas | Fixas, definidas por seed; 5 conquistas iniciais com bônus de XP | `03` |
| D-13 | Streak | Dias consecutivos (data local do usuário) com ≥ 1 conclusão | `03` |
| D-14 | Fuso horário | Persistência em UTC; fuso IANA no perfil do usuário e ID IANA ou Windows reconhecido pelo runtime no grupo (usado nos períodos do ranking) | `02`, `03` |
| D-15 | Ocorrências | Calculadas sob demanda; só conclusões são persistidas; unicidade por índice `(activity_id, user_id, occurrence_date)` | `02`, `03` |
| D-16 | Modelo de atividade | Uma única entidade `Activity` com dono polimórfico (usuário ou grupo) | `02` |
| D-17 | Privacidade | Atividades pessoais invisíveis a outros; ranking só com agregados | `04` |
| D-18 | Liderança | Líder único e fixo no MVP; sem transferência | `04` |
| D-19 | Autenticação | JWT de acesso com 60 min; sem refresh token no MVP | `01`, `04` |
| D-20 | Teto diário de XP | 500 XP/dia por usuário (configurável), contra abuso do ranking | `03` |
| D-21 | Duração estimada | Campo opcional (minutos) por atividade; usado na conquista "Estudioso" e como contexto para a IA | `02`, `05` |
| D-22 | Exclusão | Sem exclusão física de atividades; apenas arquivamento | `04` |
| D-23 | Qualidade de código | Método ≤ 30 linhas (ideal ≤ 20), ≤ 3 parâmetros, complexidade ≤ 9, aninhamento ≤ 1 nível, classe ≤ 300 linhas, ≤ 5 dependências no construtor, um nível de abstração por método, comentários evitados ao máximo; verificados por analisadores e teste de arquitetura | `01` (seção 10.1) |

---

## 7. Limites e parâmetros configuráveis

Valores padrão; todos configuráveis via `appsettings`/variáveis de ambiente (ver `07_INSTRUCOES_PARA_O_AGENTE.md`).

| Chave | Padrão | Descrição |
|---|---|---|
| `Gamification:BaseXp` | 10 | XP base da fórmula |
| `Gamification:DailyXpCap` | 500 | Teto diário de XP de atividades por usuário |
| `Limits:MaxActiveActivitiesPerUser` | 100 | Atividades pessoais ativas por usuário |
| `Limits:MaxActiveActivitiesPerGroup` | 50 | Atividades ativas por grupo |
| `Limits:MaxMembersPerGroup` | 30 | Integrantes por grupo |
| `Limits:MaxGroupsPerUser` | 10 | Grupos de que um usuário pode participar |
| `Limits:InvitationExpirationDays` | 7 | Validade de um convite |
| `Auth:AccessTokenMinutes` | 60 | Validade do JWT |
| `Ai:TimeoutSeconds` | 15 | Timeout total da avaliação |
| `Ai:MaxRetries` | 1 | Retentativas em falha transitória |
| `RateLimit:AiEvaluationsPerHourPerUser` | 20 | Chamadas que disparam avaliação de IA |
| `RateLimit:AuthRequestsPerMinutePerIp` | 10 | Register/login por IP |

---

## 8. Requisitos não funcionais

- **Segurança:** senhas com PBKDF2-HMAC-SHA256 (detalhes em `01`); JWT assinado com segredo ≥ 32 bytes vindo de variável de ambiente; autorização por recurso (matriz em `04`); recursos de terceiros respondem 404, não 403, para não vazar existência; nenhum segredo no repositório; CORS configurável; HTTPS em produção.
- **Consistência:** conclusão + transação de XP + atualização de progresso + conquistas ocorrem em **uma única transação**; duplicidade impedida por índice único; concorrência em `user_progress` tratada com concorrência otimista e retentativa (até 3).
- **Desempenho:** toda listagem é paginada; índices conforme `02`; consulta de ranking de grupo com até 30 integrantes deve responder em tempo interativo (meta: < 300 ms em base de teste).
- **Observabilidade:** logs estruturados com `traceId`/correlation id; `GET /health`; erros inesperados registrados sem expor detalhes ao cliente.
- **Privacidade:** coletar só o necessário; **nunca** enviar e-mail, nome ou identificadores do usuário ao provedor de IA.
- **Testabilidade:** tempo via `TimeProvider`; IA via interface com implementação falsa; sem dependência de rede nos testes unitários.
- **Qualidade:** `Nullable` habilitado, warnings como erros, cobertura das regras de negócio críticas por testes unitários e limites de tamanho, complexidade, parâmetros, aninhamento, dependências e comentários (D-23) verificados no build.

---

## 9. Tecnologias

| Tecnologia | Uso |
|---|---|
| C# 12 / .NET 8 | Linguagem e plataforma |
| ASP.NET Core Web API | API REST |
| PostgreSQL 16 | Banco de dados |
| Entity Framework Core 8 (Npgsql) | Persistência e migrações |
| FluentValidation | Validação de entrada |
| JWT Bearer | Autenticação |
| Swagger / OpenAPI (Swashbuckle) | Documentação da API |
| xUnit + Moq | Testes unitários |
| Testcontainers (PostgreSQL) + `WebApplicationFactory` | Testes de integração |
| Docker / Docker Compose | Ambiente de execução |

Pacotes e versões detalhados em `docs/01_ARQUITETURA.md`.

---

## 10. SOLID e padrões de projeto (resumo)

Detalhamento e mapeamento para classes em `docs/01_ARQUITETURA.md`.

| Princípio / Padrão | Aplicação |
|---|---|
| **SRP** | Casos de uso separados para criar atividade, concluir ocorrência, calcular XP, atualizar nível/streak e verificar conquistas |
| **OCP** | Novas conquistas = nova implementação de `IAchievementCriterion`; novos tipos de recorrência = nova `IRecurrenceStrategy`; sem alterar o fluxo central |
| **LSP** | Implementações de repositórios, estratégias e avaliador respeitam os contratos (testes de contrato) |
| **ISP** | Interfaces pequenas por responsabilidade (`IActivityRepository`, `IUserProgressRepository`, `IGroupRepository`…) |
| **DIP** | Casos de uso dependem de abstrações; Infrastructure implementa |
| **Strategy** | Recorrência (`IRecurrenceStrategy`) e critérios de conquista (`IAchievementCriterion`) |
| **Observer / Domain Events** | `ActivityCompleted` e `GroupMemberJoined` disparam verificação de conquistas |
| **Specification** | Regras de elegibilidade (ex.: ocorrência concluível, usuário pode ser convidado) |
| **Factory Method** | Criação validada de objetos de valor (`RecurrenceRule.Create(...)`) |
| **State** | **Não** aplicado formalmente: `ActivityStatus` (Ativa/Arquivada) é simples; o status de ocorrência é calculado, não persistido |

---

## 11. Riscos e pontos de atenção

| Risco | Mitigação |
|---|---|
| Resposta da IA incorreta, instável ou manipulada (prompt injection) | Saída estruturada + validação rígida no backend; IA só altera peso/dificuldade (1–5); cache por hash de entrada evita reavaliar o mesmo texto |
| Abuso de XP (muitas atividades triviais) | Limite de atividades, fator de recorrência, teto diário, rate limit de avaliação |
| Fusos horários e virada de dia | `TimeProvider` + `TimeZoneInfo`; testes com casos de borda (23:59/00:00, mudança de fuso, horário de verão) |
| Concorrência na conclusão | Índice único + transação + concorrência otimista em `user_progress` |
| Custo e latência da IA | Timeout, retentativa única, rate limit, modelo configurável |

---

## 12. Mapa de rastreabilidade (resumo)

| Área | Regras |
|---|---|
| Atividades / XP / IA | RN-01 a RN-12, RN-24, RN-29, RN-34, RN-35, RN-36, RN-37 |
| Recorrência / ocorrências | RN-21, RN-22, RN-25 a RN-28, RN-33 |
| Grupos / ranking / privacidade | RN-13 a RN-20, RN-30 a RN-32 |
| Conquistas | RN-23 |

Cada fase do plano lista as RN que cobre. Ao final do projeto, toda RN deve ter ao menos um teste associado.
