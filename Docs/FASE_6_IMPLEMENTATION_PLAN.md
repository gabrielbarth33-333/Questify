# Fase 6 — Grupos, integrantes e convites — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implementar grupos privados, integrantes, convites, limites, autorização, arquivamento e o evento `GroupMemberJoined` para a primeira entrega da Questify.

**Architecture:** A implementação seguirá fatias verticais independentes, preservando a separação Clean Architecture existente. Entidades e eventos ficarão no domínio; casos de uso e DTOs na Application; EF Core, repositórios e migration na Infrastructure; controllers e contratos HTTP na API. Operações de criação e aceite usarão `IUnitOfWork` para persistir estado relacionado atomicamente e publicarão eventos somente após o commit, conforme a Fase 4.

**Tech Stack:** .NET 8, C# nullable, ASP.NET Core, EF Core 8, PostgreSQL/Npgsql, xUnit, Moq, Testcontainers, FluentValidation, `TimeProvider` e `FakeTimeProvider`.

## Global Constraints

- Manter a primeira entrega limitada às Fases 0–4, 6, 7 e 9; Fases 5 (conquistas) e 8 (ranking) permanecem adiadas.
- Não implementar nesta fase atividades de grupo, grupos públicos, links de convite, múltiplos administradores ou transferência de liderança.
- Não usar `DateTime.Now` nem `DateTime.UtcNow`; todo instante atual deve vir de `TimeProvider.GetUtcNow()`.
- Grupo arquivado deve ser tratado como recurso não visível nas operações normais e não pode aceitar convites ou novos integrantes.
- Cada grupo ativo deve ter exatamente um líder; o líder não pode sair nem ser removido.
- O limite de convite é de sete dias, calculado no momento da criação e reavaliado na leitura/tentativa de resposta; não criar job de expiração.
- O alvo do convite é localizado por `usernameOrEmail`, sem expor dados de usuários a terceiros.
- Recursos não visíveis retornam `404 not_found`; integrante sem permissão de líder retorna `403 forbidden`.
- Consultas de leitura devem usar projeções e `AsNoTracking()`.
- Toda operação pública deve aceitar e propagar `CancellationToken`.
- A implementação deve preservar conclusões, XP e progresso quando um integrante sair ou for removido.
- Todo commit desta fase deve ser pequeno, executável e incluir testes da fatia correspondente.

---

## Mapeamento de arquivos e responsabilidades

### Domínio

- Create: `src/Questify.Domain/Entities/Group.cs` — identidade, dados do grupo, arquivamento e atualização.
- Create: `src/Questify.Domain/Entities/GroupMember.cs` — associação, papel e data de entrada.
- Create: `src/Questify.Domain/Entities/GroupInvitation.cs` — ciclo de vida do convite e expiração.
- Create: `src/Questify.Domain/ValueObjects/GroupRole.cs` — enum `Leader|Member`.
- Create: `src/Questify.Domain/ValueObjects/InvitationStatus.cs` — enum `Pending|Accepted|Declined|Cancelled`.
- Create: `src/Questify.Domain/Events/GroupMemberJoined.cs` — evento pós-commit.
- Use: `src/Questify.Domain/Exceptions/DomainException.cs` — reutilizar o contrato existente para invariantes novas; não alterar o arquivo.

### Application

- Create: `src/Questify.Application/DTOs/GroupDtos.cs` — comandos, queries e respostas públicas.
- Create: `src/Questify.Application/Abstractions/IGroupRepository.cs` — persistência e consultas de grupos.
- Create: `src/Questify.Application/Abstractions/IGroupMemberRepository.cs` — persistência e consultas de integrantes.
- Create: `src/Questify.Application/Abstractions/IGroupInvitationRepository.cs` — persistência e consultas de convites.
- Create: `src/Questify.Application/UseCases/Groups/GroupAccessService.cs` — carregamento de grupo ativo e autorização de líder/integrante.
- Create: `src/Questify.Application/UseCases/Groups/CreateGroupUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/GetGroupUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/ListGroupsUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/UpdateGroupUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/ArchiveGroupUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/ListGroupMembersUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/RemoveGroupMemberUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/LeaveGroupUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/SendGroupInvitationUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/ListSentInvitationsUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/CancelGroupInvitationUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/ListReceivedInvitationsUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/AcceptGroupInvitationUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/DeclineGroupInvitationUseCase.cs`
- Modify: `src/Questify.Application/DependencyInjection.cs` — registrar os casos de uso e abstrações auxiliares.
- Use: `src/Questify.Domain/Interfaces/IUserRepository.cs` — reutilizar `FindByLoginAsync` para localizar username ou e-mail; a contagem de grupos ficará em `IGroupMemberRepository`.

### Infrastructure

- Modify: `src/Questify.Infrastructure/Data/QuestifyDbContext.cs` — adicionar `DbSet<Group>`, `DbSet<GroupMember>` e `DbSet<GroupInvitation>`.
- Create: `src/Questify.Infrastructure/Data/Configurations/GroupConfiguration.cs`
- Create: `src/Questify.Infrastructure/Data/Configurations/GroupMemberConfiguration.cs`
- Create: `src/Questify.Infrastructure/Data/Configurations/GroupInvitationConfiguration.cs`
- Create: `src/Questify.Infrastructure/Repositories/GroupRepository.cs`
- Create: `src/Questify.Infrastructure/Repositories/GroupMemberRepository.cs`
- Create: `src/Questify.Infrastructure/Repositories/GroupInvitationRepository.cs`
- Modify: `src/Questify.Infrastructure/DependencyInjection.cs` — registrar repositórios.
- Create: `src/Questify.Infrastructure/Migrations/20261203_AddGroupsAndInvitations.cs`
- Create: `src/Questify.Infrastructure/Migrations/20261203_AddGroupsAndInvitations.Designer.cs`
- Modify: `src/Questify.Infrastructure/Migrations/QuestifyDbContextModelSnapshot.cs` — gerado pelo EF Core.

### API

- Create: `src/Questify.API/Contracts/Groups/GroupRequests.cs` — requests de criação, atualização e convite.
- Create: `src/Questify.API/Contracts/Groups/GroupResponses.cs` — responses de grupo, integrante e convite.
- Create: `src/Questify.API/Controllers/GroupsController.cs` — rotas `/api/v1/groups`.
- Create: `src/Questify.API/Controllers/UserInvitationsController.cs` — rotas `/api/v1/users/me/invitations`.

### Testes

- Create: `tests/Questify.UnitTests/Domain/GroupTests.cs`
- Create: `tests/Questify.UnitTests/Domain/GroupMemberTests.cs`
- Create: `tests/Questify.UnitTests/Domain/GroupInvitationTests.cs`
- Create: `tests/Questify.UnitTests/Application/GroupUseCaseTests.cs`
- Create: `tests/Questify.UnitTests/Application/GroupInvitationUseCaseTests.cs`
- Create: `tests/Questify.UnitTests/Infrastructure/GroupMappingTests.cs`
- Create: `tests/Questify.IntegrationTests/GroupManagementTests.cs`
- Create: `tests/Questify.IntegrationTests/GroupMemberTests.cs`
- Create: `tests/Questify.IntegrationTests/GroupInvitationTests.cs`
- Modify: `tests/Questify.IntegrationTests/HealthTests.cs` — reutilizar a factory, `FakeTimeProvider` e a criação de clientes com partição de rate limiter.

---

### Task 1: Criar entidades, enums e evento de domínio

**Files:**
- Create: `src/Questify.Domain/ValueObjects/GroupRole.cs`
- Create: `src/Questify.Domain/ValueObjects/InvitationStatus.cs`
- Create: `src/Questify.Domain/Entities/Group.cs`
- Create: `src/Questify.Domain/Entities/GroupMember.cs`
- Create: `src/Questify.Domain/Entities/GroupInvitation.cs`
- Create: `src/Questify.Domain/Events/GroupMemberJoined.cs`
- Test: `tests/Questify.UnitTests/Domain/GroupTests.cs`
- Test: `tests/Questify.UnitTests/Domain/GroupMemberTests.cs`
- Test: `tests/Questify.UnitTests/Domain/GroupInvitationTests.cs`

**Interfaces:**
- Consumes: `DateTimeOffset now`, validação de domínio existente e o padrão de entidades com construtor privado e factories estáticas.
- Produces: `Group.Create`, `Group.Update`, `Group.Archive`, `GroupMember.CreateLeader`, `GroupMember.CreateMember`, `GroupInvitation.Create`, `GroupInvitation.Accept`, `GroupInvitation.Decline`, `GroupInvitation.Cancel`, `GroupInvitation.IsExpired` e `GroupMemberJoined`.

- [ ] **Step 1: Escrever os testes de domínio que falham**

```csharp
[Fact]
public void Create_group_creates_a_leader_member_with_group_identity()
{
    var now = new DateTimeOffset(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);
    var group = Group.Create(" Estudos ", "Plano semanal", "America/Sao_Paulo", now);
    var leader = GroupMember.CreateLeader(group.Id, Guid.NewGuid(), now);

    group.Name.Should().Be("Estudos");
    group.Description.Should().Be("Plano semanal");
    group.TimeZoneId.Should().Be("America/Sao_Paulo");
    leader.Role.Should().Be(GroupRole.Leader);
    leader.GroupId.Should().Be(group.Id);
}

[Fact]
public void Archived_group_cannot_be_updated_or_invited()
{
    var now = new DateTimeOffset(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);
    var group = Group.Create("Estudos", null, "UTC", now);
    group.Archive(now);

    var update = () => group.Update("Novo nome", null, "UTC", now);

    update.Should().Throw<DomainException>().Which.Code.Should().Be("group_archived");
}

[Fact]
public void Leader_cannot_leave_or_be_removed()
{
    var member = GroupMember.CreateLeader(
        Guid.NewGuid(),
        Guid.NewGuid(),
        new DateTimeOffset(2026, 1, 10, 12, 0, 0, TimeSpan.Zero));

    var leave = () => member.Remove(new DateTimeOffset(2026, 1, 10, 12, 0, 0, TimeSpan.Zero));

    leave.Should().Throw<DomainException>().Which.Code.Should().Be("leader_cannot_leave");
}

[Fact]
public void Invitation_expires_after_seven_days_and_acceptance_changes_status()
{
    var created = new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    var invitation = GroupInvitation.Create(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), created);

    invitation.IsExpired(created.AddDays(7).AddTicks(-1)).Should().BeFalse();
    invitation.IsExpired(created.AddDays(7)).Should().BeTrue();
    invitation.Accept(created.AddDays(1));
    invitation.Status.Should().Be(InvitationStatus.Accepted);
}
```

- [ ] **Step 2: Executar os testes para confirmar a falha**

Run:

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~GroupTests|FullyQualifiedName~GroupMemberTests|FullyQualifiedName~GroupInvitationTests"
```

Expected: FAIL because the new domain types and transitions do not exist.

- [ ] **Step 3: Implementar as invariantes mínimas**

Use enums com os valores exatos `Leader`, `Member`, `Pending`, `Accepted`, `Declined` e `Cancelled`. As entidades devem:

```csharp
public static Group Create(string name, string? description, string timeZoneId, DateTimeOffset now);
public void Update(string name, string? description, string timeZoneId, DateTimeOffset now);
public void Archive(DateTimeOffset now);

public static GroupMember CreateLeader(Guid groupId, Guid userId, DateTimeOffset now);
public static GroupMember CreateMember(Guid groupId, Guid userId, DateTimeOffset now);
public void Remove(DateTimeOffset now);

public static GroupInvitation Create(Guid groupId, Guid invitedUserId, Guid invitedByUserId, DateTimeOffset now);
public bool IsExpired(DateTimeOffset now);
public void Accept(DateTimeOffset now);
public void Decline(DateTimeOffset now);
public void Cancel(DateTimeOffset now);
```

Validar no domínio nome entre 3 e 60 caracteres, descrição até 500 caracteres, fuso horário existente e estado arquivado antes de atualização. O convite deve rejeitar qualquer transição que não parta de `Pending` com `invitation_not_pending`; `IsExpired` deve comparar `now.UtcDateTime >= ExpiresAt`.

- [ ] **Step 4: Executar os testes para confirmar a aprovação**

Run the same `dotnet test` command. Expected: PASS for all new domain tests and no regression in existing unit tests.

- [ ] **Step 5: Commitar a fatia**

```powershell
git add src\Questify.Domain tests\Questify.UnitTests\Domain\GroupTests.cs tests\Questify.UnitTests\Domain\GroupMemberTests.cs tests\Questify.UnitTests\Domain\GroupInvitationTests.cs
git commit -m "feat: add group and invitation domain model`n`nCo-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>"
```

---

### Task 2: Mapear grupos, integrantes e convites no EF Core

**Files:**
- Modify: `src/Questify.Infrastructure/Data/QuestifyDbContext.cs`
- Create: `src/Questify.Infrastructure/Data/Configurations/GroupConfiguration.cs`
- Create: `src/Questify.Infrastructure/Data/Configurations/GroupMemberConfiguration.cs`
- Create: `src/Questify.Infrastructure/Data/Configurations/GroupInvitationConfiguration.cs`
- Create: `src/Questify.Infrastructure/Migrations/20261203_AddGroupsAndInvitations.cs`
- Create: `src/Questify.Infrastructure/Migrations/20261203_AddGroupsAndInvitations.Designer.cs`
- Modify: `src/Questify.Infrastructure/Migrations/QuestifyDbContextModelSnapshot.cs`
- Test: `tests/Questify.UnitTests/Infrastructure/GroupMappingTests.cs`

**Interfaces:**
- Consumes: entidades da Task 1 e o padrão de `IEntityTypeConfiguration<T>` existente.
- Produces: tabelas `groups`, `group_members`, `group_invitations`, chaves estrangeiras, índices parciais e `QuestifyDbContext` pronto para os repositórios.

- [ ] **Step 1: Escrever testes de mapeamento que falham**

```csharp
[Fact]
public void Group_model_has_required_columns_and_partial_leader_index()
{
    using var context = CreateContext();
    var entity = context.Model.FindEntityType(typeof(Group));

    entity.Should().NotBeNull();
    entity!.FindProperty(nameof(Group.Name))!.IsNullable.Should().BeFalse();
    entity.FindProperty(nameof(Group.Description))!.IsNullable.Should().BeTrue();
    entity.GetIndexes().Should().Contain(index =>
        index.Properties.Select(property => property.Name)
            .SequenceEqual(new[] { "GroupId", "Role" }));
}

[Fact]
public void Invitation_model_has_unique_pending_group_user_index()
{
    using var context = CreateContext();
    var entity = context.Model.FindEntityType(typeof(GroupInvitation));

    entity!.GetIndexes().Should().Contain(index =>
        index.Properties.Select(property => property.Name)
            .SequenceEqual(new[] { "GroupId", "InvitedUserId" })
        && index.IsUnique);
}
```

- [ ] **Step 2: Executar o teste para confirmar a falha**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~GroupMappingTests
```

Expected: FAIL because the entities are not registered or configured.

- [ ] **Step 3: Adicionar `DbSet`s e configurações**

Adicionar ao contexto:

```csharp
public DbSet<Group> Groups => Set<Group>();
public DbSet<GroupMember> GroupMembers => Set<GroupMember>();
public DbSet<GroupInvitation> GroupInvitations => Set<GroupInvitation>();
```

Configurar:

```csharp
builder.ToTable("groups");
builder.HasKey(group => group.Id);
builder.Property(group => group.Name).HasMaxLength(60).IsRequired();
builder.Property(group => group.Description).HasMaxLength(500);
builder.Property(group => group.TimeZoneId).HasMaxLength(100).IsRequired();
builder.Property(group => group.ArchivedAt);
builder.HasIndex(group => group.ArchivedAt);
```

Usar chave composta `(GroupId, UserId)` para `GroupMember`, enum armazenado como string, `HasOne<Group>().WithMany().OnDelete(DeleteBehavior.Cascade)` e índice único filtrado para um líder por grupo: `HasFilter("\"role\" = 'Leader'")`. Para convites, configurar `ExpiresAt`, `RespondedAt`, `Status` como string e índice único filtrado `(GroupId, InvitedUserId)` com `HasFilter("\"status\" = 'Pending'")`. As FKs para usuário devem usar `Restrict` ou `NoAction` para preservar usuários e histórico.

- [ ] **Step 4: Gerar a migration e validar o modelo**

```powershell
dotnet ef migrations add AddGroupsAndInvitations --project src\Questify.Infrastructure --startup-project src\Questify.API --output-dir Migrations
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~GroupMappingTests
```

Expected: migration `20261203_AddGroupsAndInvitations` cria as três tabelas, a chave composta, as FKs e os dois índices filtrados; mapping tests PASS.

- [ ] **Step 5: Commitar a persistência**

```powershell
git add src\Questify.Infrastructure\Data src\Questify.Infrastructure\Migrations tests\Questify.UnitTests\Infrastructure\GroupMappingTests.cs
git commit -m "feat: map groups and invitations in persistence`n`nCo-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>"
```

---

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
Task<int> CountActiveOwnedGroupsAsync(Guid userId, CancellationToken cancellationToken);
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

### Task 4: Implementar repositórios e criação/consulta/edição/arquivamento de grupos

**Files:**
- Create: `src/Questify.Infrastructure/Repositories/GroupRepository.cs`
- Create: `src/Questify.Infrastructure/Repositories/GroupMemberRepository.cs`
- Create: `src/Questify.Infrastructure/Repositories/GroupInvitationRepository.cs`
- Modify: `src/Questify.Infrastructure/DependencyInjection.cs`
- Create: `src/Questify.Application/UseCases/Groups/CreateGroupUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/GetGroupUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/ListGroupsUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/UpdateGroupUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/ArchiveGroupUseCase.cs`
- Modify: `src/Questify.Application/DependencyInjection.cs`
- Test: `tests/Questify.UnitTests/Application/GroupUseCaseTests.cs`

**Interfaces:**
- Consumes: `GroupAccessService`, repositórios da Task 3, `IUserRepository`, `IUnitOfWork` e `TimeProvider`.
- Produces: criação atômica de grupo + líder e respostas de grupos visíveis para as Tasks 5–7.

Os testes de Application devem reutilizar fakes privados com contadores de
chamadas e estado configurável, seguindo o padrão existente; não adicionar
uma biblioteca de mocking.

- [ ] **Step 1: Escrever testes de casos de uso que falham**

Cobrir:

```csharp
[Fact]
public async Task Create_group_persists_group_and_leader_in_one_transaction()
{
    var unitOfWork = new FakeUnitOfWork();
    var groups = new FakeGroupRepository();
    var members = new FakeGroupMemberRepository();
    var sut = CreateCreateGroupUseCase(groups, members, unitOfWork);

    var result = await sut.ExecuteAsync(
        new CreateGroupCommand("Estudos", null, "UTC"),
        CancellationToken.None);

    Assert.Equal(1, unitOfWork.TransactionCallCount);
    result.Name.Should().Be("Estudos");
}

[Fact]
public async Task Create_group_rejects_the_group_limit()
{
    var groups = new FakeGroupRepository
    {
        ActiveGroupCount = 10
    };
    var sut = CreateCreateGroupUseCase(groups);

    var action = () => sut.ExecuteAsync(
        new CreateGroupCommand("Estudos", null, "UTC"),
        CancellationToken.None);

    await action.Should().ThrowAsync<ConflictException>()
        .Where(exception => exception.Code == "group_limit_reached");
}
```

- [ ] **Step 2: Executar os testes e confirmar a falha**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~GroupUseCaseTests
```

Expected: FAIL because use cases and repositories are absent.

- [ ] **Step 3: Implementar repositórios com projeção de leitura**

Usar `AsNoTracking()` nas listagens e respostas projetadas. `CreateGroupUseCase` deve:

```csharp
var group = Group.Create(command.Name, command.Description, command.TimeZoneId, now);
var leader = GroupMember.CreateLeader(group.Id, currentUser.UserId, now);
await unitOfWork.ExecuteInTransactionAsync(async token =>
{
    await groups.AddAsync(group, token);
    await members.AddAsync(leader, token);
}, cancellationToken);
await eventDispatcher.PublishAsync(new GroupMemberJoined(...), cancellationToken);
```

O limite de grupos deve ser `10` (`Limits:MaxGroupsPerUser`) e lançar `group_limit_reached`; o limite de membros deve ser `30` (`Limits:MaxMembersPerGroup`) e lançar `group_full`. `GetGroupUseCase` e `ListGroupsUseCase` devem mostrar somente grupos ativos nos quais o usuário participa. `UpdateGroupUseCase` e `ArchiveGroupUseCase` exigem líder; um grupo já arquivado deve ser tratado como `404 not_found`.

- [ ] **Step 4: Executar testes unitários e de compilação**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~GroupUseCaseTests
dotnet build Questify.sln --no-restore
```

Expected: PASS and zero warnings/errors.

- [ ] **Step 5: Commitar a fatia de grupos**

```powershell
git add src\Questify.Application src\Questify.Infrastructure tests\Questify.UnitTests\Application\GroupUseCaseTests.cs
git commit -m "feat: add group management use cases`n`nCo-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>"
```

---

### Task 5: Implementar membros, remoção, saída e preservação do histórico

**Files:**
- Create: `src/Questify.Application/UseCases/Groups/ListGroupMembersUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/RemoveGroupMemberUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/LeaveGroupUseCase.cs`
- Modify: `src/Questify.Application/DependencyInjection.cs`
- Modify: `src/Questify.Infrastructure/Repositories/GroupMemberRepository.cs`
- Test: `tests/Questify.UnitTests/Application/GroupUseCaseTests.cs`
- Test: `tests/Questify.IntegrationTests/GroupMemberTests.cs`

**Interfaces:**
- Consumes: `GroupAccessService`, `IGroupMemberRepository` e `IUnitOfWork`.
- Produces: listagem de integrantes e operações transacionais de remoção/saída.

- [ ] **Step 1: Escrever testes unitários para autorização e líder protegido**

```csharp
[Theory]
[InlineData("remove")]
[InlineData("leave")]
public async Task Leader_operations_are_rejected(string operation)
{
    var sut = CreateMemberUseCasesWithLeader();
    var action = operation == "remove"
        ? () => sut.RemoveAsync(Guid.NewGuid(), currentUser.UserId, CancellationToken.None)
        : () => sut.LeaveAsync(Guid.NewGuid(), CancellationToken.None);

    await action.Should().ThrowAsync<ConflictException>()
        .Where(exception => exception.Code is "cannot_remove_leader" or "leader_cannot_leave");
}

[Fact]
public async Task Non_leader_cannot_remove_a_member()
{
    var sut = CreateMemberUseCasesAsMember();

    var action = () => sut.RemoveAsync(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None);

    await action.Should().ThrowAsync<ForbiddenException>();
}
```

- [ ] **Step 2: Implementar listagem, remoção e saída**

`ListGroupMembersUseCase` exige apenas membro e retorna projeções de usuário sem senha. `RemoveGroupMemberUseCase` exige líder, carrega o alvo no mesmo grupo, rejeita líder com `cannot_remove_leader` e remove apenas a associação. `LeaveGroupUseCase` exige membro, rejeita papel `Leader` com `leader_cannot_leave` e remove a associação. Ambos devem executar a exclusão dentro de `IUnitOfWork`.

- [ ] **Step 3: Escrever integração do fluxo de reentrada e preservação**

```csharp
[Fact]
public async Task Removed_member_can_rejoin_after_a_new_invitation_without_losing_progress()
{
    var leader = await RegisterAndLoginAsync("leader");
    var member = await RegisterAndLoginAsync("member");
    var group = await CreateGroupAsync(leader, "Estudos");

    await InviteAndAcceptAsync(leader, member, group.Id);
    await RemoveMemberAsync(leader, member, group.Id);

    var progressBefore = await GetProgressAsync(member);
    await InviteAndAcceptAsync(leader, member, group.Id);
    var progressAfter = await GetProgressAsync(member);

    progressAfter.TotalXp.Should().Be(progressBefore.TotalXp);
    progressAfter.CurrentStreak.Should().Be(progressBefore.CurrentStreak);
}
```

- [ ] **Step 4: Executar testes**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~GroupUseCaseTests
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter FullyQualifiedName~GroupMemberTests
```

Expected: PASS; remoção não altera tabelas de progresso, conclusões ou XP.

- [ ] **Step 5: Commitar a fatia de membros**

```powershell
git add src\Questify.Application src\Questify.Infrastructure tests\Questify.UnitTests\Application\GroupUseCaseTests.cs tests\Questify.IntegrationTests\GroupMemberTests.cs
git commit -m "feat: add group member management`n`nCo-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>"
```

---

### Task 6: Implementar convites enviados e recebidos

**Files:**
- Create: `src/Questify.Application/UseCases/Groups/SendGroupInvitationUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/ListSentInvitationsUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/CancelGroupInvitationUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/ListReceivedInvitationsUseCase.cs`
- Create: `src/Questify.Application/UseCases/Groups/DeclineGroupInvitationUseCase.cs`
- Modify: `src/Questify.Infrastructure/Repositories/GroupInvitationRepository.cs`
- Modify: `src/Questify.Application/DependencyInjection.cs`
- Test: `tests/Questify.UnitTests/Application/GroupInvitationUseCaseTests.cs`
- Test: `tests/Questify.IntegrationTests/GroupInvitationTests.cs`

**Interfaces:**
- Consumes: `GroupAccessService`, `IGroupInvitationRepository`, `IGroupMemberRepository`, `IUserRepository`, `TimeProvider` e limites de domínio.
- Produces: convite pendente, listagens, cancelamento e recusa; aceite será concluído na Task 7.

- [ ] **Step 1: Escrever testes de regras de convite**

```csharp
[Theory]
[InlineData("already_member")]
[InlineData("invitation_already_pending")]
[InlineData("group_full")]
public async Task Send_invitation_rejects_domain_conflicts(string code)
{
    var context = CreateInvitationContextForConflict(code);
    var action = () => context.Sut.ExecuteAsync(
        new SendGroupInvitationCommand(context.GroupId, context.Target),
        CancellationToken.None);

    await action.Should().ThrowAsync<ConflictException>()
        .Where(exception => exception.Code == code);
}

[Fact]
public async Task Expired_invitation_is_not_listed_as_pending()
{
    var clock = new FakeTimeProvider(new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero));
    var invitations = CreateInvitationRepositoryWithExpiredInvitation();
    var sut = CreateListReceivedUseCase(clock, invitations);

    var result = await sut.ExecuteAsync(CancellationToken.None);

    result.Should().BeEmpty();
}
```

- [ ] **Step 2: Implementar envio, listagens, cancelamento e recusa**

`SendGroupInvitationUseCase` deve exigir líder, procurar o alvo por username/e-mail normalizado, rejeitar alvo inexistente como `not_found`, verificar participação, duplicidade pendente e limite do grupo, criar `ExpiresAt = now.UtcDateTime.AddDays(7)` e persistir. `ListSentInvitationsUseCase` retorna somente convites do grupo solicitado e exige líder. `CancelGroupInvitationUseCase` exige o grupo líder e status `Pending`. `ListReceivedInvitationsUseCase` retorna apenas convites do usuário autenticado que ainda não expiraram. `DeclineGroupInvitationUseCase` deve localizar o convite pelo usuário convidado e transformar status pendente em `Declined`; convite expirado retorna `invitation_expired`.

- [ ] **Step 3: Escrever integração dos fluxos enviados/recebidos**

Cobrir criação por líder, `404` para usuário inexistente, `403` para integrante comum, `409` para duplicidade, `422` para grupo cheio, cancelamento pelo líder, recusa pelo convidado e ocultação do convite para usuário não convidado.

- [ ] **Step 4: Executar os testes**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~GroupInvitationUseCaseTests
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter FullyQualifiedName~GroupInvitationTests
```

Expected: PASS.

- [ ] **Step 5: Commitar a fatia de convites**

```powershell
git add src\Questify.Application src\Questify.Infrastructure tests\Questify.UnitTests\Application\GroupInvitationUseCaseTests.cs tests\Questify.IntegrationTests\GroupInvitationTests.cs
git commit -m "feat: add group invitation flows`n`nCo-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>"
```

---

### Task 7: Implementar aceite concorrente, evento pós-commit e limites

**Files:**
- Create: `src/Questify.Application/UseCases/Groups/AcceptGroupInvitationUseCase.cs`
- Modify: `src/Questify.Infrastructure/Repositories/GroupInvitationRepository.cs`
- Modify: `src/Questify.Infrastructure/Repositories/GroupMemberRepository.cs`
- Modify: `src/Questify.Application/DependencyInjection.cs`
- Test: `tests/Questify.UnitTests/Application/GroupInvitationUseCaseTests.cs`
- Test: `tests/Questify.UnitTests/Application/EventDispatcherTests.cs`
- Test: `tests/Questify.IntegrationTests/GroupInvitationTests.cs`

**Interfaces:**
- Consumes: `FindPendingForUpdateAsync`, `IUnitOfWork`, `IEventDispatcher`, `TimeProvider`, limites de membros/grupos e o evento da Task 1.
- Produces: aceite atômico, `GroupMemberJoined` emitido após commit e comportamento determinístico sob concorrência.

Os testes devem usar fakes privados para `IUnitOfWork` e `IEventDispatcher`,
registrando o evento publicado e o número de transações, sem nova dependência
de mocking.

- [ ] **Step 1: Escrever testes de aceite**

```csharp
[Fact]
public async Task Accept_invitation_adds_member_and_marks_invitation_accepted_in_one_transaction()
{
    var unitOfWork = new FakeUnitOfWork();
    var dispatcher = new FakeEventDispatcher();
    var invitation = PendingInvitation();
    var sut = CreateAcceptUseCase(invitation, unitOfWork, dispatcher);

    var result = await sut.ExecuteAsync(invitation.Id, CancellationToken.None);

    result.Status.Should().Be(InvitationStatus.Accepted);
    Assert.Equal(1, unitOfWork.TransactionCallCount);
    Assert.Equal(invitation.InvitedUserId, dispatcher.PublishedEvent!.UserId);
}

[Fact]
public async Task Accept_expired_invitation_returns_invitation_expired()
{
    var clock = new FakeTimeProvider(new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero));
    var invitation = PendingInvitation(createdAt: clock.GetUtcNow().AddDays(-8));
    var sut = CreateAcceptUseCase(invitation, clock);

    var action = () => sut.ExecuteAsync(invitation.Id, CancellationToken.None);

    await action.Should().ThrowAsync<ConflictException>()
        .Where(exception => exception.Code == "invitation_expired");
}
```

- [ ] **Step 2: Implementar o fluxo transacional**

O caso de uso deve:

```csharp
var invitation = await invitations.FindPendingForUpdateAsync(
    invitationId, currentUser.UserId, cancellationToken)
    ?? throw new NotFoundException("not_found", "Recurso não encontrado.");

if (invitation.IsExpired(now))
    throw new ConflictException("invitation_expired", "O convite expirou.");

await EnsureUserGroupLimitAsync(currentUser.UserId, cancellationToken);
await EnsureGroupMemberLimitAsync(invitation.GroupId, cancellationToken);

var member = GroupMember.CreateMember(invitation.GroupId, currentUser.UserId, now);
await unitOfWork.ExecuteInTransactionAsync(async token =>
{
    await members.AddAsync(member, token);
    invitation.Accept(now);
    await invitations.UpdateAsync(invitation, token);
}, cancellationToken);

await dispatcher.PublishAsync(
    new GroupMemberJoined(invitation.GroupId, currentUser.UserId, now.UtcDateTime),
    cancellationToken);
```

O lock de aceite deve usar `SELECT ... FOR UPDATE` e as constraints do banco continuam sendo a proteção final. Classificar violação de índice pendente/associação duplicada como conflito de negócio, sem converter falhas genéricas em sucesso. O handler de conquistas não deve ser criado nesta fase.

- [ ] **Step 3: Escrever testes de concorrência**

Criar duas tarefas de aceite para o mesmo convite com `Task.WhenAll`; exigir exatamente um `Accepted`, uma linha `group_members` e uma resposta de conflito ou `not_found` para a segunda operação. Criar também dois convites concorrentes para o mesmo grupo/usuário e exigir que o índice parcial permita apenas um pendente.

- [ ] **Step 4: Executar os testes**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~GroupInvitationUseCaseTests
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter FullyQualifiedName~GroupInvitationTests
```

Expected: PASS; evento somente depois do commit e nunca para uma transação abortada.

- [ ] **Step 5: Commitar aceite e concorrência**

```powershell
git add src\Questify.Application src\Questify.Infrastructure tests\Questify.UnitTests tests\Questify.IntegrationTests
git commit -m "feat: add atomic group invitation acceptance`n`nCo-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>"
```

---

### Task 8: Expor os contratos HTTP e controllers

**Files:**
- Create: `src/Questify.API/Contracts/Groups/GroupRequests.cs`
- Create: `src/Questify.API/Contracts/Groups/GroupResponses.cs`
- Create: `src/Questify.API/Controllers/GroupsController.cs`
- Create: `src/Questify.API/Controllers/UserInvitationsController.cs`
- Modify: `src/Questify.API/Middleware/ExceptionHandlingMiddleware.cs` — somente se novos códigos precisarem de mapeamento HTTP explícito.
- Test: `tests/Questify.IntegrationTests/GroupManagementTests.cs`
- Test: `tests/Questify.IntegrationTests/GroupMemberTests.cs`
- Test: `tests/Questify.IntegrationTests/GroupInvitationTests.cs`

**Interfaces:**
- Consumes: casos de uso das Tasks 4–7 e contratos de erro da API.
- Produces: as rotas públicas completas da Fase 6.

- [ ] **Step 1: Definir requests/responses**

```csharp
public sealed record CreateGroupRequest(string Name, string? Description, string TimeZoneId);
public sealed record UpdateGroupRequest(string Name, string? Description, string TimeZoneId);
public sealed record SendInvitationRequest(string UsernameOrEmail);
public sealed record GroupResponse(Guid Id, string Name, string? Description, string TimeZoneId, Guid LeaderUserId, DateTime CreatedAt, DateTime UpdatedAt);
public sealed record GroupMemberResponse(Guid UserId, string Username, string DisplayName, GroupRole Role, DateTime JoinedAt);
public sealed record GroupInvitationResponse(Guid Id, Guid GroupId, string GroupName, Guid InvitedUserId, string InvitedUsername, InvitationStatus Status, DateTime CreatedAt, DateTime ExpiresAt, DateTime? RespondedAt);
```

- [ ] **Step 2: Implementar `GroupsController`**

Usar `[Route("api/v1/groups")]`, `[Authorize]` e as rotas:

```csharp
[HttpPost]
[HttpGet]
[HttpGet("{id:guid}")]
[HttpPut("{id:guid}")]
[HttpPost("{id:guid}/archive")]
[HttpGet("{id:guid}/members")]
[HttpDelete("{id:guid}/members/{userId:guid}")]
[HttpPost("{id:guid}/leave")]
[HttpPost("{id:guid}/invitations")]
[HttpGet("{id:guid}/invitations")]
[HttpPost("{id:guid}/invitations/{invitationId:guid}/cancel")]
```

O controller deve somente converter requests em comandos, chamar o caso de uso e mapear `200`, `201`, `204` e `404`; não duplicar autorização, limites ou transações. Criar `UserInvitationsController` com:

```csharp
[Route("api/v1/users/me/invitations")]
[HttpGet]
[HttpPost("{invitationId:guid}/accept")]
[HttpPost("{invitationId:guid}/decline")]
```

- [ ] **Step 3: Adicionar respostas de erro e documentação de status**

Declarar `ProducesResponseType` para `400`, `401`, `403`, `404`, `409`, `422` nos endpoints aplicáveis, seguindo `ActivitiesController`. O middleware deve mapear `ForbiddenException` para `403 forbidden`, `ConflictException` para `409` ou `422` conforme o tipo existente e preservar os códigos específicos `already_member`, `invitation_already_pending`, `group_full`, `group_limit_reached`, `leader_cannot_leave`, `cannot_remove_leader`, `invitation_not_pending` e `invitation_expired`.

- [ ] **Step 4: Executar testes HTTP**

```powershell
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --filter "FullyQualifiedName~GroupManagementTests|FullyQualifiedName~GroupMemberTests|FullyQualifiedName~GroupInvitationTests"
```

Expected: PASS para autenticação, isolamento, autorização, status e payloads.

- [ ] **Step 5: Commitar a API**

```powershell
git add src\Questify.API tests\Questify.IntegrationTests
git commit -m "feat: expose group and invitation endpoints`n`nCo-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>"
```

---

### Task 9: Completar documentação, regressão e validação da fase

**Files:**
- Modify: `Docs/02_MODELO_DE_DADOS.md` — registrar tabelas, índices e estados efetivamente implementados.
- Modify: `Docs/03_REGRAS_DE_DOMINIO.md` — confirmar limites, autorização e expiração.
- Modify: `Docs/04_API.md` — registrar rotas e payloads da Fase 6.
- Modify: `Docs/06_PLANO_DE_IMPLEMENTACAO.md` — marcar Fase 6 concluída quando todos os critérios passarem.
- Modify: `Docs/FASE_6_DESIGN.md` — registrar somente desvios aprovados durante a implementação; se não houver desvios, manter o design inalterado.
- Test: solução completa.

**Interfaces:**
- Consumes: implementação completa das Tasks 1–8.
- Produces: evidência reproduzível de que a Fase 6 não quebrou as Fases 0–4 e não incluiu escopo adiado.

- [ ] **Step 1: Executar validações específicas**

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj
dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj
dotnet build Questify.sln --no-restore
git diff --check
```

Expected: todos os testes passam, build sem warnings/erros e `git diff --check` sem saída.

- [ ] **Step 2: Verificar os critérios de aceite**

Confirmar explicitamente:

1. criação atômica de grupo e líder;
2. índice único de líder;
3. índice único de convite pendente;
4. FK e chave composta de integrantes;
5. expiração calculada com `FakeTimeProvider`;
6. aceite concorrente com uma única associação;
7. evento `GroupMemberJoined` somente pós-commit;
8. remoção/saída preservando XP e conclusões;
9. arquivamento removendo o grupo das listagens;
10. isolamento de todos os endpoints;
11. ausência de ranking, conquistas e atividades de grupo no código da fase.

- [ ] **Step 3: Atualizar documentação**

Documentar exatamente os nomes dos endpoints, os códigos de erro e os limites implementados. Manter as seções de Fases 5 e 8 como futuras; não adicionar handlers de conquistas nem ranking como consequência do evento.

- [ ] **Step 4: Executar a validação final**

```powershell
git status --short
git log -8 --oneline
dotnet test Questify.sln
```

Expected: worktree contém somente alterações da Fase 6 ou relatórios SDD previamente existentes, suíte completa PASS e histórico com commits pequenos das fatias.

- [ ] **Step 5: Commitar documentação e fechamento**

```powershell
git add Docs
git commit -m "docs: complete phase 6 implementation records`n`nCo-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>"
```

---

## Self-review do plano

- **Cobertura:** o plano cobre entidades, transições, evento, mapeamento EF, migration, repositórios, limites, autorização, criação, consulta, atualização, arquivamento, membros, remoção, saída, convites enviados/recebidos, aceite/recusa/cancelamento, concorrência, API, integração, regressão e documentação.
- **Consistência:** `GroupRole`, `InvitationStatus`, `GroupInvitation.IsExpired`, `IUnitOfWork`, `IEventDispatcher`, `GroupMemberJoined` e os códigos HTTP usados nas tasks são consistentes entre as fatias.
- **Escopo:** não há implementação de conquistas, ranking ou atividades de grupo; o evento é publicado sem handler de recompensa.
- **Persistência:** as invariantes críticas são verificadas no domínio e reforçadas por constraints PostgreSQL.
- **Testes:** cada fatia tem teste falhando, implementação mínima, teste direcionado e commit independente; a Task 9 executa a regressão completa.
