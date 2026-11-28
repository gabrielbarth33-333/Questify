# Fase 0 — Fundação
**Status:** concluída

## Entregue
- Testes de arquitetura atualizados em `tests/Questify.UnitTests/Architecture/ProjectDependencyTests.cs` cobrindo dependências proibidas e bloqueio de referência de produção para assemblies de teste.
- Ajustes de segurança/configuração em `appsettings.json` e `appsettings.Development.json` (`Jwt:Secret` vazio e sem senha de banco versionada).
- Execução do gate local completo com evidências de saída.
- Verificação manual de arquivos alterados e checagem de whitespace (`git diff --check`).

## Critérios de aceite
- Dependências entre camadas validadas por:
  - `dotnet test tests\Questify.UnitTests --configuration Release --no-restore`
  - Evidência: `Aprovado ... Total: 28, Com falha: 0`.
- Testes de integração/health:
  - `dotnet test tests\Questify.IntegrationTests --configuration Release --no-restore`
  - Evidência: `Aprovado ... Total: 13, Com falha: 0`.
- Build release:
  - `dotnet build --configuration Release --no-restore`
  - Evidência: `Compilação com êxito. 0 Erro(s)`.
- Docker Compose:
  - `docker compose config`
  - Evidência: composição renderizada com `db` + `api` e healthchecks.
- Health check do Compose (Task 6):
  - `docker compose up --build -d`
  - `Invoke-WebRequest http://localhost:8080/health -UseBasicParsing`
  - `docker compose down`
  - Evidência: `StatusCode 200`, containers iniciados/parados com sucesso.

## Regras cobertas
- `Domain` não referencia `Application`, `Infrastructure` ou `API`.
- `Application` não referencia `Infrastructure` ou `API` (e referencia `Domain`).
- `Infrastructure` não referencia `API` (e referencia `Application`/`Domain`).
- Assemblies de produção (`Domain`, `Application`, `Infrastructure`, `API`) não referenciam `Questify.UnitTests` nem `Questify.IntegrationTests`.

## Decisões/desvios
- O comando bruto do gate (`dotnet build/test` sem preparação) falhou por feed privado inacessível (`NU1900` em `NeoNuget@Local`).
- Workaround aplicado **somente no restore**:
  - `dotnet restore -p:RestoreIgnoreFailedSources=true -p:RestoreTreatWarningsAsErrors=false -p:NuGetAudit=false -p:WarningsNotAsErrors=NU1801%3BNU1900`
  - restores direcionados para os projetos de teste em `Release` antes de `--no-restore`.
- As políticas de rate limit (`auth` e `ai-evaluation`) permanecem registradas no bootstrap da API, mas não são aplicadas em endpoints nesta fase porque a Fase 0 expõe apenas `/health`.
- Migração vazia não se aplica na Fase 0: a primeira migração EF só deve ser gerada na Fase 1, quando as entidades do domínio forem introduzidas.
- Não foi necessário criar `Docs/DECISOES_PENDENTES.md`.

## Como validar
Pré-requisito: SDK .NET **8.0.x** disponível localmente (baseline fixado em `global.json` com `rollForward: latestFeature`).

```powershell
dotnet restore -p:RestoreIgnoreFailedSources=true -p:RestoreTreatWarningsAsErrors=false -p:NuGetAudit=false -p:WarningsNotAsErrors=NU1801%3BNU1900
dotnet build --configuration Release --no-restore
dotnet restore tests\Questify.UnitTests\Questify.UnitTests.csproj -p:Configuration=Release -p:RestoreIgnoreFailedSources=true -p:RestoreTreatWarningsAsErrors=false -p:NuGetAudit=false -p:WarningsNotAsErrors=NU1801%3BNU1900
dotnet test tests\Questify.UnitTests --configuration Release --no-restore
dotnet restore tests\Questify.IntegrationTests\Questify.IntegrationTests.csproj -p:Configuration=Release -p:RestoreIgnoreFailedSources=true -p:RestoreTreatWarningsAsErrors=false -p:NuGetAudit=false -p:WarningsNotAsErrors=NU1801%3BNU1900
dotnet test tests\Questify.IntegrationTests --configuration Release --no-restore
docker compose config
docker compose up --build -d
Invoke-WebRequest http://localhost:8080/health -UseBasicParsing
docker compose down
git --no-pager diff --check
```
