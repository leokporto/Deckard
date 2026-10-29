---

description: "Task list for 001-pessoas-ativos"
---

# Tasks: Pessoas e ativos

**Input**: Design documents from `specs/001-pessoas-ativos/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/http-api.md, quickstart.md

**Revisão 2026-10-29**: regenerado após a troca do banco para SQL Server (Azure SQL Database gratuito em
produção, SQL Server em contêiner em dev/teste; constitution 2.0.0) e após FR-033 a FR-035 (espera da
retomada do banco, indisponibilidade por cota, alerta de cota).

**Tests**: incluídos. A constitution (XII) exige testes de integração contra SQL Server real para regras
que dependem do banco, e o plan define a stack de testes. Regras puras de `Deckard.Core` têm testes de
unidade. Em cada história, os testes vêm antes da implementação e devem falhar primeiro.

**Organization**: tarefas agrupadas por história de usuário (spec.md), para que cada uma seja
implementável e testável de forma independente.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: pode rodar em paralelo (arquivos diferentes, sem dependência de tarefa incompleta)
- **[Story]**: história de usuário (US1–US5)

## Path Conventions

- Backend: `api/src/Deckard.*/`, testes em `api/tests/Deckard.*Tests/`
- Frontend: raiz npm em `web/src/`, código em `web/src/src/`
- Referências: DM = data-model.md, CT = contracts/http-api.md, R# = research.md

---

## Phase 1: Setup (limpeza do scaffold e troca de pacotes)

**Purpose**: deixar o scaffold coerente com a constitution e o plan (R1) antes de escrever código.

- [X] T001 Remover dos `.csproj` as propriedades já definidas em `api/Directory.Build.props` (`TargetFramework`, `Nullable`, `ImplicitUsings`), mantendo `UserSecretsId`, `OutputType`, `RootNamespace` e `TestingPlatformDotnetTestSupport`, em `api/src/*/*.csproj` e `api/tests/*/*.csproj`
- [X] T002 [P] Em `api/src/Deckard.Infrastructure/Deckard.Infrastructure.csproj`: remover `MailKit`, `Microsoft.Extensions.Caching.Memory` e `Npgsql`; adicionar `Microsoft.Data.SqlClient` 7.1.1, `Microsoft.Extensions.Resilience` e `Microsoft.Extensions.Options.DataAnnotations` (versões 10.0.x); manter `Azure.Identity`, `Dapper`, `Microsoft.Graph`, `Microsoft.Extensions.Hosting.Abstractions`, `Microsoft.Extensions.Options.ConfigurationExtensions`
- [X] T003 [P] Em `api/src/Deckard.Api/Deckard.Api.csproj`: remover `CsvHelper`; em `api/src/Deckard.Api/Properties/launchSettings.json`: remover o perfil `https` (porta 7249), mantendo `http` em `http://localhost:5080`
- [X] T004 [P] Em `api/src/Deckard.Migrator/Deckard.Migrator.csproj`: trocar `dbup-postgresql` por `dbup-sqlserver` 7.2.0 e adicionar `ProjectReference` para `..\Deckard.Infrastructure\Deckard.Infrastructure.csproj` (reuso da espera do banco, R7); criar `api/src/Deckard.Migrator/Properties/launchSettings.json` com perfil `Deckard.Migrator` e `"environmentVariables": { "DOTNET_ENVIRONMENT": "Development" }` (R13)
- [X] T005 [P] Em `api/tests/Deckard.IntegrationTests/Deckard.IntegrationTests.csproj`: trocar `Npgsql` por `Microsoft.Data.SqlClient` 7.1.1 e `Testcontainers.PostgreSql` por `Testcontainers.MsSql` 4.13.0
- [X] T006 [P] Remover os placeholders `api/src/Deckard.Core/Class1.cs`, `api/src/Deckard.Infrastructure/Class1.cs`, `api/tests/Deckard.UnitTests/UnitTest1.cs`, `api/tests/Deckard.IntegrationTests/UnitTest1.cs`
- [X] T007 [P] Frontend: remover `@microsoft/signalr` e `next-themes` de `web/src/package.json` (`npm uninstall`); remover o proxy `/hubs` de `web/src/vite.config.ts`; em `web/src/src/components/ui/sonner.tsx` trocar `useTheme()` por `theme="light"` fixo; apagar `web/src/src/App.css`, `web/src/src/App.tsx` e `web/src/src/assets/{hero.png,react.svg,vite.svg}`
- [X] T008 [P] Criar `web/src/.env.example` com `VITE_ENTRA_TENANT_ID=`, `VITE_ENTRA_CLIENT_ID=`, `VITE_API_SCOPE=api://<client-id>/access_as_user` (substituir o conteúdo existente)
- [X] T009 [P] Criar `compose.prod.yaml` como arquivo só de produção (R13; antes `compose.yaml`, renomeado na T012): serviços `migrator` (`restart: "no"`, entrypoint `dotnet /app/migrator/Deckard.Migrator.dll`), `app` (`depends_on: migrator: service_completed_successfully`, healthcheck `wget -qO- http://localhost:8080/api/health`) e `cloudflared`; **sem** serviço `db`, **sem** `extra_hosts`, **sem** `ports`, **sem** `volumes` (o banco é o Azure SQL, remoto); variáveis com prefixo `Deckard__` e `${VAR:?required}`: `Deckard__Database__ConnectionString`, `Deckard__Entra__TenantId`, `Deckard__Entra__ClientId`, `Deckard__Entra__ClientSecret`, `Deckard__Entra__Audience`, `CLOUDFLARE_TUNNEL_TOKEN`; remover SMTP, `NOTIFICATION_RECIPIENTS`, `POSTGRES_*` e `Spin__Jobs__NightlyEnabled`. Atualizar `.env.example` da raiz com as mesmas variáveis (sem valores) e um comentário com o formato da connection string do Azure SQL (R14)
- [X] T010 [P] Reescrever `compose.yaml` como arquivo de dev (R13; antes `compose.override.yaml`, renomeado na T012), só com o serviço `db` completo com `image: mcr.microsoft.com/mssql/server:2025-latest`, `ports: ["14330:1433"]`, `environment: ACCEPT_EULA: "Y"`, `MSSQL_PID: Developer`, `MSSQL_SA_PASSWORD: "Deckard_dev_2026!"` (contêiner local descartável, não é segredo), volume `mssqldata:/var/opt/mssql`, healthcheck `["CMD-SHELL", "/opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P \"$$MSSQL_SA_PASSWORD\" -Q \"SELECT 1\" || exit 1"]` com `interval: 10s`, `retries: 10`, `start_period: 30s`; **sem** `adminer` e sem os serviços de produção; declarar `volumes: mssqldata:`
- [X] T011 [P] Corrigir `Dockerfile`: no estágio `api-build`, copiar `api/Directory.Build.props` e `api/global.json` para `/src/`, e fazer `dotnet restore`/`publish` por `.csproj` (`src/Deckard.Api/Deckard.Api.csproj`, `src/Deckard.Migrator/Deckard.Migrator.csproj`) em vez do `.slnx`; no estágio `web-build` usar `node:22-alpine` e `npm run build`
- [X] T012 Verificar: `dotnet build api/Deckard.slnx` sem warnings, `docker compose up -d db` fica `healthy`, e `cd web/src && npm ci && npx tsc --noEmit` (o `main.tsx` pode temporariamente renderizar `null` até T036)

---

## Phase 2: Foundational (pré-requisitos bloqueantes)

**Purpose**: schema, acesso a dados, resiliência, erros, autenticação e casca da SPA.

**⚠️ CRITICAL**: nenhuma história começa antes do fim desta fase.

### Domínio e schema

- [X] T013 [P] Criar enums em `Deckard.Core` (DM "Enums"): `api/src/Deckard.Core/People/PersonSource.cs` (`Entra`, `Manual`); `api/src/Deckard.Core/Assets/AssetType.cs` (`Notebook`, `Desktop`, `PhysicalServer`, `VirtualServer`, `NetworkDevice`, `Monitor`, `Phone`, `Other`), `AssetStatus.cs` (`InStock`, `InUse`, `InRepair`, `Retired`, `Lost`), `ServerEnvironment.cs` (`Production`, `Test`, `Development`), `AssignmentEndReason.cs` (`Return`, `Transfer`, `Retirement`, `Loss`, `Correction`, `Retroactive`); `api/src/Deckard.Core/Sync/SyncStatus.cs` (`Succeeded`, `Failed`)
- [X] T014 [P] Criar `api/src/Deckard.Core/Time/BusinessCalendar.cs`: recebe `TimeProvider`, expõe `DateOnly Today` calculado em `America/Sao_Paulo` (`TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")`)
- [X] T015 Escrever `api/src/Deckard.Migrator/Scripts/0001_initial_schema.sql` em T-SQL (R2, R3, DM completo), schema `dbo`, sem `GO`:
  - Tabelas `person`, `asset`, `asset_assignment`, `asset_status_change`, `sync_run`; PK `id bigint IDENTITY(1,1)` com nome `pk_<tabela>`; momentos em `datetimeoffset(3)`; datas efetivas em `date`; texto em `nvarchar` com os tamanhos do DM (`display_name nvarchar(200)`, `email nvarchar(320)`, `job_title`/`department nvarchar(200)`, `phone nvarchar(50)`, `asset_tag nvarchar(50)`, `serial_number`/`manufacturer`/`model nvarchar(100)`, `created_by`/`closed_by`/`triggered_by nvarchar(320)`, `notes`/`note`/`error_message nvarchar(max)`); booleanos `bit`; `entra_object_id uniqueidentifier`; `person.is_active bit NOT NULL CONSTRAINT df_person_is_active DEFAULT 1`; contagens de `sync_run` `int NOT NULL` com default 0
  - Colunas de enum `nvarchar(30)` com `CHECK (... IN (...))` nos valores snake_case do DM, nomes `ck_person_source`, `ck_asset_type`, `ck_asset_status`, `ck_asset_environment`, `ck_asset_assignment_end_reason`, `ck_asset_status_change_from_status`, `ck_asset_status_change_to_status`, `ck_sync_run_status`
  - Colunas computadas `PERSISTED`: `person.email_key AS LOWER(LTRIM(RTRIM(email)))`, `asset.asset_tag_key AS UPPER(LTRIM(RTRIM(asset_tag)))`, `asset.serial_number_key AS UPPER(LTRIM(RTRIM(serial_number)))`
  - FKs: `fk_asset_host` (`host_asset_id` → `asset.id`), `fk_asset_assignment_asset`, `fk_asset_assignment_person`, `fk_asset_status_change_asset`
  - Constraints com estes nomes exatos: `ck_person_source_entra` (`source <> 'entra' OR (entra_object_id IS NOT NULL AND account_enabled IS NOT NULL)`), `ck_person_source_manual` (`source <> 'manual' OR (entra_object_id IS NULL AND account_enabled IS NULL)`), `ck_person_display_name` (`LEN(display_name) BETWEEN 1 AND 200`), `ck_asset_asset_tag` (`LEN(asset_tag) BETWEEN 1 AND 50`), `ck_asset_server_fields` (`type IN ('physical_server','virtual_server') OR (environment IS NULL AND cpu_cores IS NULL)`), `ck_asset_host_only_vm` (`host_asset_id IS NULL OR type = 'virtual_server'`), `ck_asset_host_not_self` (`host_asset_id <> id`), `ck_asset_warranty` (`warranty_end IS NULL OR purchase_date IS NULL OR warranty_end >= purchase_date`), `ck_asset_cpu_cores` (`cpu_cores IS NULL OR cpu_cores > 0`), `ck_asset_assignment_end` (`end_date`, `end_reason`, `closed_by`, `closed_at` todos nulos ou todos preenchidos), `ck_asset_assignment_dates` (`end_date IS NULL OR end_date >= start_date`), `ck_asset_assignment_correction_note` (`end_reason IS NULL OR end_reason <> 'correction' OR LEN(LTRIM(note)) > 0`), `ck_asset_status_change_differs` (`from_status IS NULL OR from_status <> to_status`)
  - Índices únicos: `ux_person_entra_object_id` em `entra_object_id` `WHERE entra_object_id IS NOT NULL`; `ux_person_email` em `email_key` `WHERE email IS NOT NULL`; `ux_asset_tag` em `asset_tag_key`; `ux_asset_serial_number` em `serial_number_key` `WHERE serial_number IS NOT NULL`; `ux_asset_assignment_open` em `asset_id` `WHERE end_date IS NULL`
  - Índices: `ix_asset_assignment_asset_start` (`asset_id, start_date`), `ix_asset_assignment_person` (`person_id`), `ix_asset_status_change_asset` (`asset_id, effective_date, created_at`)

### Acesso a dados e resiliência

- [X] T016 [P] Criar `api/src/Deckard.Infrastructure/Options/DatabaseOptions.cs` (`ConnectionString` `[Required]`) e `EntraOptions.cs` (`TenantId`, `ClientId`, `ClientSecret`, `Audience` todos `[Required]`), seção `Deckard:Database` e `Deckard:Entra`, registrados com `AddOptions<T>().BindConfiguration(...).ValidateDataAnnotations().ValidateOnStart()` em `api/src/Deckard.Infrastructure/DependencyInjection.cs`
- [X] T017 [P] Criar `api/src/Deckard.Infrastructure/Data/SqlErrors.cs` (R7, R9): `public static class SqlErrors` com `IReadOnlySet<int> Transient = { 40613, 40197, 40501, 49918, 49919, 49920, 4221, 10928, 10929, 1205, 233, 64, 10053, 10054, 10060 }`, `bool IsTransient(SqlException)` (verdadeiro se algum `SqlError.Number` do `Errors` estiver no conjunto), constantes `UniqueIndex = 2601`, `UniqueConstraint = 2627`, `ConstraintConflict = 547`, e `string? TryGetConstraintName(string message)` com a regex `["']((?:ux|ck|fk|pk)_[a-z0-9_]+)["']`. `-2` (timeout de comando), `40615` e `18456` **não** são transitórios
- [X] T018 [P] Testes de unidade em `api/tests/Deckard.UnitTests/Data/SqlErrorsTests.cs`: `IsTransient` por número via método auxiliar `IsTransientNumber(int)` (expor `internal` + `InternalsVisibleTo("Deckard.UnitTests")` em `Deckard.Infrastructure.csproj`): 40613 e 1205 → true; 40615, 18456, -2, 2601 → false; `TryGetConstraintName` com mensagens reais: `Cannot insert duplicate key row in object 'dbo.asset' with unique index 'ux_asset_tag'. The duplicate key value is (NB-001).` → `ux_asset_tag`; `The INSERT statement conflicted with the CHECK constraint "ck_asset_warranty". The conflict occurred in database "deckard", table "dbo.asset".` → `ck_asset_warranty`; mensagem sem nome do projeto → `null`
- [X] T019 Criar `api/src/Deckard.Infrastructure/Data/SqlConnectionFactory.cs` e `api/src/Deckard.Infrastructure/Data/DapperSetup.cs` (R3): `SqlConnectionFactory` singleton com `SqlConnection Create()` a partir de `DatabaseOptions` (não alterar `Min Pool Size`; R7); `DapperSetup.Configure()` chamado uma vez no registro de DI: `DefaultTypeMap.MatchNamesWithUnderscores = true` e `SqlMapper.AddTypeHandler` de `SnakeCaseEnumHandler<T>` para os seis enums; `SnakeCaseEnumHandler<T> : SqlMapper.TypeHandler<T> where T : struct, Enum` em `api/src/Deckard.Infrastructure/Data/SnakeCaseEnumHandler.cs` com `SetValue` gravando `JsonNamingPolicy.SnakeCaseLower.ConvertName(value.ToString())` (`DbType.String`, `Size = 30`) e `Parse` por dicionário inverso pré-calculado (valor desconhecido → `InvalidOperationException` com o valor no texto)
- [X] T020 Criar `api/src/Deckard.Infrastructure/Data/SqlResilience.cs` e `api/src/Deckard.Infrastructure/Data/Db.cs` (R7): pipeline `"sql"` com `AddResiliencePipeline` — retry `MaxRetryAttempts = 7`, `BackoffType = DelayBackoffType.Exponential`, `UseJitter = true`, `Delay = 1s`, `MaxDelay = 20s`, `ShouldHandle` só para `SqlException` com `SqlErrors.IsTransient`; timeout de 30 s por tentativa (estratégia interna ao retry) e timeout total de 90 s (estratégia externa, envolvendo o retry), para ficar abaixo dos 100 s em que o Cloudflare encerra a requisição com 524. Criar `api/src/Deckard.Infrastructure/Data/DatabaseUnavailableException.cs`. Classe `Db` com `Task<T> ReadAsync<T>(Func<SqlConnection, CancellationToken, Task<T>>)` e `Task<T> InTransactionAsync<T>(Func<SqlConnection, SqlTransaction, CancellationToken, Task<T>>)` (`IsolationLevel.ReadCommitted`), em que o retry envolve abrir a conexão, iniciar a transação, executar e fazer commit; se, esgotadas as tentativas, a `SqlException` final veio de `OpenAsync` (qualquer número de erro: 10061, 0, 2, 53, 40615, 18456, cota esgotada…), relançar como `DatabaseUnavailableException` com a original em `InnerException` (R7); log em nível Warning a cada nova tentativa com o número do erro (`40613` = banco retomando da pausa)
- [X] T021 Criar `api/src/Deckard.Infrastructure/Data/DatabaseStartup.cs`: `static Task WaitForDatabaseAsync(string connectionString, Action<string> onRetry, CancellationToken)` executando `SELECT 1` com pipeline próprio (`MaxRetryAttempts = 10`, exponencial com jitter, `Delay = 1s`, `MaxDelay = 20s`, ~2 min), tratando `SqlErrors.IsTransient` e também `SqlException` 10061 / 0 (servidor de dev ainda subindo); **não** tratar `40615`/`18456`; esgotado, relança. A API passa um `onRetry` que loga Warning; o Migrator passa `Console.WriteLine`
- [X] T022 Implementar `api/src/Deckard.Migrator/MigrationRunner.cs` e `api/src/Deckard.Migrator/Program.cs` (R13): `public static class MigrationRunner { public static void Run(string connectionString, bool ensureDatabase) }` — se `ensureDatabase`, `EnsureDatabase.For.SqlDatabase(connectionString)`; depois `DeployChanges.To.SqlDatabase(connectionString).WithScriptsEmbeddedInAssembly(typeof(MigrationRunner).Assembly).WithTransactionPerScript().LogToConsole().Build().PerformUpgrade()`, lançando em falha. `Program` lê `Deckard:Database:ConnectionString` de appsettings/user-secrets/variáveis de ambiente (prefixo `Deckard__`); `ensureDatabase = DOTNET_ENVIRONMENT == "Development"`; quando `ensureDatabase` é `false`, chama antes `DatabaseStartup.WaitForDatabaseAsync` (em produção o banco costuma estar pausado); sai com código ≠ 0 em falha ou connection string ausente. Garantir `<EmbeddedResource Include="Scripts\*.sql" />` no `.csproj`

### Infraestrutura de testes

- [X] T023 Criar `api/tests/Deckard.IntegrationTests/Infrastructure/SqlServerFixture.cs` (R13): `MsSqlContainer` de `new MsSqlBuilder().WithImage("mcr.microsoft.com/mssql/server:2025-latest").Build()`, iniciado uma vez por assembly via `[assembly: AssemblyFixture(typeof(SqlServerFixture))]`; `ConnectionString` = a do contêiner com `InitialCatalog = "deckard"` (`SqlConnectionStringBuilder`); na inicialização chama `MigrationRunner.Run(ConnectionString, ensureDatabase: true)` e, conectado ao `master`, `ALTER DATABASE deckard SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE` (igual ao Azure, R4); `ResetAsync()` executa `DELETE FROM asset_assignment; DELETE FROM asset_status_change; DELETE FROM asset; DELETE FROM person; DELETE FROM sync_run;` nessa ordem (sem `TRUNCATE`, sem reiniciar identity; testes não dependem de valores de id)
- [X] T024 Criar `api/tests/Deckard.IntegrationTests/Infrastructure/TestAuthHandler.cs` e `DeckardApiFactory.cs`: `WebApplicationFactory<Program>` que injeta a connection string do fixture e valores fictícios de `Deckard:Entra:*`, substitui o esquema de autenticação por `TestAuthHandler` (lê cabeçalhos `X-Test-User` e `X-Test-Roles`; sem `X-Test-User` → não autenticado), expõe `TimeProvider` falso (`FakeTimeProvider` não está no plan: usar subclasse simples de `TimeProvider` em `api/tests/Deckard.IntegrationTests/Infrastructure/FixedTimeProvider.cs`); a substituição de `IEntraDirectoryReader` entra em T077; helpers `CreateClient(user, params string[] roles)`; classe base `IntegrationTest` que chama `ResetAsync()` antes de cada teste. Adicionar `public partial class Program;` ao final de `api/src/Deckard.Api/Program.cs`
- [X] T025 Teste de ida e volta (R3) em `api/tests/Deckard.IntegrationTests/Data/TypeMappingTests.cs`, usando `SqlConnectionFactory` + `DapperSetup.Configure()`: para cada valor de cada um dos seis enums, gravar via Dapper com parâmetro e ler de volta (e conferir no banco o texto snake_case, ex. `in_stock`); ida e volta de `DateOnly` (`date`) e de `DateTimeOffset` UTC (`datetimeoffset(3)`, volta com offset zero); `ux_asset_assignment_open` rejeita segundo vínculo aberto do mesmo ativo inserido direto via SQL (`SqlException.Number == 2601`); `ux_asset_tag` rejeita `" nb-001"` depois de `"NB-001"` (2601). Se o handler de enum ou o `DateOnly` falhar na leitura, aplicar o fallback de R3 (string nos records de linha / `TypeHandler<DateOnly>`) em `DapperSetup.cs` e registrar no próprio teste

### API: erros, validação, autenticação, composição

- [X] T026 [P] Criar `api/src/Deckard.Api/Errors/ConstraintMessages.cs`: dicionário nome-de-índice/constraint → mensagem pt-BR para `ux_person_entra_object_id`, `ux_person_email` ("Já existe uma pessoa com este e-mail."), `ux_asset_tag` ("Já existe um ativo com esta etiqueta patrimonial."), `ux_asset_serial_number` ("Já existe um ativo com este número de série."), `ux_asset_assignment_open` ("Este ativo já está com outra pessoa.") e as `ck_*` do T015; fallback genérico; nome obtido com `SqlErrors.TryGetConstraintName`
- [X] T027 Criar `api/src/Deckard.Api/Errors/GlobalExceptionHandler.cs` (`IExceptionHandler`, R9, FR-034): `SqlException` 2601/2627 → 409 com mensagem de `ConstraintMessages`; 547 → 400 `ProblemDetails`; `DatabaseUnavailableException`, `SqlException` transitória após retries ou `TimeoutRejectedException` → 503 com `detail` exatamente "O banco de dados está indisponível no momento. Se o limite gratuito deste mês tiver sido atingido, ele volta no dia 1º."; demais → 500 sem detalhes; tudo logado em Error com o número do `SqlException` quando houver; registrar com `AddProblemDetails()` + `AddExceptionHandler<GlobalExceptionHandler>()`
- [X] T028 [P] Criar `api/src/Deckard.Api/Validation/ValidationFilter.cs`: `IEndpointFilter` genérico `ValidationFilter<TRequest>` que resolve `IValidator<TRequest>`, e em falha retorna `TypedResults.ValidationProblem(errors)`; configurar `ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("pt-BR")`; extensão `WithValidation<TRequest>()` para `RouteHandlerBuilder`
- [X] T029 [P] Criar `api/src/Deckard.Api/Auth/AuthSetup.cs` e `api/src/Deckard.Api/Auth/CurrentUser.cs` (R8): `AddMicrosoftIdentityWebApi` lendo `Deckard:Entra` (`Instance=https://login.microsoftonline.com/`, `TenantId`, `ClientId`, `Audience`); `FallbackPolicy` = usuário autenticado; policies `"Admin"` (`RequireRole("Admin")`) e `"Reader"` (`RequireRole("Admin","Viewer")`); `CurrentUser` scoped com `Username` = claim `preferred_username` → `upn` → `oid`, `Name`, `Roles`
- [X] T030 Reescrever `api/src/Deckard.Api/Program.cs`: Serilog com `RenderedCompactJsonFormatter` no console e `UseSerilogRequestLogging`; `TimeProvider.System` e `BusinessCalendar` singleton; `AddInfrastructure()` (T016–T020); ProblemDetails/handler (T027); validadores (`AddValidatorsFromAssemblyContaining<Program>()`); auth (T029); OpenAPI e `MapScalarApiReference()` só em Development; sem `UseHttpsRedirection`; `UseDefaultFiles`/`UseStaticFiles`; `await DatabaseStartup.WaitForDatabaseAsync(...)` antes de `app.Run()`; `MapFallbackToFile("index.html")` com `AllowAnonymous`; remover WeatherForecast
- [X] T031 [P] Criar `api/src/Deckard.Api/Endpoints/HealthEndpoints.cs` (`GET /api/health` → `Ok<HealthResponse>`, `AllowAnonymous`, **sem nenhum acesso ao banco** — comentário em inglês explicando que uma consulta aqui impediria a pausa do Azure SQL, R7) e `api/src/Deckard.Api/Endpoints/MeEndpoints.cs` (`GET /api/me` → `Ok<MeResponse>` com `name`, `username`, `roles`, apenas autenticado, também sem acesso ao banco — CT "Sistema"); records em `api/src/Deckard.Api/Contracts/SystemContracts.cs`; mapear em `Program.cs`
- [X] T032 Testes em `api/tests/Deckard.IntegrationTests/Api/SystemEndpointsTests.cs`: `/api/health` anônimo → 200; `/api/me` sem autenticação → 401; `/api/me` autenticado sem papel → 200 com `roles` vazio; `/api/me` com Viewer → `["Viewer"]`
- [X] T033 Teste em `api/tests/Deckard.IntegrationTests/Api/StartupTests.cs`: a aplicação não inicia quando `Deckard:Entra:ClientSecret` está ausente (`OptionsValidationException`)

### SPA: casca

- [X] T034 Criar `web/src/src/app/auth.ts` (configuração MSAL com `VITE_ENTRA_TENANT_ID`, `VITE_ENTRA_CLIENT_ID`, `redirectUri = window.location.origin`, `cacheLocation: "sessionStorage"`, escopo `VITE_API_SCOPE`) e reescrever `web/src/src/main.tsx` com `MsalProvider`, `QueryClientProvider` e `RouterProvider`, login por `loginRedirect` quando não houver conta; `QueryClient` com `retry` desligado para respostas 4xx/503 (a API já fez as tentativas) e `refetchOnWindowFocus: false`
- [X] T035 [P] Criar `web/src/src/lib/api.ts`: `apiFetch<T>(path, init?)` que obtém token com `acquireTokenSilent` (fallback `acquireTokenRedirect`), envia `Authorization: Bearer`, **sem timeout próprio** (a primeira resposta após a pausa do banco pode levar ~1 min, FR-033), e em resposta não-2xx lança `ApiError` tipado com `status`, `title`, `detail` e `errors?: Record<string, string[]>` (ValidationProblem); sem `any`
- [X] T036 [P] Criar `web/src/src/lib/format.ts`: `formatDate("yyyy-MM-dd")` → `dd/MM/yyyy` com date-fns `parseISO` + `format` e locale `ptBR`; `formatDateTime(isoUtc)` com `Intl.DateTimeFormat("pt-BR", { timeZone: "America/Sao_Paulo", dateStyle: "short", timeStyle: "short" })`; rótulos pt-BR dos enums (DM "Rótulos pt-BR" e tipos de ativo: Notebook, Desktop, Servidor físico, Servidor virtual, Equipamento de rede, Monitor, Telefone, Outro; origem: Entra ID, Manual)
- [X] T037 [P] Criar `web/src/src/app/SlowRequestNotice.tsx` (FR-033): usa `useIsFetching()` + `useIsMutating({ predicate: (m) => m.options.mutationKey?.[0] !== "sync-entra" })` do TanStack Query (a sincronização com o Entra fica de fora, FR-033); quando houver requisição em andamento há 5 s ou mais, mostra um aviso fixo (componente `Alert` do shadcn/ui, no topo do conteúdo) com o texto exato "O banco de dados está sendo iniciado, isso pode levar até 1 minuto"; some quando não houver mais requisição em andamento; os indicadores de carregamento das telas continuam visíveis
- [X] T038 Criar `web/src/src/features/access/useMe.ts` (query `["me"]` em `/api/me`), `web/src/src/features/access/NoAccessPage.tsx` (texto pt-BR explicando a falta de acesso, com `name` e `username` da conta e orientação para pedir acesso à TI), `web/src/src/features/access/RequireAdmin.tsx` (renderiza o filho; se o usuário não for Admin, desabilita e envolve em `Tooltip` "Requer o papel Admin")
- [X] T039 Criar `web/src/src/app/router.tsx` e `web/src/src/app/Layout.tsx`: rotas da CT "Rotas da SPA" (`/` → `/ativos`; `/ativos`, `/ativos/:id`, `/pessoas`, `/pessoas/:id` com páginas placeholder; `/sem-acesso`); guarda que redireciona para `/sem-acesso` quando `roles` está vazio; layout com navegação "Ativos" e "Pessoas", `SlowRequestNotice` (T037) e `Toaster` (sonner); erros 503 de qualquer query mostram o `detail` da API (FR-034) num `Alert` no lugar do conteúdo
- [X] T040 [P] Testes em `web/src/src/features/access/access.test.tsx` e `web/src/src/app/SlowRequestNotice.test.tsx`: `NoAccessPage` mostra nome e usuário; `RequireAdmin` deixa o botão habilitado para Admin e desabilitado com tooltip para Viewer; com timers falsos (`vi.useFakeTimers()`) e uma query pendente, o aviso de FR-033 não aparece aos 4 s e aparece aos 5 s, e some quando a query resolve; uma mutação pendente com `mutationKey: ["sync-entra"]` não dispara o aviso

**Checkpoint**: `dotnet test` e `npx vitest run` passam; login funciona; conta sem papel vê `/sem-acesso`.

---

## Phase 3: User Story 1 - Entrar conforme o papel e ver as pessoas (Priority: P1) 🎯 MVP

**Goal**: listar pessoas (Entra e manuais), ver detalhe, cadastrar e manter terceirizados; Entra somente leitura.

**Independent Test**: com pessoas do Entra inseridas no banco, entrar como Admin, Viewer e sem papel; cadastrar um terceirizado; tentar editar campo de pessoa do Entra.

### Tests for User Story 1 ⚠️

- [X] T041 [P] [US1] Testes de unidade em `api/tests/Deckard.UnitTests/People/PersonEditRulesTests.cs`: pessoa `Entra` aceita mudança só em `notes`; mudança em `displayName`, `email`, `jobTitle`, `department` ou `phone` é recusada; pessoa `Manual` aceita todos os campos; ativar/desativar só para `Manual`
- [X] T042 [P] [US1] Testes de integração em `api/tests/Deckard.IntegrationTests/People/PersonEndpointsTests.cs` (CT "Pessoas"): lista com `openAssetCount`; detalhe 404; `POST` cria pessoa `manual` com `isActive = true`; e-mail duplicado (diferença só de maiúsculas ou espaços) → 409 com mensagem de `ux_person_email`; `displayName` vazio ou > 200 → 400 `ValidationProblem`; `PUT` em pessoa `entra` alterando nome → 409 e só `notes` → 200; `deactivate`/`reactivate` em manual → 200, em `entra` → 409; Viewer em `POST` → 403; sem papel em `GET /api/persons` → 403

### Implementation for User Story 1

- [X] T043 [P] [US1] Criar `api/src/Deckard.Core/People/PersonEditRules.cs`: função pura que, dado a origem e os valores atual/novo, retorna se a alteração é permitida e a mensagem pt-BR "Campos sincronizados do Entra ID não podem ser editados no Deckard."; `CanToggleActive(PersonSource)`
- [X] T044 [P] [US1] Criar `api/src/Deckard.Api/Contracts/PersonContracts.cs` com `PersonListItem`, `PersonDetail`, `CreatePersonRequest`, `UpdatePersonRequest` exatamente como CT "Pessoas"
- [X] T045 [P] [US1] Criar `api/src/Deckard.Api/Validation/PersonValidators.cs`: `displayName` obrigatório, 1–200 caracteres após `Trim`; `email` opcional, formato de e-mail, até 254; `jobTitle`, `department` até 200; `phone` até 50; `notes` até 2000
- [X] T046 [US1] Criar `api/src/Deckard.Infrastructure/Data/PersonStore.cs` (SQL em `const string`, parâmetros Dapper, via `Db`): `ListAsync` (todas as pessoas com `open_asset_count` = vínculos com `end_date IS NULL`, ordem por `display_name`), `GetAsync(id)`, `InsertManualAsync` (`source = 'manual'`, `account_enabled = NULL`, `created_at`/`updated_at` de `TimeProvider.GetUtcNow()`, `OUTPUT INSERTED.id`), `UpdateAsync`, `SetActiveAsync`; `email` gravado com `Trim`; nunca selecionar as colunas computadas `*_key`; registrar em `DependencyInjection.cs`
- [X] T047 [US1] Criar `api/src/Deckard.Api/Endpoints/PersonEndpoints.cs` com `MapPersonEndpoints(this IEndpointRouteBuilder)`: `GET /api/persons`, `GET /api/persons/{id}` (policy `Reader`), `POST /api/persons`, `PUT /api/persons/{id}`, `POST /api/persons/{id}/deactivate`, `POST /api/persons/{id}/reactivate` (policy `Admin`), com as assinaturas `Results<...>` da CT, `WithValidation<T>()` e `PersonEditRules`; mapear em `Program.cs`
- [X] T048 [P] [US1] Criar `web/src/src/features/people/api.ts`: tipos TS espelhando CT "Pessoas"; `usePeople()`, `usePerson(id)`, `useCreatePerson()`, `useUpdatePerson()`, `useSetPersonActive()`; mutações invalidam `["persons"]` e `["persons", id]`
- [X] T049 [US1] Criar `web/src/src/features/people/PeopleListPage.tsx`: TanStack Table com colunas Nome, E-mail, Cargo, Departamento, Origem, Situação (habilitada/desabilitada para Entra; ativa/desativada para manual), Ativos em uso; busca por nome e e-mail; filtros por origem e situação; botão "Novo terceirizado" dentro de `RequireAdmin`; linha leva a `/pessoas/:id`
- [X] T050 [US1] Criar `web/src/src/features/people/PersonForm.tsx` (react-hook-form + zod com as mesmas regras do T045; mostra `errors` do `ValidationProblem` nos campos; para pessoa `entra` só "Observações" é editável e os demais aparecem somente leitura com a indicação "Sincronizado do Entra ID") e `web/src/src/features/people/PersonDetailPage.tsx` (dados da pessoa, editar e desativar/reativar dentro de `RequireAdmin`, toasts de sucesso/erro com `detail` do ProblemDetails); ligar ao router

**Checkpoint**: US1 funcional e testável sozinha.

---

## Phase 4: User Story 2 - Cadastrar ativos e registrar com quem estão (Priority: P1)

**Goal**: cadastro de ativos e todas as movimentações com histórico append-only.

**Independent Test**: cadastrar notebook, entregar, transferir, enviar para reparo, voltar a "em uso", devolver, marcar perdido, corrigir lançamento e registrar período anterior, conferindo estado e detentor a cada passo.

### Tests for User Story 2 ⚠️

- [X] T051 [P] [US2] Testes de unidade em `api/tests/Deckard.UnitTests/Assets/AssetRulesTests.cs` cobrindo cada linha da tabela "Ciclo de vida do ativo" do DM, incluindo recusas: entregar ativo `Retired`/`Lost`/com vínculo; transferir para a mesma pessoa; `InUse` sem vínculo; `InStock` com vínculo; mudar para o mesmo estado; pessoa inativa
- [X] T052 [P] [US2] Testes de unidade em `api/tests/Deckard.UnitTests/Assets/PeriodRulesTests.cs`: data efetiva futura (data de São Paulo) recusada; ausente = hoje; fechamento antes do início recusado; período anterior com `endDate >= hoje` ou `endDate < startDate` recusado; sobreposição semiaberta `[start, end)` (mesmo dia de fim/início não sobrepõe; período vazio nunca sobrepõe)
- [X] T053 [P] [US2] Testes de integração em `api/tests/Deckard.IntegrationTests/Assets/AssetEndpointsTests.cs`: `POST` cria com `status = in_stock` e grava `asset_status_change` `null → in_stock`; etiqueta repetida com outra caixa/espaços → 409; número de série repetido → 409; dois ativos sem número de série → ok; `environment`/`cpuCores` em notebook → 400; `hostAssetId` em notebook → 400; hospedeiro que não é `physical_server` → 409; `PUT` não altera `type` nem `status`; Viewer em `POST` → 403
- [X] T054 [P] [US2] Testes de integração em `api/tests/Deckard.IntegrationTests/Assets/AssetMovementTests.cs` (cenários US2 da spec): entrega → `in_use` com autor (`X-Test-User`); segunda entrega → 409; transferência fecha com `transfer` e abre na mesma data; devolução com `targetStatus` padrão e com `in_repair`; reparo mantém detentor e volta a `in_use`; `lost` fecha com `loss` e nova entrega → 409; terceirizado desativado → 409; pessoa Entra desabilitada → 200; correção sem nota → 400, com nota → vínculo `end_date = start_date`, `end_reason = correction` e ativo `in_stock`; período anterior sobreposto → 409, período anterior que só encosta numa correção (período vazio) → 200, e válido → `end_reason = retroactive` sem mudar estado/detentor; data futura → 400; duas entregas simultâneas (`Task.WhenAll`) do mesmo ativo → exatamente uma 200 e uma 409; cada operação que muda estado gera uma linha em `asset_status_change`

### Implementation for User Story 2

- [X] T055 [P] [US2] Criar `api/src/Deckard.Core/Assets/AssetRules.cs`: funções puras por operação (entregar, transferir, devolver, mudar estado, corrigir) recebendo estado atual, existência de vínculo aberto, pessoa atual/alvo e `isActive`, e retornando decisão (permitido + novo estado + motivo de fim + se fecha/abre/mantém vínculo) ou recusa com mensagem pt-BR, conforme a tabela do DM
- [X] T056 [P] [US2] Criar `api/src/Deckard.Core/Assets/PeriodRules.cs`: resolução da data efetiva (`null` → `BusinessCalendar.Today`), validação "não futura", "fechamento ≥ início", validação de período anterior (`endDate < hoje`, `endDate >= startDate`) e `Overlaps(start1, end1?, start2, end2?)` semiaberto, em que período vazio (`end == start`) nunca sobrepõe
- [X] T057 [P] [US2] Criar `api/src/Deckard.Api/Contracts/AssetContracts.cs` com `AssetListItem`, `AssetDetail`, `CreateAssetRequest`, `UpdateAssetRequest`, `AssignRequest`, `TransferRequest`, `ReturnRequest`, `ChangeStatusRequest`, `CorrectionRequest`, `PastAssignmentRequest` como CT "Ativos"; enums serializados como string snake_case (`JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)` configurado em `Program.cs`)
- [X] T058 [P] [US2] Criar `api/src/Deckard.Api/Validation/AssetValidators.cs`: `assetTag` obrigatório, 1–50 após `Trim`; `serialNumber`, `manufacturer`, `model` até 100; `notes` até 2000; `cpuCores > 0`; `warrantyEnd >= purchaseDate` quando ambos; `environment`/`cpuCores` só para `physical_server`/`virtual_server`; `hostAssetId` só para `virtual_server`; `effectiveDate` não futura (via `BusinessCalendar`); `CorrectionRequest.note` obrigatório; `PastAssignmentRequest` com `startDate`, `endDate` obrigatórios e `endDate >= startDate`; `ReturnRequest.targetStatus` ∈ {`in_stock`, `in_repair`, `retired`, `lost`}
- [X] T059 [US2] Criar `api/src/Deckard.Infrastructure/Data/AssetStore.cs`: `ListAsync` (com detentor atual via vínculo aberto), `GetAsync(id)` (com `host` e `hostedVms`), `InsertAsync` (insere `asset` com `status = 'in_stock'` usando `OUTPUT INSERTED.id` e `asset_status_change` `NULL → in_stock` na mesma transação; valida que `hostAssetId` aponta para `physical_server`), `UpdateAsync` (sem `type`/`status`; mesma validação de hospedeiro); nunca selecionar as colunas computadas `*_key`; registrar em DI
- [X] T060 [US2] Criar `api/src/Deckard.Infrastructure/Data/AssetMovements.cs`: uma operação por movimentação (`AssignAsync`, `TransferAsync`, `ReturnAsync`, `ChangeStatusAsync`, `CorrectAsync`, `AddPastAssignmentAsync`), cada uma em `Db.InTransactionAsync` começando por `SELECT id, type, status FROM asset WITH (UPDLOCK, ROWLOCK) WHERE id = @Id` (R4); carrega vínculo aberto e pessoa alvo, aplica `AssetRules`/`PeriodRules`, verifica sobreposição em SQL contra todos os vínculos do ativo com `start_date < @End AND @Start < COALESCE(end_date, '9999-12-31') AND (end_date IS NULL OR end_date > start_date)`, com `@End` = fim do novo período ou `'9999-12-31'` quando aberto; atualiza `asset.status`/`updated_at`, fecha vínculo preenchendo `end_date`, `end_reason`, `closed_by`, `closed_at` (único `UPDATE` permitido em `asset_assignment`, com `WHERE id = @Id AND end_date IS NULL`), insere vínculo novo e linha em `asset_status_change` quando o estado muda; correção grava `end_date = start_date` e a nota; momentos de `TimeProvider.GetUtcNow()`; retorna resultado discriminado (sucesso, não encontrado, conflito com mensagem)
- [X] T061 [US2] Criar `api/src/Deckard.Api/Endpoints/AssetEndpoints.cs` com `MapAssetEndpoints`: `GET /api/assets`, `GET /api/assets/{id}` (Reader); `POST /api/assets`, `PUT /api/assets/{id}`, `POST /api/assets/{id}/assign|transfer|return|status|correction|past-assignments` (Admin), assinaturas `Results<...>` da CT, autor de `CurrentUser.Username`; mapear em `Program.cs`
- [X] T062 [P] [US2] Criar `web/src/src/features/assets/api.ts`: tipos TS da CT "Ativos" e hooks `useAssets`, `useAsset`, `useCreateAsset`, `useUpdateAsset` e um hook por movimentação; mutações invalidam `["assets"]`, `["assets", id]`, `["assets", id, "timeline"]` e `["persons"]`
- [X] T063 [US2] Criar `web/src/src/features/assets/AssetListPage.tsx`: TanStack Table com Etiqueta, Tipo, Estado, Fabricante/Modelo, Nº de série, Detentor atual; busca por etiqueta, número de série, modelo e detentor; filtros por tipo e estado; "Novo ativo" dentro de `RequireAdmin`
- [X] T064 [US2] Criar `web/src/src/features/assets/AssetForm.tsx`: react-hook-form + zod com as regras do T058; campos Ambiente e Cores só para servidores; campo Hospedeiro (select de servidores físicos) só para servidor virtual; tipo não editável na edição
- [X] T065 [US2] Criar `web/src/src/features/assets/MovementDialogs.tsx`: diálogos Entregar, Transferir (pessoa + data), Devolver (estado de destino, padrão "Em reserva", + data), Alterar estado (só os estados permitidos pelo estado atual conforme DM), Corrigir lançamento (nota obrigatória, aviso de que o ativo volta para "Em reserva"), Registrar período anterior (pessoa, início, fim); data padrão hoje; botão de confirmar desabilitado enquanto a mutação está pendente (evita envio duplo durante a espera de FR-033); erros 409 mostram `detail` do ProblemDetails
- [X] T066 [US2] Criar `web/src/src/features/assets/AssetDetailPage.tsx`: dados do ativo, detentor atual, VMs hospedadas, botões de movimentação (via `RequireAdmin`) habilitados conforme estado e vínculo; ligar ao router
- [X] T067 [P] [US2] Teste em `web/src/src/features/assets/AssetForm.test.tsx`: campos de servidor aparecem só para servidor físico/virtual; hospedeiro só para servidor virtual

**Checkpoint**: US1 + US2 formam o MVP: sabe-se com quem está cada máquina.

---

## Phase 5: User Story 3 - Linha do tempo do ativo (Priority: P2)

**Goal**: linha do tempo única de vínculos e mudanças de estado.

**Independent Test**: ativo com entrega, transferência, reparo, correção, período anterior e devolução; conferir todos os eventos na ordem.

- [X] T068 [P] [US3] Testes de integração em `api/tests/Deckard.IntegrationTests/Assets/AssetTimelineTests.cs`: `GET /api/assets/{id}/timeline` devolve todos os vínculos (inclusive `correction` e `retroactive`) com `createdBy`/`closedBy` e todas as mudanças de estado; 404 para ativo inexistente; Viewer → 200
- [X] T069 [P] [US3] Criar `web/src/src/features/assets/timeline.ts` com `buildTimeline(response)`: transforma vínculos em eventos de início e de fim e intercala com mudanças de estado, ordenando por data efetiva e, no empate, por momento de registro (R11); e teste `web/src/src/features/assets/timeline.test.ts` cobrindo empate no mesmo dia e correção
- [X] T070 [US3] Adicionar `AssetTimelineResponse` a `api/src/Deckard.Api/Contracts/AssetContracts.cs` e `GetTimelineAsync(id)` a `api/src/Deckard.Infrastructure/Data/AssetStore.cs` (duas queries: vínculos com `display_name` da pessoa e mudanças de estado do ativo)
- [X] T071 [US3] Adicionar `GET /api/assets/{id}/timeline` (Reader, `Results<Ok<AssetTimelineResponse>, NotFound<ProblemDetails>>`) em `api/src/Deckard.Api/Endpoints/AssetEndpoints.cs`
- [X] T072 [US3] Criar `web/src/src/features/assets/AssetTimeline.tsx` (nome diferente de `timeline.ts` porque o Windows não distingue maiúsculas; lista vertical com data, descrição pt-BR do evento, autor e momento do registro; correções e registros retroativos com `Badge` distinto) e incluir em `AssetDetailPage.tsx`

**Checkpoint**: US3 funcional.

---

## Phase 6: User Story 4 - O que a pessoa tem e quem usou antes (Priority: P2)

**Goal**: na tela da pessoa, ativos atuais com detentores anteriores e ativos que ela já teve.

**Independent Test**: notebook que passou por A e depois B; tela de B mostra A como detentor anterior com período.

- [X] T073 [P] [US4] Testes de integração em `api/tests/Deckard.IntegrationTests/People/PersonAssetsTests.cs`: `current` traz ativos com vínculo aberto e `previousHolders` do mais recente para o mais antigo, incluindo `retroactive` e excluindo `correction`; `past` traz vínculos fechados da pessoa exceto `correction`; 404 para pessoa inexistente
- [X] T074 [US4] Adicionar `PersonAssetsResponse` a `api/src/Deckard.Api/Contracts/PersonContracts.cs` e `GetAssetsAsync(personId)` a `api/src/Deckard.Infrastructure/Data/PersonStore.cs` (DM "Consultas derivadas")
- [X] T075 [US4] Adicionar `GET /api/persons/{id}/assets` (Reader, `Results<Ok<PersonAssetsResponse>, NotFound<ProblemDetails>>`) em `api/src/Deckard.Api/Endpoints/PersonEndpoints.cs` e `usePersonAssets(id)` em `web/src/src/features/people/api.ts`
- [X] T076 [US4] Em `web/src/src/features/people/PersonDetailPage.tsx`, seções "Ativos em uso" (cada ativo com link, início do vínculo e lista "Usado antes por" com nome e período) e "Ativos anteriores" (ativo, período, motivo do fim)

**Checkpoint**: a pergunta original ("de quem era a máquina?") é respondida.

---

## Phase 7: User Story 5 - Sincronizar pessoas com o Entra ID (Priority: P3)

**Goal**: sincronização manual idempotente, sem tocar vínculos.

**Independent Test**: com o leitor do Entra substituído, sincronizar contas novas, alteradas, sem licença, desabilitadas e removidas; repetir e obter zero alterações.

### Preparação da User Story 5

- [X] T077 [US5] Criar `api/src/Deckard.Core/Sync/EntraUser.cs` (record: `ObjectId`, `DisplayName`, `Mail`, `UserPrincipalName`, `JobTitle`, `Department`, `AccountEnabled`, `HasLicense`) e `api/src/Deckard.Infrastructure/Graph/IEntraDirectoryReader.cs` (`Task<IReadOnlyList<EntraUser>> ListMemberUsersAsync(CancellationToken)`); ajustar `api/tests/Deckard.IntegrationTests/Infrastructure/DeckardApiFactory.cs` para substituir `IEntraDirectoryReader` por um substituto NSubstitute configurável por teste (usado em T079)

### Tests for User Story 5 ⚠️

- [X] T078 [P] [US5] Testes de unidade em `api/tests/Deckard.UnitTests/Sync/EntraSyncPlannerTests.cs` (R5): conta com licença sem pessoa → criar; conta sem licença sem pessoa → ignorar; pessoa existente que perdeu licenças → continua sendo atualizada; campos iguais → nenhuma atualização; `accountEnabled = false` → atualizar para desabilitada; `entra_object_id` ausente do resultado → desabilitar; reabilitada → habilitar; correspondência por e-mail normalizado (`lower(trim(mail ?? upn))`) converte pessoa `manual` para `entra`; contagens criadas/atualizadas/desabilitadas
- [X] T079 [P] [US5] Testes de integração em `api/tests/Deckard.IntegrationTests/Sync/EntraSyncTests.cs` com o `IEntraDirectoryReader` substituto de T077: primeira execução cria e grava `sync_run` `succeeded`; segunda execução idêntica → contagens zeradas e nenhum `updated_at` alterado (SC-006); pessoa desabilitada mantém vínculos; leitor lançando exceção → 503, `sync_run` `failed` com `error_message`, nenhuma pessoa alterada; duas execuções simultâneas → uma 409; Viewer → 403; `GET /api/sync/entra/last` devolve a última execução ou `run: null`

### Implementation for User Story 5

- [X] T080 [P] [US5] Criar `api/src/Deckard.Core/Sync/EntraSyncPlanner.cs` (função pura: pessoas existentes + `EntraUser` do Entra → listas de criações, atualizações e desabilitações com contagens, conforme T078)
- [X] T081 [P] [US5] Criar `api/src/Deckard.Infrastructure/Graph/GraphEntraDirectoryReader.cs` (R5/R6) implementando `IEntraDirectoryReader`: `ClientSecretCredential` com `EntraOptions`; `HttpClient` de `GraphClientFactory.Create` com `RetryHandlerOption { MaxRetry = 3, Delay = 2 }` e `Timeout = 60s`; `GET /users` com `$filter=userType eq 'Member'` e `$select=id,displayName,mail,userPrincipalName,jobTitle,department,accountEnabled,assignedLicenses`, paginado com `PageIterator`; `HasLicense = assignedLicenses.Count > 0`; nenhum retry adicional; registrar em DI
- [X] T082 [P] [US5] Criar `api/src/Deckard.Infrastructure/Data/SyncRunStore.cs` (`InsertAsync`, `GetLastAsync` com `SELECT TOP (1) ... ORDER BY started_at DESC`) e acrescentar a `api/src/Deckard.Infrastructure/Data/PersonStore.cs` `ListForSyncAsync` e `ApplySyncPlanAsync(plan, conn, tx)` (inserções e `UPDATE`s só dos campos espelhados `display_name`, `email`, `job_title`, `department`, `account_enabled`, mais `source`/`entra_object_id` na conversão de manual; nunca toca `asset_assignment`)
- [X] T083 [US5] Criar `api/src/Deckard.Infrastructure/Graph/EntraSyncService.cs`: lê o Entra (fora da transação), depois em `Db.InTransactionAsync` executa `DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'deckard:entra-sync', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 0; SELECT @r;` (R5) — resultado `< 0` → resultado "em andamento"; carrega pessoas, executa `EntraSyncPlanner` e aplica; grava `sync_run` (sucesso ou falha) fora da transação de dados; em falha após retries loga Error e devolve resultado de falha com o id da execução; `triggeredBy` = usuário atual
- [X] T084 [US5] Criar `api/src/Deckard.Api/Contracts/SyncContracts.cs` (`SyncRunResponse`, `LastSyncResponse`) e `api/src/Deckard.Api/Endpoints/SyncEndpoints.cs`: `POST /api/sync/entra` (Admin, `Results<Ok<SyncRunResponse>, Conflict<ProblemDetails>, ProblemHttpResult>`, 503 via `TypedResults.Problem` com `extensions.syncRunId`) e `GET /api/sync/entra/last` (Reader); mapear em `Program.cs`
- [X] T085 [US5] Criar `web/src/src/features/people/SyncButton.tsx`: botão "Sincronizar com o Entra ID" (dentro de `RequireAdmin`) com estado de carregamento próprio; a mutação usa `mutationKey: ["sync-entra"]` (excluída do aviso de FR-033 em T037); toast com resumo ("X criadas, Y atualizadas, Z desabilitadas") ou erro, e texto "Última sincronização: <data/hora> — <resultado>" via `GET /api/sync/entra/last`; incluir em `PeopleListPage.tsx` e invalidar `["persons"]` após sucesso

**Checkpoint**: todas as histórias funcionais.

---

## Phase 8: Polish & Cross-Cutting Concerns

- [X] T086 [P] Criar `deploy/README.md` (pt-BR; R13, R14, FR-034, FR-035), com comandos `az` em uma linha cada (sem `\` de continuação):
  - criar servidor lógico (`az sql server create`) e o banco `deckard` gratuito (`az sql db create --name deckard --edition GeneralPurpose --family Gen5 --capacity 2 --compute-model Serverless --use-free-limit true --free-limit-exhaustion-behavior AutoPause`); explicar que `BillOverUsage` não tem volta
  - firewall: regra com o IP público de saída atual (como descobrir, ex. `curl https://ifconfig.me`); "Permitir serviços do Azure" desligado; saída TCP 1433 liberada na rede da empresa; o que fazer quando o IP mudar (log com erro 40615 e o IP recusado → atualizar a regra)
  - usuário contido: conectado como admin do servidor no banco `deckard`, `CREATE USER deckard WITH PASSWORD = '<senha forte>'; ALTER ROLE db_owner ADD MEMBER deckard;`; admin do servidor fora de qualquer configuração do Deckard
  - `.env` com `Deckard__Database__ConnectionString=Server=tcp:<servidor>.database.windows.net,1433;Initial Catalog=deckard;User ID=deckard;Password=<senha>;Encrypt=True;TrustServerCertificate=False;Connect Timeout=30`, `chmod 600`, subida com `docker compose -f compose.prod.yaml up -d`
  - alerta (FR-035): regra de alerta do Azure Monitor na métrica *Free amount remaining* < 10.000 com grupo de ações enviando e-mail ao responsável
  - comportamento esperado: pausa após 15 min sem uso, primeiro acesso de até ~1 min; cota esgotada → indisponível até o dia 1º (FR-034); fechar SSMS/VS Code ao terminar
  - teste de restauração obrigatório antes da produção: restauração point-in-time para um banco novo `deckard-restore-test`, conferir contagens de `person`, `asset` e `asset_assignment` com o banco original, apagar o banco restaurado (não é gratuito)
- [X] T087 [P] Atualizar `README.md` (pt-BR): configuração com user-secrets (`Deckard:*`, connection string de dev `Server=localhost,14330;Database=deckard;User ID=sa;Password=<senha do compose.override.yaml>;Encrypt=True;TrustServerCertificate=True` na API e no Migrator), variáveis `VITE_*`, registro do aplicativo no Entra (app roles `Admin`/`Viewer`, escopo `access_as_user`, permissões `User.Read.All` e `Organization.Read.All`), consulta ao banco com a extensão MSSQL do VS Code ou SSMS, link para `deploy/README.md` e referência a `specs/001-pessoas-ativos/quickstart.md`
- [X] T088 Rodar `dotnet build api/Deckard.slnx`, `dotnet test api/Deckard.slnx`, e em `web/src` `npm run lint`, `npx tsc --noEmit`, `npx vitest run`, `npm run build`; corrigir falhas
- [X] T089 Validar a imagem: `docker build -t deckard .` e `docker compose -f compose.prod.yaml config` com `.env` de exemplo preenchido; confirmar que nenhum serviço publica porta e que não há serviço `db`
- [X] T090 Executar a validação manual de `specs/001-pessoas-ativos/quickstart.md` (passos 1–17 em dev e P1–P7 contra o Azure SQL a partir da máquina de desenvolvimento) e registrar o resultado
  - **Resultado (2026-10-29):** passos 1–17 validados pelo responsável pelo projeto, depois de três correções: o `global.json` foi para a raiz, a inicialização do login passou a mostrar os erros na tela, e as claims do token v1 passaram a ser lidas sem o renomeio do ASP.NET. Os passos P1–P7 (produção no Azure SQL) não foram executados: o banco de produção vai para o SQL Server da VM (`sqlserver-vm-sdd.md`), e a validação de produção passa para essa spec.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: sem dependências.
- **Foundational (Phase 2)**: depende do Setup; bloqueia todas as histórias. T015 antes de T022; T016–T021 antes de T022 e T030; T022 → T023 → T024/T025; T017 antes de T018 e T026; T026–T029 antes de T030; T034 → T039; T037 antes de T039.
- **US1 (Phase 3)** e **US2 (Phase 4)**: dependem só da Phase 2. US2 usa pessoas, mas os testes as inserem direto no banco; a tela de entrega usa `usePeople` (T048) — fazer US1 antes de US2 na prática.
- **US3 (Phase 5)**: depende de US2 (movimentações geram os eventos).
- **US4 (Phase 6)**: depende de US2 (vínculos) e da tela de pessoa da US1.
- **US5 (Phase 7)**: depende só da Phase 2 e de `PersonStore` (T046). Dentro dela, T077 (interface, record e substituto do leitor) vem antes dos testes T078/T079.
- **Polish (Phase 8)**: depois das histórias desejadas; T090 depende do banco criado conforme T086.

### Within Each User Story

- Testes primeiro, falhando; regras puras de Core → contratos/validadores → stores → endpoints → telas.

### Parallel Opportunities

- Setup: T002–T011 em paralelo após T001.
- Foundational: T013, T014, T016, T017, T018, T026, T028, T029, T035, T036, T037 em paralelo.
- Cada história: testes [P] juntos; Core, contratos e validadores [P] juntos.
- US5 pode correr em paralelo com US3/US4.

---

## Parallel Example: User Story 2

```bash
# Testes primeiro:
Task: "AssetRulesTests em api/tests/Deckard.UnitTests/Assets/AssetRulesTests.cs"
Task: "PeriodRulesTests em api/tests/Deckard.UnitTests/Assets/PeriodRulesTests.cs"
Task: "AssetEndpointsTests em api/tests/Deckard.IntegrationTests/Assets/AssetEndpointsTests.cs"
Task: "AssetMovementTests em api/tests/Deckard.IntegrationTests/Assets/AssetMovementTests.cs"

# Depois, regras e contratos:
Task: "AssetRules em api/src/Deckard.Core/Assets/AssetRules.cs"
Task: "PeriodRules em api/src/Deckard.Core/Assets/PeriodRules.cs"
Task: "AssetContracts em api/src/Deckard.Api/Contracts/AssetContracts.cs"
Task: "AssetValidators em api/src/Deckard.Api/Validation/AssetValidators.cs"
```

---

## Implementation Strategy

### MVP First

1. Phase 1 + Phase 2.
2. US1 (pessoas e acesso) → validar.
3. US2 (ativos e movimentações) → validar. **MVP**: com quem está cada máquina.

### Incremental Delivery

4. US3 (linha do tempo) e US4 (quem usou antes) → respondem a pergunta original.
5. US5 (sincronização manual) → pessoas do Entra sem cadastro manual.
6. Polish → banco no Azure SQL e produção.

---

## Notes

- Uma task por vez, na ordem (CLAUDE.md). Ambiguidade ou conflito com a constitution ⇒ parar e perguntar.
- SQL sempre em `const string` com parâmetros; nunca interpolar valores. Dialeto T-SQL (`OUTPUT INSERTED`, `TOP`, `WITH (UPDLOCK)`), sem sintaxe PostgreSQL.
- Após a primeira execução do Migrator, `0001_initial_schema.sql` não pode mais ser editado: mudanças viram `0002_*.sql`.
- Nada pode manter conexão aberta com o banco sem uso (health check, `Min Pool Size`, timers): impediria a pausa do Azure SQL e esgotaria a cota (R7, R14).
- Commit após cada task ou grupo lógico.
