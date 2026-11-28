# Questify Phase 0 — Local Setup

## Checklist de validação local (ordem exata)

```powershell
dotnet restore
dotnet build --no-restore
dotnet test tests\Questify.UnitTests
docker compose up --build
Invoke-WebRequest http://localhost:8080/health -UseBasicParsing
```

### Resultado esperado

- `Invoke-WebRequest http://localhost:8080/health -UseBasicParsing` retorna **status 200**.
- Conexão local padrão: `Host=localhost;Port=5432;Database=questify_dev;Username=questify;Password=questify`.
- Provider de IA para fases futuras deve ser `Fake` em desenvolvimento.
- `Jwt:Secret` deve ter no mínimo **32 bytes**.

## Docker

1. Copie `.env.example` para `.env`.
2. Ajuste os placeholders para o ambiente local.
3. Execute:

```powershell
docker compose up --build -d
```

Para encerrar sem remover o volume nomeado do banco:

```powershell
docker compose down
```
