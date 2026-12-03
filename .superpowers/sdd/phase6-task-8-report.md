# Fase 6 — Task 8

## Status

Concluída: contratos HTTP, controllers, mapeamentos e códigos de resposta expostos para grupos, membros, convites enviados e convites recebidos.

## Implementação

- Adicionados `GroupRequests` e `GroupResponses`.
- Adicionados `GroupsController` e `UserInvitationsController` com autenticação, rotas completas e `ProducesResponseType`.
- Adicionadas fachadas de casos de uso para manter os limites de dependências dos controllers.
- Mapeados explicitamente para HTTP 422 `group_full`, `group_limit_reached`, `leader_cannot_leave`, `cannot_remove_leader`, `invitation_not_pending` e `invitation_expired`; `already_member` e `invitation_already_pending` permanecem em HTTP 409.
- Corrigida a ordenação traduzível da listagem visível de grupos.
- Não foram adicionadas rotas de ranking, conquistas ou atividades de grupo.
- Relatórios SDD existentes foram preservados.

## Validação

- `GroupManagementTests` — 3 testes HTTP: criação/listagem/get/update/archive, isolamento/autorização e 401.
- `GroupMemberTests` — 3 testes HTTP adicionados, preservando o teste direto existente: rotas de membros, isolamento, remoção, 422 do líder e 401.
- `GroupInvitationTests` — 1 teste HTTP adicionado, preservando os testes diretos existentes: envio/cancelamento, 409 duplicado, isolamento, aceitação e recusa expiradas em 422 e recusa.
- `dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter "FullyQualifiedName~GroupManagementTests|FullyQualifiedName~GroupMemberTests|FullyQualifiedName~GroupInvitationTests"` — PASS (17/17).
- `dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --no-restore` — PASS (99/99).
- Suíte unitária — PASS (575/575).
- `dotnet build src\Questify.API\Questify.API.csproj --no-restore` — PASS, 0 avisos/erros.
- `git diff --check` — PASS.
- O teste HTTP de recusa de convite expirado verifica `422 Unprocessable Entity` e o código `invitation_expired`.

## Concerns

Não há concerns funcionais conhecidos. Os testes usam as partições de rate limit configuradas pela factory e `FakeTimeProvider` para validar expiração.
