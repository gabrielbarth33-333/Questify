# Entrega 2 — Task 1 (API Questify)

## Arquivos alterados

- `src\Questify.Domain\Services\LevelCalculationResult.cs` (novo)
- `src\Questify.Domain\Services\LevelCalculator.cs` (novo)
- `src\Questify.Domain\Services\EffectiveStreakCalculator.cs` (novo)
- `src\Questify.Domain\Entities\User.cs` (modificado)
- `tests\Questify.UnitTests\Domain\LevelCalculatorTests.cs` (novo)
- `tests\Questify.UnitTests\Domain\EffectiveStreakCalculatorTests.cs` (novo)
- `tests\Questify.UnitTests\Domain\UserTests.cs` (modificado)

## Decisões de implementação

1. **Nível e progresso**
   - Implementado com `long` usando `50L * level * (level - 1)` e limite em `MaxLevel = 100`.
   - `ProgressPercent` no contrato de domínio foi implementado com `decimal.Round(..., 2, MidpointRounding.ToEven)` conforme o brief (sem `double`).
2. **Streak efetivo**
   - Regras aplicadas: sem `lastActiveDate` ou data anterior a `today - 1` resulta `0`; dia atual/ontem preserva `currentStreak`.
   - Rejeição explícita de `currentStreak` negativo e `lastActiveDate` futura.
3. **Mutação segura de perfil**
   - Novo método `User.UpdateProfile(displayName, timeZoneId, now)`.
   - Revalida obrigatoriedade, formato de `displayName` (2–60 após trim), validade de timezone e atualiza `UpdatedAt` em UTC.
4. **Ajustes de testes para analyzer**
   - Uso de `DateOnly.ParseExact(..., CultureInfo.InvariantCulture)` para evitar `CA1305` em testes.

## Evidências TDD (comandos e resultados)

1. **Teste antes da implementação de nível (falha esperada)**
   - Comando:
     - `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~LevelCalculatorTests" --no-restore`
   - Resultado: **FAIL** (tipos `LevelCalculator`/`Services` inexistentes).

2. **Teste antes da implementação de streak (falha esperada)**
   - Comando:
     - `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~EffectiveStreakCalculatorTests" --no-restore`
   - Resultado: **FAIL** (classe `EffectiveStreakCalculator` inexistente na etapa).

3. **Teste antes da implementação de `UpdateProfile` (falha esperada)**
   - Comando:
     - `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~UserTests" --no-restore`
   - Resultado: **FAIL** (`User.UpdateProfile` inexistente na etapa).

4. **Suíte direcionada após implementação**
   - Comando:
     - `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --filter "FullyQualifiedName~Domain" --no-restore`
   - Resultado final: **PASS** (`Total: 52`, `Failed: 0`).

## Self-review

- Implementação ficou restrita ao escopo da Task 1 do brief.
- Estilo e padrões existentes de `User.cs` foram preservados (validações, mensagens e normalização).
- Sem alterações em artefatos fora do escopo de código/testes + relatório solicitado.

## Concerns

- O brief contém uma inconsistência entre:
  - exemplo de teste com `99.8888888888888889` para `4499 XP`; e
  - implementação proposta com arredondamento para 2 casas.
- Foi seguido o contrato da implementação proposta (`decimal.Round(..., 2, MidpointRounding.ToEven)`), portanto o caso foi validado como `99.89`.
