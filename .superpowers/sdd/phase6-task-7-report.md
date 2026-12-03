# Fase 6 — Task 7: aceite atômico de convite

## Implementação

- Adicionado `AcceptGroupInvitationUseCase` com autenticação, `SELECT ... FOR UPDATE`, expiração antes dos limites, lock/advisory locks existentes de usuário e grupo, limites configuráveis (10 grupos e 30 membros), criação de associação física e transição para `Accepted` na mesma transação.
- Corrigida a ordem de concorrência: aceite e envio adquirem primeiro o advisory lock do grupo; somente depois o aceite relê o grupo do convite e executa `SELECT ... FOR UPDATE` do convite. A validação do convite ocorre após esse lock, eliminando a inversão que podia causar deadlock.
- Adicionado teste de duas criações concorrentes para o mesmo grupo/usuário, exigindo um único convite pendente e conflito `invitation_already_pending`.
- Adicionado fluxo de remoção, novo convite e aceite, confirmando que a associação é reinserida e que o progresso do usuário permanece intacto.
- O evento `GroupMemberJoined` é publicado somente depois do commit.
- Adicionado conflito explícito `already_member` para violação da chave primária de `group_members`; convites consumidos ou de outro usuário retornam `not_found`; convites expirados retornam `invitation_expired`; limites retornam `group_limit_reached`/`group_full`.
- Registro DI e serviço de agrupamento de dependências adicionados. Nenhum handler de conquistas ou endpoint HTTP foi criado.

## Testes e comandos

- `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore --filter FullyQualifiedName~GroupInvitationUseCaseTests` — PASS (18).
- `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore --filter FullyQualifiedName~EventDispatcherTests` — PASS (4).
- `dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --no-restore --filter FullyQualifiedName~GroupInvitationTests` — PASS (9), incluindo concorrência PostgreSQL.
- `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore` — PASS (575).
- `dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --no-restore` — PASS (92).
- `dotnet build --no-restore` — PASS, 0 warnings, 0 errors.
- `git diff --check` — PASS; somente avisos de normalização LF/CRLF em relatórios SDD preexistentes.

## Concerns

- O evento é pós-commit, portanto uma falha no dispatcher não desfaz a associação já confirmada; isso é intencional e evita publicar eventos de transações abortadas.
- A resposta da segunda operação concorrente pode ser `not_found` após o lock liberar, conforme o contrato da busca pendente.
