# 01 — Arquitetura

> Complementa `Questify_Especificacao.md`. Define camadas, projetos, pacotes, padrões e convenções técnicas.

---

## 1. Estrutura da solução

```text
Questify/
├── global.json                      # fixa o SDK 8.0.x
├── Directory.Build.props            # Nullable, ImplicitUsings, TreatWarningsAsErrors
├── .editorconfig                    # severidade das regras de qualidade (seção 10.1)
├── CodeMetricsConfig.txt            # limite de complexidade ciclomática (CA1502)
├── SonarLint.xml                    # limites de linhas, parâmetros e aninhamento
├── docker-compose.yml
├── .env.example
├── Questify.sln
│
├── src/
│   ├── Questify.API/
│   │   ├── Controllers/
│   │   ├── Contracts/               # Requests/Responses HTTP (se diferentes dos DTOs de Application)
│   │   ├── Middlewares/             # ExceptionHandling, CorrelationId
│   │   ├── Extensions/              # Registro de DI, Swagger, JWT, RateLimiter
│   │   ├── Security/                # CurrentUser (implementa ICurrentUser)
│   │   ├── appsettings.json
│   │   ├── Dockerfile
│   │   └── Program.cs
│   │
│   ├── Questify.Application/
│   │   ├── Abstractions/            # ICurrentUser, IPasswordHasher, ITokenService, IActivityEvaluator,
│   │   │                            # IUnitOfWork, IDomainEventDispatcher, query interfaces (leitura)
│   │   ├── DTOs/
│   │   ├── UseCases/
│   │   │   ├── Users/
│   │   │   ├── Activities/
│   │   │   ├── Completions/
│   │   │   ├── Groups/
│   │   │   ├── Invitations/
│   │   │   ├── Gamification/
│   │   │   └── Achievements/
│   │   ├── EventHandlers/           # Handlers de eventos de domínio
│   │   ├── Validators/              # FluentValidation
│   │   ├── Exceptions/              # Exceções de aplicação (NotFound, Conflict, Forbidden…)
│   │   └── DependencyInjection.cs
│   │
│   ├── Questify.Domain/
│   │   ├── Entities/
│   │   ├── ValueObjects/            # RecurrenceRule, Weight, Difficulty, XpAmount…
│   │   ├── Enums/
│   │   ├── Services/                # XpCalculator, LevelCalculator
│   │   ├── Recurrence/              # IRecurrenceStrategy e implementações
│   │   ├── Achievements/            # IAchievementCriterion e implementações
│   │   ├── Specifications/
│   │   ├── Events/
│   │   ├── Interfaces/              # Contratos de repositório (escrita)
│   │   └── Exceptions/              # DomainException e derivadas
│   │
│   └── Questify.Infrastructure/
│       ├── Data/                    # QuestifyDbContext, UnitOfWork, Migrations/, Seed
│       ├── Configurations/          # IEntityTypeConfiguration<T>
│       ├── Repositories/
│       ├── Queries/                 # Implementações das query interfaces (projeções EF)
│       ├── Authentication/          # PasswordHasher, JwtTokenService
│       ├── Ai/                      # AnthropicActivityEvaluator, FakeActivityEvaluator, options
│       ├── Events/                  # InProcessDomainEventDispatcher
│       └── DependencyInjection.cs
│
└── tests/
    ├── Questify.UnitTests/          # Domain + Application (Moq)
    └── Questify.IntegrationTests/   # WebApplicationFactory + Testcontainers PostgreSQL
```

> **Mudança em relação à especificação inicial:** `Questify.Tests` foi dividido em dois projetos porque os testes de integração exigem Docker e pacotes próprios (Testcontainers, `Mvc.Testing`). Os testes unitários devem rodar sem Docker nem rede.

## 2. Regra de dependência entre projetos

```text
API ──► Application ──► Domain
 │            ▲
 └──► Infrastructure ──► Application, Domain
```

| Projeto | Pode referenciar | Não pode referenciar |
|---|---|---|
| Domain | nada (somente BCL) | Application, Infrastructure, API, EF Core, ASP.NET, FluentValidation |
| Application | Domain | Infrastructure, API, EF Core, ASP.NET |
| Infrastructure | Application, Domain | API |
| API | Application, Infrastructure (somente para composição de DI) | — |

O Domain **não** usa atributos de EF Core nem de serialização. Mapeamento fica em `Infrastructure/Configurations`.

Recomenda-se um teste de arquitetura simples (reflexão sobre assemblies referenciados) em `UnitTests` que falhe se a regra acima for violada.

## 3. Pacotes (NuGet)

Use a **última versão estável 8.x** para pacotes Microsoft/EF/Npgsql, compatíveis com .NET 8.

| Projeto | Pacotes |
|---|---|
| API | `Microsoft.AspNetCore.Authentication.JwtBearer`, `Swashbuckle.AspNetCore` |
| Application | `FluentValidation`, `FluentValidation.DependencyInjectionExtensions`, `Microsoft.Extensions.DependencyInjection.Abstractions`, `Microsoft.Extensions.Logging.Abstractions` |
| Infrastructure | `Npgsql.EntityFrameworkCore.PostgreSQL`, `Microsoft.EntityFrameworkCore.Design`, `EFCore.NamingConventions` (snake_case), `Microsoft.Extensions.Http.Resilience`, `System.IdentityModel.Tokens.Jwt` |
| Todos os projetos de `src/` | `SonarAnalyzer.CSharp` (somente análise: `PrivateAssets="all"`; ver seção 10.1) |
| UnitTests | `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, `Moq`, `Microsoft.Extensions.TimeProvider.Testing` |
| IntegrationTests | os de UnitTests + `Microsoft.AspNetCore.Mvc.Testing`, `Testcontainers.PostgreSql` |

**Decisões de dependência:**

- **Não** usar MediatR: o dispatcher de eventos e os handlers de casos de uso são simples e implementados no próprio projeto (menos dependências e nenhuma questão de licenciamento).
- **Não** usar bibliotecas de asserção adicionais: usar `Assert` do xUnit.
- **Não** usar AutoMapper: mapeamento manual (métodos de extensão ou construtores estáticos nos DTOs).

## 4. Casos de uso (Application)

Cada caso de uso é uma **classe própria**, com um único método público, registrada no DI como `Scoped`:

```csharp
public sealed class CompleteOccurrenceUseCase
{
    public Task<CompletionResult> ExecuteAsync(
        CompleteOccurrenceCommand command, CancellationToken cancellationToken);
}
```

Regras:

- Comandos/consultas são `record` imutáveis.
- O caso de uso orquestra: carrega agregados via repositórios, chama o domínio, persiste via `IUnitOfWork`, dispara eventos. **Regra de negócio fica no Domain**, não no caso de uso.
- Autorização por recurso é verificada no caso de uso (usando `ICurrentUser`) antes de qualquer mutação.
- Toda assinatura assíncrona pública recebe `CancellationToken`.
- Validação de entrada com FluentValidation **antes** de executar o caso de uso (filtro/middleware na API ou chamada explícita no início do caso de uso — escolher uma abordagem e aplicá-la uniformemente).

### Leitura vs. escrita (CQRS leve)

- **Escrita:** repositórios de agregado (`Domain/Interfaces`), ex.: `IActivityRepository`, `IUserRepository`, `IUserProgressRepository`, `IGroupRepository`, `IGroupInvitationRepository`, `IActivityCompletionRepository`, `IAchievementRepository`.
- **Leitura:** interfaces de consulta em `Application/Abstractions` retornando DTOs de projeção (ex.: `IAgendaQueries`, `IRankingQueries`, `ICompletionHistoryQueries`), implementadas em `Infrastructure/Queries` com `AsNoTracking()` e projeção direta (`Select`) — sem carregar agregados inteiros.

## 5. Tratamento de erros

Exceções para fluxos não felizes (suficiente para o porte do projeto), mapeadas por um middleware global para `ProblemDetails` (RFC 9457):

| Exceção | Camada | HTTP | `code` típico |
|---|---|---|---|
| `ValidationException` (FluentValidation) | Application | 400 | `validation_error` |
| `UnauthorizedException` | Application | 401 | `unauthorized` |
| `ForbiddenException` | Application | 403 | `forbidden` |
| `NotFoundException` | Application | 404 | `not_found` |
| `ConflictException` | Application | 409 | específico (ver `04_API.md`) |
| `DomainException` (e derivadas) | Domain | 422 | específico (ver `04_API.md`) |
| `ExternalServiceUnavailableException` | Application | 503 | `ai_evaluation_unavailable` |
| Qualquer outra | — | 500 | `internal_error` (sem detalhes ao cliente; log completo) |

Cada exceção carrega um `Code` estável (string `snake_case`) usado no campo `code` do `ProblemDetails`. Mensagens ao usuário em PT-BR.

## 6. Eventos de domínio

- Entidades acumulam eventos em uma lista (`IReadOnlyCollection<IDomainEvent> DomainEvents`).
- `IDomainEventDispatcher` (Application/Abstractions) despacha eventos **em processo e de forma síncrona**, **dentro da mesma unidade de trabalho/transação**, antes do commit final.
- Handlers implementam `IDomainEventHandler<TEvent>` e são resolvidos por DI.
- Eventos do MVP: `ActivityCompleted`, `GroupMemberJoined`.
- Sem outbox nem mensageria no MVP.

## 7. Persistência

- `QuestifyDbContext` com `IEntityTypeConfiguration<T>` por entidade; snake_case via `EFCore.NamingConventions`.
- Enums persistidos como **string** (`HasConversion<string>()`).
- Datas/horas em `timestamptz` (UTC). Datas de calendário em `date` (`DateOnly`).
- **Concorrência otimista** em `user_progress` e `activities` usando a coluna de sistema `xmin` do PostgreSQL como token de concorrência, conforme a documentação do provider Npgsql para EF Core 8.
- `IUnitOfWork.SaveChangesAsync` envolve a transação; casos de uso que fazem várias escritas dependentes (conclusão) usam **uma única transação**.
- Violação de índice único (`PostgresException` SQLSTATE `23505`) é traduzida em `ConflictException` pelo repositório/UoW, não vazada para a API.
- Migrações em `Infrastructure/Data/Migrations`; aplicar automaticamente no start **somente** em `Development` e em testes; em produção, via comando explícito.

## 8. Autenticação e segurança

- **Hash de senha:** PBKDF2-HMAC-SHA256 via `Rfc2898DeriveBytes.Pbkdf2`, salt aleatório de 16 bytes, ≥ 600.000 iterações, hash de 32 bytes; formato armazenado autodescritivo (ex.: `v1.<iterações>.<saltBase64>.<hashBase64>`) para permitir migração futura. Comparação com `CryptographicOperations.FixedTimeEquals`.
- **JWT:** algoritmo HS256, claims `sub` (userId), `email`, `jti`, `iat`, `exp`; validação de emissor, audiência, assinatura e expiração; `ClockSkew` de no máximo 1 minuto. Segredo (`Jwt:Secret`) com ≥ 32 bytes, lido de variável de ambiente.
- **Autorização:** `[Authorize]` por padrão em todos os controllers; apenas `register`, `login` e `health` anônimos (`[AllowAnonymous]`). Regras por recurso nos casos de uso.
- **Rate limiting:** `AddRateLimiter` nativo do ASP.NET Core 8: política por IP para `auth/*` e política por usuário para endpoints que disparam IA.
- **Fuso horário:** imagem Docker deve conter `tzdata` (necessário para IDs IANA em Linux).
- **CORS:** origens configuráveis em `Cors:AllowedOrigins`.

## 9. Mapeamento SOLID / padrões para o código

| Elemento | Onde | Observações |
|---|---|---|
| `IRecurrenceStrategy` + `NoRecurrenceStrategy`, `DailyRecurrenceStrategy`, `WeeklyRecurrenceStrategy`, `MonthlyRecurrenceStrategy` | `Domain/Recurrence` | Métodos: `IsOccurrenceOn(rule, date)`, `GetOccurrences(rule, from, to)`, `XpFactor(rule)`. Resolvidas por `RecurrenceType` (mapa/fábrica estática). |
| `IAchievementCriterion` + uma classe por conquista | `Domain/Achievements` | Cada uma declara quais eventos a disparam e avalia o critério sobre dados fornecidos por uma interface de consulta. Adicionar conquista não altera o fluxo central (OCP). |
| `XpCalculator`, `LevelCalculator` | `Domain/Services` | Funções puras, sem I/O. |
| `UserProgress.AddXp`, `UserProgress.RegisterActivityDay` | `Domain/Entities` | Mantêm invariantes de XP/nível/streak. |
| Specifications | `Domain/Specifications` | Ex.: `OccurrenceCanBeCompletedSpecification`, `UserCanBeInvitedSpecification`. |
| `IActivityEvaluator` | `Application/Abstractions` | Implementada em `Infrastructure/Ai`. Ver `05_AVALIACAO_IA.md`. |
| `RecurrenceRule` (value object) | `Domain/ValueObjects` | Criação por `Create(...)` validando invariantes; imutável. |

## 10. Convenções de código

- C# 12, `Nullable` habilitado, `ImplicitUsings` habilitado, namespaces *file-scoped*.
- Classes `sealed` por padrão; `record` para DTOs/comandos/eventos.
- Entidades com construtores privados + métodos de fábrica estáticos; setters privados; mudanças de estado apenas por métodos que preservam invariantes.
- Sem `async void`; sufixo `Async` em métodos assíncronos; sem `.Result`/`.Wait()`.
- Não usar `DateTime.UtcNow`/`DateTime.Now`: **sempre `TimeProvider`** injetado.
- Identificadores em inglês; mensagens ao usuário em PT-BR centralizadas (constantes ou recursos), não espalhadas.
- Um tipo público por arquivo; nome do arquivo = nome do tipo.
- Sem lógica de negócio em controllers: controller só faz binding, chama o caso de uso e mapeia o resultado HTTP.
- Logs com `ILogger<T>` e *message templates* (sem interpolação de string); nunca logar senhas, tokens, chave de API nem texto livre completo de atividades.

### 10.1 Limites de qualidade do código (D-23)

Valem para todo código de `src/`. Violação **quebra o build** (ver "Como é verificado").

| Regra | Limite |
|---|---|
| Linhas por método | Ideal até 20; **máximo 30** |
| Parâmetros por método | **Até 3** (`CancellationToken` conta). Acima disso, agrupar em `record` (comando, request, query ou value object) |
| Complexidade ciclomática | **Até 9** por método |
| Aninhamento (`if`/`for`/`while`/`switch`/`try`) | **Até 1 nível**: dentro de um bloco de controle não pode haver outro |
| Linhas por classe | **Até 300** |
| Dependências no construtor | **Até 5** |
| Nível de abstração | **Um por método**. Se precisa de comentário para separar blocos, extrair um método |
| Comentários | **Evitar ao máximo** (política abaixo) |

**Fora do escopo dos limites:** código gerado, migrações e *snapshot* do EF, `record` posicionais usados como DTO/comando (a regra de parâmetros vale para métodos e construtores de classes comuns) e projetos de teste.

#### Como cumprir na prática

- **Retorno antecipado (*guard clauses*)** no lugar de `if` aninhado: validar e sair primeiro, deixar o caminho feliz sem recuo.
- **Extrair método** com nome que descreve a intenção. O método público de um caso de uso deve ler como um **sumário** de passos, cada um com nome próprio:

```csharp
public async Task<CompletionResult> ExecuteAsync(
    CompleteOccurrenceCommand command, CancellationToken cancellationToken)
{
    var activity = await _access.GetVisibleActiveAsync(command.ActivityId, cancellationToken);
    var occurrence = await _resolver.ResolveAsync(activity, command.OccurrenceDate, cancellationToken);
    var completion = await _recorder.RecordAsync(activity, occurrence, cancellationToken);
    await _unitOfWork.CommitAsync(cancellationToken);
    return CompletionResult.From(completion);
}
```

- **LINQ ou método extraído** no lugar de `foreach` com `if` dentro (`foreach (var a in items.Where(IsEligible)) Process(a);`).
- **Polimorfismo / Strategy / Specification** no lugar de cadeias de `if`/`switch` (já previstos: `IRecurrenceStrategy`, `IAchievementCriterion`, `Specifications`).
- **Objeto de parâmetros** quando passar de 3 argumentos: o `record` deve representar um conceito (ex.: `AgendaQuery(UserId, From, To)`, `ActivityDraft(...)`), não um "saco de argumentos".
- **Controllers:** ações com rota + corpo + `CancellationToken` passam de 3 parâmetros com facilidade; usar um *request* que agrupa as origens (`[FromRoute]`, `[FromBody]`) em vez de vários parâmetros.
- **Dependências ≤ 5:** quando um caso de uso precisar de mais, **agrupar dependências coesas** atrás de um colaborador com responsabilidade única (ex.: `IOccurrenceResolver`, `ICompletionRecorder`, `IUserLocalClock` que combina `TimeProvider` e fuso do usuário). **Não** contornar com `IServiceProvider`, *service locator* ou um "contexto" que apenas empacota dependências. A retentativa por concorrência otimista fica em um colaborador próprio, fora do caso de uso.
- **Classe perto de 300 linhas** é sinal de múltiplas responsabilidades: dividir por responsabilidade, não por tamanho.

#### Política de comentários

- Não comentar **o quê** o código faz: renomear ou extrair um método.
- Sem código comentado. Sem `TODO` solto: pendências vão para `docs/DECISOES_PENDENTES.md`.
- Sem comentários XML (`///`). A documentação narrativa da API fica em `04_API.md`; no Swagger usar apenas atributos (`[ProducesResponseType]`) e nomes claros.
- Referência a regra de negócio nos testes é feita por `[Trait("Rule", "RN-xx")]`, não por comentário.
- **Única exceção:** comentário curto (1 a 3 linhas), junto do trecho, explicando o **porquê** de um método muito complexo que não pode ser simplificado (ex.: contorno de limitação de um provedor, algoritmo não óbvio).
- Supressão de regra de análise só com `[SuppressMessage(..., Justification = "...")]` preenchida; nunca `#pragma warning disable` sem justificativa.

#### Como é verificado

1. **`.editorconfig`** na raiz com as regras abaixo em severidade `error`.
2. **`CodeMetricsConfig.txt`** (incluído como `AdditionalFiles`) com `CA1502: 9` para complexidade ciclomática, com `CA1502` e `CA1506` habilitadas como erro. Na Fase 0, validar com um método de teste que o limite de 9 passa e 10 falha (confirmar se o analisador dispara em "maior que" ou "maior ou igual" o valor configurado e ajustar o número).
3. **`SonarAnalyzer.CSharp`** configurado por `SonarLint.xml` (incluído como `AdditionalFiles`):

```xml
<AnalysisInput>
  <Rules>
    <Rule><Key>S138</Key><Parameters><Parameter><Key>max</Key><Value>30</Value></Parameter></Parameters></Rule>
    <Rule><Key>S107</Key><Parameters>
      <Parameter><Key>max</Key><Value>3</Value></Parameter>
      <Parameter><Key>constructorMax</Key><Value>5</Value></Parameter>
    </Parameters></Rule>
    <Rule><Key>S134</Key><Parameters><Parameter><Key>max</Key><Value>1</Value></Parameter></Parameters></Rule>
    <Rule><Key>S104</Key><Parameters><Parameter><Key>maximumFileLocThreshold</Key><Value>300</Value></Parameter></Parameters></Rule>
  </Rules>
</AnalysisInput>
```

   (S138 = linhas por método, S107 = parâmetros de método e de construtor, S134 = aninhamento, S104 = linhas por arquivo, que equivale a linhas por classe com um tipo por arquivo.) **Confirmar os nomes das regras e dos parâmetros na documentação da versão instalada do pacote**; se algum limite não puder ser configurado, cobri-lo com o teste de arquitetura do item 4.
4. **Teste de arquitetura de qualidade** (`UnitTests`, por reflexão): nenhuma classe de `src/` com mais de 5 dependências no construtor e nenhum método com mais de 3 parâmetros (excluídos os itens "fora do escopo" acima). Esse teste é a rede de segurança independente do analisador.
5. **Revisão:** a ausência de comentários desnecessários e o nível de abstração único por método não são verificáveis por ferramenta; fazem parte do checklist final (`07`, seção 10).

## 11. Testes

| Tipo | Escopo | Ferramentas |
|---|---|---|
| Unitários — Domain | XP, níveis, recorrência (incluindo bordas de mês/ano/bissexto), streak, conquistas, value objects, invariantes | xUnit, `FakeTimeProvider` |
| Unitários — Application | Casos de uso com repositórios e `IActivityEvaluator` simulados (Moq): fluxo, autorização, erros | xUnit, Moq |
| Contrato — IA | `AnthropicActivityEvaluator` com `HttpMessageHandler` falso: resposta válida, JSON inválido, valores fora da faixa, timeout, 429, 5xx, `stop_reason` anômalo | xUnit |
| Integração | Fluxos HTTP ponta a ponta contra PostgreSQL real (Testcontainers) com `FakeActivityEvaluator` | `WebApplicationFactory`, Testcontainers |
| Arquitetura | Regra de dependência entre projetos; limites de qualidade (≤ 5 dependências no construtor, ≤ 3 parâmetros por método — seção 10.1) | reflexão |

Convenções: nome `Metodo_Cenario_ResultadoEsperado`; padrão Arrange-Act-Assert; testes determinísticos (sem `Thread.Sleep`, sem relógio real); cada teste de regra referencia o `RN-xx` por `[Trait("Rule", "RN-xx")]` (sem comentários).

Casos de integração mínimos (ver também `06_PLANO_DE_IMPLEMENTACAO.md`):

1. Registro → login → criar atividade → concluir → ver XP/nível.
2. Concluir duas vezes a mesma ocorrência → segundo retorna 409 e XP não duplica; chamadas concorrentes concedem XP uma vez só.
3. Falha da IA → 503 e nenhuma atividade criada.
4. Grupo: criar → convidar → aceitar → atividade de grupo → conclusão individual → ranking.
5. Isolamento: usuário B não acessa atividade pessoal do usuário A (404).

## 12. Docker

- `Dockerfile` multi-stage (SDK 8.0 para build; `aspnet:8.0` para runtime), usuário não-root, `tzdata` presente.
- `docker-compose.yml` com serviços `db` (PostgreSQL 16, volume nomeado, `healthcheck` com `pg_isready`) e `api` (depende de `db` saudável; variáveis via `.env`).
- `.env.example` versionado; `.env` no `.gitignore`.
