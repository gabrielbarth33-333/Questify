# Task 6 Report — Docker, Local Config and Documentation

## Status
- ✅ Completed.

## Commits
- `chore(phase-0): add docker local setup and docs`

## Exact Commands and Outputs
1. Command:
   `dotnet restore`
   Output:
   `error NU1900 ... Não é possível carregar o índice de serviço ... NeoNuget@Local ...`

2. Command:
   `dotnet restore -p:RestoreIgnoreFailedSources=true -p:RestoreTreatWarningsAsErrors=false -p:NuGetAudit=false -p:WarningsNotAsErrors=NU1801%3BNU1900`
   Output:
   `... restaurado ...` for all projects.

3. Command:
   `dotnet build --no-restore -p:RestoreIgnoreFailedSources=true -p:RestoreTreatWarningsAsErrors=false -p:NuGetAudit=false -p:WarningsNotAsErrors=NU1801%3BNU1900`
   Output:
   `Compilação com êxito. 0 Aviso(s), 0 Erro(s)`

4. Command:
   `dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --no-restore -p:RestoreIgnoreFailedSources=true -p:RestoreTreatWarningsAsErrors=false -p:NuGetAudit=false -p:WarningsNotAsErrors=NU1801%3BNU1900`
   Output:
   `Aprovado! – Com falha: 0, Aprovado: 27, Ignorado: 0, Total: 27`

5. Command:
   `docker compose config`
   Output:
   Compose rendered both services, PostgreSQL healthcheck (`pg_isready`), API dependency on healthy DB and named volume `questify-postgres-data`.

6. Command:
   `docker compose up --build -d`
   Output:
   Build succeeded; `questify-db` and `questify-api` started.

7. Command:
   `Invoke-WebRequest http://localhost:8080/health -UseBasicParsing`
   Output:
   `HealthStatusCode=200`

8. Command:
   `docker compose down`
   Output:
   API/DB containers and network removed.

9. Command:
   `docker volume ls --filter name=questify-phase-0_questify-postgres-data`
   Output:
   `local questify-phase-0_questify-postgres-data` (named volume preserved).

## Concerns
- Local `dotnet restore` without flags fails due inaccessible private feed (`NeoNuget@Local`) and NU1900; validations were completed with the same mitigation flags already used in previous tasks.
- First `Invoke-WebRequest` attempt failed in non-interactive PowerShell mode; `-UseBasicParsing` was required for scripted smoke check.

## Task 6 Review Fix (README health smoke command)

### Files
- `README.md`

### Commands and outputs
1. `Select-String` focused doc/config check:
   - Command:
     `Select-String -Path 'README.md' -SimpleMatch 'Invoke-WebRequest http://localhost:8080/health -UseBasicParsing'`
   - Output: `expected-command-lines=2`
   - Command:
     `Select-String -Path 'README.md' -Pattern '^Invoke-WebRequest http://localhost:8080/health$'`
   - Output: `legacy-command-lines=0`
2. `docker compose config`
   - Output: compose config rendered successfully for `api` and `db` services.

### Commit hash
- `4a34cb8`
