# 07 — Instruções para o Agente Executor

> Este documento diz **como trabalhar**. O **que** construir está em `Questify_Especificacao.md` e nos documentos `01` a `06`.

---

## 1. Missão

Implementar a API **Questify** (C# / .NET 8, Clean Architecture, PostgreSQL) exatamente conforme a especificação, **fase por fase** (`06_PLANO_DE_IMPLEMENTACAO.md`), com testes automatizados, executável via Docker.

## 2. Leitura obrigatória (nesta ordem, antes de escrever código)

1. `Questify_Especificacao.md` — escopo, regras `RN-xx`, decisões `D-xx`, limites.
2. `docs/01_ARQUITETURA.md` — camadas, pacotes, convenções.
3. `docs/03_REGRAS_DE_DOMINIO.md` — fórmulas, algoritmos, fluxos (fonte da verdade dos cálculos).
4. `docs/02_MODELO_DE_DADOS.md` — schema e constraints.
5. `docs/04_API.md` — contratos HTTP.
6. `docs/05_AVALIACAO_IA.md` — integração com IA.
7. `docs/06_PLANO_DE_IMPLEMENTACAO.md` — ordem e critérios de aceite.

Antes de começar cada fase, releia a seção correspondente em `06` e as RN listadas para ela.

## 3. Regras invioláveis

1. **XP, nível, streak, conquistas e ranking são calculados só no backend.** O cliente nunca informa esses valores.
2. **Domain não depende de nada** (nem EF Core, ASP.NET, FluentValidation). Application não depende de Infrastructure/API.
3. **IA sempre atrás de `IActivityEvaluator`.** Falha da IA → 503 e nada é persistido (RN-34).
4. **Unicidade por índice no banco** (`activity_completions`, conquistas, convites pendentes, líder único). Código sozinho não basta.
5. **Conclusão = uma única transação** (conclusão + XP + progresso + conquistas).
6. **Sem `DateTime.Now/UtcNow`:** sempre `TimeProvider`.
7. **Sem exclusão física** de atividades, conclusões ou transações de XP.
8. **Recursos de terceiros respondem 404**, não 403 (ver matriz em `03`, seção 10).
9. **Nenhum segredo no repositório** (chave de IA, segredo JWT, senhas). Usar variáveis de ambiente; versionar apenas `.env.example`.
10. **Nunca logar** senhas, tokens, chave de API nem textos livres completos de atividade.
11. **Não adicionar dependências fora das listadas** em `01_ARQUITETURA.md` sem registrar justificativa em `DECISOES_PENDENTES.md`. Em especial: sem MediatR, AutoMapper ou bibliotecas de asserção extras.
12. **Não inventar comportamento.** Se a especificação for omissa ou contraditória, siga a seção 4.
13. **Respeitar os limites de qualidade de código** de `01_ARQUITETURA.md`, seção 10.1 (tamanho de método e classe, parâmetros, complexidade, aninhamento, dependências, comentários). O build falha se forem violados; não relaxar `.editorconfig` ou `CodeMetricsConfig.txt` para "passar", nem enfraquecer a configuração dos analisadores.

## 4. Quando a especificação for ambígua ou contraditória

1. Procure a resposta nos documentos (use a precedência: `RN` > `03` > `02` > `04` > demais).
2. Se não houver resposta, **escolha a opção mais conservadora e simples** (a que menos amplia o escopo e mais protege a integridade dos dados) e **continue**.
3. Registre em `docs/DECISOES_PENDENTES.md` (crie o arquivo se não existir), uma entrada por item:

```markdown
## DP-01 — <título curto>
- **Fase:** <n>
- **Contexto:** o que estava ambíguo/contraditório e onde (arquivo/seção)
- **Opção adotada:** o que foi implementado
- **Alternativas:** outras opções consideradas
- **Impacto:** o que muda se a decisão for outra
- **Status:** adotada provisoriamente | confirmada | revertida
```

4. Só **pare e pergunte** quando a dúvida bloquear a implementação **ou** puder causar perda/corrupção de dados, brecha de segurança ou violação de uma regra inviolável.

## 5. Convenções de código

(Resumo; detalhes em `01_ARQUITETURA.md`, seção 10.)

- C# 12, `Nullable` habilitado, warnings como erros, namespaces *file-scoped*, classes `sealed`, `record` para DTOs/comandos/eventos.
- Entidades com construtores privados, fábricas estáticas e setters privados; mudanças de estado só por métodos que preservam invariantes.
- Casos de uso: uma classe por caso de uso, método `ExecuteAsync(command, cancellationToken)`.
- `CancellationToken` em toda operação assíncrona pública; sem `async void`; sem `.Result`/`.Wait()`.
- Identificadores em inglês; mensagens ao usuário em PT-BR, centralizadas.
- Controllers finos: binding → caso de uso → resposta HTTP.
- Mapeamento de DTOs manual.
- **Limites (detalhes e técnicas em `01`, seção 10.1):** método ≤ 30 linhas (ideal ≤ 20); ≤ 3 parâmetros (senão, `record`); complexidade ≤ 9; aninhamento ≤ 1 nível; classe ≤ 300 linhas; ≤ 5 dependências no construtor; um nível de abstração por método.
- **Comentários:** evitar ao máximo. Nomear e extrair em vez de comentar; sem código comentado, sem `///`, sem `TODO` solto. Só se admite comentário curto sobre o **porquê** de um método muito complexo que não pode ser simplificado.
- Commits no padrão **Conventional Commits** (`feat:`, `fix:`, `test:`, `refactor:`, `docs:`, `chore:`), pequenos e coesos, mencionando a fase (ex.: `feat(phase-4): complete occurrence with daily xp cap`).

## 6. Como rodar e validar

### Pré-requisitos

.NET SDK 8.0.x, Docker (necessário para `docker compose` e para os testes de integração).

### Comandos

```bash
# Subir só o banco para desenvolvimento local
docker compose up -d db

# Restaurar, compilar e testar
dotnet restore
dotnet build --no-restore
dotnet test tests/Questify.UnitTests
dotnet test tests/Questify.IntegrationTests      # requer Docker (Testcontainers)

# Criar migração (a partir da raiz da solução)
dotnet ef migrations add <NomeDaMigracao> \
  --project src/Questify.Infrastructure \
  --startup-project src/Questify.API \
  --output-dir Data/Migrations

# Aplicar migrações manualmente
dotnet ef database update \
  --project src/Questify.Infrastructure \
  --startup-project src/Questify.API

# Subir tudo em contêineres
docker compose up --build
```

### Variáveis de ambiente (`.env.example`)

```dotenv
# Banco
POSTGRES_DB=questify
POSTGRES_USER=questify
POSTGRES_PASSWORD=troque-esta-senha
ConnectionStrings__Default=Host=db;Port=5432;Database=questify;Username=questify;Password=troque-esta-senha

# JWT (segredo com no mínimo 32 bytes)
Jwt__Secret=troque-por-um-segredo-aleatorio-com-pelo-menos-32-bytes
Jwt__Issuer=questify
Jwt__Audience=questify-clients
Auth__AccessTokenMinutes=60

# IA
Ai__Provider=Fake
Ai__ApiKey=
Ai__Model=claude-sonnet-5-5
Ai__BaseUrl=https://api.anthropic.com
Ai__TimeoutSeconds=15
Ai__MaxRetries=1
Ai__MaxTokens=500

# Limites e gamificação (opcionais; padrões em Questify_Especificacao.md, seção 7)
Gamification__BaseXp=10
Gamification__DailyXpCap=500
Limits__MaxActiveActivitiesPerUser=100
Limits__MaxActiveActivitiesPerGroup=50
Limits__MaxMembersPerGroup=30
Limits__MaxGroupsPerUser=10
Limits__InvitationExpirationDays=7
RateLimit__AiEvaluationsPerHourPerUser=20
RateLimit__AuthRequestsPerMinutePerIp=10

# CORS
Cors__AllowedOrigins=http://localhost:3000
```

- `Ai__Provider=Fake` permite rodar tudo **sem chave de API**. Para usar o provedor real: `Ai__Provider=Anthropic` + `Ai__ApiKey` válida.
- A chave real nunca deve ir para o repositório, logs ou testes. Testes de integração usam sempre o `FakeActivityEvaluator`.

## 7. Relatório ao final de cada fase

Ao concluir uma fase, produza um resumo curto (no PR/commit final da fase ou em `docs/RELATORIO_FASE_<n>.md`):

```markdown
# Fase <n> — <nome>
**Status:** concluída | parcial

## Entregue
- itens implementados (referenciando rotas, classes principais)

## Critérios de aceite
- [x] critério — teste que o cobre (arquivo::nome)
- [ ] critério não atendido — motivo

## Regras cobertas
RN-xx, RN-yy …

## Decisões/desvios
- referências a DP-xx em DECISOES_PENDENTES.md

## Como validar
comandos e chamadas de exemplo
```

Não avance de fase com critério de aceite pendente, a menos que o motivo esteja registrado e o bloqueio seja externo.

## 8. Diretrizes de testes

- Nome: `Metodo_Cenario_ResultadoEsperado`; estrutura Arrange-Act-Assert; um conceito por teste.
- Cada teste de regra de negócio cita o ID pelo atributo `[Trait("Rule", "RN-05")]` (não por comentário).
- Determinismo: relógio via `FakeTimeProvider`; sem `Thread.Sleep`; sem rede nos unitários e nos de contrato.
- Unitários de Application usam Moq para repositórios e `IActivityEvaluator`; **verifique também a ausência de efeitos colaterais** em falhas (ex.: nada persistido quando a IA falha).
- Integração: `WebApplicationFactory<Program>` + PostgreSQL via Testcontainers, banco novo por classe/coleção de testes, `FakeActivityEvaluator`, relógio controlável. Cenários mínimos em `01_ARQUITETURA.md`, seção 11, e nos critérios de cada fase.
- Teste concorrente obrigatório: múltiplas requisições simultâneas de conclusão da mesma ocorrência → exatamente uma conclusão e XP uma única vez.
- Bordas de tempo obrigatórias: virada de dia, fusos distintos, horário de verão, 29/02, dia 31 em meses curtos, semana iniciando na segunda.

## 9. O que **não** fazer

- Não implementar itens de "Fora do MVP" (`Questify_Especificacao.md`, seção 4): refresh token, transferência de liderança, grupos públicos, desarquivar atividade, notificações, etc.
- Não criar endpoints, campos ou tabelas além do especificado sem registrar em `DECISOES_PENDENTES.md`.
- Não expor atividades pessoais de um usuário a outros usuários, nem em rankings.
- Não aceitar XP, nível, streak ou valores aceitos de peso/dificuldade vindos do cliente.
- Não persistir enum como número inteiro; não usar `float`/`double` em cálculo de XP.
- Não "corrigir" silenciosamente contradições entre documentos — registre-as.
- Não pular testes para "avançar mais rápido".

## 10. Checklist de conformidade final

Antes de declarar o projeto concluído, verifique:

- [ ] Todas as fases (0–9) com critérios de aceite cumpridos e relatórios gerados.
- [ ] `docs/RASTREABILIDADE.md` mapeando `RN-01`…`RN-37` → testes.
- [ ] `docs/DECISOES_PENDENTES.md` sem itens "adotada provisoriamente" sem justificativa.
- [ ] `dotnet build` limpo e `dotnet test` verde (unitários + integração).
- [ ] Clone limpo + `docker compose up` funciona; Swagger acessível em ambiente de desenvolvimento.
- [ ] Rota de dependência entre projetos respeitada (teste de arquitetura verde).
- [ ] Limites de qualidade respeitados (analisadores e teste de arquitetura verdes); exceções, se houver, só com `SuppressMessage` justificada.
- [ ] Revisão manual: um nível de abstração por método, nenhum comentário que explique o "o quê", nenhum código comentado nem `TODO` solto.
- [ ] Nenhum segredo versionado; `.env` ignorado pelo Git; `.env.example` completo.
- [ ] Endpoints, códigos de status e `code` de erro idênticos a `04_API.md`.
