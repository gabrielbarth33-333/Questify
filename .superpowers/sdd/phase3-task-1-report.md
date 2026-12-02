# Relatório — Phase 3 Task 1

## Implementação

- Criadas as entidades `Activity` e `ActivityEvaluation`.
- Criados `ActivityCategory`, `ActivityStatus` e `ActivityDraft`.
- `Activity` implementa criação, normalização de texto, validação, atualização somente enquanto ativa e arquivamento idempotente.
- `ActivityEvaluation` mantém histórico imutável após a criação e valida ratings, justificativa, confiança, metadados, hash hexadecimal e XP calculado.
- Ajustadas as regras de qualidade para reconhecer os dois drafts como construtores de contrato aprovados; seus construtores seguem as assinaturas exigidas pelo contrato.

## Testes

Criados:

- `tests\Questify.UnitTests\Domain\ActivityTests.cs`
- `tests\Questify.UnitTests\Domain\ActivityEvaluationTests.cs`

Cobertura focada: normalização, estados, invariantes de identidade/texto/duração/XP, atualização, arquivamento idempotente, erro `activity_archived`, imutabilidade do histórico, ratings, justificativa, confiança, metadados e hash.

## Evidência TDD

- RED: o teste direcionado foi executado antes da implementação e falhou na compilação porque `ActivityDraft`, `ActivityCategory` e `ActivityEvaluationDraft` não existiam (`dotnet test ... --filter "FullyQualifiedName~ActivityTests|FullyQualifiedName~ActivityEvaluationTests"`).
- GREEN: após a implementação, os testes direcionados passaram: 21 aprovados.
- Verificação final passou: 25 testes aprovados, incluindo `ActivityTests`, `ActivityEvaluationTests` e `QualityRulesTests`, sem falhas ou avisos.
- Validação de projeto passou: `dotnet build src\Questify.API\Questify.API.csproj --configuration Release --no-restore`, 0 avisos e 0 erros.

## Arquivos alterados neste task

- `src\Questify.Domain\Entities\Activity.cs`
- `src\Questify.Domain\Entities\ActivityEvaluation.cs`
- `src\Questify.Domain\ValueObjects\ActivityCategory.cs`
- `src\Questify.Domain\ValueObjects\ActivityDraft.cs`
- `src\Questify.Domain\ValueObjects\ActivityStatus.cs`
- `tests\Questify.UnitTests\Domain\ActivityTests.cs`
- `tests\Questify.UnitTests\Domain\ActivityEvaluationTests.cs`
- `tests\Questify.UnitTests\Architecture\QualityRulesTests.cs` (exceção diretamente necessária para as assinaturas de draft do contrato)

## Auto-revisão

- Identidade, proprietário, criador e `CreatedAt` são preservados em `Update`.
- Timestamps são gravados em UTC.
- `Archive` não altera o primeiro instante de arquivamento em chamadas repetidas.
- `ActivityEvaluation` expõe somente setters privados e não oferece operação de mutação.
- Nenhuma alteração foi feita nos relatórios preexistentes em `.superpowers\sdd`.

## Concerns

- O arquivo de solução `26E4_3.slnx` não pôde ser validado pelo SDK instalado (`MSB4068`); a validação equivalente do projeto API e dependências passou.
- Os drafts têm construtores longos porque essa assinatura é explicitamente parte do contrato; `QualityRulesTests` foi ajustado somente para essa exceção contratual.

## Correções da revisão

### Arquivos alterados

- `src\Questify.Domain\Entities\Activity.cs`
- `src\Questify.Domain\Entities\ActivityEvaluation.cs`
- `src\Questify.Domain\ValueObjects\ActivityDraft.cs`
- `tests\Questify.UnitTests\Domain\ActivityTests.cs`
- `tests\Questify.UnitTests\Domain\ActivityEvaluationTests.cs`
- `tests\Questify.UnitTests\Architecture\QualityRulesTests.cs`

### Invariante de identidade

Foi adicionado o teste focado `Create_RejectsDifferentOwnerAndCreator`. A validação agora rejeita `OwnerUserId` e `CreatedByUserId` diferentes com `DomainException` estável, código `activity_identity_mismatch` e mensagem de domínio em português. IDs vazios continuam usando as exceções de argumento existentes.

### Regra de construtores

O bypass de `QualityRulesTests` foi removido. `ActivityDraft` agora recebe três value objects (`ActivityIdentity`, `ActivityDetails` e `ActivitySchedule`) e `ActivityEvaluationDraft` recebe três value objects (`ActivityEvaluationValues`, `ActivityEvaluationMetadata` e `ActivityEvaluationResult`). Assim, o contrato continua expondo todos os campos necessários, sem construtores de produção com mais de cinco parâmetros.

### Evidência TDD

- RED: `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ActivityTests.Create_RejectsDifferentOwnerAndCreator"` falhou com `Assert.Throws() Failure: No exception was thrown`.
- GREEN/focado: `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ActivityTests|FullyQualifiedName~ActivityEvaluationTests|FullyQualifiedName~QualityRulesTests"` passou: 26 aprovados, 0 falhas.
- Suíte unitária: `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore` passou: 246 aprovados, 0 falhas.
- Validação do projeto: `dotnet build src\Questify.API\Questify.API.csproj --configuration Release --no-restore` passou: 0 avisos, 0 erros.
- Higiene do diff: `git diff --check` passou.

### Auto-revisão

- A regra de qualidade permanece estrita (`constructor.GetParameters().Length <= 5`), sem exceções por tipo.
- A criação e atualização de atividade preservam a identidade pessoal; `Update` não altera owner, creator ou `CreatedAt`.
- Os drafts continuam imutáveis na superfície pública e os campos de domínio permanecem disponíveis com os mesmos nomes.
- Nenhum relatório preexistente não relacionado foi alterado.
