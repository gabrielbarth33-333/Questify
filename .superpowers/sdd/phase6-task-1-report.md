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
- `91dd9f6` — `docs: report phase 6 task 1`

## Testes e validação

1. `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~GroupTests|FullyQualifiedName~GroupMemberTests|FullyQualifiedName~GroupInvitationTests" --no-restore`
   - PASS — 20 testes.
2. `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore`
   - PASS — 533 testes.
3. `dotnet build src\Questify.Domain\Questify.Domain.csproj --no-restore -c Release`
   - PASS — 0 warnings, 0 errors.
4. `git diff --check`
   - PASS.

## Concerns

Nenhuma concern funcional ou de validação conhecida. O ajuste na regra
arquitetural foi necessário porque as assinaturas de quatro parâmetros são
explicitamente exigidas pelo contrato da Task 1.

## Fix da revisão

### Arquivos

- `src/Questify.Domain/Entities/GroupInvitation.cs`
- `tests/Questify.UnitTests/Domain/GroupInvitationTests.cs`
- `tests/Questify.UnitTests/Architecture/QualityRulesTests.cs`

### Alterações

- `Accept` e `Decline` agora rejeitam convites expirados, inclusive no instante
  limite, com `DomainException` de código `invitation_expired`, antes de
  qualquer transição.
- Adicionados testes unitários para aceite e recusa após expiração.
- A exceção arquitetural agora compara `MethodInfo` com as assinaturas exatas
  de `Group.Create`, `Group.Update` e `GroupInvitation.Create`, em vez de
  aprovar qualquer método futuro com esses nomes.

### Comandos e resultados

1. `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~GroupInvitationTests" --no-restore`
   - FAIL esperado antes da correção — 2 testes de expiração falharam.
2. `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~GroupInvitationTests|FullyQualifiedName~QualityRulesTests" --no-restore`
   - PASS — 12 testes.
3. `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore`
   - PASS — 535 testes.
4. `git diff --check`
   - PASS.

Os quatro relatórios SDD pré-existentes foram preservados sem modificação.

## Correção do finding restante

### Arquivos

- `src/Questify.Domain/Entities/GroupInvitation.cs`
- `tests/Questify.UnitTests/Domain/GroupInvitationTests.cs`

### Alterações

- `Accept` e `Decline` agora validam `Status == Pending` antes de verificar
  expiração, garantindo `invitation_not_pending` para convites já `Accepted` ou
  `Declined`, mesmo quando `ExpiresAt` também já passou.
- Adicionados testes unitários para aceite de convite `Accepted` expirado e
  recusa de convite `Declined` expirado, confirmando a precedência
  `invitation_not_pending`.

### Comando e resultado

1. `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore`
   - PASS — 537 testes.
