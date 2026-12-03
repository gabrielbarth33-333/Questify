# Fase 6 — Task 8

## Status

Concluída: contratos HTTP, controllers, mapeamentos e códigos de resposta expostos para grupos, membros, convites enviados e convites recebidos.

## Implementação

- Adicionados `GroupRequests` e `GroupResponses`.
- Adicionados `GroupsController` e `UserInvitationsController` com autenticação, rotas completas e `ProducesResponseType`.
- Adicionadas fachadas de casos de uso para manter os limites de dependências dos controllers.
- Mapeado `group_limit_reached` para HTTP 422; demais conflitos específicos preservam seus códigos e HTTP 409.
- Não foram adicionadas rotas de ranking, conquistas ou atividades de grupo.
- Relatórios SDD existentes foram preservados.

## Validação

- `dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter "FullyQualifiedName~GroupManagementTests|FullyQualifiedName~GroupMemberTests|FullyQualifiedName~GroupInvitationTests"` — PASS (10/10).
- Suíte de integração — PASS (92/92).
- Suíte unitária — PASS (575/575).
- `dotnet build src\Questify.API\Questify.API.csproj --no-restore` — PASS, 0 avisos/erros.
- `git diff --check` — PASS.

## Concerns

Os testes HTTP específicos de `GroupManagementTests` não estão presentes como classe independente no checkout; o filtro executou os testes de membros e convites existentes. Não há concerns funcionais conhecidos.
