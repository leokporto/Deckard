---

description: "Task list for 001-pessoas-ativos"
---

# Tasks: Pessoas e ativos

**Input**: Design documents from `specs/001-pessoas-ativos/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/http-api.md, quickstart.md

**Tests**: incluídos. A constitution (XII) exige testes de integração contra PostgreSQL real para regras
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

## Phase 1: Setup (limpeza do scaffold)

**Purpose**: deixar o scaffold coerente com a constitution e o plan (R1) antes de escrever código.

- [ ] T001 Remover dos `.csproj` as propriedades já definidas em `api/Directory.Build.props` (`TargetFramework`, `Nullable`, `ImplicitUsings`), mantendo `UserSecretsId`, `OutputType`, `RootNamespace` e `TestingPlatformDotnetTestSupport`, em `api/src/*/*.csproj` e `api/tests/*/*.csproj`
- [ ] T002 [P] Em `api/src/Deckard.Infrastructure/Deckard.Infrastructure.csproj`: remover `MailKit` e `Microsoft.Extensions.Caching.Memory`; adicionar `Microsoft.Extensions.Resilience` e `Microsoft.Extensions.Options.DataAnnotations` (versões 10.0.x); manter `Azure.Identity`, `Dapper`, `Microsoft.Graph`, `Npgsql`, `Microsoft.Extensions.Hosting.Abstractions`, `Microsoft.Extensions.Options.ConfigurationExtensions`
- [ ] T003 [P] Em `api/src/Deckard.Api/Deckard.Api.csproj`: remover `CsvHelper`; em `api/src/Deckard.Api/Properties/launchSettings.json`: remover o perfil `https` (porta 7249), mantendo `http` em `http://localhost:5080`
- [ ] T004 [P] Remover os placeholders `api/src/Deckard.Core/Class1.cs`, `api/src/Deckard.Infrastructure/Class1.cs`, `api/tests/Deckard.UnitTests/UnitTest1.cs`, `api/tests/Deckard.IntegrationTests/UnitTest1.cs`
- [ ] T005 [P] Frontend: remover `@microsoft/signalr` e `next-themes` de `web/src/package.json` (`npm uninstall`); remover o proxy `/hubs` de `web/src/vite.config.ts`; em `web/src/src/components/ui/sonner.tsx` trocar `useTheme()` por `theme="light"` fixo; apagar `web/src/src/App.css`, `web/src/src/App.tsx` e `web/src/src/assets/{hero.png,react.svg,vite.svg}`
- [ ] T006 [P] Criar `web/src/.env.example` com `VITE_ENTRA_TENANT_ID=`, `VITE_ENTRA_CLIENT_ID=`, `VITE_API_SCOPE=api://<client-id>/access_as_user` (substituir o conteúdo existente)
- [ ] T007 [P] Reescrever `compose.yaml` como arquivo só de produção (R13): serviços `migrator` (`restart: "no"`, entrypoint `dotnet /app/migrator/Deckard.Migrator.dll`), `app` (`depends_on: migrator: service_completed_successfully`, healthcheck em `/api/health`) e `cloudflared`; sem serviço `db`, sem `ports`; `extra_hosts: ["host.docker.internal:host-gateway"]` em `migrator` e `app`; variáveis com prefixo `Deckard__` e `${VAR:?required}`: `Deckard__Database__ConnectionString`, `Deckard__Entra__TenantId`, `Deckard__Entra__ClientId`, `Deckard__Entra__ClientSecret`, `Deckard__Entra__Audience`, `CLOUDFLARE_TUNNEL_TOKEN`; remover SMTP, `NOTIFICATION_RECIPIENTS` e `Spin__Jobs__NightlyEnabled`. Atualizar `.env.example` da raiz com as mesmas variáveis (sem valores)
- [ ] T008 [P] Reescrever `compose.override.yaml` (dev): serviço `db` completo (`postgres:17-alpine`, porta `5433:5432`, `POSTGRES_DB=deckard`, `POSTGRES_USER=deckard`, `POSTGRES_PASSWORD=devpassword`, volume `pgdata`, healthcheck `pg_isready`) e `adminer` (`8081:8080`, depende de `db`); `migrator`, `app` e `cloudflared` com `profiles: ["never"]`; declarar `volumes: pgdata:`
- [ ] T009 [P] Corrigir `Dockerfile`: no estágio `api-build`, copiar `api/Directory.Build.props` e `api/global.json` para `/src/`, e fazer `dotnet restore`/`publish` por `.csproj` (`src/Deckard.Api/Deckard.Api.csproj`, `src/Deckard.Migrator/Deckard.Migrator.csproj`) em vez do `.slnx`; no estágio `web-build` usar `node:22-alpine` e `npm run build`
- [ ] T010 Verificar: `dotnet build api/Deckard.slnx` sem warnings e `cd web/src && npm ci && npx tsc --noEmit` (o `main.tsx` pode temporariamente renderizar `null` até T030)

---

## Phase 2: Foundational (pré-requisitos bloqueantes)

**Purpose**: schema, acesso a dados, resiliência, erros, autenticação e casca da SPA.

**⚠️ CRITICAL**: nenhuma história começa antes do fim desta fase.

### Domínio e schema

- [ ] T011 [P] Criar enums em `Deckard.Core` (DM "Enums"): `api/src/Deckard.Core/People/PersonSource.cs` (`Entra`, `Manual`); `api/src/Deckard.Core/Assets/AssetType.cs` (`Notebook`, `Desktop`, `PhysicalServer`, `VirtualServer`, `NetworkDevice`, `Monitor`, `Phone`, `Other`), `AssetStatus.cs` (`InStock`, `InUse`, `InRepair`, `Retired`, `Lost`), `ServerEnvironment.cs` (`Production`, `Test`, `Development`), `AssignmentEndReason.cs` (`Return`, `Transfer`, `Retirement`, `Loss`, `Correction`, `Retroactive`); `api/src/Deckard.Core/Sync/SyncStatus.cs` (`Succeeded`, `Failed`)
- [ ] T012 [P] Criar `api/src/Deckard.Core/Time/BusinessCalendar.cs`: recebe `TimeProvider`, expõe `DateOnly Today` calculado em `America/Sao_Paulo` (`TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")`)
- [ ] T013 Escrever `api/src/Deckard.Migrator/Scripts/0001_initial_schema.sql` (R2, DM completo): tipos enum `person_source`, `asset_type`, `asset_status`, `server_environment`, `assignment_end_reason`, `sync_status` com os valores snake_case do DM; tabelas `person`, `asset`, `asset_assignment`, `asset_status_change`, `sync_run` com PK `bigint generated always as identity`, `timestamptz` para momentos e `date` para datas efetivas; constraints com estes nomes exatos: `ck_person_source_entra`, `ck_person_source_manual`, `ux_person_entra_object_id` (único parcial `WHERE entra_object_id IS NOT NULL`), `ux_person_email` (único em `lower(email)` `WHERE email IS NOT NULL`), `ux_asset_tag` (único em `upper(trim(asset_tag))`), `ux_asset_serial_number` (único em `upper(trim(serial_number))` `WHERE serial_number IS NOT NULL`), `ck_asset_server_fields` (`type NOT IN ('physical_server','virtual_server')` ⇒ `environment IS NULL AND cpu_cores IS NULL`), `ck_asset_host_only_vm` (`host_asset_id IS NOT NULL` ⇒ `type = 'virtual_server'`), `ck_asset_host_not_self`, `ck_asset_warranty` (`warranty_end >= purchase_date` quando ambos), `ck_asset_cpu_cores` (`cpu_cores > 0`), `ux_asset_assignment_open` (único em `asset_id` `WHERE end_date IS NULL`), `ck_asset_assignment_end` (`end_date`, `end_reason`, `closed_by`, `closed_at` todos nulos ou todos preenchidos), `ck_asset_assignment_dates` (`end_date >= start_date`), `ck_asset_assignment_correction_note` (`end_reason = 'correction'` ⇒ `note` não vazio), `ck_asset_status_change_differs` (`from_status IS DISTINCT FROM to_status`); `display_name` `text not null` com `CHECK (length between 1 and 200)`, `asset_tag` `CHECK (length between 1 and 50)`; `person.is_active boolean not null default true`; índices `asset_assignment(asset_id, start_date)`, `asset_assignment(person_id)`, `asset_status_change(asset_id, effective_date, created_at)`
- [ ] T014 Implementar `api/src/Deckard.Migrator/Program.cs` e `api/src/Deckard.Migrator/MigrationRunner.cs`: `public static class MigrationRunner { public static void Run(string connectionString) }` com DbUp (`DeployChanges.To.PostgresqlDatabase(...).WithScriptsEmbeddedInAssembly(typeof(MigrationRunner).Assembly).WithTransactionPerScript().LogToConsole()`), `EnsureDatabase.For.PostgresqlDatabase` em dev; `Program` lê `Deckard:Database:ConnectionString` de appsettings/user-secrets/variáveis de ambiente (prefixo `Deckard__`), sai com código ≠ 0 em falha ou connection string ausente

### Acesso a dados e resiliência

- [ ] T015 [P] Criar `api/src/Deckard.Infrastructure/Options/DatabaseOptions.cs` (`ConnectionString` `[Required]`) e `EntraOptions.cs` (`TenantId`, `ClientId`, `ClientSecret`, `Audience` todos `[Required]`), seção `Deckard:Database` e `Deckard:Entra`, registrados com `AddOptions<T>().BindConfiguration(...).ValidateDataAnnotations().ValidateOnStart()` em `api/src/Deckard.Infrastructure/DependencyInjection.cs`
- [ ] T016 Criar `api/src/Deckard.Infrastructure/Data/DataSourceSetup.cs` (R3): `NpgsqlDataSource` singleton via `NpgsqlDataSourceBuilder` com `MapEnum<T>()` para os seis enums (tradutor snake_case padrão); `DefaultTypeMap.MatchNamesWithUnderscores = true`; `PostgresEnumTypeHandler<T> : SqlMapper.TypeHandler<T>` que em `SetValue` atribui o enum CLR a `parameter.Value` sem converter para inteiro, registrado para cada enum; registrar em `DependencyInjection.cs`
- [ ] T017 Criar `api/src/Deckard.Infrastructure/Data/PostgresResilience.cs` e `api/src/Deckard.Infrastructure/Data/Db.cs` (R7): pipeline `"postgres"` com `AddResiliencePipeline` — retry `MaxRetryAttempts = 3`, `BackoffType = Exponential`, `UseJitter = true`, `Delay = 200ms`, `ShouldHandle` só para `NpgsqlException { IsTransient: true }`, mais timeout de 15 s; classe `Db` com `Task<T> ReadAsync<T>(Func<NpgsqlConnection, CancellationToken, Task<T>>)` e `Task<T> InTransactionAsync<T>(Func<NpgsqlConnection, NpgsqlTransaction, CancellationToken, Task<T>>)` em que o retry envolve abrir conexão, transação, execução e commit; log em nível Warning a cada nova tentativa
- [ ] T018 Criar `api/src/Deckard.Infrastructure/Data/DatabaseStartup.cs`: `Task WaitForDatabaseAsync(NpgsqlDataSource, ILogger, CancellationToken)` executando `SELECT 1` com pipeline próprio (exponencial com jitter, até ~60 s, só falhas transitórias/`SocketException`); esgotado, loga Critical e relança

### Infraestrutura de testes

- [ ] T019 Criar `api/tests/Deckard.IntegrationTests/Infrastructure/PostgresFixture.cs`: `PostgreSqlContainer` (`postgres:17-alpine`) iniciado uma vez por assembly via `[assembly: AssemblyFixture(typeof(PostgresFixture))]`, aplica `MigrationRunner.Run`, expõe `ConnectionString` e `ResetAsync()` que executa `TRUNCATE person, asset, asset_assignment, asset_status_change, sync_run RESTART IDENTITY CASCADE`
- [ ] T020 Criar `api/tests/Deckard.IntegrationTests/Infrastructure/TestAuthHandler.cs` e `DeckardApiFactory.cs`: `WebApplicationFactory<Program>` que injeta a connection string do fixture e valores fictícios de `Deckard:Entra:*`, substitui o esquema de autenticação por `TestAuthHandler` (lê cabeçalhos `X-Test-User` e `X-Test-Roles`; sem `X-Test-User` → não autenticado), expõe `TimeProvider` falso (`FakeTimeProvider` não está no plan: usar subclasse simples de `TimeProvider` em `api/tests/Deckard.IntegrationTests/Infrastructure/FixedTimeProvider.cs`); a substituição de `IEntraDirectoryReader` entra em T078; helpers `CreateClient(user, params string[] roles)`; classe base `IntegrationTest` que chama `ResetAsync()` antes de cada teste. Adicionar `public partial class Program;` ao final de `api/src/Deckard.Api/Program.cs`
- [ ] T021 Teste de ida e volta (R3) em `api/tests/Deckard.IntegrationTests/Data/TypeMappingTests.cs`: para cada valor de cada um dos seis enums e para `DateOnly`, gravar via Dapper com parâmetro e ler de volta, usando o `NpgsqlDataSource` de `DataSourceSetup`; teste de que `ux_asset_assignment_open` rejeita segundo vínculo aberto do mesmo ativo inserido direto via SQL (SQLSTATE 23505)

### API: erros, validação, autenticação, composição

- [ ] T022 [P] Criar `api/src/Deckard.Api/Errors/ConstraintMessages.cs`: dicionário nome-de-constraint → mensagem pt-BR para `ux_person_entra_object_id`, `ux_person_email` ("Já existe uma pessoa com este e-mail."), `ux_asset_tag` ("Já existe um ativo com esta etiqueta patrimonial."), `ux_asset_serial_number` ("Já existe um ativo com este número de série."), `ux_asset_assignment_open` ("Este ativo já está com outra pessoa.") e as `ck_*` do T013; fallback genérico
- [ ] T023 Criar `api/src/Deckard.Api/Errors/GlobalExceptionHandler.cs` (`IExceptionHandler`, R9): `PostgresException` 23505 → 409 com mensagem de `ConstraintMessages`; 23503 e 23514 → 400 `ProblemDetails`; `NpgsqlException` transitória após retries e `TimeoutRejectedException` → 503 ("O banco de dados está indisponível no momento. Tente novamente."); demais → 500 sem detalhes; tudo logado em Error; registrar com `AddProblemDetails()` + `AddExceptionHandler<GlobalExceptionHandler>()`
- [ ] T024 [P] Criar `api/src/Deckard.Api/Validation/ValidationFilter.cs`: `IEndpointFilter` genérico `ValidationFilter<TRequest>` que resolve `IValidator<TRequest>`, e em falha retorna `TypedResults.ValidationProblem(errors)`; configurar `ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("pt-BR")`; extensão `WithValidation<TRequest>()` para `RouteHandlerBuilder`
- [ ] T025 [P] Criar `api/src/Deckard.Api/Auth/AuthSetup.cs` e `api/src/Deckard.Api/Auth/CurrentUser.cs` (R8): `AddMicrosoftIdentityWebApi` lendo `Deckard:Entra` (`Instance=https://login.microsoftonline.com/`, `TenantId`, `ClientId`, `Audience`); `FallbackPolicy` = usuário autenticado; policies `"Admin"` (`RequireRole("Admin")`) e `"Reader"` (`RequireRole("Admin","Viewer")`); `CurrentUser` scoped com `Username` = claim `preferred_username` → `upn` → `oid`, `Name`, `Roles`
- [ ] T026 Reescrever `api/src/Deckard.Api/Program.cs`: Serilog com `RenderedCompactJsonFormatter` no console e `UseSerilogRequestLogging`; `TimeProvider.System` e `BusinessCalendar` singleton; `AddInfrastructure()` (T015–T017); ProblemDetails/handler (T023); validadores (`AddValidatorsFromAssemblyContaining<Program>()`); auth (T025); OpenAPI e `MapScalarApiReference()` só em Development; sem `UseHttpsRedirection`; `UseDefaultFiles`/`UseStaticFiles`; `await DatabaseStartup.WaitForDatabaseAsync(...)` antes de `app.Run()`; `MapFallbackToFile("index.html")` com `AllowAnonymous`; remover WeatherForecast
- [ ] T027 [P] Criar `api/src/Deckard.Api/Endpoints/HealthEndpoints.cs` (`GET /api/health` → `Ok<HealthResponse>`, `AllowAnonymous`) e `api/src/Deckard.Api/Endpoints/MeEndpoints.cs` (`GET /api/me` → `Ok<MeResponse>` com `name`, `username`, `roles`, apenas autenticado — CT "Sistema"); records em `api/src/Deckard.Api/Contracts/SystemContracts.cs`; mapear em `Program.cs`
- [ ] T028 Testes em `api/tests/Deckard.IntegrationTests/Api/SystemEndpointsTests.cs`: `/api/health` anônimo → 200; `/api/me` sem autenticação → 401; `/api/me` autenticado sem papel → 200 com `roles` vazio; `/api/me` com Viewer → `["Viewer"]`
- [ ] T029 Teste em `api/tests/Deckard.IntegrationTests/Api/StartupTests.cs`: a aplicação não inicia quando `Deckard:Entra:ClientSecret` está ausente (`OptionsValidationException`)

### SPA: casca

- [ ] T030 Criar `web/src/src/app/auth.ts` (configuração MSAL com `VITE_ENTRA_TENANT_ID`, `VITE_ENTRA_CLIENT_ID`, `redirectUri = window.location.origin`, `cacheLocation: "sessionStorage"`, escopo `VITE_API_SCOPE`) e reescrever `web/src/src/main.tsx` com `MsalProvider`, `QueryClientProvider` e `RouterProvider`, login por `loginRedirect` quando não houver conta
- [ ] T031 [P] Criar `web/src/src/lib/api.ts`: `apiFetch<T>(path, init?)` que obtém token com `acquireTokenSilent` (fallback `acquireTokenRedirect`), envia `Authorization: Bearer`, e em resposta não-2xx lança `ApiError` tipado com `status`, `title`, `detail` e `errors?: Record<string, string[]>` (ValidationProblem); sem `any`
- [ ] T032 [P] Criar `web/src/src/lib/format.ts`: `formatDate("yyyy-MM-dd")` → `dd/MM/yyyy` com date-fns `parseISO` + `format` e locale `ptBR`; `formatDateTime(isoUtc)` com `Intl.DateTimeFormat("pt-BR", { timeZone: "America/Sao_Paulo", dateStyle: "short", timeStyle: "short" })`; rótulos pt-BR dos enums (DM "Rótulos pt-BR" e tipos de ativo: Notebook, Desktop, Servidor físico, Servidor virtual, Equipamento de rede, Monitor, Telefone, Outro; origem: Entra ID, Manual)
- [ ] T033 Criar `web/src/src/features/access/useMe.ts` (query `["me"]` em `/api/me`), `web/src/src/features/access/NoAccessPage.tsx` (texto pt-BR explicando a falta de acesso, com `name` e `username` da conta e orientação para pedir acesso à TI), `web/src/src/features/access/RequireAdmin.tsx` (renderiza o filho; se o usuário não for Admin, desabilita e envolve em `Tooltip` "Requer o papel Admin")
- [ ] T034 Criar `web/src/src/app/router.tsx` e `web/src/src/app/Layout.tsx`: rotas da CT "Rotas da SPA" (`/` → `/ativos`; `/ativos`, `/ativos/:id`, `/pessoas`, `/pessoas/:id` com páginas placeholder; `/sem-acesso`); guarda que redireciona para `/sem-acesso` quando `roles` está vazio; layout com navegação "Ativos" e "Pessoas" e `Toaster` (sonner)
- [ ] T035 [P] Testes em `web/src/src/features/access/access.test.tsx`: `NoAccessPage` mostra nome e usuário; `RequireAdmin` deixa o botão habilitado para Admin e desabilitado com tooltip para Viewer

**Checkpoint**: `dotnet test` e `npx vitest run` passam; login funciona; conta sem papel vê `/sem-acesso`.

---

## Phase 3: User Story 1 - Entrar conforme o papel e ver as pessoas (Priority: P1) 🎯 MVP

**Goal**: listar pessoas (Entra e manuais), ver detalhe, cadastrar e manter terceirizados; Entra somente leitura.

**Independent Test**: com pessoas do Entra inseridas no banco, entrar como Admin, Viewer e sem papel; cadastrar um terceirizado; tentar editar campo de pessoa do Entra.

### Tests for User Story 1 ⚠️

- [ ] T036 [P] [US1] Testes de unidade em `api/tests/Deckard.UnitTests/People/PersonEditRulesTests.cs`: pessoa `Entra` aceita mudança só em `notes`; mudança em `displayName`, `email`, `jobTitle`, `department` ou `phone` é recusada; pessoa `Manual` aceita todos os campos; ativar/desativar só para `Manual`
- [ ] T037 [P] [US1] Testes de integração em `api/tests/Deckard.IntegrationTests/People/PersonEndpointsTests.cs` (CT "Pessoas"): lista com `openAssetCount`; detalhe 404; `POST` cria pessoa `manual` com `isActive = true`; e-mail duplicado (diferença só de maiúsculas) → 409 com mensagem de `ux_person_email`; `displayName` vazio ou > 200 → 400 `ValidationProblem`; `PUT` em pessoa `entra` alterando nome → 409 e só `notes` → 200; `deactivate`/`reactivate` em manual → 200, em `entra` → 409; Viewer em `POST` → 403; sem papel em `GET /api/persons` → 403

### Implementation for User Story 1

- [ ] T038 [P] [US1] Criar `api/src/Deckard.Core/People/PersonEditRules.cs`: função pura que, dado a origem e os valores atual/novo, retorna se a alteração é permitida e a mensagem pt-BR "Campos sincronizados do Entra ID não podem ser editados no Deckard."; `CanToggleActive(PersonSource)`
- [ ] T039 [P] [US1] Criar `api/src/Deckard.Api/Contracts/PersonContracts.cs` com `PersonListItem`, `PersonDetail`, `CreatePersonRequest`, `UpdatePersonRequest` exatamente como CT "Pessoas"
- [ ] T040 [P] [US1] Criar `api/src/Deckard.Api/Validation/PersonValidators.cs`: `displayName` obrigatório, 1–200 caracteres após `Trim`; `email` opcional, formato de e-mail, até 254; `jobTitle`, `department` até 200; `phone` até 50; `notes` até 2000
- [ ] T041 [US1] Criar `api/src/Deckard.Infrastructure/Data/PersonStore.cs` (SQL em `const string`, parâmetros Dapper, via `Db`): `ListAsync` (todas as pessoas com `open_asset_count` = vínculos com `end_date IS NULL`, ordem por `display_name`), `GetAsync(id)`, `InsertManualAsync` (`source = 'manual'`, `account_enabled = null`), `UpdateAsync`, `SetActiveAsync`; `email` gravado com `Trim`; registrar em `DependencyInjection.cs`
- [ ] T042 [US1] Criar `api/src/Deckard.Api/Endpoints/PersonEndpoints.cs` com `MapPersonEndpoints(this IEndpointRouteBuilder)`: `GET /api/persons`, `GET /api/persons/{id}` (policy `Reader`), `POST /api/persons`, `PUT /api/persons/{id}`, `POST /api/persons/{id}/deactivate`, `POST /api/persons/{id}/reactivate` (policy `Admin`), com as assinaturas `Results<...>` da CT, `WithValidation<T>()` e `PersonEditRules`; mapear em `Program.cs`
- [ ] T043 [P] [US1] Criar `web/src/src/features/people/api.ts`: tipos TS espelhando CT "Pessoas"; `usePeople()`, `usePerson(id)`, `useCreatePerson()`, `useUpdatePerson()`, `useSetPersonActive()`; mutações invalidam `["persons"]` e `["persons", id]`
- [ ] T044 [US1] Criar `web/src/src/features/people/PeopleListPage.tsx`: TanStack Table com colunas Nome, E-mail, Cargo, Departamento, Origem, Situação (habilitada/desabilitada para Entra; ativa/desativada para manual), Ativos em uso; busca por nome e e-mail; filtros por origem e situação; botão "Novo terceirizado" dentro de `RequireAdmin`; linha leva a `/pessoas/:id`
- [ ] T045 [US1] Criar `web/src/src/features/people/PersonForm.tsx` (react-hook-form + zod com as mesmas regras do T040; mostra `errors` do `ValidationProblem` nos campos; para pessoa `entra` só "Observações" é editável e os demais aparecem somente leitura com a indicação "Sincronizado do Entra ID") e `web/src/src/features/people/PersonDetailPage.tsx` (dados da pessoa, editar e desativar/reativar dentro de `RequireAdmin`, toasts de sucesso/erro com `detail` do ProblemDetails); ligar ao router

**Checkpoint**: US1 funcional e testável sozinha.

---

## Phase 4: User Story 2 - Cadastrar ativos e registrar com quem estão (Priority: P1)

**Goal**: cadastro de ativos e todas as movimentações com histórico append-only.

**Independent Test**: cadastrar notebook, entregar, transferir, enviar para reparo, voltar a "em uso", devolver, marcar perdido, corrigir lançamento e registrar período anterior, conferindo estado e detentor a cada passo.

### Tests for User Story 2 ⚠️

- [ ] T046 [P] [US2] Testes de unidade em `api/tests/Deckard.UnitTests/Assets/AssetRulesTests.cs` cobrindo cada linha da tabela "Ciclo de vida do ativo" do DM, incluindo recusas: entregar ativo `Retired`/`Lost`/com vínculo; transferir para a mesma pessoa; `InUse` sem vínculo; `InStock` com vínculo; mudar para o mesmo estado; pessoa inativa
- [ ] T047 [P] [US2] Testes de unidade em `api/tests/Deckard.UnitTests/Assets/PeriodRulesTests.cs`: data efetiva futura (data de São Paulo) recusada; ausente = hoje; fechamento antes do início recusado; período anterior com `endDate >= hoje` ou `endDate < startDate` recusado; sobreposição semiaberta `[start, end)` (mesmo dia de fim/início não sobrepõe; período vazio nunca sobrepõe)
- [ ] T048 [P] [US2] Testes de integração em `api/tests/Deckard.IntegrationTests/Assets/AssetEndpointsTests.cs`: `POST` cria com `status = in_stock` e grava `asset_status_change` `null → in_stock`; etiqueta repetida com outra caixa/espaços → 409; número de série repetido → 409; dois ativos sem número de série → ok; `environment`/`cpuCores` em notebook → 400; `hostAssetId` em notebook → 400; hospedeiro que não é `physical_server` → 409; `PUT` não altera `type` nem `status`; Viewer em `POST` → 403
- [ ] T049 [P] [US2] Testes de integração em `api/tests/Deckard.IntegrationTests/Assets/AssetMovementTests.cs` (cenários US2 da spec): entrega → `in_use` com autor (`X-Test-User`); segunda entrega → 409; transferência fecha com `transfer` e abre na mesma data; devolução com `targetStatus` padrão e com `in_repair`; reparo mantém detentor e volta a `in_use`; `lost` fecha com `loss` e nova entrega → 409; terceirizado desativado → 409; pessoa Entra desabilitada → 200; correção sem nota → 400, com nota → vínculo `end_date = start_date`, `end_reason = correction` e ativo `in_stock`; período anterior sobreposto → 409 e válido → `end_reason = retroactive` sem mudar estado/detentor; data futura → 400; duas entregas simultâneas (`Task.WhenAll`) do mesmo ativo → exatamente uma 200 e uma 409; cada operação que muda estado gera uma linha em `asset_status_change`

### Implementation for User Story 2

- [ ] T050 [P] [US2] Criar `api/src/Deckard.Core/Assets/AssetRules.cs`: funções puras por operação (entregar, transferir, devolver, mudar estado, corrigir) recebendo estado atual, existência de vínculo aberto, pessoa atual/alvo e `isActive`, e retornando decisão (permitido + novo estado + motivo de fim + se fecha/abre/mantém vínculo) ou recusa com mensagem pt-BR, conforme a tabela do DM
- [ ] T051 [P] [US2] Criar `api/src/Deckard.Core/Assets/PeriodRules.cs`: resolução da data efetiva (`null` → `BusinessCalendar.Today`), validação "não futura", "fechamento ≥ início", validação de período anterior (`endDate < hoje`, `endDate >= startDate`) e `Overlaps(start1, end1?, start2, end2?)` semiaberto
- [ ] T052 [P] [US2] Criar `api/src/Deckard.Api/Contracts/AssetContracts.cs` com `AssetListItem`, `AssetDetail`, `CreateAssetRequest`, `UpdateAssetRequest`, `AssignRequest`, `TransferRequest`, `ReturnRequest`, `ChangeStatusRequest`, `CorrectionRequest`, `PastAssignmentRequest` como CT "Ativos"; enums serializados como string snake_case (`JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)` configurado em `Program.cs`)
- [ ] T053 [P] [US2] Criar `api/src/Deckard.Api/Validation/AssetValidators.cs`: `assetTag` obrigatório, 1–50 após `Trim`; `serialNumber`, `manufacturer`, `model` até 100; `notes` até 2000; `cpuCores > 0`; `warrantyEnd >= purchaseDate` quando ambos; `environment`/`cpuCores` só para `physical_server`/`virtual_server`; `hostAssetId` só para `virtual_server`; `effectiveDate` não futura (via `BusinessCalendar`); `CorrectionRequest.note` obrigatório; `PastAssignmentRequest` com `startDate`, `endDate` obrigatórios e `endDate >= startDate`; `ReturnRequest.targetStatus` ∈ {`in_stock`, `in_repair`, `retired`, `lost`}
- [ ] T054 [US2] Criar `api/src/Deckard.Infrastructure/Data/AssetStore.cs`: `ListAsync` (com detentor atual via vínculo aberto), `GetAsync(id)` (com `host` e `hostedVms`), `InsertAsync` (insere `asset` com `status = 'in_stock'` e `asset_status_change` `null → in_stock` na mesma transação; valida que `hostAssetId` aponta para `physical_server`), `UpdateAsync` (sem `type`/`status`; mesma validação de hospedeiro); registrar em DI
- [ ] T055 [US2] Criar `api/src/Deckard.Infrastructure/Data/AssetMovements.cs`: uma operação por movimentação (`AssignAsync`, `TransferAsync`, `ReturnAsync`, `ChangeStatusAsync`, `CorrectAsync`, `AddPastAssignmentAsync`), cada uma em `Db.InTransactionAsync` começando por `SELECT ... FROM asset WHERE id = @id FOR UPDATE` (R4); carrega vínculo aberto e pessoa alvo, aplica `AssetRules`/`PeriodRules`, verifica sobreposição em SQL com `daterange(start_date, end_date, '[)') && daterange(@start, @end, '[)')` contra todos os vínculos do ativo; atualiza `asset.status`/`updated_at`, fecha vínculo preenchendo `end_date`, `end_reason`, `closed_by`, `closed_at` (único `UPDATE` permitido em `asset_assignment`), insere vínculo novo e linha em `asset_status_change` quando o estado muda; correção grava `end_date = start_date` e a nota; retorna resultado discriminado (sucesso, não encontrado, conflito com mensagem)
- [ ] T056 [US2] Criar `api/src/Deckard.Api/Endpoints/AssetEndpoints.cs` com `MapAssetEndpoints`: `GET /api/assets`, `GET /api/assets/{id}` (Reader); `POST /api/assets`, `PUT /api/assets/{id}`, `POST /api/assets/{id}/assign|transfer|return|status|correction|past-assignments` (Admin), assinaturas `Results<...>` da CT, autor de `CurrentUser.Username`; mapear em `Program.cs`
- [ ] T057 [P] [US2] Criar `web/src/src/features/assets/api.ts`: tipos TS da CT "Ativos" e hooks `useAssets`, `useAsset`, `useCreateAsset`, `useUpdateAsset` e um hook por movimentação; mutações invalidam `["assets"]`, `["assets", id]`, `["assets", id, "timeline"]` e `["persons"]`
- [ ] T058 [US2] Criar `web/src/src/features/assets/AssetListPage.tsx`: TanStack Table com Etiqueta, Tipo, Estado, Fabricante/Modelo, Nº de série, Detentor atual; busca por etiqueta, número de série, modelo e detentor; filtros por tipo e estado; "Novo ativo" dentro de `RequireAdmin`
- [ ] T059 [US2] Criar `web/src/src/features/assets/AssetForm.tsx`: react-hook-form + zod com as regras do T053; campos Ambiente e Cores só para servidores; campo Hospedeiro (select de servidores físicos) só para servidor virtual; tipo não editável na edição
- [ ] T060 [US2] Criar `web/src/src/features/assets/MovementDialogs.tsx`: diálogos Entregar, Transferir (pessoa + data), Devolver (estado de destino, padrão "Em reserva", + data), Alterar estado (só os estados permitidos pelo estado atual conforme DM), Corrigir lançamento (nota obrigatória, aviso de que o ativo volta para "Em reserva"), Registrar período anterior (pessoa, início, fim); data padrão hoje; erros 409 mostram `detail` do ProblemDetails
- [ ] T061 [US2] Criar `web/src/src/features/assets/AssetDetailPage.tsx`: dados do ativo, detentor atual, VMs hospedadas, botões de movimentação (via `RequireAdmin`) habilitados conforme estado e vínculo; ligar ao router
- [ ] T062 [P] [US2] Teste em `web/src/src/features/assets/AssetForm.test.tsx`: campos de servidor aparecem só para servidor físico/virtual; hospedeiro só para servidor virtual

**Checkpoint**: US1 + US2 formam o MVP: sabe-se com quem está cada máquina.

---

## Phase 5: User Story 3 - Linha do tempo do ativo (Priority: P2)

**Goal**: linha do tempo única de vínculos e mudanças de estado.

**Independent Test**: ativo com entrega, transferência, reparo, correção, período anterior e devolução; conferir todos os eventos na ordem.

- [ ] T063 [P] [US3] Testes de integração em `api/tests/Deckard.IntegrationTests/Assets/AssetTimelineTests.cs`: `GET /api/assets/{id}/timeline` devolve todos os vínculos (inclusive `correction` e `retroactive`) com `createdBy`/`closedBy` e todas as mudanças de estado; 404 para ativo inexistente; Viewer → 200
- [ ] T064 [P] [US3] Criar `web/src/src/features/assets/timeline.ts` com `buildTimeline(response)`: transforma vínculos em eventos de início e de fim e intercala com mudanças de estado, ordenando por data efetiva e, no empate, por momento de registro (R11); e teste `web/src/src/features/assets/timeline.test.ts` cobrindo empate no mesmo dia e correção
- [ ] T065 [US3] Adicionar `AssetTimelineResponse` a `api/src/Deckard.Api/Contracts/AssetContracts.cs` e `GetTimelineAsync(id)` a `api/src/Deckard.Infrastructure/Data/AssetStore.cs` (duas queries: vínculos com `display_name` da pessoa e mudanças de estado do ativo)
- [ ] T066 [US3] Adicionar `GET /api/assets/{id}/timeline` (Reader, `Results<Ok<AssetTimelineResponse>, NotFound<ProblemDetails>>`) em `api/src/Deckard.Api/Endpoints/AssetEndpoints.cs`
- [ ] T067 [US3] Criar `web/src/src/features/assets/Timeline.tsx` (lista vertical com data, descrição pt-BR do evento, autor e momento do registro; correções e registros retroativos com `Badge` distinto) e incluir em `AssetDetailPage.tsx`

**Checkpoint**: US3 funcional.

---

## Phase 6: User Story 4 - O que a pessoa tem e quem usou antes (Priority: P2)

**Goal**: na tela da pessoa, ativos atuais com detentores anteriores e ativos que ela já teve.

**Independent Test**: notebook que passou por A e depois B; tela de B mostra A como detentor anterior com período.

- [ ] T068 [P] [US4] Testes de integração em `api/tests/Deckard.IntegrationTests/People/PersonAssetsTests.cs`: `current` traz ativos com vínculo aberto e `previousHolders` do mais recente para o mais antigo, incluindo `retroactive` e excluindo `correction`; `past` traz vínculos fechados da pessoa exceto `correction`; 404 para pessoa inexistente
- [ ] T069 [US4] Adicionar `PersonAssetsResponse` a `api/src/Deckard.Api/Contracts/PersonContracts.cs` e `GetAssetsAsync(personId)` a `api/src/Deckard.Infrastructure/Data/PersonStore.cs` (DM "Consultas derivadas")
- [ ] T070 [US4] Adicionar `GET /api/persons/{id}/assets` (Reader, `Results<Ok<PersonAssetsResponse>, NotFound<ProblemDetails>>`) em `api/src/Deckard.Api/Endpoints/PersonEndpoints.cs` e `usePersonAssets(id)` em `web/src/src/features/people/api.ts`
- [ ] T071 [US4] Em `web/src/src/features/people/PersonDetailPage.tsx`, seções "Ativos em uso" (cada ativo com link, início do vínculo e lista "Usado antes por" com nome e período) e "Ativos anteriores" (ativo, período, motivo do fim)

**Checkpoint**: a pergunta original ("de quem era a máquina?") é respondida.

---

## Phase 7: User Story 5 - Sincronizar pessoas com o Entra ID (Priority: P3)

**Goal**: sincronização manual idempotente, sem tocar vínculos.

**Independent Test**: com o leitor do Entra substituído, sincronizar contas novas, alteradas, sem licença, desabilitadas e removidas; repetir e obter zero alterações.

### Tests for User Story 5 ⚠️

- [ ] T072 [P] [US5] Testes de unidade em `api/tests/Deckard.UnitTests/Sync/EntraSyncPlannerTests.cs` (R5): conta com licença sem pessoa → criar; conta sem licença sem pessoa → ignorar; pessoa existente que perdeu licenças → continua sendo atualizada; campos iguais → nenhuma atualização; `accountEnabled = false` → atualizar para desabilitada; `entra_object_id` ausente do resultado → desabilitar; reabilitada → habilitar; correspondência por e-mail normalizado (`lower(trim(mail ?? upn))`) converte pessoa `manual` para `entra`; contagens criadas/atualizadas/desabilitadas
- [ ] T073 [P] [US5] Testes de integração em `api/tests/Deckard.IntegrationTests/Sync/EntraSyncTests.cs` com `IEntraDirectoryReader` substituto: primeira execução cria e grava `sync_run` `succeeded`; segunda execução idêntica → contagens zeradas e nenhum `updated_at` alterado (SC-006); pessoa desabilitada mantém vínculos; leitor lançando exceção → 503, `sync_run` `failed` com `error_message`, nenhuma pessoa alterada; duas execuções simultâneas → uma 409; Viewer → 403; `GET /api/sync/entra/last` devolve a última execução ou `run: null`

### Implementation for User Story 5

- [ ] T074 [P] [US5] Criar `api/src/Deckard.Core/Sync/EntraUser.cs` (record: `ObjectId`, `DisplayName`, `Mail`, `UserPrincipalName`, `JobTitle`, `Department`, `AccountEnabled`, `HasLicense`) e `api/src/Deckard.Core/Sync/EntraSyncPlanner.cs` (função pura: pessoas existentes + usuários do Entra → listas de criações, atualizações e desabilitações com contagens, conforme T072)
- [ ] T075 [P] [US5] Criar `api/src/Deckard.Infrastructure/Graph/IEntraDirectoryReader.cs` (`Task<IReadOnlyList<EntraUser>> ListMemberUsersAsync(CancellationToken)`) e `GraphEntraDirectoryReader.cs` (R5/R6): `ClientSecretCredential` com `EntraOptions`; `HttpClient` de `GraphClientFactory.Create` com `RetryHandlerOption { MaxRetry = 3, Delay = 2 }` e `Timeout = 60s`; `GET /users` com `$filter=userType eq 'Member'` e `$select=id,displayName,mail,userPrincipalName,jobTitle,department,accountEnabled,assignedLicenses`, paginado com `PageIterator`; `HasLicense = assignedLicenses.Count > 0`; nenhum retry adicional; registrar em DI
- [ ] T076 [P] [US5] Criar `api/src/Deckard.Infrastructure/Data/SyncRunStore.cs` (`InsertAsync`, `GetLastAsync`) e acrescentar a `api/src/Deckard.Infrastructure/Data/PersonStore.cs` `ListForSyncAsync` e `ApplySyncPlanAsync(plan, conn, tx)` (inserções e `UPDATE`s só dos campos espelhados `display_name`, `email`, `job_title`, `department`, `account_enabled`, mais `source`/`entra_object_id` na conversão de manual; nunca toca `asset_assignment`)
- [ ] T077 [US5] Criar `api/src/Deckard.Infrastructure/Graph/EntraSyncService.cs`: lê o Entra (fora da transação), depois em `Db.InTransactionAsync` obtém `pg_try_advisory_xact_lock` (sem lock → resultado "em andamento"), carrega pessoas, executa `EntraSyncPlanner` e aplica; grava `sync_run` (sucesso ou falha) fora da transação de dados; em falha após retries loga Error e devolve resultado de falha com o id da execução; `triggeredBy` = usuário atual
- [ ] T078 [US5] Criar `api/src/Deckard.Api/Contracts/SyncContracts.cs` (`SyncRunResponse`, `LastSyncResponse`) e `api/src/Deckard.Api/Endpoints/SyncEndpoints.cs`: `POST /api/sync/entra` (Admin, `Results<Ok<SyncRunResponse>, Conflict<ProblemDetails>, ProblemHttpResult>`, 503 via `TypedResults.Problem` com `extensions.syncRunId`) e `GET /api/sync/entra/last` (Reader); mapear em `Program.cs`; ajustar `DeckardApiFactory` para substituir `IEntraDirectoryReader`
- [ ] T079 [US5] Criar `web/src/src/features/people/SyncButton.tsx`: botão "Sincronizar com o Entra ID" (dentro de `RequireAdmin`) com estado de carregamento, toast com resumo ("X criadas, Y atualizadas, Z desabilitadas") ou erro, e texto "Última sincronização: <data/hora> — <resultado>" via `GET /api/sync/entra/last`; incluir em `PeopleListPage.tsx` e invalidar `["persons"]` após sucesso

**Checkpoint**: todas as histórias funcionais.

---

## Phase 8: Polish & Cross-Cutting Concerns

- [ ] T080 [P] Criar `deploy/backup.sh` (R13): `pg_dump -Fc` do banco `deckard` para `/var/backups/deckard/deckard-YYYYMMDD-HHMM.dump`, remove arquivos com mais de 30 dias (`find -mtime +30 -delete`), sai com erro se o dump falhar; comentários em inglês
- [ ] T081 [P] Criar `deploy/README.md` (pt-BR): instalação do PostgreSQL 17 nativo, usuário `deckard` sem superusuário dono do banco, `pg_hba.conf` restrito a localhost e à sub-rede da bridge Docker, `.env` com `chmod 600`, subida com `docker compose -f compose.yaml up -d`, cron diário do `backup.sh` e procedimento obrigatório de teste de restauração com `pg_restore` num banco descartável antes da produção
- [ ] T082 [P] Atualizar `README.md` (pt-BR): configuração com user-secrets (`Deckard:*`), variáveis `VITE_*`, registro do aplicativo no Entra (app roles `Admin`/`Viewer`, escopo `access_as_user`, permissões `User.Read.All` e `Organization.Read.All`), referência a `specs/001-pessoas-ativos/quickstart.md`
- [ ] T083 Rodar `dotnet build api/Deckard.slnx`, `dotnet test api/Deckard.slnx`, e em `web/src` `npm run lint`, `npx tsc --noEmit`, `npx vitest run`, `npm run build`; corrigir falhas
- [ ] T084 Validar a imagem: `docker build -t deckard .` e `docker compose -f compose.yaml config` com `.env` de exemplo preenchido; confirmar que nenhum serviço publica porta
- [ ] T085 Executar a validação manual de `specs/001-pessoas-ativos/quickstart.md` (passos 1–17) e registrar o resultado

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: sem dependências.
- **Foundational (Phase 2)**: depende do Setup; bloqueia todas as histórias. T013 → T014 → T019 → T020/T021; T015–T018 antes de T026; T022–T025 antes de T026; T030 → T034.
- **US1 (Phase 3)** e **US2 (Phase 4)**: dependem só da Phase 2. US2 usa pessoas, mas os testes as inserem direto no banco; a tela de entrega usa `usePeople` (T043) — fazer US1 antes de US2 na prática.
- **US3 (Phase 5)**: depende de US2 (movimentações geram os eventos).
- **US4 (Phase 6)**: depende de US2 (vínculos) e da tela de pessoa da US1.
- **US5 (Phase 7)**: depende só da Phase 2 e de `PersonStore` (T041).
- **Polish (Phase 8)**: depois das histórias desejadas.

### Within Each User Story

- Testes primeiro, falhando; regras puras de Core → contratos/validadores → stores → endpoints → telas.

### Parallel Opportunities

- Setup: T002–T009 em paralelo após T001.
- Foundational: T011, T012, T015, T022, T024, T025, T031, T032 em paralelo.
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
6. Polish → produção.

---

## Notes

- Uma task por vez, na ordem (CLAUDE.md). Ambiguidade ou conflito com a constitution ⇒ parar e perguntar.
- SQL sempre em `const string` com parâmetros; nunca interpolar valores.
- Após a primeira execução do Migrator, `0001_initial_schema.sql` não pode mais ser editado: mudanças viram `0002_*.sql`.
- Commit após cada task ou grupo lógico.
