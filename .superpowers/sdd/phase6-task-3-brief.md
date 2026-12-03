### Task 3: Criar contratos de Application, abstrações e acesso compartilhado

**Files:**
- Create: `src/Questify.Application/DTOs/GroupDtos.cs`
- Create: `src/Questify.Application/Abstractions/IGroupRepository.cs`
- Create: `src/Questify.Application/Abstractions/IGroupMemberRepository.cs`
- Create: `src/Questify.Application/Abstractions/IGroupInvitationRepository.cs`
- Create: `src/Questify.Application/UseCases/Groups/GroupAccessService.cs`
- Test: `tests/Questify.UnitTests/Application/GroupUseCaseTests.cs`

**Interfaces:**
- Consumes: `ICurrentUser`, `IUnitOfWork`, `TimeProvider`, entidades da Task 1 e padrão de exceções `UnauthorizedException`, `NotFoundException`, `ForbiddenException`, `ConflictException` e `ValidationException`.
- Produces: DTOs e contratos usados pelas Tasks 4–7.

Os testes de Application devem usar fakes privados no próprio arquivo,
seguindo o padrão já usado em `CreateActivityUseCaseTests.cs`; não adicionar
uma biblioteca de mocking ao projeto.

- [ ] **Step 1: Definir os contratos públicos**

Adicionar DTOs com estas assinaturas:

```csharp
public sealed record CreateGroupCommand(string Name, string? Description, string TimeZoneId);
public sealed record UpdateGroupCommand(string Name, string? Description, string TimeZoneId);
public sealed record SendGroupInvitationCommand(Guid GroupId, string UsernameOrEmail);
public sealed record GroupResponse(Guid Id, string Name, string? Description, string TimeZoneId, Guid LeaderUserId, DateTime CreatedAt, DateTime UpdatedAt);
public sealed record GroupMemberResponse(Guid UserId, string Username, string DisplayName, GroupRole Role, DateTime JoinedAt);
public sealed record GroupInvitationResponse(Guid Id, Guid GroupId, string GroupName, Guid InvitedUserId, string InvitedUsername, InvitationStatus Status, DateTime CreatedAt, DateTime ExpiresAt, DateTime? RespondedAt);
```

As interfaces devem expor operações pequenas e explícitas:

```csharp
Task<int> CountActiveMembershipsAsync(Guid userId, CancellationToken cancellationToken);
Task AddAsync(Group group, CancellationToken cancellationToken);
Task<Group?> FindVisibleToUserAsync(Guid groupId, Guid userId, CancellationToken cancellationToken);
Task<IReadOnlyList<GroupResponse>> ListVisibleAsync(Guid userId, CancellationToken cancellationToken);
Task<GroupMember?> FindMemberAsync(Guid groupId, Guid userId, CancellationToken cancellationToken);
Task<int> CountMembersAsync(Guid groupId, CancellationToken cancellationToken);
Task AddAsync(GroupMember member, CancellationToken cancellationToken);
Task RemoveAsync(GroupMember member, CancellationToken cancellationToken);
Task<GroupInvitation?> FindPendingForUpdateAsync(Guid invitationId, Guid invitedUserId, CancellationToken cancellationToken);
Task<bool> ExistsPendingAsync(Guid groupId, Guid invitedUserId, CancellationToken cancellationToken);
```

- [ ] **Step 2: Escrever testes para autenticação, visibilidade e autorização**

```csharp
[Fact]
public async Task Group_access_requires_authentication()
{
    var currentUser = CurrentUser.Unauthenticated();
    var sut = CreateAccessService(currentUser);

    var action = () => sut.RequireAuthenticatedUser();

    await action.Should().ThrowAsync<UnauthorizedException>();
}

[Fact]
public async Task Non_member_group_lookup_is_not_found()
{
    var repository = new FakeGroupRepository
    {
        VisibleGroup = null
    };
    var sut = CreateAccessService(repository);

    var action = () => sut.RequireVisibleGroupAsync(Guid.NewGuid(), CancellationToken.None);

    await action.Should().ThrowAsync<NotFoundException>();
}
```

- [ ] **Step 3: Implementar DTOs, interfaces e `GroupAccessService`**

`GroupAccessService` deve centralizar somente autenticação, carregamento de grupo ativo, exigência de membro e exigência de líder. Não deve conter regras de convite nem persistência além das queries recebidas pelas abstrações. Recursos arquivados devem resultar em `NotFoundException("not_found", "Recurso não encontrado")`.

- [ ] **Step 4: Executar os testes**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~GroupUseCaseTests
```

Expected: PASS.

- [ ] **Step 5: Commitar os contratos**

```powershell
git add src\Questify.Application tests\Questify.UnitTests\Application\GroupUseCaseTests.cs
git commit -m "feat: define group application contracts`n`nCo-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>"
```

---
