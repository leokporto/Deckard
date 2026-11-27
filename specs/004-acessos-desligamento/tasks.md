---

description: "Task list for 004-acessos-desligamento"
---

# Tasks: Acessos e desligamento

**Input**: Design documents from `specs/004-acessos-desligamento/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/http-api.md, quickstart.md

**Tests**: incluídos. A constitution (XII) exige testes de integração contra SQL Server real para regras
que dependem do banco (acesso aberto único, desligamento aberto único, transação da conclusão), e o
quickstart define a cobertura esperada. Regras puras de `Deckard.Core` têm testes de unidade. Em cada
história, os testes vêm antes da implementação e devem falhar primeiro.

**Escopo de ambiente**: só desenvolvimento (R11). Nenhuma tarefa mexe em `Dockerfile`,
`compose.prod.yaml`, `deploy/` ou banco de produção; isso é da 006.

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

**Purpose**: confirmar que a base da 001–003 está verde antes de qualquer mudança.

- [X] T001 Verificar a linha de base: `docker compose up -d db` fica `healthy`, `dotnet test api/Deckard.slnx` passa e `cd web/src && npm run lint && npx tsc --noEmit -p tsconfig.app.json && npx vitest run` passa, sem nenhuma alteração de código

---

## Phase 2: Foundational (pré-requisitos bloqueantes)

**Purpose**: schema aditivo, enums, regras puras, mensagens de constraint e infraestrutura de teste.

**⚠️ CRITICAL**: nenhuma história começa antes do fim desta fase.

### Domínio e schema

- [X] T002 [P] Criar e estender os enums (DM "Enums novos"), um arquivo por enum, valores PascalCase que o `EnumText` converte para snake_case:
  - acrescentar `Offboarding` em `api/src/Deckard.Core/Assets/AssignmentEndReason.cs` e em `api/src/Deckard.Core/Licenses/GrantEndReason.cs`;
  - criar `api/src/Deckard.Core/Access/AccessEndReason.cs` (`Revocation`, `Offboarding`, `Correction`);
  - criar em `api/src/Deckard.Core/Offboarding/`: `OffboardingStatus.cs` (`Open`, `Completed`, `Cancelled`), `OffboardingTaskKind.cs` (`CollectAsset`, `RemoveLicense`, `ReduceSeat`, `RevokeAccess`, `TransferHolder`), `OffboardingTaskStatus.cs` (`Pending`, `Done`, `NotApplicable`).
- [X] T003 Escrever `api/src/Deckard.Migrator/Scripts/0003_access_offboarding.sql` em T-SQL compatível com SQL Server 2017, schema `dbo`, sem `GO`, **aditivo** (R1; não editar `0001`/`0002`):
  - Tabela `access_system` (DM "access_system"): `id bigint IDENTITY(1,1)` (`pk_access_system`); `name nvarchar(200) NOT NULL` com `ck_access_system_name` (`LEN(name) BETWEEN 1 AND 200`); `name_key AS UPPER(LTRIM(RTRIM(name))) PERSISTED` com `ux_access_system_name_key` `UNIQUE`; `description nvarchar(500) NULL`; `notes nvarchar(max) NULL`; `is_active bit NOT NULL DEFAULT 1`; `created_at`, `updated_at datetimeoffset(3) NOT NULL`.
  - Tabela `access_grant` (DM "access_grant"): `id bigint IDENTITY(1,1)` (`pk_access_grant`); `system_id bigint NOT NULL` (`fk_access_grant_system` → `access_system(id)`); `person_id bigint NOT NULL` (`fk_access_grant_person` → `person(id)`); `account nvarchar(200) NOT NULL` com `ck_access_grant_account` (`LEN(account) BETWEEN 1 AND 200`); `start_date date NOT NULL`; `end_date date NULL`; `end_reason nvarchar(30) NULL` com `ck_access_grant_end_reason` (`'revocation','offboarding','correction'`); `note nvarchar(max) NULL`; `created_by nvarchar(320) NOT NULL`; `created_at datetimeoffset(3) NOT NULL`; `closed_by nvarchar(320) NULL`; `closed_at datetimeoffset(3) NULL`. Constraints: `ck_access_grant_end` (os quatro campos de encerramento todos nulos ou todos preenchidos, igual a `ck_asset_assignment_end`); `ck_access_grant_dates` (`end_date IS NULL OR end_date >= start_date`); `ck_access_grant_correction_note` (`end_reason <> 'correction' OR note IS NOT NULL`, nulos aceitos). Índices: `ux_access_grant_open (system_id, person_id) WHERE end_date IS NULL`; `ix_access_grant_person (person_id)`.
  - Tabela `offboarding` (DM "offboarding"): `id bigint IDENTITY(1,1)` (`pk_offboarding`); `person_id bigint NOT NULL` (`fk_offboarding_person`); `status nvarchar(30) NOT NULL` com `ck_offboarding_status` (`'open','completed','cancelled'`); `effective_date date NULL`; `opened_by nvarchar(320) NOT NULL`; `opened_at datetimeoffset(3) NOT NULL`; `checklist_generated_at datetimeoffset(3) NOT NULL`; `closed_by nvarchar(320) NULL`; `closed_at datetimeoffset(3) NULL`; `reinstated_by nvarchar(320) NULL`; `reinstated_at datetimeoffset(3) NULL`. Constraints: `ck_offboarding_effective_date` (`effective_date` não nula sse `status = 'completed'`); `ck_offboarding_closed` (`closed_by`/`closed_at` não nulos sse `status <> 'open'`); `ck_offboarding_reinstated` (`reinstated_by` e `reinstated_at` juntos, e só com `status = 'completed'`). Índices: `ux_offboarding_open (person_id) WHERE status = 'open'`; `ux_offboarding_offboarded (person_id) WHERE status = 'completed' AND reinstated_at IS NULL`.
  - Tabela `offboarding_task` (DM "offboarding_task"): `id bigint IDENTITY(1,1)` (`pk_offboarding_task`); `offboarding_id bigint NOT NULL` (`fk_offboarding_task_offboarding`); `kind nvarchar(30) NOT NULL` com `ck_offboarding_task_kind` (`'collect_asset','remove_license','reduce_seat','revoke_access','transfer_holder'`); `asset_assignment_id bigint NULL` (`fk_offboarding_task_asset_assignment`); `license_grant_id bigint NULL` (`fk_offboarding_task_license_grant`); `access_grant_id bigint NULL` (`fk_offboarding_task_access_grant`); `license_id bigint NULL` (`fk_offboarding_task_license`); `due_date date NULL`; `status nvarchar(30) NOT NULL` com `ck_offboarding_task_status` (`'pending','done','not_applicable'`); `justification nvarchar(1000) NULL`; `resolved_by nvarchar(320) NULL`; `resolved_at datetimeoffset(3) NULL`; `created_at datetimeoffset(3) NOT NULL`. Constraints: `ck_offboarding_task_one_ref` (soma de `CASE WHEN <col> IS NOT NULL THEN 1 ELSE 0 END` das quatro referências = 1); `ck_offboarding_task_kind_ref` (`collect_asset` ⇒ `asset_assignment_id`; `remove_license`/`reduce_seat` ⇒ `license_grant_id`; `revoke_access` ⇒ `access_grant_id`; `transfer_holder` ⇒ `license_id`); `ck_offboarding_task_due_date` (`kind = 'reduce_seat' OR due_date IS NULL`); `ck_offboarding_task_justification` (`status <> 'not_applicable' OR LEN(LTRIM(RTRIM(justification))) > 0`); `ck_offboarding_task_resolved` (`resolved_by`/`resolved_at` nulos sse `status = 'pending'`). Índices únicos filtrados: `ux_offboarding_task_asset_assignment (offboarding_id, kind, asset_assignment_id) WHERE asset_assignment_id IS NOT NULL`, e do mesmo jeito `ux_offboarding_task_license_grant`, `ux_offboarding_task_access_grant`, `ux_offboarding_task_license`.
  - Ampliar os dois `CHECK` (DM "Alterações em tabelas existentes"): `ALTER TABLE dbo.asset_assignment DROP CONSTRAINT ck_asset_assignment_end_reason;` + `ADD CONSTRAINT ck_asset_assignment_end_reason CHECK (end_reason IN ('return','transfer','retirement','loss','correction','retroactive','offboarding'))`; o mesmo em `license_grant` com `ck_license_grant_end_reason` e `('removal','asset_retired','asset_lost','license_deactivated','sync','correction','offboarding')`. Nenhuma outra estrutura existente muda.
- [X] T004 Atualizar a limpeza entre testes em `api/tests/Deckard.IntegrationTests/Infrastructure/SqlServerFixture.cs`, respeitando as FKs: `DELETE FROM offboarding_task; DELETE FROM offboarding; DELETE FROM access_grant; DELETE FROM access_system;` **antes** de `DELETE FROM license_grant;`
- [X] T005 [P] Acrescentar em `api/tests/Deckard.IntegrationTests/Infrastructure/TestData.cs` (SQL direto, mesmo estilo dos métodos existentes, `Now` fixo), todos devolvendo o `id`: `AccessSystemAsync(string name, bool isActive = true)`, `AccessGrantAsync(long systemId, long personId, string account, DateOnly? start = null)` e `OffboardedPersonAsync(long personId, DateOnly effectiveDate)`, que cria um `offboarding` `completed` com `effective_date`, `closed_by`/`closed_at` para uma pessoa existente. Para vínculos de ativo, usar o `OpenAssignmentAsync(assetId, personId, start)` existente (o ativo de teste é criado com `AssetAsync(tag, status: "in_use")`) e obter o id do vínculo com `ScalarAsync<long>("SELECT id FROM asset_assignment WHERE asset_id = @Id AND end_date IS NULL", new { Id = assetId })`; não criar helper novo para isso
- [X] T006 [P] Estender `api/tests/Deckard.IntegrationTests/Data/TypeMappingTests.cs`: ida e volta via `EnumText.Of`/`Parse` de cada valor de `AccessEndReason`, `OffboardingStatus`, `OffboardingTaskKind`, `OffboardingTaskStatus` e de `AssignmentEndReason.Offboarding`/`GrantEndReason.Offboarding`, gravando nas tabelas e conferindo o texto snake_case no banco (ex.: `not_applicable`, `transfer_holder`, `reduce_seat`, `offboarding`)
- [X] T007 [P] Testes de schema em `api/tests/Deckard.IntegrationTests/Offboarding/OffboardingSchemaTests.cs`, com SQL direto:
  - segundo `access_grant` aberto da mesma pessoa ao mesmo sistema → `ux_access_grant_open`; mesmo sistema a pessoas diferentes → aceito;
  - dois sistemas com nome `"ERP"` e `" erp "` → `ux_access_system_name_key`;
  - segundo `offboarding` `open` da mesma pessoa → `ux_offboarding_open`; segundo `completed` sem `reinstated_at` → `ux_offboarding_offboarded`; `completed` reativado + novo `completed` → aceito;
  - `offboarding_task` com duas referências ou nenhuma → `ck_offboarding_task_one_ref`; `collect_asset` com `license_grant_id` → `ck_offboarding_task_kind_ref`; `due_date` em `remove_license` → `ck_offboarding_task_due_date`;
  - `not_applicable` com justificativa nula ou `'   '` → `ck_offboarding_task_justification`; `done` sem `resolved_by` → `ck_offboarding_task_resolved`;
  - mesma tarefa (offboarding, kind, item) duas vezes → índice único correspondente;
  - `asset_assignment.end_reason = 'offboarding'` e `license_grant.end_reason = 'offboarding'` → aceitos.
- [X] T008 Acrescentar em `api/src/Deckard.Api/Errors/ConstraintMessages.cs` mensagens pt-BR para `ux_access_system_name_key` ("Já existe um sistema com este nome."), `ux_access_grant_open` ("Esta pessoa já tem acesso aberto a este sistema."), `ux_offboarding_open` ("Esta pessoa já tem um desligamento aberto."), `ux_offboarding_offboarded` ("Esta pessoa já está desligada. Reative-a antes."), `ck_offboarding_task_justification` ("Informe a justificativa para \"não se aplica\"."), `ux_offboarding_task_asset_assignment`/`_license_grant`/`_access_grant`/`_license` ("Este item já tem tarefa no checklist."), `ck_access_grant_dates`, `ck_access_grant_correction_note`

### Regras puras (R4, R7)

- [X] T009 [P] Testes de unidade em `api/tests/Deckard.UnitTests/Access/AccessRulesTests.cs` para T011: concessão recusada para sistema desativado, pessoa manual desativada e pessoa desligada (cada um com sua mensagem); aceita para pessoa `Entra` com `accountEnabled = false` e para pessoa com desligamento aberto (FR-007)
- [X] T010 [P] Testes de unidade em `api/tests/Deckard.UnitTests/Offboarding/OffboardingChecklistTests.cs` e `OffboardingRulesTests.cs` para T012/T013:
  - **`MissingTasks`** (R4) com a pessoa do teste independente da US2 (notebook, licença por seat, licença de pacote, acesso ao ERP, titular de licença ativa) e checklist vazio → exatamente 6 tarefas: `CollectAsset`, `RemoveLicense` + `ReduceSeat` (com `DueDate` = `next_billing_date`) da licença por seat, `RemoveLicense` da de pacote, `RevokeAccess`, `TransferHolder`;
  - licença `per_seat` sem `next_billing_date` → `ReduceSeat` com `DueDate = null`; `fixed_cost` e `included_in_package` → só `RemoveLicense`;
  - titular de licença desativada → nenhuma tarefa; concessões a ativos não entram (a entrada só traz concessões à pessoa);
  - com todas as tarefas já existentes → vazio; com tarefa existente para item agora encerrado → a tarefa não some e nada novo é gerado; com um item novo → só a tarefa dele.
  - **`OffboardingRules`**: `CheckOpen(personIsOffboarded)` recusa com "Pessoa já desligada; reative-a antes de abrir um novo desligamento." (R7, FR-009); `CheckChange(status)` recusa fora de `Open` (FR-026); `CheckResolve(status, justification)` recusa `NotApplicable` com justificativa vazia ou só espaços e `Pending` como alvo; `CheckReinstate(isOffboarded)` recusa pessoa não desligada (pessoa desligada nunca tem desligamento aberto, FR-009); `CheckEffectiveDate(date, today, latestItemStart)` recusa futura e anterior ao início de algum item a encerrar.
- [X] T011 [P] Criar `api/src/Deckard.Core/Access/AccessRules.cs` (estático, sem I/O, padrão de `LicenseRules`): `CheckGrant(bool systemIsActive, PersonSource personSource, bool personIsActive, bool personIsOffboarded)` devolvendo `null` ou a mensagem pt-BR; mensagens como constantes públicas: "Sistema desativado não recebe novos acessos.", "Pessoa desativada não pode receber acessos.", "Pessoa desligada não pode receber acessos. Reative-a antes." (manter a regra "manual desativada" igual à das outras features: pessoa `Entra` desabilitada é aceita)
- [X] T012 [P] Criar `api/src/Deckard.Core/Offboarding/OffboardingChecklist.cs`: records `OpenItems` (listas de `OpenAssignment(long Id, string Label)`, `OpenPersonGrant(long Id, string Label, LicenseBilling? Billing, DateOnly? NextBillingDate, LicenseSource Source)`, `OpenAccess(long Id, string Label)`, `HeldLicense(long Id, string Label)`), `ExistingTask(OffboardingTaskKind Kind, long ItemId)` e `PlannedTask(OffboardingTaskKind Kind, long ItemId, DateOnly? DueDate)`; método estático `MissingTasks(OpenItems items, IReadOnlyCollection<ExistingTask> existing)` com as regras de R4 (só insere; `ReduceSeat` só quando `Billing == PerSeat`)
- [X] T013 [P] Criar `api/src/Deckard.Core/Offboarding/OffboardingRules.cs` com `CheckOpen`, `CheckChange`, `CheckResolve`, `CheckReinstate` e `CheckEffectiveDate` (assinaturas de T010), mensagens pt-BR como constantes públicas, incluindo "O desligamento não está aberto." e "Informe a justificativa para \"não se aplica\"."
- [X] T014 [P] Acrescentar em `web/src/src/lib/format.ts` os rótulos pt-BR: `AccessEndReason` (revogação, desligamento, correção), `OffboardingStatus` (aberto, concluído, cancelado), `OffboardingTaskKind` (recolher o ativo, remover a licença, reduzir o seat no portal do fornecedor, revogar o acesso, transferir a titularidade), `OffboardingTaskStatus` (pendente, executada, não se aplica), e `offboarding` = "desligamento" nos rótulos de motivo de encerramento de ativo e de licença existentes

**Checkpoint**: `dotnet run --project api/src/Deckard.Migrator` aplica `0003` no banco de dev; `dotnet test` passa com os testes de schema e de regras.

---

## Phase 3: User Story 1 - Registrar os acessos de cada pessoa a sistemas (Priority: P1) 🎯 MVP

**Goal**: catálogo de sistemas e acessos por pessoa, append-only, um aberto por pessoa e sistema;
desativar sistema com acesso aberto é recusado com a lista dos acessos.

**Independent Test**: cadastrar dois sistemas, conceder acesso a uma pessoa em cada um, revogar um
deles e conferir a tela da pessoa e o histórico (quickstart, itens 1, 2 e 14).

### Tests for User Story 1 ⚠️

- [X] T015 [P] [US1] Testes de integração em `api/tests/Deckard.IntegrationTests/Access/AccessSystemEndpointsTests.cs` (CT "Sistemas de acesso"):
  - `POST /api/access-systems` → 201, aparece ativo em `GET /api/access-systems` com `openGrantCount = 0`;
  - 400 para nome vazio ou > 200 e descrição > 500; 409 para nome repetido com outra caixa/espaços;
  - `PUT` → 200; 404 inexistente;
  - `deactivate` com dois acessos abertos → 409 com a extensão `openGrants` listando as duas pessoas e contas, `is_active` continua 1 e os acessos continuam abertos (FR-002); o mesmo quando um dos acessos é de pessoa com desligamento aberto (a tarefa `revoke_access` continua `pending`);
  - revogar os dois e `deactivate` → 200, `is_active = 0`, e nova concessão ao sistema → 409; `reactivate` → 200; repetir `deactivate`/`reactivate` é idempotente;
  - `GET /api/access-systems/{id}` traz `openGrants` com pessoa e conta (FR-008);
  - Viewer: `GET` → 200, escrita → 403; sem papel → 403.
- [X] T016 [P] [US1] Testes de integração em `api/tests/Deckard.IntegrationTests/Access/AccessGrantTests.cs` (CT "Acessos", cenários 2–5 da US1):
  - conceder com conta e data → 201; `GET /api/persons/{id}/accesses` traz o acesso aberto com sistema, conta e início; `startDate` omitida → hoje;
  - segundo acesso aberto ao mesmo sistema → 409 com a mensagem de `ux_access_grant_open` (FR-004);
  - revogar com data e nota → aparece encerrado com `revocation`; novo acesso ao mesmo sistema depois → 201; novo acesso com início dentro do período revogado → 409 (sobreposição);
  - 400: conta vazia ou > 200, início futuro, fim futuro; 409: fim antes do início, revogar já encerrado;
  - correção sem nota → 400; com nota → `end_date = start_date`, `end_reason = correction`, marcado como correção na resposta (FR-006);
  - sistema desativado, pessoa manual desativada e pessoa desligada (`TestData.OffboardedPersonAsync`) → 409; pessoa `Entra` desabilitada → 201 (FR-007);
  - sistema ou pessoa inexistente → 404;
  - Viewer em `POST`/`revoke`/`correction` → 403.

### Implementation for User Story 1

- [X] T017 [P] [US1] Criar `api/src/Deckard.Api/Contracts/AccessContracts.cs` com os records da CT: `AccessSystemListItem`, `AccessSystemDetail`, `SystemRequest`, `AccessGrantResponse` (o `AccessGrant` da CT, com `system`, `person`, `account`, período, `endReason`, `note`, autores), `AccessGrantRequest`, `RevokeAccessRequest`, `AccessCorrectionRequest`. Enums em snake_case como nas rotas existentes.
- [X] T018 [P] [US1] Criar `api/src/Deckard.Api/Validation/AccessValidators.cs` (FluentValidation, padrão de `LicenseValidators.cs`): `SystemRequest` (nome 1–200 após `Trim`; descrição até 500; `notes` até 2000); `AccessGrantRequest` (`systemId`/`personId` > 0; `account` 1–200 após `Trim`; `startDate` não futura por `BusinessCalendar.Today`; `note` até 2000); `RevokeAccessRequest` (`endDate` não futura; `note` até 2000); `AccessCorrectionRequest` (`note` obrigatória, 1–2000)
- [X] T019 [US1] Criar `api/src/Deckard.Infrastructure/Data/AccessStore.cs` (leitura; SQL em `const string`; registrar em `api/src/Deckard.Infrastructure/DependencyInjection.cs`): `ListSystemsAsync` (com `openGrantCount`, ordem por `name`), `GetSystemAsync(id)` (com `openGrants` e nome da pessoa), `ListForPersonAsync(personId)` (abertos e encerrados, com nome do sistema; `null` para pessoa inexistente)
- [X] T020 [US1] Criar `api/src/Deckard.Infrastructure/Data/AccessGrants.cs` (escrita; registrar em `DependencyInjection.cs`), todas as operações em `Db.InTransactionAsync` devolvendo `WriteResult`:
  - `InsertSystemAsync`, `UpdateSystemAsync` (com `updated_at`);
  - `DeactivateSystemAsync`: `UPDLOCK, ROWLOCK` no sistema; com acesso aberto, devolve conflito com a lista dos acessos abertos (pessoa e conta) sem gravar nada; sem acesso aberto, `is_active = 0` e `updated_at`. **Nunca** encerra acessos (FR-002, constitution V). Como o resultado precisa levar a lista, usar o mesmo transporte de lista definido para a conclusão em T043 (introduzi-lo aqui, primeiro uso); `ReactivateSystemAsync`: só `is_active = 1`;
  - `GrantAsync`: `UPDLOCK, ROWLOCK` no sistema, depois na `person` (ordem de R6: a pessoa é a última linha bloqueada); calcula `personIsOffboarded` com a consulta de R2 (`EXISTS offboarding WHERE status = 'completed' AND reinstated_at IS NULL`); aplica `AccessRules.CheckGrant`; confere sobreposição semiaberta como `LicenseGrants.OverlapSql`; insere com `created_by` = UPN;
  - `RevokeAsync(grantId, endDate, note)`: motivo `revocation`; recusa já encerrado e fim antes do início (`PeriodRules`);
  - `CorrectAsync(grantId, note)`: `end_date = start_date`, motivo `correction`; recusa já encerrado.
- [X] T021 [US1] Criar `api/src/Deckard.Api/Endpoints/AccessEndpoints.cs` com `MapAccessEndpoints(this IEndpointRouteBuilder)` e mapear em `api/src/Deckard.Api/Program.cs`: grupo `/api/access-systems` (Reader: `GET /`, `GET /{id:long}`; Admin: `POST /`, `PUT /{id:long}`, `POST /{id:long}/deactivate`, `POST /{id:long}/reactivate`) e grupo `/api/access-grants` (Admin: `POST /`, `POST /{id:long}/revoke`, `POST /{id:long}/correction`); assinaturas `Results<...>`/`TypedResults` exatamente como a CT, com `WithValidation<T>()` e `CurrentUser`; a recusa de `deactivate` é `Conflict<ProblemDetails>` com `Extensions["openGrants"]`. Acrescentar `GET /{id:long}/accesses` (Reader, `Results<Ok<AccessGrantResponse[]>, NotFound<ProblemDetails>>`) em `api/src/Deckard.Api/Endpoints/PersonEndpoints.cs`.
- [X] T022 [P] [US1] Criar `web/src/src/features/systems/api.ts`: tipos TS espelhando a CT, sem `any`; `systemKeys` (`all`, `detail(id)`); hooks `useSystems()`, `useSystem(id)`, `usePersonAccesses(personId)` (chave `[...personKeys.detail(id), 'accesses']`), `useCreateSystem()`, `useUpdateSystem()`, `useSetSystemActive()`, `useGrantAccess()`, `useRevokeAccess()`, `useCorrectAccess()`; as mutações invalidam `systemKeys.all` e `personKeys.all`
- [X] T023 [US1] Criar `web/src/src/features/systems/SystemForm.tsx` (react-hook-form + zod com as regras de T018) e `web/src/src/features/systems/AccessDialogs.tsx` com os diálogos "Conceder acesso" (sistema ativo, pessoa, conta, início com padrão hoje, observação), "Revogar" (data de fim, observação) e "Corrigir" (observação obrigatória), no padrão de `GrantDialogs.tsx`; toasts com o `detail` do ProblemDetails
- [X] T024 [US1] Criar `web/src/src/features/systems/SystemListPage.tsx` (TanStack Table com Nome, Descrição, Situação e Acessos abertos; nome com link para o detalhe; filtro ativos/desativados, padrão ativos; "Novo sistema" dentro de `RequireAdmin`) e `web/src/src/features/systems/SystemDetailPage.tsx` (dados do sistema e a tabela de quem tem acesso aberto, com pessoa (link para `/pessoas/:id`), conta e início (FR-008); "Editar", "Desativar" e "Reativar" dentro de `RequireAdmin`; no 409 de "Desativar", mostrar a lista `openGrants` "Revogue estes acessos antes de desativar"). Em `web/src/src/app/router.tsx`, rotas `/sistemas` e `/sistemas/:id`; em `web/src/src/app/Layout.tsx`, item de menu "Sistemas".
- [X] T025 [US1] Criar `web/src/src/features/people/PersonAccessSection.tsx` e incluí-la em `PersonDetailPage.tsx`: "Acessos" (abertos com sistema, conta e início), "Acessos passados" (período e motivo) e as correções à parte, fora do uso real (FR-006, FR-008); "Conceder acesso", "Revogar" e "Corrigir" dentro de `RequireAdmin`
- [X] T026 [P] [US1] Testes Vitest em `web/src/src/features/systems/AccessDialogs.test.tsx`: "Conceder" sem conta não envia; só oferece sistemas ativos; "Corrigir" sem observação não envia; e em `web/src/src/features/people/PersonAccessSection.test.tsx`: acesso corrigido aparece separado dos passados; Viewer não vê os botões

**Checkpoint**: US1 funcional e testável sozinha. É o MVP: responde "a que sistemas a pessoa X tem acesso, com qual conta" (SC-005).

---

## Phase 4: User Story 2 - Conduzir o desligamento por um checklist (Priority: P1)

**Goal**: "Iniciar desligamento" abre o desligamento e gera o checklist ("Ver tarefas" mostra o aberto) sem alterar
nenhum vínculo; o Admin marca, justifica e reabre tarefas; o Viewer só consulta.

**Independent Test**: pessoa com notebook, licença por seat, licença de pacote, acesso ao ERP e
titularidade; "Iniciar desligamento" gera as seis tarefas sem mudar vínculos; marcar e conferir autor e
momento (quickstart, itens 3–6).

### Tests for User Story 2 ⚠️

- [X] T027 [P] [US2] Testes de integração em `api/tests/Deckard.IntegrationTests/Offboarding/OffboardingOpenTests.cs` (CT "Desligamento", cenários 1, 2 e 6 da US2):
  - `POST /api/persons/{id}/offboardings` → 201 com as seis tarefas do teste independente, `label` legível (etiqueta e modelo, nome da licença, `sistema · conta`), `dueDate` do `reduce_seat` = `next_billing_date`, `isOpen = true`, `checklistGeneratedAt` e `openedBy`; contagem de vínculos, concessões e acessos abertos da pessoa idêntica antes e depois (FR-011);
  - segundo `POST` → 200 com o mesmo desligamento (FR-009);
  - dois `POST` simultâneos (`Task.WhenAll`) → um único `offboarding` `open` no banco (R6);
  - pessoa sem nada concedido → checklist vazio e `canComplete = true`;
  - pessoa já desligada (`TestData.OffboardedPersonAsync`) → 409 com "reative-a antes" e nada criado (R7, FR-009);
  - pessoa inexistente → 404;
  - `GET /api/offboardings/{id}` e `GET /api/persons/{id}/offboardings` → 200 para Viewer; `POST` como Viewer → 403.
- [X] T028 [P] [US2] Testes de integração em `api/tests/Deckard.IntegrationTests/Offboarding/OffboardingTaskTests.cs` (cenários 3–5 da US2, FR-013 a FR-016):
  - `resolve` com `done` → `status = done`, `resolvedBy` = UPN, `resolvedAt` = agora fixo;
  - `not_applicable` sem justificativa, com `""` ou `"   "` → 400; com "seat reatribuído a Maria" → 200 com a justificativa gravada;
  - `resolve` em tarefa já resolvida troca a resolução (autor e momento novos);
  - `reopen` → `pending`, justificativa/autor/momento limpos;
  - `resolvedCount`/`taskCount` no detalhe refletem as marcações;
  - `status` fora do enum → 400; tarefa inexistente → 404;
  - tarefa `reduce_seat` de licença manual traz `item.licenseSource = "manual"` (para o aviso de FR-016);
  - Viewer em `resolve`/`reopen` → 403.

### Implementation for User Story 2

- [X] T029 [P] [US2] Criar `api/src/Deckard.Api/Contracts/OffboardingContracts.cs` com os records da CT: `OffboardingSummary`, `TaskItem`, `OffboardingTaskResponse`, `OffboardingDetail` (com `canComplete`), `ResolveTaskRequest`, `CompleteRequest`, `MissingItems` (`pendingTasks`, `itemsWithoutTask`). Em `api/src/Deckard.Api/Contracts/PersonContracts.cs`, acrescentar `offboardedOn?`, `hasOpenOffboarding` nos itens da lista e no detalhe, e `openOffboardingId?` no detalhe (CT "Acréscimos em rotas existentes").
- [X] T030 [P] [US2] Criar `api/src/Deckard.Api/Validation/OffboardingValidators.cs`: `ResolveTaskRequest` (`status` em `done`/`not_applicable`; `justification` obrigatória e não vazia após `Trim` quando `not_applicable`, até 1000); `CompleteRequest` (`effectiveDate` não futura quando informada)
- [X] T031 [US2] Criar `api/src/Deckard.Infrastructure/Data/OffboardingStore.cs` (leitura; registrar em `DependencyInjection.cs`):
  - `LoadOpenItemsAsync(connection, transaction, personId)` estático (usado também na escrita): vínculos de ativo abertos com etiqueta/tipo/modelo, concessões de licença abertas **à pessoa** com `billing`, `next_billing_date` e `source`, acessos abertos com `sistema · conta`, licenças **ativas** com `holder_person_id` = pessoa — monta `OffboardingChecklist.OpenItems`;
  - `GetAsync(offboardingId)`: detalhe com as tarefas, `TaskItem.label`/`isOpen` calculados por `LEFT JOIN` em cada tabela referenciada (titularidade: `isOpen` = licença ainda tem a pessoa como titular), `canComplete` = nenhuma pendente e `MissingTasks` vazio;
  - `ListForPersonAsync(personId)`: resumos de todos os desligamentos da pessoa, mais recente primeiro.
- [X] T032 [US2] Criar `api/src/Deckard.Infrastructure/Data/Offboardings.cs` (escrita; registrar em `DependencyInjection.cs`), começando nesta história por:
  - `OpenAsync(personId, user)`: transação; `UPDLOCK, ROWLOCK` na `person` (404 se não existe); `OffboardingRules.CheckOpen(personIsOffboarded)` → 409; se há aberto, devolve o id com indicador "já existia"; senão insere `offboarding` `open` (`opened_*`, `checklist_generated_at` = agora) e as tarefas de `OffboardingChecklist.MissingTasks(items, [])` com `status = 'pending'`; violação de `ux_offboarding_open` (2601/2627) é tratada como "já existe" e devolve o aberto (R6);
  - `ResolveTaskAsync(taskId, status, justification, user)` e `ReopenTaskAsync(taskId)`: bloqueiam a linha do `offboarding` da tarefa (`UPDLOCK`), aplicam `OffboardingRules.CheckChange`/`CheckResolve`; reabrir limpa `justification`, `resolved_by`, `resolved_at`.
  - Nenhuma dessas operações toca `asset_assignment`, `license_grant`, `access_grant` ou `license` (FR-011).
- [X] T033 [US2] Em `api/src/Deckard.Infrastructure/Data/PersonStore.cs`, acrescentar à lista e ao detalhe, com `OUTER APPLY` sobre `offboarding` (R2): `OffboardedOn` (`effective_date` do `completed` sem `reinstated_at`), `HasOpenOffboarding` e `OpenOffboardingId`; mapear em `PersonEndpoints.cs`
- [X] T034 [US2] Criar `api/src/Deckard.Api/Endpoints/OffboardingEndpoints.cs` com `MapOffboardingEndpoints` e mapear em `Program.cs`: `GET /api/offboardings/{id:long}` (Reader), `POST /api/offboarding-tasks/{taskId:long}/resolve` e `/reopen` (Admin). Em `PersonEndpoints.cs`: `GET /{id:long}/offboardings` (Reader) e `POST /{id:long}/offboardings` (Admin; `Created` quando aberto agora, `Ok` quando já havia, `NotFound`, `Conflict`). Assinaturas exatamente como a CT.
- [X] T035 [P] [US2] Criar `web/src/src/features/offboarding/api.ts`: tipos da CT sem `any`; `offboardingKeys` (`detail(id)`, `forPerson(personId)`); hooks `useOffboarding(id)`, `usePersonOffboardings(personId)`, `useOpenOffboarding()`, `useResolveTask()`, `useReopenTask()`; as mutações invalidam `offboardingKeys` e `personKeys.all`
- [X] T036 [US2] Criar `web/src/src/features/offboarding/OffboardingPage.tsx` (rota `/pessoas/:id/desligamento` em `router.tsx`, mostrando o desligamento aberto da pessoa via `openOffboardingId`): cabeçalho com pessoa, abertura e andamento "resolvidas / total"; tabela de tarefas com tipo, item, prazo (ou "sem data de cobrança" em `reduce_seat` sem `dueDate`), situação, justificativa, autor, momento e "item ainda aberto/encerrado" (FR-016); na tarefa `reduce_seat` com `licenseSource = manual`, aviso "A quantidade da licença será reduzida em 1 no Desligar; não a edite antes."; ações "Executada", "Não se aplica" e "Reabrir" dentro de `RequireAdmin`
- [X] T037 [US2] Criar `web/src/src/features/offboarding/ResolveTaskDialog.tsx` (react-hook-form + zod: justificativa obrigatória em "não se aplica", até 1000) e, em `web/src/src/features/people/PersonDetailPage.tsx`, o botão "Ver tarefas" dentro de `RequireAdmin` (chama `useOpenOffboarding` e navega para `/pessoas/:id/desligamento`); para Viewer, link "Ver desligamento" só quando `hasOpenOffboarding`
- [X] T038 [P] [US2] Testes Vitest em `web/src/src/features/offboarding/OffboardingPage.test.tsx`: andamento "2 / 6"; "não se aplica" sem justificativa não envia; `reduce_seat` sem prazo mostra "sem data de cobrança"; aviso de licença manual aparece; Viewer vê o checklist sem nenhum botão de ação (cenário 6)

**Checkpoint**: US1 e US2 funcionam juntas; o checklist reflete 100% dos itens concedidos (SC-001).

---

## Phase 5: User Story 3 - Concluir o desligamento numa única operação (Priority: P1)

**Goal**: "Atualizar checklist" acrescenta o que falta; "Desligar" só passa com tudo resolvido e
nenhum item sem tarefa e, numa transação, encerra tudo, devolve ativos à reserva, reduz seats manuais
e marca a pessoa como desligada; pessoa desligada não recebe itens.

**Independent Test**: checklist da US2 todo resolvido; conceder um acesso novo; "Desligar" recusado
com o item listado; "Atualizar checklist"; resolver; "Desligar"; conferir vínculos, reserva, disponível
da licença de pacote e pessoa desligada (quickstart, itens 7–11).

### Tests for User Story 3 ⚠️

- [X] T039 [P] [US3] Testes de integração em `api/tests/Deckard.IntegrationTests/Offboarding/OffboardingCompleteTests.cs` (cenários 1–5 da US3, FR-017 a FR-024):
  - tarefa pendente → `complete` 409 com `missing.pendingTasks` listando-a e nada alterado; `canComplete = false`;
  - tudo resolvido + acesso concedido depois da geração → 409 com `missing.itemsWithoutTask` (`kind = revoke_access`, item com sistema e conta), nada alterado;
  - `refresh` → uma tarefa nova; as resolvidas mantêm `status`, `justification`, `resolvedBy`, `resolvedAt`; `checklistGeneratedAt` atualizado; nenhuma tarefa removida;
  - conclusão com sucesso (pessoa com notebook `in_use`, desktop `in_repair`, licença manual por seat quantidade 5 com `reduce_seat` `done`, licença por seat com `reduce_seat` `not_applicable`, licença de pacote, licença `entra`, acesso, titularidade): vínculos de ativo encerrados com `offboarding` e `end_date` = data efetiva; notebook `in_stock` com `asset_status_change`; desktop continua `in_repair` sem detentor; todas as concessões à pessoa (inclusive `entra`) encerradas com `offboarding`; quantidade da licença com `done` = 4 e da com `not_applicable` inalterada; licença de pacote com `available` +1; licença `entra` com quantidade inalterada; acesso encerrado com `offboarding`; titular da licença inalterado; `offboarding` `completed` com `effective_date`, `closed_by`, `closed_at`; `GET /api/persons/{id}` com `offboardedOn` (FR-021, FR-022, FR-022a, SC-002);
  - licença manual por seat com `quantity = 0` e `reduce_seat` `done` → continua 0 (R5);
  - licença manual por seat quantidade 5 cuja concessão o Admin encerrou à mão (`POST /api/license-grants/{id}/end`) antes do `complete`, com `reduce_seat` `done` → quantidade 4 depois do `complete`, e a concessão mantém o `end_reason = removal` original (FR-022a, FR-023);
  - licença `entra` por seat com `reduce_seat` `done` → quantidade inalterada pela conclusão;
  - item encerrado antes da conclusão (devolução registrada antes) → tarefa ainda exigida enquanto pendente; na conclusão o vínculo não é alterado de novo (`closed_at` original preservado) (FR-023);
  - `effectiveDate` futura → 400; anterior ao início de algum item → 409 citando o item; omitida → hoje;
  - falha forçada no último passo da conclusão, no padrão de `AssetLicenseClosingTests.Failure_after_ending_the_grants_applies_nothing`: criar antes do `complete` o gatilho `EXEC('CREATE TRIGGER tr_test_fail ON offboarding AFTER UPDATE AS THROW 50000, ''forced'', 1;')` e removê-lo num `finally` (`DROP TRIGGER tr_test_fail`) → resposta de erro e nada aplicado: vínculos, concessões e acessos abertos, ativo em `in_use`, quantidade original, desligamento `open` (cenário 5);
  - `refresh`/`complete`/`resolve`/`reopen` em desligamento `completed` → 409 (FR-026);
  - `complete` como Viewer → 403.
- [X] T040 [P] [US3] Testes de integração em `api/tests/Deckard.IntegrationTests/Offboarding/OffboardedPersonTests.cs` (FR-030, R7): para pessoa desligada, `POST /api/assets/{id}/assign`, `.../transfer` para ela, `POST /api/licenses/{id}/grants` com `personId` e `POST /api/access-grants` → 409 "Pessoa desligada"; pessoa com desligamento **aberto** → os quatro aceitos e o item aparece como sem tarefa no `complete`
- [X] T041 [P] [US3] Testes de integração em `api/tests/Deckard.IntegrationTests/Sync/OffboardingSyncTests.cs` com `IEntraDirectoryReader` substituído por NSubstitute (padrão de `M365SyncTests`):
  - desligamento aberto, Microsoft 365 removido no Entra, sincronizar → concessão encerrada com `sync`, tarefa `remove_license` continua `pending` e `isOpen = false` (FR-029); depois de resolvida, `complete` não toca a concessão já encerrada;
  - M365 atribuído no Entra depois da geração → sincronizar abre a concessão; `complete` → 409 com item sem tarefa;
  - pessoa desligada, conta reabilitada no Entra, sincronizar → `accountEnabled = true` e `offboardedOn` continua preenchido (FR-028); nenhuma linha de `offboarding` muda;
  - pessoa desligada ainda com M365 no Entra → sincronizar reabre a concessão para ela (003 FR-029), sem erro;
  - desligamento aberto e pessoa removida do Entra (ausente da lista do leitor, tratada como desabilitada pela 001) → sincronizar não altera o `offboarding` nem as tarefas, e `resolve`/`refresh`/`complete` continuam funcionando normalmente (Edge Cases).

### Implementation for User Story 3

- [X] T042 [US3] Em `api/src/Deckard.Infrastructure/Data/Offboardings.cs`, acrescentar `RefreshAsync(offboardingId)`: bloqueia o `offboarding`, `CheckChange`, carrega itens (`OffboardingStore.LoadOpenItemsAsync`) e tarefas existentes, insere só `MissingTasks`, atualiza `checklist_generated_at`; nunca altera tarefa existente (FR-017)
- [X] T043 [US3] Em `api/src/Deckard.Infrastructure/Data/Offboardings.cs`, acrescentar `CompleteAsync(offboardingId, effectiveDate, user)` exatamente nos passos de R5, numa única `Db.InTransactionAsync` com `commitWhen` só no sucesso (retry da transação inteira):
  1. `UPDLOCK, ROWLOCK` no `offboarding`, exige `open`;
  2. lê os itens abertos e bloqueia, em ordem de id, `asset` e depois `license` envolvidos;
  3. `UPDLOCK` na `person`; relê itens e tarefas; pendentes ou `MissingTasks` não vazio → devolve conflito com a lista (sem gravar);
  4. `OffboardingRules.CheckEffectiveDate` → conflito citando o item;
  5. encerra `asset_assignment` abertos com `offboarding`, `end_date` = data efetiva; ativo `in_use` → `in_stock` com `asset_status_change`; `in_repair` permanece;
  6. encerra todas as `license_grant` abertas com `person_id` = pessoa (manual e `entra`) com `offboarding`;
  7. `UPDATE license SET quantity = CASE WHEN quantity > 0 THEN quantity - 1 ELSE 0 END, updated_at = @Now` uma vez por tarefa `reduce_seat` `done` do desligamento, na licença `source = 'manual'` da concessão referenciada (`license_grant.license_id`), **independentemente de a concessão ter sido encerrada no passo 6 ou antes** (FR-022a, achado U1); agregar por licença (`quantity - COUNT(tarefas)`, com piso 0) para fazer um único `UPDATE` por licença;
  8. encerra `access_grant` abertos com `offboarding`;
  9. `offboarding` → `completed`, `effective_date`, `closed_by`, `closed_at`.
  Todos os `UPDATE` com `WHERE end_date IS NULL`. Introduzir em `WriteResult` (ou num resultado próprio de `CompleteAsync`) o transporte da lista de pendências para o endpoint, sem quebrar os usos existentes de `WriteResult`.
- [X] T044 [US3] Recusa de itens para pessoa desligada (R6, R7), lendo a pessoa com `UPDLOCK` como **última** linha bloqueada e calculando `personIsOffboarded` pela consulta de R2:
  - `api/src/Deckard.Core/Assets/AssetRules.cs`: `Assign` e `Transfer` recebem `bool personIsOffboarded` e recusam com a constante nova `OffboardedPerson` = "Pessoa desligada não pode receber ativos. Reative-a antes."; atualizar `api/tests/Deckard.UnitTests/Assets/AssetRulesTests.cs` com os casos novos;
  - `api/src/Deckard.Core/Licenses/LicenseRules.cs`: `GrantTargetState` ganha `PersonIsOffboarded` (padrão `false` para ativo) e `CheckGrant` recusa alvo pessoa desligada com "Pessoa desligada não pode receber licenças. Reative-a antes."; atualizar `api/tests/Deckard.UnitTests/Licenses/LicenseRulesTests.cs`;
  - `api/src/Deckard.Infrastructure/Data/AssetMovements.cs`: `PersonSql` com `UPDLOCK, ROWLOCK` e o `EXISTS` de R2, lida depois do bloqueio do ativo que já existe em `RunAsync`; `AssignAsync`/`TransferAsync` passam o dado às regras. `AddPastAssignmentAsync` **não** recusa pessoa desligada (histórico, Edge Cases e R6);
  - `api/src/Deckard.Infrastructure/Data/LicenseGrants.cs` (achado I1): em `GrantAsync` com alvo pessoa, **mover a leitura da pessoa para depois de `LockLicenseSql`**, para que a ordem seja licença → pessoa (R6), e só então ler `PersonSql` com `UPDLOCK, ROWLOCK` e o `EXISTS` de R2; o caminho de alvo ativo continua ativo → licença;
  - a sincronização (`EntraSyncService`) não passa por essas regras e não muda;
  - acrescentar a `OffboardedPersonTests` (T040) um caso de vínculo retroativo (`POST /api/assets/{id}/past-assignments`) para pessoa desligada → aceito.
- [X] T045 [US3] Em `api/src/Deckard.Api/Endpoints/OffboardingEndpoints.cs`, acrescentar `POST /api/offboardings/{id:long}/refresh` e `/complete` (Admin, `Results<...>` da CT). A recusa com pendências é `TypedResults.Conflict(ProblemDetails)` com `Extensions["missing"] = MissingItems` (R9); as demais recusas, `ProblemDetails` pt-BR sem extensão.
- [X] T046 [US3] Em `web/src/src/features/offboarding/api.ts`, acrescentar `useRefreshChecklist()` e `useCompleteOffboarding()`; o sucesso de `complete` invalida pessoas, ativos (`assetKeys.all`), licenças (`licenseKeys.all`), sistemas (`systemKeys.all`) e desligamentos (R10); o 409 expõe `missing` tipado
- [X] T047 [US3] Em `web/src/src/features/offboarding/OffboardingPage.tsx`, botões "Atualizar checklist" e "Desligar" (este desabilitado enquanto `!canComplete`, FR-018) dentro de `RequireAdmin`; criar `web/src/src/features/offboarding/CompleteDialog.tsx` com a data efetiva (padrão hoje, sem futuro) e, no 409, a lista "Tarefas pendentes" e "Itens sem tarefa" vinda de `missing`, com o atalho "Atualizar checklist"
- [X] T048 [US3] Em `web/src/src/features/people/PersonDetailPage.tsx`, quando `offboardedOn`: selo "Desligada em dd/MM/yyyy", "Ver tarefas" oculto (R10, FR-009) e diálogos de entrega de ativo, concessão de licença e concessão de acesso não oferecidos para ela (o 409 da API continua sendo a garantia)
- [X] T049 [P] [US3] Testes Vitest em `web/src/src/features/offboarding/CompleteDialog.test.tsx`: "Desligar" desabilitado com tarefa pendente; 409 com `missing` mostra o item sem tarefa e o atalho "Atualizar checklist"; data futura não envia; e em `web/src/src/features/people/PersonDetailPage.test.tsx`: pessoa desligada mostra o selo e não mostra "Ver tarefas"

**Checkpoint**: US1–US3 funcionando; SC-002 e SC-003 verificados pelos testes de integração.

---

## Phase 6: User Story 4 - Cancelar um desligamento e reativar uma pessoa desligada (Priority: P2)

**Goal**: cancelar desligamento aberto sem alterar nada; reativar pessoa desligada sem reabrir nada;
lista de pessoas com indicação e filtro de situação; histórico de desligamentos na pessoa.

**Independent Test**: abrir e cancelar um desligamento e conferir vínculos inalterados; desligar outra
pessoa, reabilitá-la no Entra, sincronizar, conferir que continua desligada e reativá-la (quickstart,
itens 12 e 13).

### Tests for User Story 4 ⚠️

- [X] T050 [P] [US4] Testes de integração em `api/tests/Deckard.IntegrationTests/Offboarding/OffboardingCancelReinstateTests.cs` (cenários 1, 2 e 4 da US4, FR-025 a FR-027):
  - `cancel` com tarefas resolvidas → `cancelled` com `closed_by`/`closed_at`; vínculos, concessões, acessos e tarefas inalterados; aparece em `GET /api/persons/{id}/offboardings` com o checklist em `GET /api/offboardings/{id}`;
  - depois de cancelar, `POST /api/persons/{id}/offboardings` → 201 com novo desligamento gerado a partir do estado atual;
  - `cancel` de desligamento já `cancelled`/`completed` → 409;
  - `reinstate` de pessoa desligada → 200, `offboardedOn = null`, `reinstated_by`/`reinstated_at` gravados no desligamento concluído; nenhum vínculo reaberto; depois disso entrega de ativo, concessão de licença e acesso → 201; e abrir novo desligamento → 201;
  - `reinstate` de pessoa não desligada → 409;
  - `GET /api/persons` traz `offboardedOn` e `hasOpenOffboarding` corretos para pessoa desligada, com desligamento aberto e sem nada (FR-032);
  - Viewer em `cancel`/`reinstate` → 403.

### Implementation for User Story 4

- [X] T051 [US4] Em `api/src/Deckard.Infrastructure/Data/Offboardings.cs`, acrescentar `CancelAsync(offboardingId, user)` (bloqueia, `CheckChange`, `status = 'cancelled'`, `closed_*`; nada mais) e `ReinstateAsync(personId, user)` (`UPDLOCK` na `person`, localiza o `completed` sem `reinstated_at`, `OffboardingRules.CheckReinstate(isOffboarded)`, grava `reinstated_by`/`reinstated_at`; não toca vínculos)
- [X] T052 [US4] Em `api/src/Deckard.Api/Endpoints/OffboardingEndpoints.cs`, `POST /api/offboardings/{id:long}/cancel` (Admin); em `PersonEndpoints.cs`, `POST /{id:long}/reinstate` (Admin, `Results<Ok<PersonDetail>, NotFound<ProblemDetails>, Conflict<ProblemDetails>>`)
- [X] T053 [US4] Frontend: em `web/src/src/features/offboarding/api.ts`, `useCancelOffboarding()` e `useReinstatePerson()` (invalidam pessoas e desligamentos); em `OffboardingPage.tsx`, "Cancelar desligamento" com confirmação dentro de `RequireAdmin`; em `PersonDetailPage.tsx`, "Reativar no Deckard" com confirmação para pessoa desligada, e a seção "Desligamentos" com os concluídos e cancelados (situação, datas, autor, andamento, link para o checklist em modo somente leitura) (FR-031, SC-006)
- [X] T054 [US4] Em `web/src/src/features/people/PeopleListPage.tsx`, coluna/selo "Desligada" e "Desligamento aberto" e filtro de situação (todas, desligadas, com desligamento aberto, ativas no Deckard) (FR-032)
- [X] T055 [P] [US4] Testes Vitest em `web/src/src/features/people/PeopleListPage.test.tsx`: filtro "desligadas" mostra só a pessoa com `offboardedOn`; filtro "com desligamento aberto" usa `hasOpenOffboarding`; selos aparecem

**Checkpoint**: todas as histórias funcionando de forma independente.

---

## Phase 7: Polish & Cross-Cutting Concerns

- [X] T056 [P] Revisar o código novo contra as regras do `CLAUDE.md`: nenhum valor interpolado em SQL; nenhum `DELETE` fora da limpeza de testes; nenhuma chamada nova ao Graph; nenhum `any` no TypeScript; textos de interface em pt-BR e identificadores, comentários e logs em inglês; todo endpoint novo com `Results<...>`/`TypedResults`
- [X] T057 [P] Atualizar `api/src/Deckard.Api/Deckard.Api.http` com exemplos das rotas novas (sistemas, acessos, desligamento, tarefas, conclusão, cancelamento, reativação)
- [X] T058 Rodar o aceite automatizado (R11): `dotnet test api/Deckard.slnx` e `cd web/src && npm run lint && npx tsc --noEmit -p tsconfig.app.json && npx vitest run && npm run build`, todos verdes
- [ ] T059 Executar o roteiro manual de `specs/004-acessos-desligamento/quickstart.md` em dev, com as contas Admin, Viewer e sem papel, itens 1–14 (incluindo 10a), e registrar qualquer divergência como tarefa nova antes de concluir. Cronometrar o tempo de uso do sistema do item 3 ao item 9 (sem o tempo das ações fora dele) e registrá-lo; acima de 10 minutos, SC-004 não é atendido e vira tarefa nova

---

## Phase 8: Ajuste pós-quickstart (Session 2026-11-27)

**Goal**: ver as tarefas não abre desligamento. "Iniciar desligamento" é a ação explícita do Admin;
"Ver tarefas" só leva ao checklist do desligamento aberto (FR-009). A API não muda: o POST de
abertura continua devolvendo o aberto quando já existe.

- [X] T060 Atualizar spec.md (Clarifications 2026-11-27, US2, US4 cenário 2, FR-009), plan.md, research.md (R10), quickstart.md (itens 3, 4, 10a, 13) e `deckard-sdd.md`, trocando a abertura por "Iniciar desligamento"; ajustar os comentários que citam "Ver tarefas" em `PersonEndpoints.cs`, `Deckard.Api.http`, `OffboardingOpenTests.cs` e `features/offboarding/api.ts`
- [X] T061 Em `web/src/src/features/people/PersonDetailPage.tsx`: sem desligamento aberto e não desligada, botão "Iniciar desligamento" dentro de `RequireAdmin` com `ConfirmDialog` (chama `useOpenOffboarding` e navega para `/pessoas/:id/desligamento`); com desligamento aberto, link "Ver tarefas" para qualquer leitor, no lugar de "Ver desligamento"; desligada, nenhum dos dois. Testes em `PersonDetailPage.test.tsx` para os três estados e para a confirmação
- [X] T062 Rodar o aceite automatizado de T058 de novo, todos verdes; T059 passa a seguir o roteiro com o fluxo novo

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: sem dependências.
- **Foundational (Phase 2)**: depende de T001; bloqueia todas as histórias. T002 e T003 antes de T004–T008; T009/T010 antes de T011–T013.
- **US1 (Phase 3)**: depende da Phase 2. É o MVP.
- **US2 (Phase 4)**: depende da Phase 2 e de T019/T020 da US1 (o checklist inclui acessos e os testes concedem acessos pela API).
- **US3 (Phase 5)**: depende da US2 (desligamento aberto e tarefas).
- **US4 (Phase 6)**: depende da US3 (reativar exige pessoa desligada; cancelar só precisa da US2).
- **Polish (Phase 7)**: depende das histórias concluídas.

### Within Each User Story

- Testes primeiro, falhando; depois contratos/validadores → stores → endpoints → frontend.
- `OffboardingStore.LoadOpenItemsAsync` (T031) antes de `Offboardings` (T032, T042, T043).
- `AssetRules`/`LicenseRules` (T044) mudam assinaturas públicas: atualizar os testes de unidade na mesma tarefa.

### Parallel Opportunities

- Phase 2: T002 e T003 juntos; T005–T007 em paralelo depois de T003; T009–T014 em paralelo entre si.
- US1: T015 e T016 em paralelo; T017, T018 e T022 em paralelo.
- US2: T027 e T028 em paralelo; T029, T030 e T035 em paralelo.
- US3: T039, T040 e T041 em paralelo.
- `OffboardingPage.tsx` é tocado em T036, T047 e T053: serializar.

---

## Parallel Example: User Story 1

```text
# Testes da US1 juntos:
T015 AccessSystemEndpointsTests.cs
T016 AccessGrantTests.cs

# Contratos, validadores e cliente juntos:
T017 AccessContracts.cs
T018 AccessValidators.cs
T022 features/systems/api.ts
```

## Parallel Example: User Story 3

```text
T039 OffboardingCompleteTests.cs
T040 OffboardedPersonTests.cs
T041 OffboardingSyncTests.cs
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Phase 1 e Phase 2 (schema `0003`, enums, regras puras).
2. Phase 3 (US1).
3. **Parar e validar**: itens 1, 2 e 14 do quickstart em dev.

### Incremental Delivery

1. US1 → catálogo e acessos (MVP).
2. US2 → abrir desligamento e conduzir o checklist (ainda sem concluir).
3. US3 → atualizar e concluir; pessoa desligada não recebe itens.
4. US4 → cancelar, reativar, lista e histórico.
5. Polish → aceite automatizado e roteiro manual do quickstart. Publicação em produção: 006.

---

## Notes

- [P] = arquivos diferentes, sem dependência de tarefa incompleta.
- Uma tarefa por vez, na ordem (CLAUDE.md). Ambiguidade ou conflito com a constitution: parar e perguntar.
- `0003_access_offboarding.sql` não é editado depois de aplicado em algum banco; correção = `0004_*.sql`.
- Commit só quando o responsável pedir.
