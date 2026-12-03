# Fase 6 — Task 4

## Status

Implementação concluída para repositórios de grupos, membros e convites,
DI, criação/consulta/listagem/atualização/arquivamento de grupos e testes
unitários. Nenhum endpoint HTTP de membros ou convites foi adicionado.

## Implementação

- `GroupRepository`, `GroupMemberRepository` e `GroupInvitationRepository`
  registrados na infraestrutura.
- Consultas de listagem usam projeção, `AsNoTracking()` e filtram grupos
  ativos com participação vigente.
- Criação valida autenticação, usuário existente e `MaxGroupsPerUser = 10`;
  persiste grupo e líder na mesma transação e publica `GroupMemberJoined`
  somente depois do commit.
- Atualização e arquivamento exigem líder; grupo arquivado resulta em
  `not_found`.
- Contrato de grupo recebeu `UpdateAsync` para persistir alterações.
- Casos de uso registrados na aplicação.

## TDD, testes e build

- RED:
  `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter FullyQualifiedName~GroupUseCaseTests`
  falhou inicialmente porque os casos de uso ainda não existiam.
- Focado:
  mesmo comando após implementação — **11 aprovados, 0 falhas**.
- Suíte unitária:
  `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore`
  — **551 aprovados, 0 falhas**.
- Build:
  `dotnet build src\Questify.API\Questify.API.csproj --configuration Release --no-restore`
  — **0 avisos, 0 erros**.
- `dotnet build Questify.sln` não pôde ser executado porque esse arquivo não
  existe; o checkout usa `26E4_3.slnx`, cujo formato não é aceito pelo SDK
  disponível. O build da API e dos projetos referenciados passou.
- `git diff --check` passou.

## Self-review e concerns

- As quatro alterações prévias de relatórios SDD foram preservadas e não
  foram incluídas no commit.
- `MaxMembersPerGroup = 30` permanece reservado ao fluxo de membros/convites
  da próxima task; esta task não implementa esse fluxo HTTP.
- `FindPendingForUpdateAsync` mantém bloqueio SQL para uso transacional futuro;
  os fluxos de convite não foram expostos nesta task.
