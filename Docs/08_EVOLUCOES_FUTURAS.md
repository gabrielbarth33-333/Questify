# 08 — Evoluções Futuras

> Complementa `Questify_Especificacao.md` (seção 4, "Fora do MVP").
> **Este documento NÃO faz parte do escopo de implementação do MVP.** O agente executor **não** deve implementar nada daqui (ver `07_INSTRUCOES_PARA_O_AGENTE.md`, seção 9). Ele serve como backlog e como registro de desenhos já pensados, para que o MVP não tome decisões que dificultem essas evoluções.

---

## 1. Visão geral e priorização

Prioridade sugerida considerando valor para o usuário e dependências técnicas. Esforço: **P** (pequeno, dias), **M** (médio, 1–2 semanas), **G** (grande, várias semanas).

### Escopo explicitamente adiado da primeira entrega

As seguintes fases foram removidas da primeira entrega para reduzir o escopo,
mas continuam planejadas como uma implementação futura:

- **Fase 5 — Conquistas:** catálogo fixo, critérios, recompensas e endpoints.
- **Fase 8 — Ranking:** ranking de grupo, períodos, desempates e agregações.

As Fases 6, 7 e 9 permanecem no escopo da primeira entrega. A ausência
temporária de conquistas não impede a publicação dos eventos de domínio, e a
ausência temporária de ranking não impede grupos nem atividades de grupo.
Atividades de grupo são concluídas individualmente e não implicam handler de
conquista, recompensa, pontuação ou endpoint de ranking.

| ID | Evolução | Prioridade | Esforço | Depende de |
|---|---|---|---|---|
| EV-01 | Login com Google (OAuth/OIDC) | Alta | M | Verificação de e-mail (EV-03) para vínculo seguro |
| EV-02 | Refresh token e logout server-side | Alta | M | — |
| EV-03 | Verificação de e-mail e recuperação de senha | Alta | M | Serviço de e-mail (EV-07) |
| EV-04 | Notificações (e-mail/push) e lembretes | Alta | G | Processamento assíncrono (EV-14) |
| EV-05 | Interface web e/ou mobile | Alta | G | API estável |
| EV-06 | Transferência de liderança e múltiplos administradores | Média | P | — |
| EV-07 | Serviço de e-mail transacional | Média | P | — |
| EV-08 | Restaurar atividade arquivada | Média | P | — |
| EV-09 | Atividades coletivas e desafios com meta compartilhada | Média | G | — |
| EV-10 | Grupos públicos e convite por link/código | Média | M | Moderação básica (EV-12) |
| EV-11 | Temporadas, ligas e ranking global | Média | G | EV-10 (para ranking global fazer sentido) |
| EV-12 | Moderação: bloquear usuário, denunciar, remover conteúdo | Média | M | — |
| EV-13 | Evolução da avaliação por IA | Média | M | — |
| EV-14 | Processamento assíncrono (outbox, filas, jobs) | Média | M | — |
| EV-15 | Observabilidade e operação (métricas, tracing, rate limit distribuído) | Média | M | — |
| EV-16 | Conquistas dinâmicas e recompensas personalizadas | Baixa | G | — |
| EV-17 | Tolerância de streak ("congelar" dia) e conclusão retroativa limitada | Baixa | M | — |
| EV-18 | Integração com calendários | Baixa | G | EV-05 |
| EV-19 | Privacidade e LGPD: exportação e exclusão de conta | Média | M | — |

---

## 2. EV-01 — Login com Google

**Resposta curta:** não é só front-end. O front abre o fluxo do Google e obtém um **ID token**; o **backend valida** o token e emite o JWT do Questify. Aceitar "o e-mail que o front mandou" sem validar permitiria forjar qualquer conta.

### Fluxo

1. Front usa Google Identity Services e recebe o `idToken`.
2. Front chama `POST /api/v1/auth/google` com o token (e, opcionalmente, `timeZoneId`).
3. Backend valida o token (assinatura, expiração, `aud` = Client ID do app) — em C#, pacote `Google.Apis.Auth` (`GoogleJsonWebSignature.ValidateAsync`) — atrás de uma abstração `IExternalIdentityVerifier` (para testar com implementação falsa, sem rede).
4. Backend exige `email_verified = true` e extrai `sub` (ID estável no Google), `email` e `name`.
5. Localiza ou cria o usuário (regras abaixo) e responde com o mesmo `AuthResponse` do login normal. O restante da API não muda.

### Mudanças no modelo e na API

- `users.password_hash` passa a ser **opcional** (conta criada só via Google não tem senha). Regra de aplicação: todo usuário tem senha **ou** ao menos um login externo.
- Nova tabela `external_logins`:

| Coluna | Tipo | Regras |
|---|---|---|
| `id` | uuid | PK |
| `user_id` | uuid | FK → `users(id)` |
| `provider` | varchar(20) | `Google` |
| `provider_subject` | varchar(100) | `sub` do provedor |
| `email_at_link` | varchar(254) | e-mail no momento do vínculo (informativo) |
| `created_at` | timestamptz | |

  Índice único `(provider, provider_subject)`. A identificação é **sempre pelo `sub`**, nunca só pelo e-mail (o e-mail pode mudar no Google).
- Endpoints novos: `POST /auth/google` (público, mesma política de rate limit `auth`); opcionalmente `POST /users/me/external-logins/google` (vincular conta logada) e `DELETE /users/me/external-logins/google` (desvincular, só se restar senha ou outro login).
- Configuração: `Google:ClientIds` (lista, para web/Android/iOS). O Client ID não é segredo, mas deve ficar em configuração, não no código.

### Decisões a tomar

| Questão | Recomendação |
|---|---|
| `username` obrigatório no primeiro acesso | Gerar automaticamente a partir do e-mail (com sufixo numérico em colisão) e permitir **alterá-lo uma vez** via `PUT /users/me`. Alternativa: fluxo em duas etapas com tela de escolha. |
| Fuso horário | Google não fornece; aceitar `timeZoneId` no corpo (o front sabe) com padrão `America/Sao_Paulo`. |
| Conta local já existente com o mesmo e-mail | Vincular automaticamente **somente se a conta local tiver e-mail verificado (EV-03)**. Sem essa verificação, exigir login com senha para vincular. |

### Cuidado de segurança (importante)

Sem verificação de e-mail nas contas locais, um atacante poderia cadastrar uma conta local com o e-mail da vítima antes dela; quando a vítima entrasse com Google e o sistema vinculasse por e-mail, o atacante (que conhece a senha local) teria acesso à conta dela. Por isso EV-03 é pré-requisito para o vínculo automático. Também: nunca confiar em `email` sem `email_verified`; nunca usar o *access token* do Google para identificar o usuário (só o ID token); validar `aud` contra a lista de Client IDs.

### Testes

Verificador falso (sucesso, token expirado, `aud` errado, `email_verified = false`); primeiro acesso cria usuário + `user_progress`; segundo acesso reaproveita pelo `sub`; colisão de `username`; vínculo/desvínculo; impossibilidade de desvincular o único método de acesso.

---

## 3. EV-02 — Refresh token e logout server-side

- Tabela `refresh_tokens` (`id`, `user_id`, `token_hash` SHA-256, `expires_at`, `revoked_at`, `replaced_by_id`, `created_at`, `user_agent`/`ip` opcionais). O token em si é aleatório (≥ 256 bits) e **só o hash** é armazenado.
- JWT de acesso curto (ex.: 15 min) + refresh de 7–30 dias com **rotação** a cada uso e **detecção de reuso** (reuso de token já substituído revoga a cadeia inteira).
- Endpoints: `POST /auth/refresh`, `POST /auth/logout` (revoga o refresh atual), `POST /auth/logout-all`.
- Impacto: `Auth:AccessTokenMinutes` cai de 60 para ~15; clientes passam a renovar silenciosamente.

## 4. EV-03 — Verificação de e-mail e recuperação de senha

- `users.email_verified_at` (nullable).
- Tokens de uso único e curta duração (tabela `user_tokens` com `purpose` = `EmailVerification` | `PasswordReset`, `token_hash`, `expires_at`, `used_at`).
- Endpoints: `POST /auth/verify-email`, `POST /auth/resend-verification`, `POST /auth/forgot-password`, `POST /auth/reset-password`.
- `forgot-password` responde sempre 200, sem revelar se o e-mail existe; limitado por rate limit; reset invalida refresh tokens (EV-02).
- Decisão: bloquear funcionalidades até verificar o e-mail (ex.: entrar em grupos) ou apenas marcar. Recomendação: não bloquear o uso individual; exigir verificação para convites e vínculos externos.

## 5. EV-04 — Notificações e lembretes

- Canais: e-mail (via EV-07), push mobile e, mais tarde, web push.
- Eventos candidatos: convite recebido, convite aceito, subida de nível, conquista desbloqueada, lembrete de atividade do dia, aviso de streak em risco, resumo semanal do ranking.
- **Lembretes por horário** exigem adicionar horário opcional (`remind_at`, hora local) à atividade — hoje a ocorrência é só uma data (`03`, seção 4.2). Isso não altera a lógica de ocorrência; é metadado de notificação.
- Preferências por usuário (`notification_preferences`: canal × tipo de evento, opt-in/out).
- Arquitetura: handlers dos eventos de domínio existentes gravam em um **outbox** (EV-14); um *worker* entrega. Não enviar notificação dentro da transação do caso de uso.

## 6. EV-05 — Interface web e/ou mobile

- A API já é independente de cliente. Pontos a preparar: CORS por ambiente, contrato OpenAPI estável (versionado), geração de clientes tipados a partir do Swagger.
- Decisão de tecnologia (SPA web, PWA ou app nativo/híbrido) deve considerar o login Google (EV-01) e notificações push (EV-04).
- Itens de UX que a API já suporta: agenda por dia, progresso para o próximo nível, justificativa de ajuste da IA, ranking com posições compartilhadas.

## 7. EV-06 — Transferência de liderança e múltiplos administradores

- **Transferência:** `POST /groups/{id}/leadership-transfer` `{ "newLeaderUserId": "…" }` — líder atual vira `Member`, destino vira `Leader`, em uma transação (o índice único parcial de um líder por grupo exige ordenar as atualizações dentro da transação). Depois disso, o líder antigo passa a poder sair (`leave`).
- **Múltiplos administradores:** novo papel `Admin` em `GroupRole`; matriz de autorização (`03`, seção 10) ganha coluna "Admin" (convidar, remover integrantes comuns, criar/editar atividades de grupo; **não** arquivar o grupo nem remover o líder). O índice único continua valendo apenas para `Leader`.
- Se o líder excluir a conta (EV-19): transferir automaticamente ao administrador mais antigo ou ao integrante mais antigo; se não houver, arquivar o grupo.

## 8. EV-07 — Serviço de e-mail transacional

Abstração `IEmailSender` em Application, implementação em Infrastructure (SMTP ou provedor transacional), com *templates* em PT-BR e modo "console/arquivo" para desenvolvimento. Pré-requisito de EV-03 e EV-04.

## 9. EV-08 — Restaurar atividade arquivada

- `POST /activities/{id}/restore` (e rota equivalente de grupo, para o líder).
- Regras: verificar limite de atividades ativas; ocorrências voltam a ser calculadas; **recomendação:** ao restaurar, aplicar a mesma regra de RN-28 (a recorrência vale a partir de amanhã) para evitar ocorrências "retroativas" no período em que estava arquivada.
- `archived_at` volta a `NULL`; manter registro de auditoria (tabela de histórico de status) se necessário.

## 10. EV-09 — Atividades coletivas e desafios com meta compartilhada

Hoje a conclusão de atividade de grupo é individual (RN-16). Evolução: **desafios coletivos** em que o progresso soma entre os integrantes.

- Nova entidade `GroupChallenge` (meta numérica, período, critério de contagem — ex.: "o grupo deve completar 100 atividades da categoria Saúde no mês") e `challenge_progress` derivado das conclusões existentes (`activity_completions`), sem duplicar dados.
- Recompensa: XP bônus a todos os integrantes que contribuíram, via nova `XpTransactionType` (`ChallengeReward`), **fora** do ranking individual (consistente com RN-30) ou com ranking próprio.
- Decisões: contribuição mínima para receber recompensa; quem entra no meio do período; o que ocorre se alguém sai.
- A abstração `IAchievementCriterion` e os eventos de domínio já existentes servem de modelo para critérios de desafio.

## 11. EV-10 — Grupos públicos e convite por link/código

- `groups.visibility` (`Private` | `Public`); grupos públicos aparecem em busca (`GET /groups/discover`) e permitem pedido de entrada (`join_requests`, aprovação do líder/admin) ou entrada livre configurável.
- **Convite por link/código:** tabela `group_invite_links` (`code` aleatório, `expires_at`, `max_uses`, `uses`, `revoked_at`); `POST /invite-links/{code}/accept`.
- Exige moderação básica (EV-12), limites anti-spam e revisão de privacidade: grupos públicos expõem nome/descrição e talvez agregados do ranking; as atividades pessoais continuam privadas (RN-31).

## 12. EV-11 — Temporadas, ligas e ranking global

- **Temporadas:** períodos fechados (ex.: mensais) com *snapshot* imutável do ranking no fechamento (`season_rankings`), para histórico e prêmios.
- **Ligas:** divisões por faixa de nível/XP com promoção e rebaixamento entre temporadas.
- **Ranking global:** só faz sentido com grupos públicos ou opt-in explícito do usuário (privacidade). Avaliar desempenho: agregações pré-computadas (tabela materializada atualizada por eventos/jobs) em vez de consulta direta sobre `activity_completions`.
- Combater abuso com o teto diário (RN-29) e, se necessário, regras antifraude adicionais.

## 13. EV-12 — Moderação

Bloquear usuário (impede convites e aparição mútua), denunciar grupo/usuário, remover integrante com motivo, listas de bloqueio por grupo. Requer um papel de moderação do sistema (fora do modelo atual) e trilha de auditoria.

## 14. EV-13 — Evolução da avaliação por IA

- **Calibração:** conjunto de casos de referência ("golden set") com valores esperados de peso/dificuldade para detectar regressões ao trocar modelo ou prompt (`criteria_version`).
- **Feedback do usuário:** permitir contestar uma avaliação (`POST /activities/{id}/evaluations/{id}/feedback`); métricas de taxa de ajuste e de contestação orientam revisões do prompt.
- **Cache semântico/controle de custo:** reuso de avaliações para insumos equivalentes entre usuários (sem expor dados pessoais), modelos menores para casos simples.
- **Sugestões:** a IA propor categoria, duração estimada ou divisão de atividades grandes — sempre como sugestão, sem alterar regras de XP.
- **Segundo provedor:** a abstração `IActivityEvaluator` permite adicionar outro provedor e fallback entre eles (hoje a falha gera 503, RN-34).
- **Avaliação em lote/fila:** criar atividade como "pendente de avaliação" e concluir de forma assíncrona (exigiria revisar RN-34, hoje "nada é criado sem avaliação").

## 15. EV-14 — Processamento assíncrono

- **Outbox transacional:** tabela `outbox_messages` gravada na mesma transação dos eventos de domínio; *worker* (`BackgroundService`) processa com retentativa e *dead-letter*.
- Substitui o dispatcher síncrono para efeitos colaterais externos (notificações, integrações). Conquistas e XP continuam **síncronos e transacionais** (RN-36).
- Jobs periódicos: expiração/limpeza de convites antigos, fechamento de temporadas (EV-11), resumos semanais (EV-04).
- Quando houver mais de uma instância da API, avaliar fila externa e *locks* distribuídos.

## 16. EV-15 — Observabilidade e operação

- OpenTelemetry (traces, métricas, logs) com exportação configurável; métricas de negócio (conclusões/dia, taxa de ajuste da IA, latência e falhas da IA, 409 por duplicidade).
- *Health checks* detalhados (banco, provedor de IA em modo leve).
- **Rate limit distribuído** (ex.: Redis) — o limitador nativo do MVP é em memória por instância.
- Estratégia de migrações em produção, *backups* e política de retenção de logs.

## 17. EV-16 — Conquistas dinâmicas e recompensas personalizadas

- Catálogo administrável (CRUD de conquistas) com critérios declarativos (tipo de métrica, limiar, janela de tempo) em vez de uma classe por conquista; manter `IAchievementCriterion` como implementação base e adicionar um critério "genérico" configurável.
- Recompensas não monetárias: títulos, molduras, *badges* de perfil, cosméticos (loja de XP/moedas exigiria uma segunda moeda — nova decisão de economia do jogo).
- Conquistas criadas por usuários/grupos: exige moderação e limites.

## 18. EV-17 — Tolerância de streak e conclusão retroativa limitada

- **Congelar dia ("streak freeze"):** consumível ou limite mensal que preserva a sequência em dia sem conclusão. Impacta o algoritmo de streak (`03`, seção 5) e precisa de tabela de usos.
- **Conclusão retroativa limitada:** hoje proibida (RN-26). Se adotada, definir janela (ex.: até 24 h), XP reduzido e marcação `is_retroactive` na conclusão; ajustar a validação de ocorrência e o ranking.
- Ambas afetam a percepção de justiça no ranking; avaliar com dados reais antes.

## 19. EV-18 — Integração com calendários

- Exportar ocorrências como feed iCalendar (`.ics`) assinado por token pessoal; depois, sincronização bidirecional com Google Calendar/Outlook via OAuth.
- A natureza "somente data" das ocorrências deve ser mapeada para eventos de dia inteiro (ou usar o horário de lembrete de EV-04).

## 20. EV-19 — Privacidade e LGPD

- **Exportação dos dados** do usuário (JSON) e **exclusão de conta** com anonimização: remover dados pessoais (e-mail, nome, hash), manter agregados necessários à integridade de grupos (ex.: conclusões vinculadas a um usuário anonimizado) ou removê-los conforme política definida.
- Registro de consentimentos e termos aceitos; política de retenção de logs.
- Revisar o envio de dados à IA (hoje só título, descrição, categoria e duração, sem identificadores — `05_AVALIACAO_IA.md`, seção 11).

---

## 21. Decisões do MVP que preparam o terreno

| Decisão do MVP | Evolução que facilita |
|---|---|
| Eventos de domínio (`ActivityCompleted`, `GroupMemberJoined`) | EV-04, EV-09, EV-14, EV-16 |
| `IActivityEvaluator` atrás de abstração + `criteria_version` + `input_hash` | EV-13 |
| `Activity` única com dono polimórfico | EV-08, EV-09 |
| Ocorrências calculadas, só conclusões persistidas | EV-17, EV-18 (sem migrar dados de ocorrências) |
| Livro-razão de XP (`xp_transactions`) com tipos | EV-09, EV-16 (novos tipos de transação) |
| `TimeProvider`; usuários aceitam IDs IANA, e grupos aceitam IDs IANA ou Windows reconhecidos pelo runtime | EV-04 (lembretes), EV-11 (fechamento de temporadas) |
| Autenticação por `ITokenService`/`ICurrentUser` | EV-01, EV-02 |
| Papel de grupo em enum + índice único parcial de líder | EV-06 |
| Consultas de leitura separadas (`*Queries`) | EV-11 (agregações pré-computadas) |

## 22. Como promover uma evolução ao escopo

1. Escolher o item e confirmar suas **decisões em aberto** (tabelas acima).
2. Atualizar `Questify_Especificacao.md`: mover o item de "Fora do MVP" para "Incluído", criar as `RN-xx` e `D-xx` novas e ajustar as regras afetadas (informar quais RN mudam).
3. Atualizar os documentos de apoio afetados: `02` (schema), `03` (regras), `04` (endpoints e erros), `05` (se envolver IA), `01` (pacotes/projetos).
4. Adicionar uma **nova fase** em `06_PLANO_DE_IMPLEMENTACAO.md` com entregas, RN cobertas e critérios de aceite verificáveis.
5. Atualizar `07_INSTRUCOES_PARA_O_AGENTE.md` (novas variáveis de ambiente, restrições) e remover o item da lista "O que não fazer".
6. Manter compatibilidade: mudanças incompatíveis na API exigem nova versão (`/api/v2`); migrações devem ser aditivas e reversíveis sempre que possível.
