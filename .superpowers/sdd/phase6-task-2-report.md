# Fase 6 — Task 2: Persistência de grupos e convites

## Status

Concluída. O contexto EF Core agora registra grupos, integrantes e convites, com
configuração PostgreSQL/Npgsql, naming `snake_case`, chaves estrangeiras,
índices parciais e migration correspondente.

## Arquivos

- `src/Questify.Infrastructure/Data/QuestifyDbContext.cs`
  - Adicionados `Groups`, `GroupMembers` e `GroupInvitations`.
- `src/Questify.Infrastructure/Data/Configurations/GroupConfiguration.cs`
- `src/Questify.Infrastructure/Data/Configurations/GroupMemberConfiguration.cs`
- `src/Questify.Infrastructure/Data/Configurations/GroupInvitationConfiguration.cs`
  - Tabelas, colunas, conversões de enums para string, timestamps, FKs e
    constraints de deleção.
  - Índice único parcial de líder por grupo:
    `("group_id", "role") WHERE "role" = 'Leader'`.
  - Índice único parcial de convite pendente:
    `("group_id", "invited_user_id") WHERE "status" = 'Pending'`.
- `src/Questify.Infrastructure/Data/Migrations/20261203214400_AddGroupsAndInvitations.cs`
- `src/Questify.Infrastructure/Data/Migrations/20261203214400_AddGroupsAndInvitations.Designer.cs`
- `src/Questify.Infrastructure/Data/Migrations/QuestifyDbContextModelSnapshot.cs`
- `tests/Questify.UnitTests/Infrastructure/GroupMappingTests.cs`

Os relatórios SDD previamente modificados não foram revertidos nem incluídos
nesta alteração.

## Validação

| Comando | Resultado |
|---|---|
| `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter FullyQualifiedName~GroupMappingTests --no-restore` | PASS — 3 testes |
| `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore` | PASS — 540 testes |
| `dotnet build src\Questify.API\Questify.API.csproj --no-restore` | PASS — 0 warnings, 0 errors |
| `dotnet ef migrations add AddGroupsAndInvitations --project src\Questify.Infrastructure --startup-project src\Questify.API --output-dir Data\Migrations` | PASS — migration e designer gerados |
| `dotnet ef migrations list --project src\Questify.Infrastructure --startup-project src\Questify.API --no-build` | PASS — migration listada |
| `dotnet ef migrations script --idempotent --project src\Questify.Infrastructure --startup-project src\Questify.API --no-build` | PASS — script gerado |
| `git diff --check` | PASS |

Durante os comandos EF, o ambiente exibiu avisos esperados de infraestrutura:
segredo JWT ausente no startup e falha de autenticação no PostgreSQL local ao
consultar migrations aplicadas. A geração/listagem do modelo e do script não
dependeu de conexão válida ao banco.

## Commits

- `a69b69b` — `feat: map groups and invitations in persistence`
- Este relatório será registrado em um commit documental separado.

## Concerns

- A migration também renomeia o índice existente de `xp_transactions` para
  refletir a configuração atual do modelo (`user_id, source_achievement_id`);
  isso é uma reconciliação necessária do snapshot anterior, sem mudança no
  escopo funcional desta task.
- A validação contra um banco PostgreSQL aplicado não foi possível neste
  ambiente por credenciais locais inválidas; a validação de modelo, migration,
  script SQL, build e testes unitários foi concluída.
