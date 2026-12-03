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
