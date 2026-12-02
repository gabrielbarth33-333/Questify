# Relatório — Fase 4, Task 2

## Status

DONE_WITH_CONCERNS

## Commits

- `feat(phase-4): resolve occurrences and publish completion events`
- `docs(phase-4): record task 2 implementation report`

## Arquivos implementados

### Domínio

- `src/Questify.Domain/Services/OccurrenceResolver.cs`
  - Resolve a ocorrência válida para conclusão.
  - Retorna a data inicial para atividades sem recorrência após o início.
  - Delega recorrências para as estratégias existentes.
  - Valida intervalos de consulta sem acessar persistência.
- `src/Questify.Domain/Events/ActivityCompleted.cs`
  - Adiciona o evento de domínio imutável da conclusão.

### Application

- `src/Questify.Application/Abstractions/IEventDispatcher.cs`
  - Define publicação assíncrona de eventos de domínio.

### Infrastructure

- `src/Questify.Infrastructure/Events/InProcessEventDispatcher.cs`
  - Mantém um snapshot somente-leitura dos handlers.
  - Executa handlers sequencialmente, na ordem de registro.
  - Propaga exceções dos handlers.
  - Conclui com sucesso quando não há handlers.
- `src/Questify.Infrastructure/DependencyInjection.cs`
  - Registra o dispatcher em escopo.
  - Extrai a configuração do avaliador de atividades para manter as regras de qualidade.

### Testes

- `tests/Questify.UnitTests/Domain/OccurrenceResolverTests.cs`
- `tests/Questify.UnitTests/Application/EventDispatcherTests.cs`

Os quatro relatórios pré-existentes modificados em `.superpowers/sdd/` foram preservados.

## Decisões

- `OccurrenceResolver` é estático, seguindo o uso definido no brief e mantendo a resolução sem estado.
- Datas inválidas geram `DomainException` com código `occurrence_not_available` e mensagem estável em português.
- O limite do resolver é aplicado antes da estratégia: `from > to` ou diferença superior a 31 dias são rejeitados.
- `InProcessEventDispatcher` recebe handlers como delegates `Func<object, CancellationToken, Task>`, copia-os para um array e os aguarda sequencialmente.
- Nenhum handler externo é registrado nesta fase; o dispatcher vazio é um no-op bem-sucedido.
- Nenhuma alteração de banco ou escrita de persistência foi introduzida.

## TDD e comandos executados

1. RED — testes adicionados antes da implementação:

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj `
  --filter "FullyQualifiedName~OccurrenceResolverTests|FullyQualifiedName~EventDispatcherTests" `
  --no-restore
```

Resultado: falha de compilação esperada pela ausência de `ActivityCompleted` e `InProcessEventDispatcher`.

2. GREEN — testes focados:

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj `
  --filter "FullyQualifiedName~OccurrenceResolverTests|FullyQualifiedName~EventDispatcherTests" `
  --no-restore
```

Resultado: 13 aprovados, 0 falhas.

3. Suíte unitária completa:

```powershell
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore
```

Resultado: 487 aprovados, 0 falhas, 0 ignorados.

4. Build aplicável:

```powershell
dotnet build src\Questify.API\Questify.API.csproj --no-restore
```

Resultado: build concluído com 0 avisos e 0 erros.

5. Self-review:

```powershell
git diff --check
```

Resultado: nenhuma falha de whitespace.

## Concerns

- O exemplo do brief usa uma data seguinte como inválida para todos os tipos. Uma recorrência diária sem `EndDate` considera essa data válida; o teste diário usa `EndDate` igual à data inicial para exercitar corretamente a rejeição, sem alterar a semântica da estratégia.
- O dispatcher não possui handlers externos nesta fase por decisão de escopo; os consumidores das próximas tasks deverão registrar delegates compatíveis quando necessário.
- Não foi necessária validação contra PostgreSQL, pois esta task não altera persistência.
