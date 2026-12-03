# Fase 6 — Task 3: Contratos de Application e acesso compartilhado

## Status

DONE

## Arquivos criados

- `src/Questify.Application/DTOs/GroupDtos.cs`
- `src/Questify.Application/Abstractions/IGroupRepository.cs`
- `src/Questify.Application/Abstractions/IGroupMemberRepository.cs`
- `src/Questify.Application/Abstractions/IGroupInvitationRepository.cs`
- `src/Questify.Application/UseCases/Groups/GroupAccessService.cs`
- `tests/Questify.UnitTests/Application/GroupUseCaseTests.cs`

## Implementação

- Adicionados os seis DTOs públicos definidos no brief, usando os value
  objects `GroupRole` e `InvitationStatus`.
- Criadas abstrações pequenas para grupos, integrantes e convites, com as
  operações explicitamente requeridas pelas Tasks 4–7.
- `GroupAccessService` agora centraliza:
  - exigência de usuário autenticado;
  - carregamento de grupo visível e ativo;
  - exigência de integrante ativo;
  - exigência de líder.
- Grupos arquivados e grupos não visíveis retornam
  `NotFoundException("not_found", "Recurso não encontrado")`.
- Falhas de associação ou de papel de líder retornam `ForbiddenException`.
- `IUserRepository` não foi alterada; `FindByLoginAsync` permanece disponível
  para uso pelas Tasks de convite.
- Os testes usam fakes privados no arquivo, sem biblioteca de mocking.

## Testes e validação

1. `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~GroupUseCaseTests --no-restore`
   - PASS — 7 testes.
2. `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore`
   - PASS — 547 testes.
3. `dotnet build src\Questify.API\Questify.API.csproj --no-restore -c Release`
   - PASS — 0 warnings, 0 errors.
4. `git diff --check`
   - PASS.

Os relatórios SDD modificados previamente e as alterações das Tasks 1–2
permaneceram intactos.

## Concerns

Nenhuma concern funcional ou de validação conhecida. A validação contra um
banco real não faz parte do escopo desta task.
