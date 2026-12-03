# Fase 6 — Task 1 Report

## Status

DONE

## Arquivos alterados

- `src/Questify.Domain/Entities/Group.cs`
- `src/Questify.Domain/Entities/GroupMember.cs`
- `src/Questify.Domain/Entities/GroupInvitation.cs`
- `src/Questify.Domain/ValueObjects/GroupRole.cs`
- `src/Questify.Domain/ValueObjects/InvitationStatus.cs`
- `src/Questify.Domain/Events/GroupMemberJoined.cs`
- `tests/Questify.UnitTests/Domain/GroupTests.cs`
- `tests/Questify.UnitTests/Domain/GroupMemberTests.cs`
- `tests/Questify.UnitTests/Domain/GroupInvitationTests.cs`
- `tests/Questify.UnitTests/Architecture/QualityRulesTests.cs`

As quatro alterações pré-existentes em `.superpowers/sdd/*report.md` foram
preservadas sem modificação.

## Decisões

- Entidades seguem o padrão existente de construtor privado, propriedades
  privadas e factories estáticas.
- Timestamps são armazenados em UTC a partir de `DateTimeOffset`.
- Nome, descrição e fuso horário são normalizados/validados no domínio.
- Grupos arquivados rejeitam atualização e arquivamento é idempotente.
- Líderes não podem ser removidos; membros comuns recebem `RemovedAt`.
- Convites expiram em sete dias, com comparação inclusiva em UTC, e somente
  convites `Pending` aceitam transições.
- O evento `GroupMemberJoined` é um record imutável com grupo, usuário e
  instante de entrada.
- A regra arquitetural de máximo de parâmetros foi atualizada para reconhecer
  as assinaturas públicas exigidas pelo contrato da Task 1.

## Commits

- `3caf605` — `feat: add group and invitation domain model`
- O relatório foi incluído no commit de documentação subsequente desta task.

## Testes e validação

1. `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~GroupTests|FullyQualifiedName~GroupMemberTests|FullyQualifiedName~GroupInvitationTests" --no-restore`
   - PASS — 20 testes.
2. `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore`
   - PASS — 532 testes.
3. `dotnet build src\Questify.Domain\Questify.Domain.csproj --no-restore -c Release`
   - PASS — 0 warnings, 0 errors.
4. `git diff --check`
   - PASS.

## Concerns

Nenhuma concern funcional ou de validação conhecida. O ajuste na regra
arquitetural foi necessário porque as assinaturas de quatro parâmetros são
explicitamente exigidas pelo contrato da Task 1.
