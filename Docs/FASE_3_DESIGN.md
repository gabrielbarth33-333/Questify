# Fase 3 — Atividades pessoais e avaliação por IA

## Status

Design aprovado em conversa. A implementação ainda não foi iniciada.

## Objetivo

Implementar o ciclo de definição e gerenciamento de atividades pessoais, com
avaliação síncrona de peso e dificuldade por IA, cálculo de XP exclusivamente
no backend, histórico de avaliações e persistência consistente.

## Escopo aprovado

### Incluído

- Entidades `Activity` e `ActivityEvaluation`.
- Enums, value objects e validações necessários para atividades.
- Persistência PostgreSQL, migrations, constraints, índices e concorrência
  otimista conforme `Docs\02_MODELO_DE_DADOS.md`.
- Contrato `IActivityEvaluator`.
- `FakeActivityEvaluator` determinístico para desenvolvimento e testes.
- `AnthropicActivityEvaluator` configurável e testável sem rede.
- Configuração `Ai:*`, rate limit `ai-evaluation` e limite de atividades ativas.
- Criação, listagem, detalhe, edição, arquivamento e histórico de avaliações.
- Endpoints pessoais em `/api/v1/activities`.
- Testes unitários, de contrato, integração HTTP e persistência.
- Atualização da documentação da API e da avaliação por IA.

### Fora do escopo

- Atividades de grupo.
- Conclusões e concessão de XP.
- Endpoint de ocorrências.
- Agenda e histórico de conclusões.
- Transações de XP.
- Conquistas.
- Grupos, convites e ranking.
- Processamento assíncrono de avaliação.

## Decisões de produto e API

- A avaliação Anthropic será síncrona durante criação e edição.
- A atividade só será persistida após uma avaliação válida.
- O `FakeActivityEvaluator` será usado em desenvolvimento local e em todos os
  testes de integração.
- Campos JSON desconhecidos serão rejeitados com HTTP 400; especialmente
  `xpReward` nunca será aceito no request.
- O cliente envia peso e dificuldade desejados; a resposta usa os valores
  aceitos pelo avaliador.
- O XP é calculado pelo domínio e nunca é recebido do cliente.
- Atividades pessoais usam `ownerUserId`; atividade de grupo não será criada
  nesta fase.
- O endpoint de ocorrências será implementado somente na Fase 4.

## Divisão em entregas verticais

### Entrega 1 — Fundação e avaliação

Criar `Activity`, `ActivityEvaluation`, enums, mapeamentos, migration,
constraints, repositórios e os contratos de avaliação. Implementar o Fake e o
avaliador Anthropic com configuração, validação de resposta, timeout,
retentativa transitória e testes de contrato com `HttpMessageHandler` falso.

Critério: os avaliadores podem ser testados isoladamente, as tabelas podem ser
criadas com todas as constraints e nenhuma chamada de rede é necessária nos
testes.

### Entrega 2 — Criação

Implementar `POST /api/v1/activities` com validação, normalização,
`input_hash`, limite de atividades ativas, rate limit `ai-evaluation`,
avaliação síncrona fora da transação e persistência atômica de atividade +
avaliação.

Critério: criação válida retorna 201, `Location`, valores aceitos,
`wasAdjusted`, justificativa e XP; falhas do avaliador retornam 503 sem
persistência.

### Entrega 3 — Gerenciamento

Implementar listagem, detalhe, edição, arquivamento e histórico de avaliações.
Aplicar reavaliação somente quando o hash dos insumos mudar; alterar somente a
recorrência recalcula XP sem IA; alterações relevantes criam nova avaliação.

Critério: isolamento por usuário, arquivamento, limites, histórico e
regras de reavaliação funcionam com testes HTTP e de aplicação.

## Modelo de domínio

`Activity` terá:

- `Id`, `OwnerUserId`, `CreatedByUserId`.
- `Title`, `Description`, `Category`.
- `Weight`, `Difficulty`, `EstimatedDurationMinutes`.
- `XpReward`.
- `RecurrenceRule`.
- `Status`, `CreatedAt`, `UpdatedAt`, `ArchivedAt`.

Uma atividade pessoal deve possuir exatamente um usuário proprietário. O
criador será o mesmo usuário nesta fase. O estado `Archived` é terminal para a
Fase 3: a atividade não pode ser editada nem voltar a `Active`.

`ActivityEvaluation` será imutável e terá:

- valores solicitados e aceitos;
- `WasAdjusted`, `Justification`, `Confidence`;
- `Provider`, `ModelId`, `CriteriaVersion`;
- `InputHash`, `XpRewardCalculated`, `CreatedAt`.

O histórico será ordenado pela criação mais recente e não será sobrescrito.

## Fluxo de criação e avaliação

1. Autenticar o usuário e rejeitar propriedades JSON desconhecidas.
2. Validar título, descrição, categoria, duração, peso, dificuldade e
   recorrência.
3. Normalizar os insumos e calcular SHA-256 em hexadecimal minúsculo.
4. Verificar limite de atividades ativas e rate limit antes da chamada externa.
5. Chamar `IActivityEvaluator` fora da transação de banco.
6. Validar a resposta: valores inteiros de `1..5`, justificativa não vazia e
   limitada, confiança entre `0` e `1`, provider/model/version válidos.
7. Criar os value objects com os valores aceitos.
8. Calcular XP usando `XpCalculator`.
9. Persistir `Activity` e `ActivityEvaluation` na mesma transação.
10. Retornar a atividade e o resultado da avaliação.

Se qualquer etapa externa ou validação da resposta falhar, lançar
`ExternalServiceUnavailableException` com código
`ai_evaluation_unavailable` para falhas de integração e não persistir
atividade alguma.

## Hash e reavaliação

`input_hash` será calculado a partir dos campos normalizados, separados por
quebra de linha:

```text
título
descrição ou vazio
nome da categoria
duração ou vazio
peso desejado
dificuldade desejada
criteria_version
```

O hash não inclui recorrência.

- Hash igual ao da avaliação vigente: não chamar IA.
- Mudança somente de recorrência: recalcular XP sem IA e sem nova avaliação.
- Mudança de título, descrição, categoria, duração, peso ou dificuldade:
  chamar IA e inserir nova avaliação.
- Conclusões futuras e histórico existente permanecem preservados para a
  próxima fase.

## Avaliadores

### Contrato

```csharp
public interface IActivityEvaluator
{
    Task<ActivityEvaluationResult> EvaluateAsync(
        ActivityEvaluationRequest request,
        CancellationToken cancellationToken);
}
```

O request não contém ID, e-mail, nome, recorrência ou qualquer dado pessoal.

### Fake

- `[[falha]]`: lança indisponibilidade externa.
- `[[ajustar]]`: peso `max(1, pedido - 1)` e dificuldade
  `min(5, pedido + 1)`.
- Caso normal: mantém os valores pedidos.
- Usa `Provider = "Fake"`, `ModelId = "fake-1"` e `CriteriaVersion = "v1"`.

### Anthropic

- Usa `HttpClient` tipado.
- Endpoint, modelo, token, timeout e retentativas vêm de `Ai:*`.
- Envia somente título, descrição, categoria, duração e valores pedidos.
- Usa structured output conforme o contrato documentado.
- Retenta uma vez apenas em timeout, rede, 429, 5xx e respostas JSON
  transitórias.
- Converte resposta ausente, JSON inválido, recusa, truncamento e campos
  inválidos em falha explícita.
- Nunca registra chave, prompt completo, descrição completa ou resposta bruta
  em nível `Information`.

## Erros e limites

- Request inválido ou campos extras: HTTP 400.
- Recorrência inválida: HTTP 422 com `invalid_recurrence`.
- Limite de atividades ativas: HTTP 422 com `activity_limit_reached`.
- Rate limit de avaliação: HTTP 429.
- Falha de IA: HTTP 503 com `ai_evaluation_unavailable`.
- Atividade inexistente ou de outro usuário: HTTP 404.
- Atividade arquivada em edição: HTTP 422 com `activity_archived`.
- O limite de atividades ativas é verificado antes da chamada da IA.

## Endpoints da fase

- `POST /api/v1/activities`
- `GET /api/v1/activities`
- `GET /api/v1/activities/{id}`
- `PUT /api/v1/activities/{id}`
- `POST /api/v1/activities/{id}/archive`
- `GET /api/v1/activities/{id}/evaluations`

Os endpoints de ocorrências e conclusões permanecem para a Fase 4.

## Testes e critérios de aceite

### Domínio e persistência

- Invariantes de atividade e avaliação.
- Dono único e constraints de recorrência.
- Índices de proprietário e status.
- Mapeamento de enum, bitmask semanal, timestamps e arquivamento.
- Concorrência otimista com `xmin`.

### Avaliadores

- Fake para sucesso, `[[falha]]` e `[[ajustar]]`.
- Contrato Anthropic com resposta válida, JSON inválido, campo ausente,
  valores fora de faixa, justificativa inválida, confiança inválida, 401,
  429 com retry, 500 persistente, timeout e ausência de dados pessoais.

### Application e HTTP

- Valores aceitos substituem os pedidos.
- XP é calculado pelo backend.
- Falha do avaliador não persiste dados.
- Hash igual não chama IA.
- Edição somente de recorrência não chama IA.
- Edição relevante cria histórico.
- Criação retorna `201`, `Location`, avaliação e XP.
- Campos extras retornam `400`.
- `[[falha]]` retorna `503` sem linhas.
- `[[ajustar]]` retorna `wasAdjusted = true`.
- Isolamento entre usuários, arquivamento, limite `422` e rate limit `429`.

## Documentação e segurança

- Atualizar `Docs\04_API.md` com os contratos efetivamente implementados.
- Atualizar `Docs\05_AVALIACAO_IA.md` se o contrato do provedor mudar.
- Não versionar chaves ou segredos.
- Não enviar dados pessoais ao provedor.
- Não registrar conteúdo completo de título/descrição ou resposta bruta.
