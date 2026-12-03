# Relatório SDD — Fase 6, Task 9

## Status

Fase 6 funcionalmente concluída. A documentação foi alinhada à implementação
efetiva de grupos, integrantes e convites. A validação unitária, de integração
e da API foi aprovada; a validação da solution completa ficou bloqueada pelo
SDK/MSBuild disponível, que não suporta `.slnx`. Portanto, a solution completa
não foi declarada como validada. Fases 5 (conquistas) e 8 (ranking) continuam
futuras; atividades de grupo não foram incluídas.

## Fixes desta revisão

- Corrigida a aceitação de convite após arquivamento: o aceite agora adquire o
  lock advisory do grupo, recarrega o grupo ativo dentro da transação e
  retorna `not_found` sem criar membro nem publicar evento quando o grupo foi
  arquivado.
- Unificado o controle de concorrência de envio, atualização e arquivamento:
  todos adquirem o mesmo lock por grupo, recarregam o estado ativo e
  revalidam autorização dentro da transação. Convites não podem ser criados
  após arquivamento e estado stale não pode sobrescrever o arquivamento.
- Adicionados testes de integração para archive→accept, archive→send e
  atualização com estado stale após arquivamento.
- Renomeada `CountActiveOwnedGroupsAsync` para
  `CountActiveMembershipsAsync`, atualizando contrato, implementação,
  callers, testes e plano sem alterar o comportamento da contagem.
- Corrigida a descrição de integridade em `Docs/02_MODELO_DE_DADOS.md`:
  FKs, chaves compostas e índices únicos parciais são reforçados pelo
  PostgreSQL; nomes, papéis/status e limites permanecem validações de
  domínio/Application, sem declarar `CHECK` inexistentes.
- Documentado `time_zone_id` público de usuários como apenas ID IANA
  reconhecido por `TimeZoneIdValidator.IsValid`; grupos permanecem documentados
  separadamente como aceitando ID IANA ou Windows reconhecido pelo
  runtime/conversão existente.
- Corrigida a referência de fusos em `Docs/08_EVOLUCOES_FUTURAS.md` para
  explicitar que usuários aceitam IDs IANA e grupos aceitam IDs IANA ou Windows
  reconhecidos pelo runtime.
- Corrigida a descrição de `activities.group_id`: a coluna e o índice são
  reservados para a Fase 7, não possuem FK para `groups` na migração atual, e
  a FK será adicionada quando atividades de grupo entrarem no escopo.
- Marcada a Fase 6 como funcionalmente concluída sem afirmar validação da
  solution `.slnx`; Fases 5 e 8 continuam futuras.
- Corrigida a tabela de `POST /groups` para documentar
  `group_limit_reached` como HTTP 422, conforme o
  `ExceptionHandlingMiddleware`, removendo a referência incorreta a 409
  também dos trechos duplicados da documentação SDD.

## Validação executada

- `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore`
  — PASS: 575/575.
- `dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --no-restore`
  — PASS: 99/99.
- `dotnet test 26E4_3.slnx --no-restore` — não executável neste SDK:
  MSBuild 17.11 não reconhece o formato `.slnx`.
- `dotnet build Questify.sln --no-restore` — falhou porque esse arquivo não
  existe no checkout.
- `dotnet build 26E4_3.slnx --no-restore` — não executável pelo mesmo
  problema de suporte ao `.slnx`.
- `dotnet build src\Questify.API\Questify.API.csproj --no-restore`
  — PASS: 0 avisos, 0 erros.
- `dotnet ef migrations list --project src\Questify.Infrastructure\Questify.Infrastructure.csproj --startup-project src\Questify.API\Questify.API.csproj --no-build`
  — PASS na enumeração; listou as 6 migrações até
  `20261203220732_RemoveGroupMemberSoftDeleteFinal`. O acesso ao banco não
  determinou migrações aplicadas por credenciais PostgreSQL inválidas, e o
  host também reportou `Jwt:Secret` ausente.
- `git diff --check` — PASS, sem erros de whitespace.
- `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore`
  — PASS: 575/575 após os fixes desta revisão.
- `dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj
  --no-restore` — PASS: 102/102 após os fixes desta revisão.
- `dotnet build src\Questify.API\Questify.API.csproj --no-restore` — PASS:
  0 avisos, 0 erros após os fixes desta revisão.
- `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj
  --no-restore --filter
  "FullyQualifiedName~UpdateUserProfileValidatorTests|FullyQualifiedName~GroupTests|FullyQualifiedName~UserTests"`
  — PASS: 43/43; confirma a validação de timezone de usuários e grupos.
- Verificação documental — PASS: `Docs/02_MODELO_DE_DADOS.md`,
  `Docs/03_REGRAS_DE_DOMINIO.md`, `Docs/04_API.md` e `Docs/FASE_6_DESIGN.md`
  declaram que usuários aceitam somente IDs IANA na entrada pública; grupos
  aceitam IDs IANA ou Windows reconhecidos pelo runtime/conversão existente;
  `activities.group_id` está documentado como reservado para a Fase 7, sem FK
  atual para `groups`.
- Busca textual por referências conflitantes — PASS: a referência de fusos em
  `Docs/08_EVOLUCOES_FUTURAS.md` agora explicita as regras distintas para
  usuários e grupos; as demais referências consultadas permanecem coerentes.
- `git status --short` e `git log -8 --oneline` — verificados; os quatro
  relatórios SDD previamente modificados foram preservados.
- Checks de documentação — PASS por inspeção dos documentos alterados; não há
  runner dedicado no checkout.

## Self-review

As alterações de documentação permanecem restritas aos documentos de
especificação relacionados e a este relatório; os relatórios SDD previamente
modificados foram preservados. Rotas, payloads, limites, índices, expiração,
transação, autorização e publicação pós-commit foram conferidos contra o
código e os testes existentes.

## Correções do review amplo r2

- Adicionada validação de Application/API para criação e atualização de grupo:
  nome entre 3 e 60 caracteres, descrição até 500 caracteres e timezone
  reconhecido. O envio de convite rejeita `usernameOrEmail` nulo ou vazio.
  Todas essas falhas usam `ValidationException("validation_error", ...)`;
  controllers também tratam body nulo sem deixar `ArgumentNullException` chegar
  ao middleware.
- Adicionados testes HTTP para create/update inválidos e envio de convite com
  valor vazio/nulo, confirmando HTTP 400 e `validation_error`.
- Cancelamento e recusa de convite agora obtêm o advisory lock comum do grupo
  dentro da transação, recarregam/revalidam o grupo ativo e só então bloqueiam
  ou alteram o convite.
- Remoção e saída de integrante agora obtêm o mesmo lock dentro da transação,
  recarregam/revalidam autorização e associação, preservando a proteção do
  líder e a remoção física/histórico de progresso.
- Adicionados cenários HTTP/PostgreSQL archive→cancel, archive→decline,
  archive→remove e archive→leave; todos retornam 404 e deixam o estado
  persistido inalterado.
- Atualizado `phase6-task-3-brief.md` para
  `CountActiveMembershipsAsync`, eliminando a orientação histórica conflitante.

## Validação desta rodada

- `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore`
  — PASS: 575/575.
- `dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj --no-restore`
  — PASS: 112/112.
- `dotnet build src\Questify.API\Questify.API.csproj --no-restore`
  — PASS: 0 avisos, 0 erros.
- `git diff --check` — PASS; somente avisos normais de conversão LF/CRLF em
  relatórios SDD preexistentes.
- Busca textual por `group_limit_reached` e `409` — PASS: nenhuma tabela ou
  trecho documental associa `group_limit_reached` a HTTP 409; a associação
  permanece documentada como HTTP 422 e alinhada ao middleware.

Os cinco relatórios SDD modificados anteriormente foram preservados.

## Correção do finding final da revisão r4

- Os repositórios de convites agora carregam o convite por identidade e
  autorização (`invitationId` + usuário convidado, ou `invitationId` +
  grupo), com `FOR UPDATE`, sem filtrar `Pending` antes da decisão.
- Aceite, recusa e cancelamento agora conseguem distinguir convite visível já
  respondido/cancelado de convite não visível. O primeiro retorna HTTP 422 com
  `invitation_not_pending`; o segundo continua retornando 404
  `not_found`, sem expor convites de terceiros ou de grupos diferentes.
- O aceite preserva a precedência de `invitation_expired` para convite
  pendente expirado; convite já respondido retorna `invitation_not_pending`
  mesmo quando sua data de expiração também passou.
- Adicionado teste HTTP cobrindo aceite repetido, recusa repetida,
  cancelamento repetido e cancelamento de convite já respondido, verificando
  HTTP 422 e o código estável.

## Validação do finding final

- `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore`
  — PASS: 575/575.
- `dotnet test tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj
  --no-restore` — PASS: 113/113, incluindo os cenários HTTP repetidos.
- `dotnet build src\Questify.API\Questify.API.csproj --no-restore` — PASS:
  0 avisos, 0 erros.
- `git diff --check` — PASS.
