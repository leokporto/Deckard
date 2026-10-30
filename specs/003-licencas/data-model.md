# Data Model: 003-licencas

Mesmas convenções da [001](../001-pessoas-ativos/data-model.md): snake_case, schema `dbo`, PK
`bigint IDENTITY(1,1)`, `datetimeoffset(3)` UTC para momentos, `date` (America/Sao_Paulo) para datas
efetivas, enums como `nvarchar(30)` com `CHECK`, sem `DELETE`. Script novo e aditivo:
`api/src/Deckard.Migrator/Scripts/0002_licenses.sql` (research R1).

## Enums (texto com `CHECK`)

| Domínio | Valores | C# (`Deckard.Core.Licenses`) | Rótulos pt-BR |
|---|---|---|---|
| `license_kind` | `license`, `package` | `LicenseKind` | licença, pacote |
| `license_metric` | `per_person`, `per_device`, `per_core`, `shared` | `LicenseMetric` | por pessoa, por dispositivo, por core, compartilhada |
| `license_origin` | `oem`, `retail`, `volume`, `subscription`, `partner_benefit`, `vs_subscription` | `LicenseOrigin` | OEM, varejo, volume, assinatura, benefício de parceiro, Visual Studio subscription |
| `license_billing` | `included_in_package`, `fixed_cost`, `per_seat` | `LicenseBilling` | incluída em pacote, custo fixo, por seat |
| `cost_period` | `monthly`, `yearly`, `one_time` | `CostPeriod` | mensal, anual, pagamento único |
| `license_source` | `manual`, `entra` | `LicenseSource` | manual, Entra ID |
| `grant_end_reason` | `removal`, `asset_retired`, `asset_lost`, `license_deactivated`, `sync`, `correction` | `GrantEndReason` | remoção, desativação do ativo, perda do ativo, desativação da licença, sincronização, correção |

A 004 acrescentará `offboarding` a `grant_end_reason` em script próprio.

## license

| Coluna | Tipo | Regra |
|---|---|---|
| `id` | bigint identity | PK |
| `kind` | `license_kind` | not null; imutável após o cadastro |
| `parent_id` | bigint null | FK → `license(id)`; o pai é `package` e não tem pai (validado na aplicação) |
| `name` | nvarchar(200) | not null, 1–200 |
| `vendor` | nvarchar(200) null | |
| `metric` | `license_metric` null | not null em `license`; null em `package` |
| `quantity` | int null | ≥ 0; null em `package`; opcional em `shared`; obrigatório nas demais métricas |
| `origin` | `license_origin` null | `oem` exige `metric IN ('per_device','per_core')` |
| `billing` | `license_billing` null | `included_in_package` exige `parent_id` |
| `start_date` | date null | início da vigência |
| `end_date` | date null | fim da vigência (validade própria); ≥ `start_date` |
| `next_billing_date` | date null | obrigatória nas escritas do Admin em licença `manual` com `billing = per_seat`; opcional em licença `entra` (a sincronização a cria vazia e o Admin preenche quando quiser) |
| `cost` | decimal(12,2) null | ≥ 0, em reais |
| `cost_period` | `cost_period` null | obrigatório quando `cost` informado |
| `contract` | nvarchar(200) null | referência do contrato |
| `portal_url` | nvarchar(500) null | URL absoluta http(s) (validação na API) |
| `holder_person_id` | bigint null | FK → `person(id)`; titular |
| `dev_test_only` | bit | not null, default 0 |
| `is_active` | bit | not null, default 1 |
| `source` | `license_source` | not null, default `manual` |
| `sku_part_number` | nvarchar(100) null | obrigatório se e só se `source = entra`; único quando presente |
| `sku_id` | uniqueidentifier null | obrigatório se e só se `source = entra` |
| `notes` | nvarchar(max) null | |
| `created_at`, `updated_at` | datetimeoffset(3) | not null |

Constraints:

- `ck_license_kind_fields`: `kind = 'package'` ⇒ `parent_id`, `metric`, `quantity` nulos;
  `kind = 'license'` ⇒ `metric` not null.
- `ck_license_parent_not_self`: `parent_id <> id`.
- `ck_license_included_needs_parent`: `billing <> 'included_in_package' OR parent_id IS NOT NULL`.
- `ck_license_oem_metric`: `origin <> 'oem' OR metric IN ('per_device','per_core')`.
- `ck_license_quantity`: `quantity IS NULL OR quantity >= 0`.
- `ck_license_dates`: `end_date IS NULL OR start_date IS NULL OR end_date >= start_date`.
- `ck_license_cost`: `cost IS NULL OR (cost >= 0 AND cost_period IS NOT NULL)`.
- `ck_license_source_entra` / `ck_license_source_manual`: `sku_part_number` e `sku_id` presentes se e
  só se `source = 'entra'`.
- `ux_license_sku_part_number` (filtrado `WHERE sku_part_number IS NOT NULL`).
- `ix_license_parent`, `ix_license_holder`.

Regras na aplicação (`LicenseRules`, research R5): pai é pacote; métrica e origem não mudam com
concessão aberta; campos espelhados de `entra` não mudam; pacote com filhas ativas não é desativado;
`entra` só é desativada/reativada pela sincronização.

## license_grant (append-only)

| Coluna | Tipo | Regra |
|---|---|---|
| `id` | bigint identity | PK |
| `license_id` | bigint | FK → `license(id)`, not null |
| `person_id` | bigint null | FK → `person(id)` |
| `asset_id` | bigint null | FK → `asset(id)` |
| `units` | int null | > 0; obrigatório em `per_core`, nulo nas demais métricas (validado na aplicação) |
| `source` | `license_source` | not null |
| `start_date` | date | not null |
| `end_date` | date null | ≥ `start_date` |
| `end_reason` | `grant_end_reason` null | |
| `note` | nvarchar(max) null | obrigatória quando `end_reason = correction` |
| `created_by` | nvarchar(320) | not null; UPN de quem registrou; na sincronização, o `triggered_by` da execução (ver abaixo) |
| `created_at` | datetimeoffset(3) | not null |
| `closed_by`, `closed_at` | null | preenchidos juntos com `end_date`/`end_reason` |

Constraints:

- `ck_license_grant_one_target`: `(CASE WHEN person_id IS NOT NULL THEN 1 ELSE 0 END) + (CASE WHEN
  asset_id IS NOT NULL THEN 1 ELSE 0 END) = 1`.
- `ck_license_grant_end`: `end_date`, `end_reason`, `closed_by`, `closed_at` todos nulos ou todos
  preenchidos (igual a `ck_asset_assignment_end`).
- `ck_license_grant_dates`, `ck_license_grant_units` (`units IS NULL OR units > 0`),
  `ck_license_grant_correction_note`.
- `ux_license_grant_open_person` (`license_id, person_id`) `WHERE end_date IS NULL AND person_id IS NOT
  NULL`.
- `ux_license_grant_open_asset` (`license_id, asset_id`) `WHERE end_date IS NULL AND asset_id IS NOT
  NULL`.
- `ix_license_grant_person`, `ix_license_grant_asset`, `ix_license_grant_license_start`.

Autor nas operações da sincronização: o `triggered_by` da execução (UPN de quem disparou), como em
`sync_run`; a origem automática fica em `source = entra` e `end_reason = sync`.

Única `UPDATE` permitida: preencher o fim de uma concessão aberta. Nenhuma data de início é alterada
(constitution III).

## sync_run (acréscimo)

`ALTER TABLE sync_run ADD`, todas `int NOT NULL` com default 0: `licenses_created`,
`licenses_updated`, `licenses_deactivated`, `grants_opened`, `grants_closed`. Execuções anteriores
ficam com zero.

## v_license_usage (view)

Uma linha por licença:

| Coluna | Cálculo |
|---|---|
| `license_id` | `l.id` |
| `consumed` | `per_core`: soma de `units` das concessões abertas; demais métricas: contagem das concessões abertas; `package`: null |
| `available` | `quantity - consumed` em `per_person`, `per_device`, `per_core`; null em `shared` e `package` |
| `effective_end_date` | `COALESCE(l.end_date, p.end_date)` |
| `end_date_inherited` | 1 quando `l.end_date IS NULL AND p.end_date IS NOT NULL` |
| `over_allocated` | 1 quando `available < 0` |
| `unassigned_paid_seats` | `available` quando `billing = 'per_seat' AND available > 0`; senão 0 |

Sem `GREATEST`/`LEAST` (SQL Server 2017).

## Ciclo de vida

```text
Licença:   ativa ──desativar (Admin; não entra; pacote sem filhas ativas)──► desativada
           desativada ──reativar (Admin; não entra)──► ativa
           entra: ativa ⇄ desativada só pela sincronização (SKU some/volta)
           OEM: desativada junto com o ativo desativado ou perdido

Concessão: aberta ──remoção | correção (Admin, só manual)──► encerrada
           aberta ──asset_retired | asset_lost (mudança de estado do ativo)──► encerrada
           aberta ──license_deactivated (desativação da licença)──► encerrada
           aberta ──sync (atribuição removida no Entra / SKU sumiu)──► encerrada
```

Ativo `in_repair` não altera concessões.

## Consultas derivadas

- **Lista em árvore**: `license` + `v_license_usage` + nome do pacote; a SPA agrupa por `parent_id`.
- **Detalhe de licença/pacote**: campos, uso, pacote, filhas (com uso e concessões abertas de cada
  uma), concessões abertas e histórico.
- **Pessoa**: concessões (abertas e passadas, correções fora do uso passado) + licenças com
  `holder_person_id` = pessoa e os alvos das concessões abertas delas.
- **Ativo**: concessões (abertas e passadas) com `units` e `dev_test_only`; para `virtual_server` com
  hospedeiro, concessões abertas de licenças `per_core` ao hospedeiro ("coberta pelo hospedeiro").
