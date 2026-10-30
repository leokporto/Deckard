---

description: "Task list for 003-licencas"
---

# Tasks: Licenças

**Input**: Design documents from `specs/003-licencas/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/http-api.md, quickstart.md

**Tests**: incluídos. A constitution (XII) exige testes de integração contra SQL Server real para regras
que dependem do banco, e o quickstart define a cobertura esperada. Regras puras de `Deckard.Core` têm
testes de unidade. Em cada história, os testes vêm antes da implementação e devem falhar primeiro.

**Escopo de ambiente**: só desenvolvimento (R13). Nenhuma tarefa mexe em `Dockerfile`,
`compose.prod.yaml`, `deploy/` ou banco de produção; isso é da 006.

**Organization**: tarefas agrupadas por história de usuário (spec.md), para que cada uma seja
implementável e testável de forma independente.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: pode rodar em paralelo (arquivos diferentes, sem dependência de tarefa incompleta)
- **[Story]**: história de usuário (US1–US5)

## Path Conventions

- Backend: `api/src/Deckard.*/`, testes em `api/tests/Deckard.*Tests/`
- Frontend: raiz npm em `web/src/`, código em `web/src/src/`
- Referências: DM = data-model.md, CT = contracts/http-api.md, R# = research.md, FR-### = spec.md

---

## Phase 1: Setup

**Purpose**: confirmar que a base da 001 está verde antes de qualquer mudança.

- [X] T001 Verificar a linha de base: `docker compose up -d db` fica `healthy`, `dotnet test api/Deckard.slnx` passa e `cd web/src && npm run lint && npx tsc --noEmit -p tsconfig.app.json && npx vitest run` passa, sem nenhuma alteração de código

---

## Phase 2: Foundational (pré-requisitos bloqueantes)

**Purpose**: schema aditivo, enums, regras puras, mensagens de constraint e infraestrutura de teste.

**⚠️ CRITICAL**: nenhuma história começa antes do fim desta fase.

### Domínio e schema

- [X] T002 [P] Criar os enums em `api/src/Deckard.Core/Licenses/` (DM "Enums"), um arquivo por enum, valores em PascalCase que o `EnumText` converte para o snake_case do banco: `LicenseKind.cs` (`License`, `Package`), `LicenseMetric.cs` (`PerPerson`, `PerDevice`, `PerCore`, `Shared`), `LicenseOrigin.cs` (`Oem`, `Retail`, `Volume`, `Subscription`, `PartnerBenefit`, `VsSubscription`), `LicenseBilling.cs` (`IncludedInPackage`, `FixedCost`, `PerSeat`), `CostPeriod.cs` (`Monthly`, `Yearly`, `OneTime`), `LicenseSource.cs` (`Manual`, `Entra`), `GrantEndReason.cs` (`Removal`, `AssetRetired`, `AssetLost`, `LicenseDeactivated`, `Sync`, `Correction`)
- [X] T003 Escrever `api/src/Deckard.Migrator/Scripts/0002_licenses.sql` em T-SQL compatível com SQL Server 2017 (sem `GREATEST`/`LEAST`), schema `dbo`, sem `GO`, **só aditivo** (R1; não editar `0001_initial_schema.sql`):
  - Tabela `license` exatamente como DM "license": `id bigint IDENTITY(1,1)` (`pk_license`); `kind nvarchar(30) NOT NULL` com `CHECK (kind IN ('license','package'))`; `parent_id bigint NULL` (`fk_license_parent` → `license(id)`); `name nvarchar(200) NOT NULL` com `ck_license_name` (`LEN(name) BETWEEN 1 AND 200`); `vendor nvarchar(200) NULL`; `metric nvarchar(30) NULL` (`per_person`, `per_device`, `per_core`, `shared`); `quantity int NULL`; `origin nvarchar(30) NULL` (`oem`, `retail`, `volume`, `subscription`, `partner_benefit`, `vs_subscription`); `billing nvarchar(30) NULL` (`included_in_package`, `fixed_cost`, `per_seat`); `start_date date NULL`; `end_date date NULL`; `next_billing_date date NULL`; `cost decimal(12,2) NULL`; `cost_period nvarchar(30) NULL` (`monthly`, `yearly`, `one_time`); `contract nvarchar(200) NULL`; `portal_url nvarchar(500) NULL`; `holder_person_id bigint NULL` (`fk_license_holder` → `person(id)`); `dev_test_only bit NOT NULL DEFAULT 0`; `is_active bit NOT NULL DEFAULT 1`; `source nvarchar(30) NOT NULL DEFAULT 'manual'` (`manual`, `entra`); `sku_part_number nvarchar(100) NULL`; `sku_id uniqueidentifier NULL`; `notes nvarchar(max) NULL`; `created_at`, `updated_at datetimeoffset(3) NOT NULL`
  - Constraints de `license` com estes nomes exatos: `ck_license_kind`, `ck_license_metric`, `ck_license_origin`, `ck_license_billing`, `ck_license_cost_period`, `ck_license_source` (valores dos enums); `ck_license_kind_fields` (`kind = 'package'` ⇒ `parent_id`, `metric`, `quantity` nulos; `kind = 'license'` ⇒ `metric IS NOT NULL`); `ck_license_parent_not_self` (`parent_id <> id`); `ck_license_included_needs_parent` (`billing <> 'included_in_package' OR parent_id IS NOT NULL`, tratando `billing` nulo como aceito); `ck_license_oem_metric` (`origin <> 'oem' OR metric IN ('per_device','per_core')`, nulos aceitos); `ck_license_quantity` (`quantity IS NULL OR quantity >= 0`); `ck_license_dates` (`end_date IS NULL OR start_date IS NULL OR end_date >= start_date`); `ck_license_cost` (`cost IS NULL OR (cost >= 0 AND cost_period IS NOT NULL)`); `ck_license_source_entra` (`source <> 'entra' OR (sku_part_number IS NOT NULL AND sku_id IS NOT NULL)`); `ck_license_source_manual` (`source <> 'manual' OR (sku_part_number IS NULL AND sku_id IS NULL)`)
  - Índices de `license`: `ux_license_sku_part_number` (`sku_part_number`) `WHERE sku_part_number IS NOT NULL`; `ix_license_parent` (`parent_id`); `ix_license_holder` (`holder_person_id`)
  - Tabela `license_grant` exatamente como DM "license_grant": `id bigint IDENTITY(1,1)` (`pk_license_grant`); `license_id bigint NOT NULL` (`fk_license_grant_license`); `person_id bigint NULL` (`fk_license_grant_person`); `asset_id bigint NULL` (`fk_license_grant_asset`); `units int NULL`; `source nvarchar(30) NOT NULL` (`ck_license_grant_source`); `start_date date NOT NULL`; `end_date date NULL`; `end_reason nvarchar(30) NULL` (`ck_license_grant_end_reason`: `removal`, `asset_retired`, `asset_lost`, `license_deactivated`, `sync`, `correction`); `note nvarchar(max) NULL`; `created_by nvarchar(320) NOT NULL`; `created_at datetimeoffset(3) NOT NULL`; `closed_by nvarchar(320) NULL`; `closed_at datetimeoffset(3) NULL`
  - Constraints de `license_grant`: `ck_license_grant_one_target` (`(CASE WHEN person_id IS NOT NULL THEN 1 ELSE 0 END) + (CASE WHEN asset_id IS NOT NULL THEN 1 ELSE 0 END) = 1`); `ck_license_grant_end` (`end_date`, `end_reason`, `closed_by`, `closed_at` todos nulos ou todos preenchidos, igual a `ck_asset_assignment_end`); `ck_license_grant_dates` (`end_date IS NULL OR end_date >= start_date`); `ck_license_grant_units` (`units IS NULL OR units > 0`); `ck_license_grant_correction_note` (`end_reason <> 'correction' OR note IS NOT NULL`, nulos aceitos)
  - Índices de `license_grant`: `ux_license_grant_open_person` (`license_id, person_id`) `WHERE end_date IS NULL AND person_id IS NOT NULL`; `ux_license_grant_open_asset` (`license_id, asset_id`) `WHERE end_date IS NULL AND asset_id IS NOT NULL`; `ix_license_grant_person` (`person_id`); `ix_license_grant_asset` (`asset_id`); `ix_license_grant_license_start` (`license_id, start_date`)
  - `ALTER TABLE dbo.sync_run ADD` `licenses_created`, `licenses_updated`, `licenses_deactivated`, `grants_opened`, `grants_closed`, todas `int NOT NULL` com default nomeado `df_sync_run_<coluna>` = 0
  - View `dbo.v_license_usage` (DM "v_license_usage"; `CREATE VIEW` precisa ser o único comando do lote: executar via `EXEC(N'CREATE VIEW ...')`): uma linha por `license`, colunas `license_id`, `consumed` (`per_core`: `SUM(units)` das concessões com `end_date IS NULL`; demais métricas: `COUNT` delas; `package`: `NULL`; licença sem concessão aberta: 0), `available` (`quantity - consumed` em `per_person`, `per_device`, `per_core` com `quantity` não nula; `NULL` em `shared` e em `package`), `effective_end_date` (`COALESCE(l.end_date, p.end_date)` com `LEFT JOIN license p ON p.id = l.parent_id`), `end_date_inherited` (`bit`: 1 quando `l.end_date IS NULL AND p.end_date IS NOT NULL`), `over_allocated` (`bit`: 1 quando `available < 0`), `unassigned_paid_seats` (`available` quando `billing = 'per_seat' AND available > 0`; senão 0)
- [X] T004 Atualizar a limpeza entre testes em `api/tests/Deckard.IntegrationTests/Infrastructure/SqlServerFixture.cs` respeitando as FKs: `DELETE FROM license_grant;` e `DELETE FROM license WHERE parent_id IS NOT NULL; DELETE FROM license;` **antes** de `asset_assignment`/`asset`/`person`
- [X] T005 [P] Acrescentar em `api/tests/Deckard.IntegrationTests/Infrastructure/TestData.cs` (SQL direto, mesmo estilo dos métodos existentes, `Now` fixo): `LicenseAsync(string name, string metric = "per_person", int? quantity = 1, string? origin = null, string? billing = null, long? parentId = null, DateOnly? endDate = null, bool isActive = true, bool devTestOnly = false, long? holderPersonId = null, DateOnly? nextBillingDate = null)`, `PackageAsync(string name, DateOnly? endDate = null)`, `EntraLicenseAsync(string skuPartNumber, Guid skuId, int quantity, string name)`, `GrantAsync(long licenseId, long? personId = null, long? assetId = null, int? units = null, DateOnly? start = null, string source = "manual")` e `ServerAsync(string tag, string type = "physical_server", int? cpuCores = null, long? hostAssetId = null, string environment = "production")`, todos devolvendo o `id`
- [X] T006 [P] Estender `api/tests/Deckard.IntegrationTests/Data/TypeMappingTests.cs`: ida e volta de cada valor dos sete enums novos de T002 via `EnumText.Of`/`Parse` gravando em `license`/`license_grant` (conferir no banco o texto snake_case, ex. `partner_benefit`, `included_in_package`, `license_deactivated`) e de `decimal(12,2)` em `license.cost`
- [X] T007 [P] Testes de schema em `api/tests/Deckard.IntegrationTests/Licenses/LicenseSchemaTests.cs`, com SQL direto: concessão com pessoa e ativo, ou com nenhum → violação de `ck_license_grant_one_target`; segunda concessão aberta da mesma licença ao mesmo alvo → `ux_license_grant_open_person`/`ux_license_grant_open_asset`, e duas concessões abertas da mesma licença a alvos diferentes → aceitas; pacote com `metric` → `ck_license_kind_fields`; `billing = 'included_in_package'` sem pai → `ck_license_included_needs_parent`; OEM `per_person` → `ck_license_oem_metric`; `entra` sem `sku_part_number` → `ck_license_source_entra`; dois `sku_part_number` iguais → `ux_license_sku_part_number`; `sync_run` antiga lê zero nas cinco colunas novas
- [X] T008 Acrescentar em `api/src/Deckard.Api/Errors/ConstraintMessages.cs` mensagens pt-BR para `ux_license_grant_open_person` ("Esta licença já está concedida a esta pessoa."), `ux_license_grant_open_asset` ("Esta licença já está concedida a este ativo."), `ux_license_sku_part_number`, `ck_license_grant_one_target` ("Informe exatamente um alvo: uma pessoa ou um ativo."), `ck_license_kind_fields`, `ck_license_included_needs_parent`, `ck_license_oem_metric`, `ck_license_cost`, `ck_license_dates`, `ck_license_grant_dates`, `ck_license_grant_units`

### Regras puras (R5, R9)

- [X] T009 [P] Testes de unidade em `api/tests/Deckard.UnitTests/Licenses/LicenseRulesTests.cs` para T011:
  - alvo × métrica (FR-004): `PerPerson` aceita pessoa e recusa ativo; `PerDevice`/`PerCore` aceitam ativo e recusam pessoa; `Shared` aceita os dois;
  - `units`: obrigatório e > 0 em `PerCore`, recusado se informado nas outras métricas;
  - recusas de FR-019: pacote, licença desativada, licença `Entra` (concessão manual), ativo `Retired`/`Lost`, pessoa manual desativada;
  - aceitos: pessoa `Entra` com `accountEnabled = false` e licença com `end_date` no passado;
  - OEM preso (FR-026): sem concessão anterior → aceita; concessão anterior ao mesmo ativo encerrada por `Removal` → aceita para o mesmo ativo e recusada para outro; todas as anteriores `Correction` → aceita para outro ativo;
  - desativação (FR-011, R9): recusada para `Entra` e para pacote com filhas ativas, aceita para pacote sem filhas ativas;
  - pai (FR-008): pai inexistente, não-pacote ou desativado → recusado; pacote com `parentId` → recusado.
- [X] T010 [P] Testes de unidade em `api/tests/Deckard.UnitTests/Licenses/LicenseEditRulesTests.cs` para T012:
  - licença `Manual` sem concessão aberta aceita mudar métrica e origem;
  - com concessão aberta, mudar métrica ou origem → recusado com a mensagem de FR-005a, e mudar só custo → aceito;
  - licença `Entra`: mudar nome, fornecedor, quantidade, métrica ou origem → recusado com a mensagem de R9; mudar pacote de origem, cobrança, datas, próxima cobrança, custo, periodicidade, contrato, link, titular, `devTestOnly` ou observações → aceito;
  - OEM com métrica `PerPerson` → recusado.
- [X] T011 [P] Criar `api/src/Deckard.Core/Licenses/LicenseRules.cs` (estático, sem I/O, padrão de `AssetRules`): `CheckGrant(...)`, `CheckOemBinding(long targetAssetId, IReadOnlyCollection<(long AssetId, GrantEndReason? EndReason)> previousGrants)`, `CheckDeactivate(LicenseSource, LicenseKind, int activeChildren)` e `CheckParent(...)`, devolvendo `null` quando aceito ou a mensagem pt-BR de recusa; mensagens como constantes públicas na classe, por exemplo:
  - "Licença por pessoa só pode ser concedida a pessoas."
  - "Licença por dispositivo ou por core só pode ser concedida a ativos."
  - "Pacotes não recebem concessões; conceda cada licença do pacote."
  - "Licença desativada não pode ser concedida."
  - "Esta licença OEM pertence a outro ativo."
  - "Pacote com licenças ativas não pode ser desativado."
  - "Licenças do Entra ID são atualizadas só pela sincronização."
- [X] T012 [P] Criar `api/src/Deckard.Core/Licenses/LicenseEditRules.cs` (padrão de `PersonEditRules.CheckUpdate`): `CheckUpdate(LicenseSource source, bool hasOpenGrants, LicenseFields current, LicenseFields requested)`, com `LicenseFields` um `record` dos campos editáveis, devolvendo `null` ou a mensagem pt-BR. Mensagens:
  - FR-005a: "Métrica e origem só podem ser alteradas sem concessões abertas. Encerre as concessões antes."
  - R9: "Nome, fornecedor, quantidade, métrica e origem de licenças do Entra ID não podem ser editados no Deckard."
  - "Licença OEM deve ser por dispositivo ou por core."
- [X] T013 [P] Acrescentar em `web/src/src/lib/format.ts` os rótulos pt-BR dos sete enums (DM "Enums", coluna "Rótulos pt-BR"), no mesmo padrão dos rótulos existentes, e um `formatCurrency(value: number)` em BRL (`Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })`) se ainda não existir

**Checkpoint**: `dotnet run --project api/src/Deckard.Migrator` aplica `0002` no banco de dev; `dotnet test` passa com os testes de schema e de regras.

---

## Phase 3: User Story 1 - Cadastrar licenças e conceder a pessoas e ativos (Priority: P1) 🎯 MVP

**Goal**: cadastro, edição e desativação de licenças; conceder, encerrar e corrigir concessões; consumo e
disponível calculados com sobrealocação sinalizada; desativar/perder ativo encerra as concessões dele.

**Independent Test**: licença por pessoa com quantidade 2, por core com 16 e compartilhada; conceder,
encerrar e conceder de novo; conferir consumo, disponível, sinal e histórico; desativar um notebook com
OEM e antivírus (quickstart, US1).

### Tests for User Story 1 ⚠️

- [X] T014 [P] [US1] Testes de integração em `api/tests/Deckard.IntegrationTests/Licenses/LicenseEndpointsTests.cs` (CT "Licenças"):
  - `POST /api/licenses` cria licença `manual` → 201 com `usage`;
  - 400 `ValidationProblem` para cada regra de validação da CT: nome vazio ou > 200, licença sem `metric`, `quantity` negativa ou ausente fora de `shared`, OEM `per_person`, `included_in_package` sem `parentId`, `per_seat` sem `nextBillingDate`, `endDate < startDate`, `cost` sem `costPeriod`, `portalUrl` não http(s);
  - 409 com titular inexistente;
  - `PUT` mudando métrica com concessão aberta → 409 com a mensagem de FR-005a; sem concessão → 200;
  - `GET /api/licenses` e `GET /api/licenses/{id}` (404 inexistente);
  - `deactivate` encerra as concessões abertas com `license_deactivated` (FR-025) e `reactivate` não as reabre;
  - Viewer em `POST`/`PUT`/`deactivate` → 403 e em `GET` → 200 com `cost`, `contract` e `portalUrl` preenchidos (FR-039);
  - sem papel → 403.
- [X] T015 [P] [US1] Testes de integração em `api/tests/Deckard.IntegrationTests/Licenses/LicenseGrantTests.cs` (CT "Concessões", cenários 1–10 e 12 da US1):
  - quantidade 2 concedida a 2 pessoas → `consumed = 2`, `available = 0`; a 3ª → 201 com `available = -1` e `overAllocated = true`;
  - por core 16: servidor com `units = 16` → `available = 0`, outro com 8 → `available = -8`;
  - compartilhada a 3 pessoas → `consumed = 3`, `available = null`;
  - encerrar com `endDate` → concessão em `closedGrants` com `removal`, `closedBy` e `closedAt`, e `available` sobe;
  - mesma licença ao mesmo alvo aberta → 409 com a mensagem de `ux_license_grant_open_person`;
  - pessoa e ativo juntos, ou nenhum → 400;
  - `units` ausente em `per_core` ou presente em `per_person` → 400;
  - data de início futura → 400; encerramento antes do início → 409; período sobreposto a concessão encerrada → 409;
  - correção → `end_date = start_date`, `end_reason = correction`, nota obrigatória (400 sem nota), fora do consumo;
  - por pessoa a notebook → 409; por dispositivo a pessoa → 409;
  - OEM concedida a N1, encerrada por remoção, concedida a N2 → 409, e a N1 de novo → 201; OEM com só correções anteriores → 201 em N2;
  - licença desativada, pacote, ativo `retired` e pessoa manual desativada → 409;
  - pessoa Entra desabilitada e licença vencida → 201;
  - encerrar concessão já encerrada → 409;
  - Viewer em `grants`/`end`/`correction` → 403.
- [X] T016 [P] [US1] Testes de integração em `api/tests/Deckard.IntegrationTests/Assets/AssetLicenseClosingTests.cs` (R7, FR-024, FR-026, SC-008):
  - notebook com OEM e antivírus por dispositivo, `POST /api/assets/{id}/status` para `retired`: as duas concessões são encerradas com `asset_retired`, a OEM fica `is_active = 0` e o antivírus volta a ter `available = 1`;
  - o mesmo para `lost` (motivo `asset_lost`) e pelo caminho `POST /api/assets/{id}/return` com estado-alvo desativado/perdido;
  - `in_repair` não altera concessões;
  - data efetiva anterior ao início de uma concessão → `end_date` = início da concessão;
  - falha forçada depois do encerramento das concessões (por exemplo, estado inválido) não deixa nada aplicado.

### Implementation for User Story 1

- [X] T017 [P] [US1] Criar `api/src/Deckard.Api/Contracts/LicenseContracts.cs` com os records da CT: `LicenseUsage`, `LicenseListItem`, `LicenseRef`, `GrantTarget`, `LicenseGrantResponse` (o `LicenseGrant` da CT), `LicenseHolder`, `LicenseChild`, `LicenseDetail`, `CreateLicenseRequest`, `UpdateLicenseRequest` (sem `kind`), `GrantRequest`, `EndGrantRequest` e `GrantCorrectionRequest`. Enums são serializados em snake_case como nas rotas da 001.
- [X] T018 [P] [US1] Criar `api/src/Deckard.Api/Validation/LicenseValidators.cs` (FluentValidation, padrão de `AssetValidators.cs`):
  - licença e pacote (CT "Validação (400)"):
    - nome obrigatório, 1–200 caracteres após `Trim`;
    - `vendor` e `contract` até 200; `portalUrl` até 500, URL absoluta `http`/`https`; `notes` até 2000;
    - pacote sem `parentId`, `metric` e `quantity`; licença com `metric`;
    - `quantity` ≥ 0 e obrigatória exceto em `shared`;
    - OEM só `per_device`/`per_core`;
    - `included_in_package` exige `parentId`; `per_seat` exige `nextBillingDate` no `CreateLicenseRequest` (licença sempre `manual`); no `UpdateLicenseRequest` essa regra depende da origem gravada e fica no endpoint (T022);
    - `endDate ≥ startDate`; `cost ≥ 0`, com até 2 casas decimais e com `costPeriod`.
  - `GrantRequest`:
    - exatamente um de `personId`/`assetId`;
    - `units` > 0 quando informado;
    - `startDate` não futura (`BusinessCalendar.Today`);
    - `note` até 2000.
  - `EndGrantRequest`: `endDate` não futura.
  - `GrantCorrectionRequest`: `note` obrigatória, 1–2000.
  - As regras que dependem do registro gravado ficam no endpoint (T022), no padrão de `AssetEndpoints.UpdateAsync`: "`units` obrigatório e > 0 só em `per_core`" (métrica da licença) e "`per_seat` exige `nextBillingDate` só em licença `manual`" (origem da licença).
- [X] T019 [US1] Criar `api/src/Deckard.Infrastructure/Data/LicenseStore.cs` (SQL em `const string`, parâmetros Dapper, `EnumText` nos enums, via `Db` e pipeline `sql`; registrar em `api/src/Deckard.Infrastructure/DependencyInjection.cs`):
  - `ListAsync`: todas as licenças com `v_license_usage`, ordem por `name`.
  - `GetAsync(id)`: campos, uso, `package` (`LicenseRef`), titular, `openGrants` e `closedGrants` com nome da pessoa ou etiqueta do ativo. Ainda sem `children`, que vem na T038.
  - `InsertAsync`:
    - `source = 'manual'`;
    - valida o pai com `LicenseRules.CheckParent` e o titular existente.
  - `UpdateAsync`:
    - em transação com `UPDLOCK, ROWLOCK` na linha;
    - conta as concessões abertas e aplica `LicenseEditRules.CheckUpdate` e `CheckParent`;
    - grava `updated_at`;
    - devolve `WriteResult`.
  - `DeactivateAsync`:
    - em transação, aplica `LicenseRules.CheckDeactivate` com a contagem de filhas ativas;
    - grava `is_active = 0`;
    - encerra as concessões abertas com `license_deactivated`, `end_date` = hoje ou o início se posterior, `closed_by` e `closed_at`.
  - `ReactivateAsync`: recusa licença `entra`; não reabre concessões.
- [X] T020 [US1] Criar `api/src/Deckard.Infrastructure/Data/LicenseGrants.cs` (SQL em `const string`; registrar em `DependencyInjection.cs`):
  - `GrantAsync`:
    - transação com bloqueio na ordem R6: com alvo ativo, primeiro `UPDLOCK` no `asset` e depois no `license`;
    - carrega licença, alvo e concessões OEM anteriores;
    - aplica `LicenseRules.CheckGrant` e `CheckOemBinding`;
    - verifica sobreposição semiaberta como em `AssetMovements.OverlapsAsync` (aberto = `9999-12-31`, períodos vazios não sobrepõem);
    - insere com `source = 'manual'`, `created_by` = UPN e `created_at`.
  - `EndAsync(grantId, endDate, note)`: motivo `removal`. Recusa concessão `entra`, já encerrada, ou fim antes do início (usar `PeriodRules`).
  - `CorrectAsync(grantId, note)`: `end_date = start_date`, motivo `correction`. Recusa `entra` e já encerrada.
  - `CloseForAssetAsync(DbTransaction, long assetId, AssetStatus target, DateOnly effectiveDate, string user, DateTimeOffset now)`, só para `Retired`/`Lost` (R7):
    - encerra todas as concessões abertas do ativo com `asset_retired`/`asset_lost` e `end_date` = `CASE WHEN start_date > @EffectiveDate THEN start_date ELSE @EffectiveDate END`;
    - antes de encerrar, faz `UPDATE license SET is_active = 0, updated_at = @Now` nas licenças `origin = 'oem'` que tinham concessão aberta ao ativo.
  - Todas as operações devolvem `WriteResult` (Ok/NotFound/Conflict) com as mensagens de `LicenseRules`.
- [X] T021 [US1] Integrar em `api/src/Deckard.Infrastructure/Data/AssetMovements.cs` (R7): quando a decisão leva o ativo a `Retired` ou `Lost`, pelo caminho de mudança de estado ou de devolução, chamar `LicenseGrants.CloseForAssetAsync` na mesma transação, depois do `UPDLOCK` no ativo que já existe. `InRepair` não chama. Injetar `LicenseGrants` no construtor sem mudar a assinatura pública dos métodos.
- [X] T022 [US1] Criar `api/src/Deckard.Api/Endpoints/LicenseEndpoints.cs` com `MapLicenseEndpoints(this IEndpointRouteBuilder)` e mapear em `api/src/Deckard.Api/Program.cs`:
  - grupo `/api/licenses` com Reader: `GET /` e `GET /{id:long}`;
  - grupo `/api/licenses` com Admin: `POST /`, `PUT /{id:long}`, `POST /{id:long}/deactivate`, `POST /{id:long}/reactivate` e `POST /{id:long}/grants`;
  - grupo `/api/license-grants` com Admin: `POST /{grantId:long}/end` e `POST /{grantId:long}/correction`;
  - assinaturas `Results<...>`/`TypedResults` exatamente como a CT, com `WithValidation<T>()` e `CurrentUser` para o UPN;
  - regras que dependem do registro gravado (U1/U2 da análise), no padrão de `AssetEndpoints.UpdateAsync`: `POST /{id}/grants` carrega a licença com `LicenseStore.GetAsync` (404 se não existe) e, antes de chamar `LicenseGrants.GrantAsync`, devolve `TypedResults.ValidationProblem` (400, chave `Units`) quando `units` falta ou é ≤ 0 em `per_core` ou vem informado em outra métrica; `PUT /{id}` carrega a licença e devolve `ValidationProblem` (chave `NextBillingDate`) quando `billing = per_seat`, a licença é `manual` e `nextBillingDate` está vazio (em `entra` aceita vazio). `WriteResult` não muda; as demais regras de negócio vêm do store como `Conflict<ProblemDetails>` (409) com `detail` pt-BR.
- [X] T023 [P] [US1] Criar `web/src/src/features/licenses/api.ts`:
  - tipos TS espelhando a CT, sem `any`;
  - `licenseKeys` (`all`, `detail(id)`);
  - hooks `useLicenses()`, `useLicense(id)`, `useCreateLicense()`, `useUpdateLicense()`, `useSetLicenseActive()`, `useGrantLicense()`, `useEndGrant()` e `useCorrectGrant()`;
  - as mutações invalidam `licenseKeys.all`, `personKeys.all` e `assetKeys.all`.
- [X] T024 [US1] Criar `web/src/src/features/licenses/LicenseForm.tsx` (react-hook-form + zod com as regras de T018; erros do `ValidationProblem` nos campos):
  - campos nome, fornecedor, métrica, quantidade, origem, cobrança, início, fim, próxima cobrança, custo, periodicidade, contrato, link do portal, titular (select de pessoas), "Restrita a desenvolvimento e teste" e observações;
  - quantidade opcional quando a métrica é compartilhada.
- [X] T025 [US1] Criar `web/src/src/features/licenses/GrantDialogs.tsx`, com os diálogos "Conceder", "Encerrar" e "Corrigir" no padrão de `MovementDialogs.tsx`:
  - **Conceder:**
    - o tipo de alvo é limitado pela métrica: só pessoa em por pessoa, só ativo em por dispositivo e por core, os dois em compartilhada;
    - campo "Cores" só em por core, sugerido com `cpuCores` do ativo escolhido (FR-013);
    - data de início com padrão hoje.
  - **Encerrar:** data de fim e observação.
  - **Corrigir:** observação obrigatória.
  - Toasts com o `detail` do ProblemDetails.
- [X] T026 [US1] Criar `web/src/src/features/licenses/LicenseListPage.tsx` (lista simples nesta história; a árvore vem na T044):
  - TanStack Table com as colunas Nome, Fornecedor, Métrica, Cobrança, Quantidade, Consumo, Disponível, Validade efetiva e Próxima cobrança;
  - `Badge` "Sobrealocada" quando `usage.overAllocated` (FR-022);
  - busca por nome e fornecedor; filtro ativas/desativadas (padrão: ativas);
  - "Nova licença" dentro de `RequireAdmin`.
- [X] T027 [US1] Criar `web/src/src/features/licenses/LicenseDetailPage.tsx` com todos os campos (FR-038), o uso e o sinal de sobrealocação.
  - Concessões abertas: alvo com link para `/pessoas/:id` ou `/ativos/:id`, cores e início.
  - Histórico de concessões encerradas: período, motivo e observação; correção identificada.
  - Para licença compartilhada, mostra "quem usa" e nenhum disponível.
  - Ações "Editar", "Desativar", "Reativar", "Conceder", "Encerrar" e "Corrigir" dentro de `RequireAdmin`.
- [X] T028 [US1] Em `web/src/src/app/router.tsx`, adicionar as rotas `/licencas` e `/licencas/:id`; em `web/src/src/app/Layout.tsx`, adicionar o item de menu "Licenças". Em `web/src/src/features/assets/api.ts`, as mutações de mudança de estado e de devolução passam a invalidar também `licenseKeys.all` (R12).
- [X] T029 [P] [US1] Testes Vitest em `web/src/src/features/licenses/LicenseForm.test.tsx`: quantidade opcional só em compartilhada; OEM com "por pessoa" mostra erro; "por seat" sem próxima cobrança mostra erro; custo sem periodicidade mostra erro; link sem `http(s)` mostra erro.
- [X] T030 [P] [US1] Testes Vitest em `web/src/src/features/licenses/GrantDialogs.test.tsx`: licença por pessoa só oferece pessoa; licença por core só oferece ativo e preenche "Cores" com os `cpuCores` do ativo; licença compartilhada oferece os dois; "Corrigir" sem observação não envia.

**Checkpoint**: US1 funcional e testável sozinha. É o MVP: substitui a planilha nas licenças manuais.

---

## Phase 4: User Story 2 - Licenças Microsoft 365 vindas do Entra ID (Priority: P1)

**Goal**: a sincronização da 001 traz também os planos e as atribuições. O que vem do Entra fica somente leitura e os campos manuais ficam preservados (R8, R9).

**Independent Test**: com o leitor do Entra falso (NSubstitute, como em `EntraSyncTests`), sincronizar e conferir licenças e concessões; mudar uma atribuição e sincronizar; sincronizar de novo sem mudanças e conferir que nada mudou. Em dev, sincronizar com o tenant real (somente leitura).

### Tests for User Story 2 ⚠️

- [X] T031 [P] [US2] Testes de unidade em `api/tests/Deckard.UnitTests/Sync/M365SyncPlannerTests.cs` para T033:
  - **SKU novo:** gera criação com nome de `SkuNames` e quantidade `prepaidUnits.enabled`. Um SKU sem entrada no dicionário usa o próprio `skuPartNumber` como nome.
  - **SKU existente:** só gera atualização quando nome ou quantidade diferem. Um SKU ausente do tenant gera desativação e encerramento das concessões abertas dele. Um SKU que reaparece gera reativação.
  - **Concessões:**
    - pessoa com plano novo → abertura;
    - pessoa que perdeu o plano → encerramento com `Sync`;
    - concessão aberta hoje e encerrada hoje → `end_date` igual ao início;
    - conta que não é pessoa no Deckard → ignorada;
    - `skuId` fora de `subscribedSkus` → ignorado;
    - concessão encerrada nunca é reaberta: a pessoa que recebe o plano de novo ganha uma concessão nova.
  - **Idempotência:** aplicar o resultado e planejar de novo com a mesma entrada dá um plano vazio (FR-031, SC-004).
- [X] T032 [P] [US2] Testes de integração em `api/tests/Deckard.IntegrationTests/Sync/M365SyncTests.cs` com `IEntraDirectoryReader` substituído por NSubstitute:
  - **Primeira sincronização:** cria licenças `entra` (`origin = subscription`, `metric = per_person`, `billing = per_seat`, `vendor = 'Microsoft'`) e concessões `entra` abertas. `sync_run` e `SyncRunResponse` trazem `licensesCreated` e `grantsOpened`.
  - **Campos manuais (FR-030):** depois que o Admin preenche pacote, custo e próxima cobrança via `PUT`, uma nova sincronização os mantém.
  - **Atribuição removida no Entra:** a concessão é encerrada com `sync` e aparece em `grantsClosed`.
  - **Segunda sincronização sem mudança:** todas as contagens de pessoas e licenças são zero, e `updated_at` e as linhas não mudam.
  - **Falha:** se `ListSubscribedSkusAsync` lança, ou se uma falha é forçada depois do plano de pessoas, nem pessoas nem licenças mudam e `sync_run` fica com status de falha (FR-032).
  - **Licença `entra` pela API (R9):**
    - `PUT` alterando nome ou quantidade → 409, e alterando só o custo, com `nextBillingDate` vazio, → 200 (U2);
    - `deactivate` → 409;
    - `grants` manual → 409;
    - `end` e `correction` de concessão `entra` → 409.

### Implementation for User Story 2

- [X] T033 [US2] Criar em `api/src/Deckard.Core/Sync/` os tipos da sincronização de planos:
  - `EntraSku.cs`: `record EntraSku(Guid SkuId, string SkuPartNumber, int EnabledUnits)`.
  - `SkuNames.cs`: dicionário estático `skuPartNumber → nome amigável`, no mínimo com `O365_BUSINESS_PREMIUM` → "Microsoft 365 Business Standard", `SPB` → "Microsoft 365 Business Premium", `O365_BUSINESS_ESSENTIALS` → "Microsoft 365 Business Basic", `EXCHANGESTANDARD` → "Exchange Online (Plan 1)", `ENTERPRISEPACK` → "Office 365 E3", `POWER_BI_STANDARD` → "Power BI (gratuito)", `FLOW_FREE` → "Power Automate Free", `AAD_PREMIUM_P2` → "Microsoft Entra ID P2" e `VISIOCLIENT` → "Visio Plan 2". Expõe `NameFor(string skuPartNumber)`, que devolve o próprio código quando não há nome.
  - `M365SyncPlanner.cs`: `static M365SyncPlan Plan(IReadOnlyCollection<EntraSku> skus, IReadOnlyCollection<EntraUser> users, IReadOnlyCollection<SyncLicense> licenses, IReadOnlyCollection<SyncGrant> openGrants, IReadOnlyDictionary<Guid, long> personIdByObjectId, DateOnly today)`.
    - `M365SyncPlan` traz criações, atualizações (nome, quantidade, `is_active`), concessões a abrir (`skuPartNumber`, `personId`) e concessões a encerrar (`grantId`, `endDate`).
    - O planner é puro e só gera operação quando algo difere.
- [X] T034 [US2] Acrescentar `IReadOnlyList<Guid> AssignedSkuIds` como último parâmetro de `api/src/Deckard.Core/Sync/EntraUser.cs` e atualizar todos os pontos de construção, inclusive `EntraSyncPlannerTests` e `EntraSyncTests`. Depois, no Graph:
  - em `api/src/Deckard.Infrastructure/Graph/IEntraDirectoryReader.cs`, acrescentar `Task<IReadOnlyList<EntraSku>> ListSubscribedSkusAsync(CancellationToken)`;
  - em `api/src/Deckard.Infrastructure/Graph/GraphEntraDirectoryReader.cs`, implementar com `GET /subscribedSkus` (`skuId`, `skuPartNumber`, `prepaidUnits.enabled`) e preencher `AssignedSkuIds` a partir de `assignedLicenses` (que o `$select` já traz);
  - só leitura (constitution IV), sem nenhuma permissão nova (R8).
- [X] T035 [US2] Em `api/src/Deckard.Infrastructure/Graph/EntraSyncService.cs` (R8):
  - **Fora da transação:** ler `ListSubscribedSkusAsync` junto com os usuários.
  - **Dentro da mesma transação e do mesmo `sp_getapplock`, depois de aplicar o plano de pessoas:**
    - carregar as licenças `source = 'entra'`, as concessões `entra` abertas e o mapa `entra_object_id → person.id`;
    - chamar `M365SyncPlanner.Plan` com `BusinessCalendar.Today`;
    - aplicar o plano com SQL em `const string`. O `INSERT` da licença leva os padrões de R8 e o `UPDATE` toca só `name`, `quantity`, `is_active` e `updated_at`, nunca campos manuais;
    - gravar as concessões com `source = 'entra'` e `created_by`/`closed_by` = `triggered_by` da execução.
  - **Contagens:** gravar as cinco em `api/src/Deckard.Infrastructure/Data/SyncRunStore.cs` (colunas novas de `sync_run`) e expô-las em `api/src/Deckard.Api/Contracts/SyncContracts.cs` (`SyncRunResponse`) e `api/src/Deckard.Api/Endpoints/SyncEndpoints.cs`.
- [X] T036 [US2] No frontend:
  - em `web/src/src/features/licenses/LicenseForm.tsx`, para licença `entra`, nome, fornecedor, quantidade, métrica e origem aparecem somente leitura com "Sincronizado do Entra ID", e os demais campos continuam editáveis;
  - em `LicenseDetailPage.tsx`, sem "Desativar"/"Reativar"/"Conceder" para licença `entra` e sem "Encerrar"/"Corrigir" em concessão `entra`, com a procedência visível;
  - em `web/src/src/features/people/SyncButton.tsx`, o resumo mostra licenças criadas, atualizadas e desativadas e concessões abertas e encerradas, e a mutação passa a invalidar também `licenseKeys.all`.

**Checkpoint**: US1 e US2 funcionam juntas; sincronizar duas vezes seguidas dá zero alterações.

---

## Phase 5: User Story 3 - Pacotes e validade efetiva (Priority: P2)

**Goal**: pacote com filhas de um nível, validade herdada e detalhe "licenças → quem usa → livres".

**Independent Test**: pacote com validade e três filhas (uma com validade própria), duas concedidas; abrir o detalhe; alterar a validade do pacote e conferir as filhas.

### Tests for User Story 3 ⚠️

- [X] T037 [P] [US3] Testes de integração em `api/tests/Deckard.IntegrationTests/Licenses/LicensePackageTests.cs`:
  - **Validade efetiva:**
    - filha sem validade própria em pacote até 30/06 → `effectiveEndDate = 30/06` e `endDateInherited = true`;
    - filha com 31/03 → 31/03, não herdada;
    - pacote sem validade → `effectiveEndDate = null`;
    - depois de `PUT` na validade do pacote, as filhas refletem a nova data.
  - **`GET /api/licenses/{packageId}`:** traz `children` com o uso e as concessões abertas de cada filha (FR-035); `usage` do pacote com `consumed`/`available` nulos.
  - **Recusas:**
    - pacote como filho, ou licença comum como pai → 409 (FR-008);
    - conceder o pacote → 409 (FR-010);
    - desativar pacote com filha ativa → 409; depois de desativar as filhas → 200 (FR-011);
    - `kind` não muda no `PUT` (CT).

### Implementation for User Story 3

- [X] T038 [US3] Em `api/src/Deckard.Infrastructure/Data/LicenseStore.cs`, preencher `children` no `GetAsync` quando `kind = package`: cada filha com `v_license_usage` e as concessões abertas dela, em duas consultas sem N+1 por filha. `ListAsync` passa a trazer `parentId` (se ainda não trouxer).
- [X] T039 [US3] No frontend:
  - em `web/src/src/features/licenses/LicenseForm.tsx`, acrescentar o campo "Tipo" (licença ou pacote) só no cadastro. Para pacote, esconder métrica, quantidade e pacote. Para licença, oferecer o select "Pacote" com os pacotes ativos;
  - em `LicenseDetailPage.tsx`, mostrar a seção "Licenças do pacote" com cada filha, quem usa (pessoa ou ativo, desde quando) e quantas estão livres. A validade efetiva leva a indicação "herdada do pacote" quando `endDateInherited`, e a filha mostra o link para o pacote.

**Checkpoint**: US3 funcional; pacote responde "o que deixa de valer e quem é afetado" (SC-002).

---

## Phase 6: User Story 4 - Ver as licenças em árvore, na pessoa e no ativo (Priority: P2)

**Goal**: lista em árvore, a seção de licenças na pessoa (concedidas, passadas, titular) e no ativo (concedidas, passadas, cobertas pelo hospedeiro).

**Independent Test**: licenças avulsas, pacote com filhas, concessões a pessoas e ativos, titular e um servidor virtual hospedado; abrir lista, pessoa e ativo.

### Tests for User Story 4 ⚠️

- [X] T040 [P] [US4] Testes de integração em `api/tests/Deckard.IntegrationTests/Licenses/LicenseTargetQueriesTests.cs` (CT "Pessoas e ativos"):
  - **`GET /api/persons/{id}/licenses`:**
    - `open` com início;
    - `past` com período e motivo, sem as correções (FR-018);
    - `held` com a licença da qual a pessoa é titular e os alvos das concessões abertas;
    - 404 para pessoa inexistente.
  - **`GET /api/assets/{id}/licenses`:**
    - servidor com por core (`units`) e licença `devTestOnly` aparece com `metric` e `devTestOnly`;
    - `past` sem as correções;
    - servidor virtual com hospedeiro que tem Datacenter por core: `coveredByHost.host` e `grants` preenchidos, e `consumed` da licença continua sendo só os cores do físico;
    - servidor virtual sem hospedeiro, ou com hospedeiro sem licença por core: `coveredByHost` nulo ou com `grants` vazio;
    - 404 para ativo inexistente.
  - Viewer → 200.

### Implementation for User Story 4

- [X] T041 [US4] Em `api/src/Deckard.Infrastructure/Data/LicenseStore.cs`, acrescentar:
  - `GetForPersonAsync(personId)`;
  - `GetForAssetAsync(assetId)`. Para `virtual_server` com `host_asset_id`, traz as concessões abertas de licenças `per_core` ao hospedeiro (R10).
  - Os tipos `PersonLicenses`/`AssetLicenses` vão em `LicenseContracts.cs`.
- [X] T042 [US4] Acrescentar `GET /{id:long}/licenses` (Reader) em `api/src/Deckard.Api/Endpoints/PersonEndpoints.cs` e em `api/src/Deckard.Api/Endpoints/AssetEndpoints.cs`, com `Results<Ok<...>, NotFound<ProblemDetails>>`.
- [X] T043 [P] [US4] Em `web/src/src/features/licenses/api.ts`, acrescentar `usePersonLicenses(id)` (chave `[...personKeys.detail(id), 'licenses']`) e `useAssetLicenses(id)` (chave `[...assetKeys.detail(id), 'licenses']`). As invalidações das mutações de T023 já cobrem essas chaves.
- [X] T044 [US4] Converter `web/src/src/features/licenses/LicenseListPage.tsx` em árvore (R11, R12): montar no cliente as linhas de um nível a partir de `parentId`, com `getSubRows`/`getExpandedRowModel` do TanStack Table e os pacotes recolhidos por padrão. Busca e filtro mantêm visível o pacote de uma filha encontrada. O `Badge` "Sobrealocada" continua nas filhas.
- [X] T045 [US4] Criar `web/src/src/features/people/PersonLicensesSection.tsx` e incluí-la em `PersonDetailPage.tsx`, com três partes: "Licenças concedidas" (abertas com início), "Concessões encerradas" (período e motivo) e "Titular de" (licença com os alvos que dependem dela). Os links levam a `/licencas/:id`.
- [X] T046 [US4] Criar `web/src/src/features/assets/AssetLicensesSection.tsx` e incluí-la em `AssetDetailPage.tsx`, com:
  - concessões abertas com cores consumidos, quando por core, e o `Badge` "Só dev/teste" quando `devTestOnly`;
  - concessões encerradas;
  - para servidor virtual, a seção "Coberta pelo hospedeiro", com o link para o hospedeiro e as licenças por core dele.
- [X] T047 [P] [US4] Testes Vitest em `web/src/src/features/licenses/LicenseListPage.test.tsx`: pacote recolhido mostra a filha só depois de expandir; a busca por nome de uma filha mostra o pacote expandido; licença sobrealocada exibe "Sobrealocada".

**Checkpoint**: US1–US4 funcionando; lista, pessoa e ativo respondem SC-001.

---

## Phase 7: User Story 5 - Licenças cobradas por seat (Priority: P3)

**Goal**: mostrar os seats pagos sem dono junto da próxima cobrança e o link do portal (FR-023).

**Independent Test**: licença por seat com 5 seats e 5 concessões; encerrar uma; reduzir a quantidade para 4.

### Tests for User Story 5 ⚠️

- [X] T048 [P] [US5] Testes de integração em `api/tests/Deckard.IntegrationTests/Licenses/LicenseSeatTests.cs`:
  - **Seat sem dono:** `per_seat` com 5 seats e 5 concessões, encerrar uma → `unassignedPaidSeats = 1`, com `nextBillingDate` na lista e no detalhe. `PUT` com `quantity = 4` → `unassignedPaidSeats = 0`.
  - **Outras cobranças:** `fixed_cost` com disponível positivo → `unassignedPaidSeats = 0`.
  - **Link do portal:** `portalUrl` aparece no detalhe.

### Implementation for User Story 5

- [X] T049 [US5] Em `web/src/src/features/licenses/LicenseListPage.tsx` e `LicenseDetailPage.tsx`, quando `usage.unassignedPaidSeats > 0`, exibir o aviso "N seat(s) pago(s) sem dono · próxima cobrança em dd/MM/yyyy". O detalhe também mostra o "Portal do fornecedor" como link externo (`target="_blank" rel="noreferrer"`) quando há `portalUrl`.
- [X] T050 [P] [US5] Teste Vitest em `web/src/src/features/licenses/LicenseDetailPage.test.tsx`: com `unassignedPaidSeats = 1` e `nextBillingDate`, o aviso aparece com a data formatada; com 0, não aparece; o link do portal aparece quando há `portalUrl`.

**Checkpoint**: todas as histórias funcionando de forma independente.

---

## Phase 8: Polish & Cross-Cutting Concerns

- [X] T051 [P] Revisar o código novo contra as regras do `CLAUDE.md`:
  - nenhum valor interpolado em SQL;
  - nenhum `DELETE` fora da limpeza de testes;
  - nenhuma chamada de escrita ao Graph (só `GET /users` e `GET /subscribedSkus`);
  - nenhum `any` no TypeScript;
  - textos de interface em pt-BR e identificadores, comentários e logs em inglês.
- [X] T052 [P] Atualizar `api/src/Deckard.Api/Deckard.Api.http` com exemplos das rotas novas (licenças, concessões, `persons/{id}/licenses`, `assets/{id}/licenses`).
- [X] T053 Rodar o aceite automatizado (R13): `dotnet test api/Deckard.slnx` e `cd web/src && npm run lint && npx tsc --noEmit -p tsconfig.app.json && npx vitest run && npm run build`, todos verdes.
- [X] T054 Executar o roteiro manual de `specs/003-licencas/quickstart.md` em dev, com as contas Admin, Viewer e sem papel, itens 1–6, e registrar qualquer divergência como tarefa nova antes de concluir.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: sem dependências.
- **Foundational (Phase 2)**: depende de T001; bloqueia todas as histórias. T003 antes de T004–T007; T009/T010 antes de T011/T012.
- **US1 (Phase 3)**: depende da Phase 2. É o MVP.
- **US2 (Phase 4)**: depende da Phase 2 e de T017, T019, T020 e T022 da US1, porque usa `PUT`, `deactivate` e concessões pela API para testar R9.
- **US3 (Phase 5)**: depende da US1 (cadastro e concessões). A US2 é independente dela.
- **US4 (Phase 6)**: depende da US1; T044 depende também da US3 (filhas na lista).
- **US5 (Phase 7)**: depende da US1 (cálculo na view de T003; telas de T026/T027).
- **Polish (Phase 8)**: depende das histórias concluídas.

### Within Each User Story

- Testes primeiro, falhando; depois contratos/validadores → stores → endpoints → frontend.
- `LicenseStore` (T019) e `LicenseGrants` (T020) antes de `AssetMovements` (T021) e dos endpoints (T022).
- `EntraUser` + reader (T034) antes do serviço (T035).

### Parallel Opportunities

- Phase 2: T002, T005, T006, T007 em paralelo depois de T003; T009–T013 em paralelo entre si.
- US1: T014, T015, T016 (testes) em paralelo; T017, T018, T023 em paralelo; T029, T030 em paralelo.
- US2: T031 e T032 em paralelo.
- Depois da US1, a US2 e a US3 podem andar em paralelo (arquivos majoritariamente distintos; ambas tocam `LicenseForm.tsx`/`LicenseDetailPage.tsx`, então serializar essas tarefas de frontend).

---

## Parallel Example: User Story 1

```text
# Testes da US1 juntos:
T014 LicenseEndpointsTests.cs
T015 LicenseGrantTests.cs
T016 AssetLicenseClosingTests.cs

# Contratos, validadores e cliente juntos:
T017 LicenseContracts.cs
T018 LicenseValidators.cs
T023 features/licenses/api.ts
```

## Parallel Example: User Story 2

```text
T031 M365SyncPlannerTests.cs
T032 M365SyncTests.cs
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Phase 1 e Phase 2 (schema `0002`, enums, regras puras).
2. Phase 3 (US1).
3. **Parar e validar**: item 1 do quickstart em dev.

### Incremental Delivery

1. US1 → licenças manuais, concessões e encerramento junto com o ativo (MVP).
2. US2 → Microsoft 365 vindo do Entra.
3. US3 → pacotes e validade herdada.
4. US4 → árvore, pessoa e ativo.
5. US5 → seats pagos sem dono.
6. Polish → aceite automatizado e roteiro manual do quickstart. Publicação em produção: 006.

---

## Notes

- [P] = arquivos diferentes, sem dependência de tarefa incompleta.
- Uma tarefa por vez, na ordem (CLAUDE.md). Ambiguidade ou conflito com a constitution: parar e perguntar.
- `0002_licenses.sql` não é editado depois de aplicado em algum banco; correção = `0003_*.sql`.
- Commit só quando o responsável pedir.
