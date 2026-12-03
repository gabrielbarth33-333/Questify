# Fase 6 — Task 5

## Status

Implementado: listagem de integrantes, remoção pelo líder e saída de integrante comum,
com autorização, exclusão física transacional da associação e preservação do progresso.
Nenhum endpoint HTTP foi adicionado.

## Alterações

- Adicionado `ListGroupMembersUseCase`, que exige integrante e retorna apenas
  projeções públicas do usuário.
- Adicionados `RemoveGroupMemberUseCase` e `LeaveGroupUseCase`, usando
  `GroupAccessService`, `IUnitOfWork` e remoção física pelo repositório.
- Líder não pode ser removido (`cannot_remove_leader`) nem sair
  (`leader_cannot_leave`); integrante sem liderança recebe `403`.
- Recursos invisíveis ou associações removidas retornam `404`.
- `GroupMemberRepository` lista todas as associações existentes e exclui a linha
  diretamente; membros removidos desaparecem das listagens.
- `GroupMember` e o schema não possuem `RemovedAt`; a migration
  `RemoveGroupMemberSoftDeleteFinal` remove a coluna.
- O teste de integração confirma que a mesma chave `(GroupId, UserId)` pode ser
  reinserida após a remoção, sem alterar XP ou progresso.
- Registrados os três use cases no DI.
- Adicionados testes unitários de autorização, líder protegido e transação, além
  de teste PostgreSQL de preservação do progresso.

## Comandos e resultados

- `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~GroupUseCaseTests --no-restore`
  — PASS, 17 testes.
- `dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter FullyQualifiedName~GroupMemberTests -p:NuGetAudit=false`
  — PASS, 1 teste PostgreSQL.
- `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore`
  — PASS, 555 testes.
- `dotnet build 26E4_3.csproj --no-restore`
  — PASS, 0 avisos, 0 erros.
- `dotnet build src\Questify.Infrastructure\Questify.Infrastructure.csproj --no-restore`
  — PASS, 0 avisos, 0 erros.
- A tentativa de integração sem `-p:NuGetAudit=false` foi bloqueada pelo índice
  privado de auditoria NuGet indisponível (`NU1900`).

## Concerns

- O fluxo de convite/reentrada não possui use case implementado nesta base; esta
  alteração apenas permite a futura aceitação por liberar a chave composta após
  a exclusão, sem tocar no histórico de XP, conclusões ou progresso.
- As alterações pré-existentes nos quatro relatórios SDD foram preservadas.
