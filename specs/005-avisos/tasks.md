---

description: "Task list for 005-avisos"
---

# Tasks: Avisos de risco

**Input**: Design documents from `specs/005-avisos/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/http-api.md, quickstart.md

**Tests**: incluídos. O aceite da feature é "testes automatizados verdes e validação manual em dev"
(plan), a constitution (XII) exige testes contra SQL Server real para regras que dependem do banco
(índice único filtrado, reconciliação) e a spec pede validação com relógio simulado. Regras puras de
`Deckard.Core` têm testes de unidade. Em cada história, os testes vêm antes da implementação e devem
falhar primeiro.

**Escopo de ambiente**: só desenvolvimento. Nenhuma tarefa mexe em `Dockerfile`, `compose.prod.yaml`,
`deploy/` ou banco de produção; isso é da 006.

**Organization**: tarefas agrupadas por história de usuário (spec.md), para que cada uma seja
implementável e testável de forma independente.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: pode rodar em paralelo (arquivos diferentes, sem dependência de tarefa incompleta)
- **[Story]**: história de usuário (US1–US4)

## Path Conventions

- Backend: `api/src/Deckard.*/`, testes em `api/tests/Deckard.*Tests/`
- Frontend: raiz npm em `web/src/`, código em `web/src/src/`
- Referências: DM = data-model.md, CT = contracts/http-api.md, R# = research.md, FR-### = spec.md

---

## Phase 1: Setup

**Purpose**: confirmar a linha de base e trazer a única dependência nova.

- [X] T001 Verificar a linha de base: `docker compose up -d db` fica `healthy`, `dotnet test api/Deckard.slnx` passa e `cd web/src && npm run lint && npx tsc --noEmit -p tsconfig.app.json && npx vitest run` passa, sem nenhuma alteração de código
- [X] T002 Acrescentar `Microsoft.Extensions.TimeProvider.Testing` (linha 10.x, a mesma dos `Microsoft.Extensions.*` já usados) **somente** em `api/tests/Deckard.UnitTests/Deckard.UnitTests.csproj` (R2); `dotnet build api/Deckard.slnx` verde

---

## Phase 2: Foundational (pré-requisitos bloqueantes)

**Purpose**: schema aditivo, enums, chave e reconciliação puras, armazenamento e laço de avaliação,
infraestrutura de teste. Sem nenhuma regra de risco ainda (elas entram nas histórias).

**⚠️ CRITICAL**: nenhuma história começa antes do fim desta fase.

### Schema e enums

- [X] T003 [P] Criar os enums em `api/src/Deckard.Core/Alerts/`, um arquivo por enum, valores PascalCase que o `EnumText` converte para snake_case (DM "Enums novos"): `AlertRule.cs` (`LicenseEnd`, `LicenseBilling`, `SeatsUnassigned`, `OverAllocated`, `HolderInactive`, `DevTestInProduction`, `DisabledAccountWithItems`, `OffboardedWithItems`, `SyncFailed`), `AlertSeverity.cs` (`Info`, `Warning`, `Critical`), `AlertCloseReason.cs` (`Resolved`, `BandChanged`)
- [X] T004 Escrever `api/src/Deckard.Migrator/Scripts/0004_alerts.sql` em T-SQL compatível com SQL Server 2017, schema `dbo`, sem `GO`, **só aditivo** (R10; não editar `0001`–`0003`, não alterar nenhuma estrutura existente):
  - Tabela `alert` (DM "Tabela alert"): `id bigint IDENTITY(1,1)` (`pk_alert`); `rule nvarchar(50) NOT NULL` com `ck_alert_rule` (`rule IN ('license_end','license_billing','seats_unassigned','over_allocated','holder_inactive','dev_test_in_production','disabled_account_with_items','offboarded_with_items','sync_failed')`); `severity nvarchar(20) NOT NULL` com `ck_alert_severity` (`'info','warning','critical'`); `dedup_key nvarchar(200) NOT NULL`; `band int NULL` com `ck_alert_band` (`band IN (60, 30, 7)`); `target_date date NULL`; `license_id bigint NULL` (`fk_alert_license` → `license(id)`); `person_id bigint NULL` (`fk_alert_person` → `person(id)`); `asset_id bigint NULL` (`fk_alert_asset` → `asset(id)`); `payload nvarchar(max) NOT NULL` com `ck_alert_payload` (`ISJSON(payload) = 1`); `opened_at datetimeoffset(3) NOT NULL`; `last_seen_at datetimeoffset(3) NOT NULL`; `closed_at datetimeoffset(3) NULL`; `close_reason nvarchar(30) NULL` com `ck_alert_close_reason` (`'resolved','band_changed'`).
  - Constraints de linha, textuais do DM: `ck_alert_closed` (`(closed_at IS NULL AND close_reason IS NULL) OR (closed_at IS NOT NULL AND close_reason IS NOT NULL)`); `ck_alert_renewal` (`(rule IN ('license_end', 'license_billing') AND band IS NOT NULL AND target_date IS NOT NULL AND license_id IS NOT NULL) OR (rule NOT IN ('license_end', 'license_billing') AND band IS NULL AND target_date IS NULL)`); `ck_alert_band_changed` (`close_reason <> 'band_changed' OR rule IN ('license_end', 'license_billing')`); `ck_alert_seen` (`last_seen_at >= opened_at AND (closed_at IS NULL OR closed_at >= opened_at)`).
  - Índices: `ux_alert_open_key` UNIQUE em `(dedup_key) WHERE closed_at IS NULL`; `ix_alert_rule_open` em `(rule) INCLUDE (dedup_key) WHERE closed_at IS NULL`; `ix_alert_license (license_id)`; `ix_alert_person (person_id)`; `ix_alert_asset (asset_id)`; `ix_alert_closed_at (closed_at)`.
  - Tabela `alert_read` (DM "Tabela alert_read"): `alert_id bigint NOT NULL` (`fk_alert_read_alert` → `alert(id)`); `username nvarchar(320) NOT NULL`; `read_at datetimeoffset(3) NOT NULL`; PK `pk_alert_read (alert_id, username)`.
- [X] T005 Atualizar a limpeza entre testes em `api/tests/Deckard.IntegrationTests/Infrastructure/SqlServerFixture.cs`: `DELETE FROM alert_read; DELETE FROM alert;` como **primeiras** instruções, antes de `DELETE FROM offboarding_task;`
- [X] T006 [P] Em `api/tests/Deckard.IntegrationTests/Infrastructure/DeckardApiFactory.cs`, acrescentar `builder.UseSetting("Deckard:Routine:SchedulerEnabled", "false");` junto das demais `UseSetting`, para o agendador não rodar nos testes de integração (R1)
- [X] T007 [P] Acrescentar em `api/tests/Deckard.IntegrationTests/Infrastructure/TestData.cs` (SQL direto, mesmo estilo e `Now` fixo dos métodos existentes, devolvendo o `id`): `AlertAsync(string rule, string severity, string dedupKey, string payloadJson = "{}", long? licenseId = null, long? personId = null, long? assetId = null, int? band = null, DateOnly? targetDate = null, DateTimeOffset? openedAt = null, DateTimeOffset? closedAt = null, string? closeReason = null)` e `SyncRunAsync(string status, DateTimeOffset startedAt, string triggeredBy = "admin@spin", string? error = null)` (insere em `sync_run` com contagens zero e `finished_at = started_at`)
- [X] T008 [P] Estender `api/tests/Deckard.IntegrationTests/Data/TypeMappingTests.cs`: ida e volta via `EnumText.Of`/`Parse` de cada valor de `AlertRule`, `AlertSeverity` e `AlertCloseReason`, gravando em `alert` e conferindo o texto snake_case no banco (ex.: `dev_test_in_production`, `band_changed`, `critical`)
- [X] T009 [P] Testes de schema em `api/tests/Deckard.IntegrationTests/Alerts/AlertSchemaTests.cs`, com SQL direto (`TestData.AlertAsync`):
  - dois avisos abertos com a mesma `dedup_key` → violação de `ux_alert_open_key`; o primeiro encerrado + um novo aberto com a mesma chave → aceito;
  - `license_end` sem `band` ou sem `target_date` → `ck_alert_renewal`; `over_allocated` com `band` → `ck_alert_renewal`;
  - `closed_at` sem `close_reason` → `ck_alert_closed`; `band_changed` em `over_allocated` → `ck_alert_band_changed`;
  - `payload = 'não é json'` → `ck_alert_payload`; `band = 15` → `ck_alert_band`;
  - mesma linha em `alert_read` duas vezes → `pk_alert_read`.

### Núcleo puro (R4, R5)

- [X] T010 [P] Testes de unidade em `api/tests/Deckard.UnitTests/Alerts/AlertKeyTests.cs` e `RenewalBandTests.cs` para T012:
  - `AlertKey.For(LicenseEnd, AlertEntity.License(42), band: 30, targetDate: 2027-01-31)` = `"license_end:license/42:30@2027-01-31"`; `AlertKey.For(OverAllocated, AlertEntity.License(9))` = `"over_allocated:license/9:-"`; `AlertEntity.System` → `"sync_failed:system:-"`; `AlertEntity.LicenseGrant(77)` → `license_grant/77`; `AlertEntity.Person(5)` → `person/5`;
  - `RenewalBand.For(daysLeft)`: 61 → nenhuma; 60 → 60; 31 → 60; 30 → 30; 8 → 30; 7 → 7; 0 → 7; −3 → 7 (R6);
  - `RenewalBand.Severity`: 60 → `Info`, 30 → `Warning`, 7 → `Critical`.
- [X] T011 [P] Testes de unidade em `api/tests/Deckard.UnitTests/Alerts/AlertReconciliationTests.cs` para T013:
  - detectado sem aberto → `Insert`; detectado com aberto da mesma chave → `Refresh` (id do existente, payload novo); aberto sem detecção → `Close` com `Resolved`;
  - aberto `license_end:license/1:60@2027-01-31` e detectado `license_end:license/1:30@2027-01-31` → `Close(BandChanged)` + `Insert`;
  - aberto `license_end:license/1:30@2027-01-31` e detectado `license_end:license/1:30@2027-02-15` (data mudou) → `Close(Resolved)` + `Insert`;
  - nada aberto e nada detectado → plano vazio; dois detectados com a mesma chave → exceção (erro de programação da regra).
- [X] T012 [P] Implementar em `api/src/Deckard.Core/Alerts/`: `AlertEntity.cs` (record `Type`/`Id`, fábricas `License`, `LicenseGrant`, `Person`, `System`, `ToString()` no formato `tipo/id` ou `system`), `AlertKey.cs` (`For(rule, entity, band?, targetDate?)` no formato de R4, regra em snake_case via um mapa próprio do Core, sem depender de `EnumText`), `RenewalBand.cs` (`For(int daysLeft) → int?`, `Severity(int band)`) e `DetectedAlert.cs` (record: `Rule`, `Severity`, `Entity`, `Key`, `Band?`, `TargetDate?`, `LicenseId?`, `PersonId?`, `AssetId?`, `object Payload`)
- [X] T013 Implementar `api/src/Deckard.Core/Alerts/AlertReconciliation.cs`: `Plan(IReadOnlyList<OpenAlert> open, IReadOnlyList<DetectedAlert> detected) → ReconciliationPlan` com `Inserts`, `Refreshes (AlertId, DetectedAlert)` e `Closes (AlertId, AlertCloseReason)`, pelas regras de R5 (o `OpenAlert` traz `Id`, `Key`, `Rule`, `Entity`, `Band?`, `TargetDate?`); depende de T012
- [X] T014 [P] Testes de unidade em `api/tests/Deckard.UnitTests/Alerts/RoutineScheduleTests.cs` para T015, com fuso `America/Sao_Paulo`: agora 2026-03-15 02:59 BRT e `DailyAt = 03:00` → próxima 2026-03-15 03:00 BRT (06:00Z); agora 03:00:00 em ponto → dia seguinte; agora 10:00 → dia seguinte 03:00; agora 23:59 de 31/12 → 01/01 03:00; `DailyAt = 22:30` respeitado
- [X] T015 [P] Implementar `api/src/Deckard.Core/Alerts/RoutineSchedule.cs`: `NextOccurrence(DateTimeOffset nowUtc, TimeOnly dailyAt, TimeZoneInfo zone) → DateTimeOffset` (UTC), estritamente posterior a `nowUtc`; horário inexistente no fuso (mudança de horário) avança uma hora

### Armazenamento e laço de avaliação

- [X] T016 Implementar `api/src/Deckard.Infrastructure/Notifications/AlertStore.cs` (singleton), SQL em `const string`, sem interpolação:
  - `ReconcileAsync(AlertRule rule, IReadOnlyList<DetectedAlert> detected, DateTimeOffset now, CancellationToken)`: uma transação via `Db.InTransactionAsync` que (1) obtém `sp_getapplock @Resource = N'deckard:alerts', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000` (falha → exceção); (2) lê os abertos da regra (`WHERE rule = @Rule AND closed_at IS NULL`); (3) aplica `AlertReconciliation.Plan`: `INSERT` com `opened_at = last_seen_at = @Now`; no refresh, `UPDATE payload, license_id, person_id, asset_id, last_seen_at` (as referências podem mudar sem mudar a chave, research R5); `UPDATE closed_at = @Now, close_reason`; payload serializado com `System.Text.Json` (camelCase, enums snake_case); devolve contagens (inseridos, atualizados, encerrados);
  - registrar em `api/src/Deckard.Infrastructure/DependencyInjection.cs`.
- [X] T017 Implementar `api/src/Deckard.Infrastructure/Notifications/AlertRuleDefinition.cs` e `AlertEvaluator.cs` (singleton):
  - `AlertRuleDefinition(AlertRule Rule, Func<Db, DateOnly, CancellationToken, Task<IReadOnlyList<DetectedAlert>>> DetectAsync)`: leitura do recorte + função pura da regra;
  - `AlertEvaluator(AlertStore store, Db db, BusinessCalendar calendar, TimeProvider time, IEnumerable<AlertRuleDefinition> rules, ILogger<AlertEvaluator>)`; `EvaluateAsync(CancellationToken)` percorre as regras **em ordem**, cada uma em `try`: detecta e reconcilia; exceção (que não seja cancelamento) → `LogError(exception, "Alert rule {Rule} failed", rule)` e segue para a próxima, sem tocar nos avisos dela (FR-003, nota 1 do plan); log `Information` por regra com as contagens; devolve `EvaluationResult` (regras ok e regras com falha), usado só por testes e log;
  - um overload `EvaluateAsync(IEnumerable<AlertRuleDefinition> rules, CancellationToken)` para os testes injetarem uma regra que falha;
  - registrar em `DependencyInjection.cs`; nesta fase a lista de regras é vazia (cada história registra as suas com `services.AddSingleton(new AlertRuleDefinition(...))` num método `AlertRules.Register(IServiceCollection)` em `api/src/Deckard.Infrastructure/Notifications/AlertRules.cs`, criado aqui e chamado por `AddInfrastructure`);
  - criar também `api/src/Deckard.Infrastructure/Notifications/AlertSnapshots.cs` (classe estática vazia), onde cada história acrescenta as leituras das suas regras.
- [X] T018 Teste de integração em `api/tests/Deckard.IntegrationTests/Alerts/AlertEvaluatorTests.cs`, chamando `Api.Services.GetRequiredService<AlertEvaluator>()` com regras de teste (definições que devolvem listas fixas de `DetectedAlert`):
  - primeira avaliação cria; segunda com a mesma detecção não cria nem encerra e atualiza `last_seen_at`/`payload` (SC-003 na forma de 10 avaliações seguidas → 1 linha);
  - detecção some → aviso encerrado com `resolved`; volta → **nova** linha (FR-021);
  - leitura em `alert_read` preservada após o refresh (FR-019);
  - mesma chave detectada com `person_id` diferente (titular A → titular B) → o aviso aberto passa a ter `person_id` = B, sem linha nova (research R5);
  - regra A lança exceção, regra B detecta: B reconcilia; os abertos de A (pré-criados com `TestData.AlertAsync`) continuam abertos e intactos (FR-003);
  - duas avaliações concorrentes (`Task.WhenAll`) com a mesma detecção → um só aviso aberto.

**Checkpoint**: schema aplicado, reconciliação provada no banco. As histórias podem começar.

---

## Phase 3: User Story 1 - Ver os riscos sem procurar (Priority: P1) 🎯 MVP

**Goal**: o Admin vê o contador de não lidos em todas as telas, a lista de avisos (abertos e
histórico), os avisos de cada licença, pessoa e ativo, e marca como lido um ou todos. O Viewer não vê
nada disso.

**Independent Test**: com avisos semeados direto no banco (`TestData.AlertAsync`), conferir contador,
lista, filtros, histórico, leitura individual e em massa, leitura por usuário e 403 para Viewer; na
SPA, contador e página com dados simulados.

### Tests for User Story 1 ⚠️

- [X] T019 [P] [US1] Testes de integração em `api/tests/Deckard.IntegrationTests/Alerts/AlertEndpointsTests.cs` (CT "Avisos"):
  - `GET /api/alerts` sem filtro → só abertos, ordem `critical`, `warning`, `info` e depois `openedAt` decrescente; cada item com `read` do usuário;
  - filtros `severity`, `rule`, `read=false`, `licenseId`, `personId`, `assetId`; `status=closed` → encerrados por `closedAt` decrescente com `closeReason`; `read` com `status=closed` → 400; `severity=xyz` → 400;
  - `GET /api/alerts/unread-count` → abertos sem leitura do usuário;
  - `POST /api/alerts/{id}/read` → 204 e contador −1; de novo → 204 sem duplicar; aviso inexistente → 404; aviso encerrado → 409;
  - `POST /api/alerts/read-all` → `marked` = não lidos; contador 0; nenhum aviso encerrado; de novo → `marked = 0`;
  - dois Admins (`Api.CreateClient("outro@spin", "Admin")`): leitura de um não muda o contador do outro (FR-022);
  - `ViewerClient` → 403 em todas as rotas de avisos (FR-022).

### Implementation for User Story 1

- [X] T020 [P] [US1] Criar `api/src/Deckard.Api/Contracts/AlertContracts.cs` (CT): `AlertItem` (`Id`, `Rule`, `Severity`, `Band?`, `TargetDate?`, `LicenseId?`, `PersonId?`, `AssetId?`, `Payload` como `JsonElement`, `OpenedAt`, `LastSeenAt`, `ClosedAt?`, `CloseReason?`, `Read`), `UnreadCount(int Count)`, `ReadAllResult(int Marked)`, `AlertQuery` (`Status?`, `Severity?`, `Rule?`, `Read?`, `LicenseId?`, `PersonId?`, `AssetId?`, ligado por `[AsParameters]`)
- [X] T021 [P] [US1] Criar `api/src/Deckard.Api/Validation/AlertValidators.cs`: `AlertQuery` com `status` em `open|closed`, `severity` e `rule` nos valores snake_case dos enums, `read` só quando `status` é `open` (ou omitido); mensagens pt-BR
- [X] T022 [US1] Acrescentar a `AlertStore.cs` as leituras e escritas da US1 (R8), SQL em `const string`: `ListAsync(AlertFilter, string username)` (abertos ordenados por gravidade via `CASE` e `opened_at DESC`; encerrados por `closed_at DESC` com `TOP (200)`; `read` = `EXISTS` em `alert_read` do usuário), `CountUnreadAsync(username)`, `MarkReadAsync(id, username, now)` → `NotFound` | `Closed` | `Ok` (insere só se não existe; trata `pk_alert_read` como já lido), `MarkAllReadAsync(username, now)` → quantidade (`INSERT ... SELECT` dos abertos sem leitura)
- [X] T023 [US1] Criar `api/src/Deckard.Api/Endpoints/AlertEndpoints.cs` com o grupo `/api/alerts` sob `Policies.Admin`, `Results<...>`/`TypedResults` conforme CT (404 "Aviso não encontrado.", 409 "Só avisos abertos podem ser marcados como lidos."), usuário de `CurrentUser.Username`; registrar `app.MapAlertEndpoints()` em `api/src/Deckard.Api/Program.cs`
- [X] T024 [P] [US1] Em `web/src/src/lib/format.ts`: tipos `AlertRule`, `AlertSeverity`, `AlertCloseReason` e rótulos pt-BR `alertRuleLabels` ("Renovação de validade", "Renovação de cobrança", "Seats sem dono", "Licença acima da quantidade", "Titular inativo", "Dev/teste em produção", "Conta desabilitada com itens", "Pessoa desligada com itens", "Falha na sincronização"), `alertSeverityLabels` ("Informativo", "Atenção", "Crítico"), `alertCloseReasonLabels` ("Condição resolvida", "Mudança de faixa")
- [X] T025 [P] [US1] Criar `web/src/src/features/alerts/api.ts`: tipos `AlertItem` e payloads por regra (DM "Payload por regra", união discriminada por `rule`, sem `any`), `alertKeys`, `useAlerts(filter)`, `useUnreadAlertCount()` com `refetchInterval: 60_000` (R9), `useMarkRead()`, `useMarkAllRead()` (ambos invalidam `alertKeys.all`); as duas queries usam `enabled: useIsAdmin()`, para o Viewer não chamar rotas que voltariam com 403
- [X] T026 [P] [US1] Criar `web/src/src/features/alerts/messages.ts` e `messages.test.ts`: `alertMessage(alert) → { title, description, links: { label, to }[] }` em pt-BR para cada regra (ex.: `license_end` de pacote: "Pacote X vence em 25 dias (30/06/2027)" com as filhas e concessões; vencida: "venceu há 3 dias"; `seats_unassigned`: "2 seats sem dono; cobrança em 20/12/2026" + link do portal; `disabled_account_with_items`: itens com link e "Inicie o desligamento"); links para `/licencas/:id`, `/pessoas/:id`, `/ativos/:id`; teste com um caso por regra
- [X] T027 [US1] Criar `web/src/src/features/alerts/AlertCard.tsx` (selo de gravidade com cor por nível, título, descrição, links, "surgiu em", "lido" e botão "Marcar como lido" quando aberto e não lido; encerrado mostra motivo e momento) e `EntityAlerts.tsx` (`{ licenseId?, personId?, assetId? }`, lista os abertos do item com `AlertCard`; para Viewer a query fica desabilitada e nada é renderizado; vazio também não renderiza)
- [X] T028 [US1] Criar `web/src/src/features/alerts/AlertsPage.tsx`: abas "Abertos" e "Histórico"; em "Abertos", filtros de gravidade, regra e não lidos, e botão "Marcar todos como lidos"; texto vazio "Nenhum aviso aberto."; rota `/avisos` em `web/src/src/app/router.tsx`, redirecionando para `/ativos` quem não é Admin (`useIsAdmin`)
- [X] T029 [US1] Em `web/src/src/app/Layout.tsx`, só para Admin (`useIsAdmin`): item de menu "Avisos" com `UnreadBadge` (novo, `web/src/src/features/alerts/UnreadBadge.tsx`, mostra o número de `useUnreadAlertCount` quando > 0) levando a `/avisos` (FR-024)
- [X] T030 [US1] Inserir `<EntityAlerts licenseId=… />` em `web/src/src/features/licenses/LicenseDetailPage.tsx`, `<EntityAlerts personId=… />` em `web/src/src/features/people/PersonDetailPage.tsx` e `<EntityAlerts assetId=… />` em `web/src/src/features/assets/AssetDetailPage.tsx`, logo abaixo do cabeçalho de cada tela (FR-026)
- [X] T031 [P] [US1] Testes Vitest em `web/src/src/features/alerts/AlertsPage.test.tsx` e `UnreadBadge.test.tsx`: lista ordenada e filtros; "Marcar como lido" chama `POST /api/alerts/{id}/read`; "Marcar todos" chama `read-all`; histórico mostra motivo; contador visível só para Admin e escondido com 0; Viewer não vê o item "Avisos"

**Checkpoint**: US1 funcional com avisos semeados; MVP de consulta.

---

## Phase 4: User Story 2 - Rotina diária: sincronizar e avaliar (Priority: P1)

**Goal**: a rotina (sincronização → avaliação) roda todo dia às 03:00 de Brasília e por disparo
manual (`202`), uma por vez; falha na sincronização vira aviso e não impede a avaliação.

**Independent Test**: com `FakeTimeProvider`, o agendador dispara às 03:00 e não às 02:59; disparo
manual 202/409/403; com o Entra falso falhando, a avaliação roda e surge `sync_failed`; sucesso
seguinte o encerra.

### Tests for User Story 2 ⚠️

- [X] T032 [P] [US2] Testes de unidade em `api/tests/Deckard.UnitTests/Alerts/Rules/SyncFailedRuleTests.cs` para T036: última execução `failed` → um aviso `Warning`, entidade `system`, chave `sync_failed:system:-`, payload com `syncRunId`, `startedAt`, `errorMessage`; última `succeeded` (mesmo com falhas antes) → nenhum; sem execução → nenhum
- [X] T033 [P] [US2] Testes de unidade em `api/tests/Deckard.UnitTests/Jobs/DailyRoutineSchedulerTests.cs` com `FakeTimeProvider` (início 2026-03-15 02:00 BRT) e uma rotina falsa que conta chamadas: avançar até 02:59 → 0; até 03:00:30 → 1, com origem `scheduler`; mais 24 h → 2; rotina ocupada no horário → pulada, sem nova tentativa no tique seguinte; `SchedulerEnabled = false` → nunca chama
- [X] T034 [P] [US2] Testes de integração em `api/tests/Deckard.IntegrationTests/Routine/RoutineEndpointsTests.cs` (CT "Rotina", "Sincronizações"):
  - `POST /api/routine/run` como Admin → 202 com `triggeredBy`, `acceptedAt` e `Location: /api/routine/status`; esperar (polling de `GET /api/routine/status`, limite 10 s) `running = false`; então a `sync_run` nova tem `triggered_by = "admin@spin"` e a avaliação já rodou (avisos presentes);
  - Entra falso bloqueado num `TaskCompletionSource` em `ListMemberUsersAsync`: `GET /api/routine/status` → `running = true` com `startedAt` e `triggeredBy`; segundo POST → 409 "Rotina em andamento"; liberar e conferir uma só `sync_run` e `running = false` ao fim;
  - execução agendada sem o agendador: `Api.Services.GetRequiredService<DailyRoutine>().TryRunAsync(DailyRoutine.SchedulerOrigin, ct)` → `true` e a `sync_run` gravada com `triggered_by = "scheduler"` (US2 cenário 1);
  - `ViewerClient` → 403 em `POST /api/routine/run` e `GET /api/routine/status`;
  - Entra falso lançando exceção → `sync_run` `failed` **e** aviso `sync_failed` aberto (avaliação rodou, FR-003); configurar o Entra para sucesso e disparar de novo → aviso encerrado com `resolved` (US2 cenário 3, US4 cenário 7);
  - `GET /api/sync/entra/runs?limit=2` → as duas mais recentes, decrescente; `limit=0` → 400; Viewer → 403.

### Implementation for User Story 2

- [X] T035 [P] [US2] Criar `api/src/Deckard.Infrastructure/Options/RoutineOptions.cs` (`SectionName = "Deckard:Routine"`, `DailyAt` `TimeOnly` padrão 03:00, `SchedulerEnabled` padrão `true`), registrar com `BindConfiguration` + `ValidateOnStart` em `DependencyInjection.cs` e acrescentar a seção em `api/src/Deckard.Api/appsettings.json` (`"Deckard": { "Routine": { "DailyAt": "03:00", "SchedulerEnabled": true } }`)
- [X] T036 [US2] Regra `sync_failed`: `api/src/Deckard.Core/Alerts/Rules/SyncFailedRule.cs` (pura: recebe a última execução ou nada → `DetectedAlert`s) e a leitura `TOP (1) ... ORDER BY started_at DESC, id DESC` em `api/src/Deckard.Infrastructure/Notifications/AlertSnapshots.cs`; registrar a definição em `AlertRules.Register` (R6)
- [X] T037 [US2] Criar `api/src/Deckard.Infrastructure/Jobs/DailyRoutine.cs` (singleton, R3): `SemaphoreSlim(1)`; propriedade `Status` (`Running`, `StartedAt?`, `Origin?`) em memória, preenchida ao obter o semáforo e limpa ao liberá-lo, depois da avaliação; `TryRunAsync(string origin, CancellationToken) → bool` (aguarda o fim; `false` se ocupado); `TryStart(string origin) → bool` (tenta o semáforo de forma síncrona e roda numa `Task` com o token de `IHostApplicationLifetime.ApplicationStopping`); o corpo chama `EntraSyncService.RunAsync(origin)` e, **qualquer** que seja o resultado (sucesso, falha, já em andamento) ou exceção da sincronização (logada), chama `AlertEvaluator.EvaluateAsync`; logs `Information` de início/fim com a origem. Constante `DailyRoutine.SchedulerOrigin = "scheduler"`
- [X] T038 [US2] Criar `api/src/Deckard.Infrastructure/Jobs/DailyRoutineScheduler.cs` (`BackgroundService`, R1): sai de imediato se `SchedulerEnabled` é `false`; `PeriodicTimer(TimeSpan.FromMinutes(1), timeProvider)`; `next = RoutineSchedule.NextOccurrence(now, DailyAt, America/Sao_Paulo)` na partida; a cada tique, se `now >= next`, chama `TryRunAsync(SchedulerOrigin)` (ocupado → `LogWarning`), e recalcula `next`; exceção da rotina → `LogError` e o laço continua, com comentário em inglês explicando que a exceção é capturada para não derrubar o host (plan, nota 1). Para o teste T033, depender de uma abstração mínima (`internal interface IDailyRoutineRunner { Task<bool> TryRunAsync(string, CancellationToken); }` implementada por `DailyRoutine`); registrar com `services.AddHostedService<DailyRoutineScheduler>()`
- [X] T039 [US2] Criar `api/src/Deckard.Api/Contracts/RoutineContracts.cs` (`RoutineAccepted(DateTimeOffset AcceptedAt, string TriggeredBy)`, `RoutineStatus(bool Running, DateTimeOffset? StartedAt, string? TriggeredBy)`) e `api/src/Deckard.Api/Endpoints/RoutineEndpoints.cs`, grupo `/api/routine` sob `Policies.Admin`: `POST /run` → `Results<Accepted<RoutineAccepted>, Conflict<ProblemDetails>>` com `Location: /api/routine/status`; 409 com título "Rotina em andamento" e detalhe "Já há uma execução da rotina em andamento. Aguarde e tente de novo."; `GET /status` → `Ok<RoutineStatus>` a partir de `DailyRoutine.Status` (CT "Rotina"); registrar em `Program.cs`. Depende de T037
- [X] T040 [US2] Acrescentar `ListAsync(int limit)` a `api/src/Deckard.Infrastructure/Data/SyncRunStore.cs` (`TOP (@Limit)`, `started_at DESC, id DESC`) e `GET /api/sync/entra/runs` em `api/src/Deckard.Api/Endpoints/SyncEndpoints.cs` sob `Policies.Admin` (`limit` 1–100, padrão 30; fora disso `ValidationProblem`); `POST /api/sync/entra` fica como está (R3)
- [X] T041 [US2] Em `web/src/src/features/people/SyncButton.tsx`: o botão passa a chamar `POST /api/routine/run` com o rótulo "Executar rotina (sincronizar e avaliar)"; com 202, toast "Rotina iniciada." e polling de `GET /api/routine/status` a cada 2 s até `running = false` (limite 2 min); então lê `/api/sync/entra/last`: execução com `startedAt` ≥ `acceptedAt` do 202 (relógio do servidor) → toast com o resumo ou "Falha na sincronização; avisos atualizados."; sem execução nova → "Avisos atualizados; a sincronização não rodou porque outra estava em andamento."; em todos os casos invalida pessoas, licenças e `alertKeys.all` (R9); 409 via `showApiError`; a linha "Última sincronização" mostra "agendada" quando `triggeredBy === 'scheduler'` (R9)
- [X] T042 [US2] Em `web/src/src/features/alerts/AlertsPage.tsx`: aba "Execuções" com `GET /api/sync/entra/runs` (início, origem "agendada"/usuário, situação, resumo ou erro) e o `SyncButton` no topo da página
- [X] T043 [P] [US2] Teste Vitest em `web/src/src/features/people/SyncButton.test.tsx`: 202 → toast de início; `status` simulado `running: true` e depois `false`; `/last` com execução posterior ao `acceptedAt` → toast de resumo; sem execução nova → toast de "sincronização não rodou"; 409 → mensagem de rotina em andamento; "agendada" exibido para `triggeredBy = 'scheduler'`

**Checkpoint**: rotina agendada e manual funcionando; o primeiro aviso real (`sync_failed`) surge e se encerra.

---

## Phase 5: User Story 3 - Avisos de renovação e de seats sem dono (Priority: P1)

**Goal**: avisos de validade e de cobrança em faixas 60/30/7 (pacote listando as filhas que herdam a
validade) e de seats pagos sem dono com cobrança em até 30 dias.

**Independent Test**: com o relógio fixo avançado dia a dia, um pacote e uma licença por seat geram,
trocam de faixa e encerram os avisos conforme a spec.

### Tests for User Story 3 ⚠️

- [X] T044 [P] [US3] Testes de unidade em `api/tests/Deckard.UnitTests/Alerts/Rules/RenewalRulesTests.cs` para T047 (hoje fixo 2026-03-15):
  - validade em 2026-05-14 (60 dias) → `license_end`, banda 60, `Info`, `daysLeft` 60; 2026-05-15 (61) → nada; 2026-04-14 (30) → banda 30 `Warning`; 2026-03-22 (7) → 7 `Critical`; 2026-03-12 (vencida há 3) → 7, `daysLeft` −3;
  - filha com `endDateInherited = true` → sem aviso próprio; pacote → aviso com `children` = filhas ativas que herdam (nome, id, concessões abertas); filha com validade própria → aviso próprio e fora de `children`;
  - `next_billing_date` em 20 dias → `license_billing` banda 30, distinto do `license_end` da mesma licença; sem datas → nada;
  - chaves com data: `license_end:license/{id}:30@2026-04-14`.
- [X] T045 [P] [US3] Testes de unidade em `api/tests/Deckard.UnitTests/Alerts/Rules/SeatsUnassignedRuleTests.cs` para T048: `per_seat`, 2 sem dono, cobrança em 20 dias → `Warning` com `unassignedSeats` 2, `nextBillingDate`, `portalUrl`; cobrança em 31 dias → nada; vencida → aviso; sem cobrança → nada; `fixed_cost` com sobra → nada; 0 sem dono → nada
- [X] T046 [P] [US3] Testes de integração em `api/tests/Deckard.IntegrationTests/Alerts/RenewalAlertsTests.cs` (dados via `TestData.PackageAsync`, `LicenseAsync`, `GrantAsync`; avaliação por `AlertEvaluator`; relógio por `Api.Time.UtcNow`):
  - licença com validade 61 dias à frente; avançar um dia por vez até o vencimento, avaliando a cada dia → exatamente 3 linhas `license_end` (60, 30, 7); a de 60 encerrada com `band_changed` no dia em que faltam 30, a de 30 no dia em que faltam 7 (SC-002);
  - aviso de 60 marcado como lido continua lido nos dias seguintes da mesma faixa; o de 30 nasce não lido (US3 cenários 2 e 3);
  - pacote com validade em 30 dias e 3 filhas (2 herdando) → um aviso para o pacote com 2 `children` e nenhum para as que herdam (cenário 4);
  - Admin muda a validade para daqui a um ano → aviso encerrado com `resolved` (cenário 5); muda para outra data na mesma faixa → `resolved` + aviso novo com a data nova;
  - licença desativada → aviso aberto encerrado na avaliação seguinte;
  - seats: 2 sem dono, cobrança em 20 dias → aviso; quantidade reduzida (sem sobra) → encerrado (cenários 6 e 7).

### Implementation for User Story 3

- [X] T047 [US3] Regras puras de renovação em `api/src/Deckard.Core/Alerts/Rules/RenewalRules.cs`: snapshot `RenewalCandidate` (`LicenseId`, `Name`, `Kind`, `EffectiveEndDate?`, `EndDateInherited`, `NextBillingDate?`, `Children: RenewalChild[]` com `LicenseId`, `Name`, `OpenGrants`); `DetectEnd(candidates, today)` e `DetectBilling(candidates, today)` usando `RenewalBand` e `AlertKey` com data (R4, R6); payloads de DM
- [X] T048 [US3] Regra pura `api/src/Deckard.Core/Alerts/Rules/SeatsUnassignedRule.cs` (snapshot `LicenseId`, `Name`, `Billing`, `UnassignedPaidSeats`, `NextBillingDate?`, `PortalUrl?`; condição de R6; payload de DM)
- [X] T049 [US3] Em `api/src/Deckard.Infrastructure/Notifications/AlertSnapshots.cs`, as leituras de US3 (só `license.is_active = 1`, sobre `v_license_usage`): candidatos de renovação com as filhas ativas de cada pacote que herdam a validade (`parent_id = pacote AND end_date IS NULL`) e a contagem de concessões abertas; candidatos de seats. Registrar `license_end`, `license_billing` e `seats_unassigned` em `AlertRules.Register`

**Checkpoint**: renovação e seats geram avisos reais; a lista da US1 mostra-os com o texto de `messages.ts`.

---

## Phase 6: User Story 4 - Avisos de uso irregular e de saída incompleta (Priority: P2)

**Goal**: avisos de sobrealocação, titular inativo, dev/teste em produção, conta desabilitada com
itens e pessoa desligada com itens.

**Independent Test**: dados de teste que produzem cada situação geram o aviso; corrigida a
situação, a avaliação seguinte encerra.

### Tests for User Story 4 ⚠️

- [X] T050 [P] [US4] Testes de unidade em `api/tests/Deckard.UnitTests/Alerts/Rules/UsageRulesTests.cs` para T052, um positivo e um negativo por regra (SC-001):
  - `over_allocated`: quantidade 2, consumo 3 → `Warning` com `excess` 1; consumo 2 → nada;
  - `holder_inactive`: titular desabilitado → aviso com `holderDisabled`; desligado → `holderOffboarded`; os dois → um só aviso com ambos; titular ativo → nada; entidade = licença, `person_id` = titular;
  - `dev_test_in_production`: concessão a servidor `production` → `Critical`, entidade `license_grant/{id}`, `license_id` e `asset_id`; servidor `test` ou sem ambiente → nada;
  - `disabled_account_with_items`: pessoa `entra` desabilitada, não desligada, sem desligamento aberto, com notebook → `Critical` listando o item; com desligamento aberto → nada; desligada → nada (vai para a regra seguinte); sem itens → nada;
  - `offboarded_with_items`: desligada com concessão aberta (habilitada ou desabilitada no Entra) → `Critical`, item com `fromEntra`; desligada sem itens → nada; reativada → nada.
- [X] T051 [P] [US4] Testes de integração em `api/tests/Deckard.IntegrationTests/Alerts/UsageAlertsTests.cs` (dados via `TestData`, inclusive `ServerAsync`, `EntraPersonAsync(accountEnabled: false)`, `OffboardedPersonAsync`, `AccessGrantAsync`):
  - cada uma das cinco situações gera exatamente um aviso aberto (US4 cenários 1–4);
  - transferir o titular (`PUT` da licença) → `holder_inactive` encerrado; iniciar o desligamento de D (`POST` da 004) → `disabled_account_with_items` encerrado (cenários 2 e 5);
  - pessoa desligada e desabilitada com concessão → só `offboarded_with_items`, nunca também `disabled_account_with_items`;
  - pessoa desligada com M365 reaberto pela sincronização (Entra falso com o plano atribuído, sincronização via `POST /api/sync/entra`) → aviso; plano removido no Entra falso e nova sincronização → aviso encerrado (cenário 6);
  - servidor virtual coberto pelo hospedeiro (concessão só no físico de produção) → aviso só para a concessão do físico;
  - licença compartilhada com muitas concessões e licença compartilhada `per_seat` → nenhum `over_allocated` nem `seats_unassigned` (a view não calcula disponível para compartilhada; spec, casos de borda);
  - **só leitura** (SC-008, FR-007): instantâneo de contagens e somas de `asset_assignment`, `license_grant`, `access_grant`, `offboarding`, `offboarding_task`, `license`, `person` antes e depois de uma avaliação com todas as regras → idênticos.

### Implementation for User Story 4

- [X] T052 [US4] Regras puras em `api/src/Deckard.Core/Alerts/Rules/`: `OverAllocatedRule.cs`, `HolderInactiveRule.cs`, `DevTestInProductionRule.cs`, `DisabledAccountWithItemsRule.cs`, `OffboardedWithItemsRule.cs`, cada uma com o seu snapshot, gravidade, entidade, referências e payload conforme R6 e DM
- [X] T053 [US4] Em `api/src/Deckard.Infrastructure/Notifications/AlertSnapshots.cs`, as leituras de US4: sobrealocadas (`v_license_usage.over_allocated = 1` e licença ativa); licenças ativas com titular desabilitado (`person.account_enabled = 0`) ou desligado (`offboarding` `completed` com `reinstated_at IS NULL`) e os alvos das concessões abertas; concessões abertas de licenças ativas `dev_test_only = 1` a ativos `environment = 'production'`; pessoas `entra` desabilitadas não desligadas e sem desligamento `open`, e pessoas desligadas, cada uma com os itens abertos (vínculo de ativo com etiqueta, concessão de licença à pessoa com nome e `source`, acesso com sistema e conta). Registrar as cinco definições em `AlertRules.Register`

**Checkpoint**: todas as nove regras ativas.

---

## Phase 7: Polish & Cross-Cutting Concerns

- [X] T054 [P] Rodar o aceite automatizado: `dotnet build api/Deckard.slnx`, `dotnet test api/Deckard.slnx`, `cd web/src && npm run lint && npx tsc --noEmit -p tsconfig.app.json && npx vitest run`; tudo verde
- [ ] T055 Aplicar `0004_alerts.sql` no banco de dev (`dotnet run --project api/src/Deckard.Migrator`) e executar o roteiro manual de `specs/005-avisos/quickstart.md` (passos 1–15) em dev; registrar no fim do quickstart a data e qualquer desvio encontrado (desvio vira pergunta ao responsável, não correção silenciosa)
- [X] T056 [P] Revisar logs da rotina em dev: início/fim com origem, contagens por regra, falha de regra com o nome; nenhum dado pessoal além do username já usado nos logs da 001

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: sem dependências.
- **Foundational (Phase 2)**: depende do Setup; bloqueia todas as histórias.
- **US1 (Phase 3)**: depende só da Phase 2 (usa avisos semeados).
- **US2 (Phase 4)**: depende da Phase 2. T041/T042 tocam arquivos da US1 (`AlertsPage.tsx`, `alertKeys`): fazer depois de T025/T028.
- **US3 (Phase 5)** e **US4 (Phase 6)**: dependem só da Phase 2 (`AlertSnapshots.cs` e `AlertRules.cs` são criados em T017).
- **Polish**: depois de todas.

### Within Each User Story

- Testes antes da implementação, falhando primeiro.
- Regra pura (Core) antes da leitura (`AlertSnapshots`) e do registro (`AlertRules.Register`).
- Contratos e validadores antes dos endpoints; `api.ts` antes de componentes.
- `AlertSnapshots.cs` e `AlertRules.cs` são tocados por T036, T049 e T053: serializar.
- `AlertStore.cs` é tocado por T016 e T022: serializar.
- `AlertsPage.tsx` é tocado por T028 e T042: serializar.

### Parallel Opportunities

- Phase 2: T003, T006, T007 juntos; depois de T004, T008 e T009; T010, T011, T014, T015 em paralelo; T012 antes de T013.
- US1: T019, T020, T021, T024, T025, T026 em paralelo; T031 depois de T027–T029.
- US2: T032, T033, T034, T035 em paralelo; T039 depois de T037.
- US3: T044, T045, T046 em paralelo; T047 e T048 em paralelo.
- US4: T050 e T051 em paralelo.

---

## Parallel Example: User Story 1

```text
# Testes e contratos juntos:
T019 AlertEndpointsTests.cs
T020 AlertContracts.cs
T021 AlertValidators.cs

# SPA base juntos:
T024 lib/format.ts
T025 features/alerts/api.ts
T026 features/alerts/messages.ts
```

## Parallel Example: User Story 3

```text
T044 RenewalRulesTests.cs
T045 SeatsUnassignedRuleTests.cs
T046 RenewalAlertsTests.cs
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Phase 1 e Phase 2 (schema `0004`, núcleo puro, reconciliação no banco).
2. Phase 3 (US1).
3. **Parar e validar**: contador, lista e leitura com avisos semeados (passos 2, 5, 6 e 14 do quickstart, com dados inseridos à mão).

### Incremental Delivery

1. US1 → ver e ler avisos (MVP).
2. US2 → rotina agendada e manual; aviso de falha da sincronização.
3. US3 → renovação e seats sem dono.
4. US4 → uso irregular e saída incompleta.
5. Polish → aceite automatizado e roteiro manual do quickstart. Publicação em produção: 006.

---

## Notes

- [P] = arquivos diferentes, sem dependência de tarefa incompleta.
- Uma tarefa por vez, na ordem (CLAUDE.md). Ambiguidade ou conflito com a constitution: parar e perguntar.
- `0004_alerts.sql` não é editado depois de aplicado em algum banco; correção = `0005_*.sql`.
- Commit só quando o responsável pedir.
