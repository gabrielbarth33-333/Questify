# Relatório — Phase 3 Task 2

## Implementação

- Criado `ActivityInputHashCalculator` com `ActivityInputHashData`.
- Normalização: `Trim` nos textos, categoria pelo nome do enum, números em
  cultura invariável e duração nula como campo vazio.
- Hash SHA-256 dos sete campos em ordem canônica, separados por `\n`, com
  hexadecimal minúsculo. Recorrência não faz parte dos dados nem do hash.
- Criado `RecurrenceBitmaskConverter` com semântica PostgreSQL:
  Monday=1, Tuesday=2, Wednesday=4, Thursday=8, Friday=16, Saturday=32 e
  Sunday=64.
- Máscaras fora de `0..127` e dias indefinidos lançam
  `ArgumentOutOfRangeException`; máscara zero retorna coleção vazia.

## Testes

Criados:

- `tests\Questify.UnitTests\Domain\ActivityInputHashCalculatorTests.cs`
- `tests\Questify.UnitTests\Domain\RecurrenceBitmaskConverterTests.cs`

Cobertura focada: hash determinístico e lowercase, normalização, cada um dos
sete insumos, campos nulos, bits individuais e combinados, round-trip, máscara
zero, máscaras inválidas e dias indefinidos.

## Evidência TDD

- RED:
  `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~ActivityInputHashCalculatorTests|FullyQualifiedName~RecurrenceBitmaskConverterTests"`
  falhou na compilação porque `ActivityInputHashData` ainda não existia
  (`CS0246`).
- GREEN focado: o mesmo comando passou com **18 aprovados, 0 falhas**.
- Suíte unitária Release:
  `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore`
  passou com **279 aprovados, 0 falhas**.
- Validação Release:
  `dotnet build src\Questify.API\Questify.API.csproj --configuration Release --no-restore`
  passou com **0 avisos e 0 erros**.
- `git diff --check` passou.

## Auto-revisão

- A ordem canônica é exatamente título, descrição, categoria, duração, peso
  solicitado, dificuldade solicitada e versão dos critérios.
- Nenhum campo de recorrência é aceito pelo contrato de hash.
- `ActivityInputHashData` é um `readonly record struct` para manter o contrato
  de sete valores sem violar a regra arquitetural de construtores.
- Nenhum relatório preexistente foi alterado.
- Nenhuma persistência, API ou arquivo não relacionado foi antecipado.

## Concerns

- Os arquivos de relatório preexistentes já estavam modificados no working
  tree antes desta tarefa e não foram incluídos no commit.

## Correções da revisão Task 2

- `ActivityInputHashCalculatorTests.Calculate_ExcludesRecurrenceFromCanonicalInput`
  agora cria duas `RecurrenceRule` válidas e verifica que regras diária e
  semanal, associadas aos mesmos sete campos canônicos, produzem o mesmo hash.
  O contrato de produção continua restrito aos sete campos especificados.
- `RecurrenceBitmaskConverterTests` agora exercita todas as 128 máscaras válidas
  (`0..127`), verifica o conjunto esperado de dias e confirma o round-trip
  `mask -> days -> mask`. Os valores inválidos `-1`, `128` e `255` continuam
  explícitos, assim como os dias indefinidos `7` e `-1`.
- Removido `ArgumentNullException.ThrowIfNull(data)`: `ActivityInputHashData`
  é `readonly record struct`, portanto a checagem de nulo era ineficaz.

## Evidência de correção

- Baseline antes das alterações: focused Release tests passaram com **18
  aprovados, 0 falhas**; a implementação já existente não apresentava uma
  regressão observável para os novos casos de cobertura, então não foi possível
  produzir um RED comportamental sem introduzir uma falha artificial.
- Após os testes e a remoção da checagem ineficaz: focused Release tests
  passaram com **147 aprovados, 0 falhas**.
- UnitTests completo em Release: **408 aprovados, 0 falhas**.
- Validação Release:
  `dotnet build src\Questify.API\Questify.API.csproj --configuration Release
  --no-restore`: **0 avisos, 0 erros**.
- `git diff --check`: passou.

## Correção final da revisão

- `Calculate_ExcludesRecurrenceFromCanonicalInput` foi reescrito para criar
  dois `ActivityDraft` públicos equivalentes, variando apenas entre regras de
  recorrência diária e semanal válidas. O helper agora extrai os sete campos
  do draft e chama `ActivityInputHashCalculator.Calculate` pela fronteira
  pública real; não aceita uma recorrência que seja descartada.
- O contrato de produção permanece com exatamente sete campos canônicos e não
  foi adicionada recorrência à API de hash.

## Evidência final

- Testes focados hash/recorrência em Release: **147 aprovados, 0 falhas**.
- UnitTests completo em Release: **408 aprovados, 0 falhas**.
