# Relatório — Phase 3 Task 5

## Status
Implementação concluída no branch atual, limitada ao evaluator Anthropic, configuração, parser, DI e testes de contrato. Nenhum use case/controller de criação/edição foi implementado.

## TDD RED/GREEN
- RED: `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~AnthropicActivityEvaluatorTests"`
- Resultado RED: falha de compilação esperada, `CS0246`, porque `AnthropicActivityEvaluator` ainda não existia.
- GREEN focado: mesmo comando após implementação — `Aprovado: 13, Ignorado: 0, Total: 13`.
- GREEN contrato + qualidade: `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~AnthropicActivityEvaluatorTests|FullyQualifiedName~QualityRulesTests"` — `Aprovado: 17, Ignorado: 0, Total: 17`.
- Validação Release completa: `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore` — `Aprovado: 445, Ignorado: 0, Total: 445`.

## Implementação
- `AiOptions`: provider, chave, modelo, URL, timeout, retry e max tokens; validação de configuração Anthropic sem expor segredos.
- `AnthropicActivityEvaluator`: `HttpClient` tipado, `POST /v1/messages`, headers documentados, schema estruturado, payload sem identificadores/dados pessoais, timeout e uma única retentativa para timeout/rede/429/5xx/resposta JSON inválida.
- `AnthropicResponseParser`: valida envelope, `stop_reason`, bloco text, tipos/faixas, campos desconhecidos; remove controles, exige justificativa e limita a 500 caracteres; descarta confidence fora de 0..1.
- DI seleciona `Fake` ou `Anthropic` e registra `AiOptions`/typed client.
- Testes usam `HttpMessageHandler` falso para contrato, privacidade, parsing, retry, 401 e cancelamento.
- `Docs\05_AVALIACAO_IA.md` registra que a documentação consultada atualmente exemplifica `anthropic-version: 2026-10-21`, mas o contrato aprovado da tarefa mantém `2023-06-01`.

## Arquivos alterados nesta tarefa
- `src\Questify.Infrastructure\AI\AiOptions.cs`
- `src\Questify.Infrastructure\AI\AnthropicActivityEvaluator.cs`
- `src\Questify.Infrastructure\AI\AnthropicResponseParser.cs`
- `src\Questify.Infrastructure\DependencyInjection.cs`
- `tests\Questify.UnitTests\Infrastructure\AnthropicActivityEvaluatorTests.cs`
- `Docs\05_AVALIACAO_IA.md`

## Self-review
- Não há log de chave, prompt completo ou resposta bruta em nível Information (não foi adicionada instrumentação de log).
- Falhas definitivas são convertidas para `ExternalServiceUnavailableException` com código `ai_evaluation_unavailable`; 401/403 não são repetidos.
- CancellationToken do chamador não é convertido em indisponibilidade nem repetido.
- A chave permanece em configuração e não é incluída em mensagens de erro.

## Concerns
- A documentação oficial consultada mudou o exemplo de versão do header para `2026-10-21`; o código mantém `2023-06-01` por exigência explícita do contrato aprovado e isso deve ser revisitado antes de produção.
- Não foi alterado `Questify.Infrastructure.csproj`: `Microsoft.Extensions.Http.Resilience` já estava disponível, embora a implementação use retry explícito para manter exatamente uma tentativa e permitir testes determinísticos com handler falso.
- O relatório não inclui alterações pré-existentes do working tree.

## Evidência de correção dos findings da revisão

- **Confidence estrito no Anthropic:** o schema enviado agora inclui `confidence` em `required`; o parser Anthropic rejeita campo ausente ou não numérico, mas mantém `decimal?` no contrato compartilhado e continua normalizando valores numéricos fora de `0..1` para `null`.
- **Rubrica e prompt injection:** o prompt de sistema agora é a rubrica v1 documentada na seção 7, incluindo escalas, regras de avaliação e a delimitação de `title`/`description` como dados não confiáveis. Os campos continuam sendo enviados somente no JSON da mensagem do usuário.
- **Timeout e retry:** o timeout é controlado por um único token vinculado ao cancelamento do chamador, cobrindo a chamada inicial, backoff e uma única retentativa. O `HttpClient` registrado no DI não aplica um timeout independente por tentativa.
- **Backoff e classificação:** a retentativa usa backoff curto de 50 ms e permanece limitada a uma repetição para rede, timeout, 429, 5xx e JSON inválido. Respostas 401/403 não são repetidas.
- **Metadados:** o parser rejeita `modelId` ausente e versões de critério diferentes de `v1`; o resultado Anthropic é construído com `Provider = "Anthropic"`, modelo configurado e `CriteriaVersion = "v1"`.
- **Testes adicionados:** confidence ausente/string, dificuldade 6, 500 persistente, 403 sem retry, headers/content-type, rubrica e versão, cancelamento sem retry e backoff determinístico.

## Validação desta correção

- Fase RED: os novos testes falharam antes da implementação por confidence permissivo, prompt curto e ausência de backoff.
- Anthropic + QualityRules Release: **25 aprovados, 0 falhas**.
- UnitTests Release completo: **453 aprovados, 0 falhas**.
- `Questify.Infrastructure` Release build: **0 avisos, 0 erros**.
- `Questify.API` Release build: **0 avisos, 0 erros**.

## Self-review da correção

- Nenhum teste usa rede; todos os contratos HTTP usam handler falso.
- O cancelamento do chamador é distinguido do timeout interno e não é convertido em indisponibilidade nem repetido.
- A chave não é incluída no prompt, corpo de erro ou logs adicionados.
- As alterações ficam limitadas ao evaluator/parser, DI, documentação, testes e este relatório; alterações pré-existentes do working tree permanecem fora do commit.
