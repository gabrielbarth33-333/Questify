# Fase 6 — Task 6: Convites de grupo

## Implementado

- Envio de convite por username/e-mail usando `IUserRepository.FindByLoginAsync`, com normalização delegada ao repositório.
- Autorização de líder, rejeição de usuário inexistente, integrante existente, convite pendente e grupo cheio.
- Limite oficial `GroupLimitsOptions.MaxMembersPerGroup = 30`.
- Expiração de sete dias baseada em `TimeProvider`.
- Listagem de convites enviados por grupo e recebidos pelo usuário autenticado.
- Ocultação de convites recebidos expirados.
- Cancelamento pelo líder e recusa pelo usuário convidado, ambos protegidos por transação e lock de convite pendente.
- Registro dos cinco use cases e suporte de dependências no container.
- Aceite não foi implementado (Task 7).

## Validação

- `dotnet build --no-restore` — PASS.
- `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore` — PASS (555 testes).
- `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~GroupInvitationUseCaseTests` — nenhum teste existente com esse filtro.
- `dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter FullyQualifiedName~GroupInvitationTests` — nenhum teste existente com esse filtro; projeto restaurado com `--ignore-failed-sources`.
- `git diff --check` — PASS (apenas avisos preexistentes de conversão LF/CRLF nos relatórios SDD).

## Concerns

- Não havia testes unitários ou de integração de convites no checkout; os filtros solicitados retornam zero casos. A infraestrutura de integração foi compilada, mas não houve cenário PostgreSQL específico para executar.
- A fonte privada NuGet não respondeu durante restauração normal; a validação usou pacotes em cache com `--ignore-failed-sources`.
- Os quatro relatórios SDD previamente modificados permaneceram intocados.

## Correções da revisão da Task 6

- `ExistsPendingAsync` agora recebe o instante de referência e ignora convites pendentes expirados.
- O envio adquire `pg_advisory_xact_lock` por grupo dentro da transação e revalida participação,
  pendência e capacidade sob o lock; o limite de 30 membros permanece aplicado.
- Convites expirados são cancelados durante o reenvio, permitindo novo convite sem job de limpeza.
- Violações explícitas do índice parcial `ix_group_invitations_group_id_invited_user_id` são
  classificadas como `invitation_already_pending`; não há captura ampla para esse mapeamento.
- Foram adicionados testes unitários de autorização, conflitos, expiração/reenvio, cancelamento e
  recusa, além de teste de integração PostgreSQL para a consulta de pendência expirada.
- Aceite continua fora do escopo (Task 7).

## Validação da correção

- `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore --filter "FullyQualifiedName~GroupInvitationUseCaseTests|FullyQualifiedName~UnitOfWorkConflictClassifierTests"` — PASS, 12 testes.
- `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore` — PASS.
- `dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --no-restore --filter FullyQualifiedName~GroupInvitationTests` — PASS, 1 teste.
- `dotnet build --no-restore` — PASS.
- `git diff --check` — PASS esperado; os avisos de conversão LF/CRLF dos relatórios SDD preexistentes permanecem.

## Limitações

- O checkout ainda não possui controllers/rotas HTTP de grupos/convites; portanto o teste de
  integração cobre o fluxo PostgreSQL/repositório disponível, não chamadas HTTP.
- O teste de concorrência end-to-end depende dos endpoints ausentes; a serialização é coberta pelo
  advisory lock e pela classificação do índice no código e por testes unitários.
