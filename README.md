# Questify Phase 0 — Local Setup

> Pré-requisito: SDK .NET **8.0.x** instalado (o `global.json` fixa `8.0.100` com `rollForward: latestFeature`, sem avanço para major 9/10).

## Checklist de validação local (ordem exata)

```powershell
dotnet restore -p:RestoreIgnoreFailedSources=true -p:RestoreTreatWarningsAsErrors=false -p:NuGetAudit=false -p:WarningsNotAsErrors=NU1801%3BNU1900
dotnet build --configuration Release --no-restore
dotnet restore tests\Questify.UnitTests\Questify.UnitTests.csproj -p:Configuration=Release -p:RestoreIgnoreFailedSources=true -p:RestoreTreatWarningsAsErrors=false -p:NuGetAudit=false -p:WarningsNotAsErrors=NU1801%3BNU1900
dotnet test tests\Questify.UnitTests --configuration Release --no-restore
dotnet restore tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj -p:Configuration=Release -p:RestoreIgnoreFailedSources=true -p:RestoreTreatWarningsAsErrors=false -p:NuGetAudit=false -p:WarningsNotAsErrors=NU1801%3BNU1900
dotnet test tests\Questify.IntegrationTests --configuration Release --no-restore
docker compose config
docker compose up --build
Invoke-WebRequest http://localhost:8080/health -UseBasicParsing
```

### Resultado esperado

- `Invoke-WebRequest http://localhost:8080/health -UseBasicParsing` retorna **status 200**.
- `ConnectionStrings__Default` deve ser fornecida por `.env`, variável de ambiente ou user-secrets (sem senha versionada em `appsettings`).
- Provider de IA para fases futuras deve ser `Fake` em desenvolvimento.
- `Jwt:Secret` deve ter no mínimo **32 bytes**.
- As políticas de rate limit (`auth` e `ai-evaluation`) já estão registradas, mas nesta Fase 0 só existe `/health`; a aplicação por endpoint ficará para as fases com endpoints funcionais.

## Docker

1. Copie `.env.example` para `.env`.
2. Ajuste os placeholders para o ambiente local (incluindo senha do banco e `ConnectionStrings__Default`).
3. Execute:

```powershell
docker compose up --build -d
```

Para encerrar sem remover o volume nomeado do banco:

```powershell
docker compose down
```

## Auth (Fase 1)

### Variáveis obrigatórias

Configure antes de subir a API:

- `ConnectionStrings__Default`
- `Jwt__Secret` (mínimo 32 bytes)
- `Jwt__Issuer`
- `Jwt__Audience`
- `Auth__AccessTokenMinutes`
- `Cors__AllowedOrigins__0`

### Register

```powershell
curl -X POST http://localhost:8080/api/v1/auth/register `
  -H "Content-Type: application/json" `
  -d "{\"email\":\"ana.silva@example.com\",\"username\":\"ana.silva\",\"displayName\":\"Ana Silva\",\"password\":\"Senha-forte-123!\",\"timeZoneId\":\"America/Sao_Paulo\"}"
```

### Login

```powershell
curl -X POST http://localhost:8080/api/v1/auth/login `
  -H "Content-Type: application/json" `
  -d "{\"emailOrUsername\":\"ana.silva\",\"password\":\"Senha-forte-123!\"}"
```
