# Fase 1 — Usuários e Autenticação

## Objetivo

Implementar cadastro, login, perfil e progresso inicial dos usuários, mantendo a
Clean Architecture aprovada e dividindo a fase em duas entregas verticais:

1. Autenticação: cadastro e login.
2. Perfil e progresso: leitura/edição do perfil e consulta do progresso.

## Decisões de escopo

- A Entrega 1 cria `UserProgress` junto com `User`, na mesma transação, com
  nível 1 e XP 0.
- Os endpoints de perfil e progresso ficam na Entrega 2.
- O cliente nunca informa `userId` para acessar seus próprios dados.
- O XP não é aceito no request; o progresso inicial é criado exclusivamente
  pelo backend.
- A implementação ocorre diretamente no branch principal, sem worktree.

## Arquitetura

O fluxo seguirá:

```text
API -> Application -> Domain
API -> Infrastructure -> Application, Domain
```

### Domain

- Entidades `User` e `UserProgress`.
- Invariantes de identidade e estado inicial.
- Nenhuma dependência de ASP.NET Core, EF Core ou infraestrutura.

### Application

- `RegisterUserUseCase`.
- `LoginUseCase`.
- Caso de uso de perfil e progresso na Entrega 2.
- Contratos imutáveis de comando, resposta e consulta.
- Abstrações `IPasswordHasher`, `ITokenService`, repositórios e `ICurrentUser`.
- Validadores FluentValidation.

Cada caso de uso terá um método público assíncrono com `CancellationToken` e
será registrado como `Scoped`.

### Infrastructure

- Configurações EF Core de `User` e `UserProgress`.
- Repositório de usuários.
- `PasswordHasher` baseado em PBKDF2-HMAC-SHA256:
  - salt aleatório de 16 bytes;
  - pelo menos 600.000 iterações;
  - hash de 32 bytes;
  - formato versionado e autodescritivo;
  - comparação com `CryptographicOperations.FixedTimeEquals`.
- `JwtTokenService` com HS256, claims `sub`, `email`, `jti`, `iat` e `exp`.
- Migração PostgreSQL com índices únicos case-insensitive para e-mail e username.

### API

#### Entrega 1

- `POST /api/v1/auth/register`
- `POST /api/v1/auth/login`

Ambos serão públicos e protegidos pela política de rate limit `auth`.

#### Entrega 2

- `GET /api/v1/users/me`
- `PUT /api/v1/users/me`
- `GET /api/v1/users/me/progress`

Esses endpoints exigirão autenticação JWT e usarão `ICurrentUser`.

## Fluxos

### Registro

1. Validar formato, tamanho e regras de senha.
2. Validar `timeZoneId`, usando `America/Sao_Paulo` como padrão quando ausente.
3. Verificar e-mail e username de forma case-insensitive.
4. Gerar hash da senha.
5. Criar `User` e `UserProgress` inicial.
6. Persistir ambos na mesma unidade de trabalho.
7. Retornar HTTP 201 com os dados do usuário e token.

Violações de unicidade retornam HTTP 409 com `email_already_registered` ou
`username_already_taken`.

### Login

1. Validar `emailOrUsername` e senha.
2. Localizar por e-mail ou username sem diferenciar maiúsculas/minúsculas.
3. Verificar o hash com comparação em tempo constante.
4. Emitir JWT com expiração configurada.
5. Retornar HTTP 200 com token, expiração e usuário.

Usuário inexistente ou senha incorreta retornam HTTP 401 com mensagem genérica.
Senha nunca aparece em logs, respostas ou exceções.

### Perfil e progresso

- `GET /api/v1/users/me` retorna apenas o usuário identificado pelo token.
- `PUT /api/v1/users/me` altera somente `displayName` e `timeZoneId`.
- `GET /api/v1/users/me/progress` retorna estado inicial correto:
  `totalXp = 0`, `level = 1`, streaks zerados e progresso para o próximo nível.
- A fórmula completa de níveis e streak será centralizada na Fase 2; a Entrega 2
  não duplicará regras de domínio.

## Erros e segurança

- Erros usam o middleware global em `ProblemDetails` RFC 9457.
- Mensagens exibidas ao usuário permanecem em PT-BR.
- Credenciais inválidas usam resposta genérica para evitar enumeração.
- Segredo JWT vem de configuração/ambiente e falha no startup quando ausente ou
  fraco.
- Endpoints de perfil/progresso não aceitam identificadores arbitrários.
- Nenhum segredo ou senha será persistido em texto puro ou versionado.

## Testes e critérios de aceite

### Entrega 1

- Testes unitários do hasher:
  hash diferente para a mesma senha, verificação correta/incorreta e formato
  inválido.
- Testes unitários de validação e emissão de claims JWT.
- Teste de integração de registro, incluindo criação atômica de progresso.
- Registro duplicado por e-mail e username retorna os códigos corretos.
- Login válido retorna token utilizável.
- Login inválido retorna 401 genérico.
- Endpoint protegido sem token retorna 401.

### Entrega 2

- `GET /users/me` retorna o usuário autenticado.
- `PUT /users/me` atualiza somente campos permitidos.
- `timeZoneId` inválido retorna 400.
- Usuário não autenticado recebe 401.
- Usuários não conseguem acessar ou alterar dados de outros usuários.
- Progresso recém-criado retorna nível 1 e XP 0.

Toda entrega deve compilar sem warnings, manter os testes anteriores verdes,
aplicar a migração do zero e respeitar os limites de dependência e qualidade.

## Fora desta fase

- Atividades, XP por conclusão, recorrência e streak efetivo.
- Refresh token, OAuth, recuperação de senha e verificação de e-mail.
- Conquistas, grupos, ranking e avaliação por IA.
