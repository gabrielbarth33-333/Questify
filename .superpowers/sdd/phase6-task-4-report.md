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

## Correções da revisão Important

- `CountActiveOwnedGroupsAsync` agora conta toda participação ativa do usuário,
  removendo a restrição ao papel `Leader`; grupos arquivados e participações
  removidas continuam fora da contagem.
- O hardcode do caso de uso foi substituído por `Limits:MaxGroupsPerUser`,
  com `GroupLimitsOptions`, validação de valor positivo e default/documentação
  configurada como `10` em `appsettings.json`, `appsettings.Development.json`
  e configurações de integração.
- A contagem e a inserção agora ocorrem na mesma transação. O repositório
  adquire `pg_advisory_xact_lock` determinístico por usuário antes da
  contagem, serializando criações concorrentes no PostgreSQL; chamadas de
  contagem fora de transação são rejeitadas.
- Foram adicionados testes de limite configurado/default, contagem como membro
  e serialização concorrente com PostgreSQL/Testcontainers.

## Revalidação dos fixes

- RED do teste de configuração: falhou antes da implementação porque
  `GroupLimitsOptions` não existia.
- Focado:
  `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter FullyQualifiedName~GroupUseCaseTests`
  — **13 aprovados, 0 falhas**.
- Integração:
  `dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --configuration Release --no-restore --filter FullyQualifiedName~GroupRepositoryTests`
  — **2 aprovados, 0 falhas**.
- Suíte unitária:
  `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore`
  — **553 aprovados, 0 falhas**.
- Build disponível:
  `dotnet build src\Questify.API\Questify.API.csproj --configuration Release --no-restore`
  — **0 avisos, 0 erros**.
- `git diff --check` passou. O build da solução continua indisponível pelas
  limitações já registradas no relatório original.

## Concerns após a correção

- A garantia de concorrência é específica ao PostgreSQL, banco já adotado pelo
  projeto; o contrato do repositório exige que a contagem seja executada em
  uma transação ativa.
- O commit inclui apenas a correção da Task 4 e seu relatório; os demais
  relatórios SDD modificados previamente permanecem fora do commit.
