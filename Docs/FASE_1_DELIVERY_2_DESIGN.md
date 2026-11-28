# Fase 1 — Entrega 2: Perfil e Progresso

## Status

Design aprovado em conversa. A implementação ainda não foi iniciada.

## Objetivo

Entregar o perfil do usuário autenticado e a consulta de progresso da Questify:

- `GET /api/v1/users/me`
- `PUT /api/v1/users/me`
- `GET /api/v1/users/me/progress`

A entrega também antecipará os calculadores de nível e streak definidos em
`Docs/03_REGRAS_DE_DOMINIO.md`, para que a API reutilize as regras canônicas e
evite uma implementação provisória na camada de aplicação.

## Escopo

### Incluído

- Leitura do perfil do usuário autenticado.
- Atualização de `displayName` e `timeZoneId`.
- Leitura de XP, nível e streak.
- Cálculo de:
  - XP acumulado dentro do nível atual;
  - XP necessário para o próximo nível;
  - percentual de progresso;
  - streak efetivo conforme a data local do usuário.
- Calculadores de domínio puros e testáveis para nível e streak.
- Validação de entrada e integração com o contrato HTTP existente.
- Testes unitários, de aplicação e de integração com PostgreSQL.
- Atualização da documentação OpenAPI/Swagger dos endpoints.

### Fora do escopo

- Registro de conclusões de tarefas.
- Alteração de XP, nível ou streak por comandos de negócio.
- Livro-razão de transações de XP.
- Conquistas, ranking, agenda ou histórico.
- Alterações estruturais no banco de dados.
- Implementação dos fluxos completos da Fase 2; os calculadores criados aqui
  serão a fundação reutilizável para esses fluxos.

## Decisões de arquitetura

### Domínio

Criar um calculador de nível que use `long` e os limiares definidos na seção 3
de `Docs/03_REGRAS_DE_DOMINIO.md`. Ele deverá calcular o nível para qualquer XP
não negativo, limitar o resultado ao nível 100 e produzir:

- nível atual;
- XP acumulado desde o início do nível;
- XP necessário para o próximo nível;
- percentual de progresso em escala de `0` a `100`;
- `null` para XP do próximo nível e percentual no nível 100.

Criar um serviço de streak efetivo que receba o estado persistido, a data local
atual e aplique a regra da seção 5 de `Docs/03_REGRAS_DE_DOMINIO.md`:

- sem atividade no último dia ou no dia atual: streak efetivo zero;
- atividade no dia atual ou anterior: preservar `CurrentStreak`.

Esses componentes não dependerão de ASP.NET Core, EF Core, relógio global ou
`ICurrentUser`.

### Application

Criar casos de uso independentes:

- `GetCurrentUserProfileUseCase`;
- `UpdateCurrentUserProfileUseCase`;
- `GetCurrentUserProgressUseCase`.

Os casos de uso receberão o `ICurrentUser`, rejeitarão contexto não autenticado
e usarão contratos de repositório orientados ao usuário atual. O update aceitará
somente `displayName` e `timeZoneId`; e-mail, username, senha e identificador
não serão editáveis nesta entrega.

O caso de uso de progresso carregará `User` e `UserProgress`, obterá a data
local usando o fuso persistido e delegará os cálculos aos componentes do
domínio. A camada de aplicação apenas orquestrará e mapeará o resultado para o
DTO de resposta.

### API

Criar um controller separado do controller de autenticação, responsável por:

- `GET /api/v1/users/me`;
- `PUT /api/v1/users/me`;
- `GET /api/v1/users/me/progress`.

As rotas exigirão autenticação Bearer. Nenhuma rota aceitará `userId` no path,
query string ou corpo para definir o alvo da operação.

Respostas de sucesso:

- perfil: `200` com `id`, `email`, `username`, `displayName` e `timeZoneId`;
- atualização: `200` com o perfil atualizado;
- progresso: `200` com `totalXp`, `level`, `xpIntoLevel`,
  `xpForNextLevel`, `progressPercent`, `currentStreak` e `longestStreak`.

Erros seguirão o pipeline existente:

- `401` para ausência ou invalidade do Bearer token;
- `400` para corpo ou campos inválidos;
- `404` somente quando o recurso autenticado não puder ser encontrado pelo
  caso de uso, sem expor detalhes internos;
- `500` para falhas inesperadas, convertidas pelo middleware global.

### Infrastructure

Estender o repositório de usuários com consultas e atualização do usuário
atual, mantendo as consultas parametrizadas e o isolamento por `UserId`.
Reutilizar o mapeamento e a relação 1:1 existentes entre `users` e
`user_progress`.

Não criar migração nesta entrega. A atualização deverá persistir somente os
campos permitidos e usar a unidade de trabalho existente.

## Validação

### Testes unitários

- fronteiras de nível: XP `0`, `99`, `100`, `299`, `300`, `4.499`,
  `4.500`, `495.000` e valores acima do máximo;
- cálculo de XP dentro do nível, próximo nível e percentual;
- nível 100 com campos de próximo nível nulos;
- streak efetivo para hoje, ontem, data anterior e estado nulo;
- normalização/validação de `displayName` e `timeZoneId`.

### Testes de aplicação

- rejeição de contexto não autenticado;
- leitura do perfil e progresso do usuário correto;
- atualização apenas dos campos permitidos;
- preservação de e-mail, username e demais dados não editáveis;
- propagação explícita de usuário ausente e falhas de persistência.

### Testes de integração

Usar o PostgreSQL/Testcontainers já adotado pela Entrega 1:

- obter perfil após registro;
- atualizar perfil e reler o resultado;
- rejeitar payload inválido;
- retornar `401` sem autenticação;
- impedir acesso cruzado entre dois usuários;
- retornar progresso inicial;
- validar cenários de nível e streak persistidos;
- confirmar que a atualização não altera `user_progress`.

## Critérios de aceite

- Os três endpoints funcionam conforme `Docs/04_API.md`.
- Os cálculos usam as fórmulas canônicas do domínio e não lógica duplicada na
  API, Application ou Infrastructure.
- O alvo de todas as operações é exclusivamente o usuário autenticado.
- Campos não editáveis permanecem inalterados.
- Os testes unitários, de aplicação e de integração passam.
- O build Release e a documentação OpenAPI são válidos.
