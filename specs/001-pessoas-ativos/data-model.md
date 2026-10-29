# Data Model: 001-pessoas-ativos

Banco: SQL Server (Azure SQL Database em produção; ver research R3, R4 e R14).

Convenções: snake_case, schema `dbo`, PK `bigint IDENTITY(1,1)`, `datetimeoffset(3)` em UTC para
momentos, `date` (calendário America/Sao_Paulo) para datas efetivas, `nvarchar` para todo texto
(`nvarchar(max)` quando sem limite), `bit` para booleano. Sem `DELETE` em nenhuma tabela. Schema em
`api/src/Deckard.Migrator/Scripts/0001_initial_schema.sql` (ver research R2).

Unicidade "quando presente": índice único **filtrado** (`WHERE col IS NOT NULL`), porque um índice único
comum no SQL Server aceita um único `NULL`. Unicidade normalizada (`lower`, `upper(trim)`): coluna
computada `PERSISTED` com a expressão e índice único sobre ela, para não depender da collation.

## Enums (texto com `CHECK`)

SQL Server não tem enum: cada coluna é `nvarchar(30)` com `CHECK (col IN (...))` nos valores abaixo,
gravados em snake_case (research R3). Nome do check: `ck_<tabela>_<coluna>`.

| Domínio | Valores | C# (`Deckard.Core`) |
|---|---|---|
| `person_source` | `entra`, `manual` | `PersonSource` |
| `asset_type` | `notebook`, `desktop`, `physical_server`, `virtual_server`, `network_device`, `monitor`, `phone`, `other` | `AssetType` |
| `asset_status` | `in_stock`, `in_use`, `in_repair`, `retired`, `lost` | `AssetStatus` |
| `server_environment` | `production`, `test`, `development` | `ServerEnvironment` |
| `assignment_end_reason` | `return`, `transfer`, `retirement`, `loss`, `correction`, `retroactive` | `AssignmentEndReason` |
| `sync_status` | `succeeded`, `failed` | `SyncStatus` |

Rótulos pt-BR (interface): em reserva, em uso, em reparo, desativado, perdido; devolução,
transferência, desativação, perda, correção, registro retroativo.

## person

| Coluna | Tipo | Regra |
|---|---|---|
| `id` | bigint identity | PK |
| `source` | `person_source` | not null |
| `entra_object_id` | uniqueidentifier | null para `manual`; único quando presente |
| `display_name` | nvarchar(200) | not null, 1–200 |
| `email` | nvarchar(320) | null permitido em `manual`; único por `lower(trim(email))` quando presente |
| `email_key` | computada `LOWER(LTRIM(RTRIM(email))) PERSISTED` | só para o índice único |
| `job_title` | nvarchar(200) | null |
| `department` | nvarchar(200) | null |
| `phone` | nvarchar(50) | null; só editável em `manual` |
| `account_enabled` | bit | espelho do Entra; `null` para `manual` |
| `is_active` | bit | not null default 1; só muda em `manual` (desativar terceirizado) |
| `notes` | nvarchar(max) | null; editável em qualquer origem (não é campo do Entra) |
| `created_at`, `updated_at` | datetimeoffset(3) | not null |

Constraints:
- `ck_person_source_entra`: `source = 'entra'` ⇒ `entra_object_id IS NOT NULL AND account_enabled IS NOT NULL`.
- `ck_person_source_manual`: `source = 'manual'` ⇒ `entra_object_id IS NULL AND account_enabled IS NULL`.
- `ux_person_entra_object_id` (único filtrado `WHERE entra_object_id IS NOT NULL`).
- `ux_person_email` único em `email_key` `WHERE email IS NOT NULL`.

Campos somente leitura para `entra` (FR-008): `display_name`, `email`, `job_title`, `department`,
`account_enabled`. Para `entra`, o Admin edita apenas `notes`.

Situação exibida (FR-031): `entra` → habilitada/desabilitada (`account_enabled`); `manual` →
ativa/desativada (`is_active`).

## asset

| Coluna | Tipo | Regra |
|---|---|---|
| `id` | bigint identity | PK |
| `asset_tag` | nvarchar(50) | not null, 1–50; único por `upper(trim(asset_tag))` |
| `asset_tag_key` | computada `UPPER(LTRIM(RTRIM(asset_tag))) PERSISTED` | só para o índice único |
| `type` | `asset_type` | not null |
| `status` | `asset_status` | not null; valor corrente, mantido na mesma transação das tabelas de histórico |
| `serial_number` | nvarchar(100) | null; único por `upper(trim(serial_number))` quando presente |
| `serial_number_key` | computada `UPPER(LTRIM(RTRIM(serial_number))) PERSISTED` | só para o índice único |
| `manufacturer`, `model` | nvarchar(100) | null |
| `purchase_date`, `warranty_end` | date | null; `warranty_end >= purchase_date` quando ambos |
| `environment` | `server_environment` | null; só em servidores |
| `cpu_cores` | int | null; > 0; só em servidores |
| `host_asset_id` | bigint FK → asset | null; só em `virtual_server`; hospedeiro deve ser `physical_server` (validado na aplicação) |
| `notes` | nvarchar(max) | null |
| `created_at`, `updated_at` | datetimeoffset(3) | not null |

Constraints:
- `ux_asset_tag` (único em `asset_tag_key`), `ux_asset_serial_number` (único em `serial_number_key`
  filtrado `WHERE serial_number IS NOT NULL`).
- `ck_asset_server_fields`: `type NOT IN ('physical_server','virtual_server')` ⇒ `environment IS NULL AND cpu_cores IS NULL`.
- `ck_asset_host_only_vm`: `host_asset_id IS NOT NULL` ⇒ `type = 'virtual_server'`.
- `ck_asset_host_not_self`: `host_asset_id <> id`.
- `ck_asset_warranty`, `ck_asset_cpu_cores`.

`type` não muda depois do cadastro (evita invalidar hospedeiro e histórico de servidores).

## asset_assignment (append-only)

| Coluna | Tipo | Regra |
|---|---|---|
| `id` | bigint identity | PK |
| `asset_id` | bigint FK → asset | not null |
| `person_id` | bigint FK → person | not null |
| `start_date` | date | not null |
| `end_date` | date | null enquanto aberto; `>= start_date` |
| `end_reason` | `assignment_end_reason` | null ⇔ `end_date` null |
| `note` | nvarchar(max) | null; obrigatório quando `end_reason = 'correction'` |
| `created_by` | nvarchar(320) | UPN; not null |
| `created_at` | datetimeoffset(3) | not null |
| `closed_by` | nvarchar(320) | null ⇔ `end_date` null |
| `closed_at` | datetimeoffset(3) | null ⇔ `end_date` null |

Constraints:
- `ux_asset_assignment_open`: único em `asset_id` filtrado `WHERE end_date IS NULL` (um vínculo aberto
  por ativo).
- `ck_asset_assignment_end`: `(end_date, end_reason, closed_by, closed_at)` todos nulos ou todos preenchidos.
- `ck_asset_assignment_dates`: `end_date >= start_date`.
- `ck_asset_assignment_correction_note`: `end_reason = 'correction'` ⇒ `LEN(LTRIM(note)) > 0`.
- Índices: `(asset_id, start_date)`, `(person_id)`.

Imutabilidade (FR-023): o único `UPDATE` permitido é preencher `end_date`, `end_reason`, `closed_by`,
`closed_at` (e acrescentar a `note` da correção) numa linha com `end_date IS NULL`. Não há endpoint que
altere `start_date`, `person_id` ou `asset_id`. Registro retroativo é inserido já fechado, com
`end_reason = 'retroactive'` e `closed_at = created_at`.

Não sobreposição: verificada na transação (research R4) contra todos os vínculos do ativo, depois do
`UPDLOCK` na linha do ativo, com a comparação semiaberta `[start_date, coalesce(end_date, '9999-12-31'))`
que ignora períodos vazios (correções).

## asset_status_change (append-only)

| Coluna | Tipo | Regra |
|---|---|---|
| `id` | bigint identity | PK |
| `asset_id` | bigint FK → asset | not null |
| `from_status` | `asset_status` | null apenas no cadastro |
| `to_status` | `asset_status` | not null; `<> from_status` |
| `effective_date` | date | not null |
| `note` | nvarchar(max) | null |
| `created_by` | nvarchar(320) | not null |
| `created_at` | datetimeoffset(3) | not null |

Índice: `(asset_id, effective_date, created_at)`. Toda operação que muda `asset.status` insere uma linha
na mesma transação; o cadastro insere `null → in_stock`.

## sync_run

| Coluna | Tipo | Regra |
|---|---|---|
| `id` | bigint identity | PK |
| `started_at`, `finished_at` | datetimeoffset(3) | not null |
| `triggered_by` | nvarchar(320) | UPN ou `system` (rotina da 004) |
| `status` | `sync_status` | not null |
| `created_count`, `updated_count`, `disabled_count` | int | not null default 0 |
| `error_message` | nvarchar(max) | null; preenchido quando `failed` |

## Ciclo de vida do ativo

Regras puras em `Deckard.Core/Assets/AssetRules.cs` (testes de unidade). "Vínculo" = vínculo aberto.

| Operação | Pré-condição | Efeito no vínculo | Novo estado | Motivo de fim |
|---|---|---|---|---|
| Cadastrar | — | — | `in_stock` | — |
| Entregar | estado `in_stock` ou `in_repair`; sem vínculo; pessoa `is_active` | abre | `in_use` | — |
| Transferir | com vínculo; pessoa diferente e `is_active` | fecha e abre na mesma data | inalterado (`in_use` ou `in_repair`) | `transfer` |
| Devolver | com vínculo | fecha | escolhido: `in_stock` (padrão), `in_repair`, `retired`, `lost` | `return` |
| Mudar estado → `in_repair` | estado `in_stock` ou `in_use` | mantém | `in_repair` | — |
| Mudar estado → `in_use` | estado `in_repair` com vínculo | mantém | `in_use` | — |
| Mudar estado → `in_stock` | sem vínculo; estado `in_repair`, `retired` ou `lost` | — | `in_stock` | — |
| Mudar estado → `retired` / `lost` | estado diferente do alvo | fecha se houver | `retired` / `lost` | `retirement` / `loss` |
| Corrigir | com vínculo; nota obrigatória | fecha com `end_date = start_date` | `in_stock` | `correction` |
| Registrar período anterior | `end_date < hoje`; `end_date >= start_date`; sem sobreposição | insere fechado | inalterado | `retroactive` |

Validações comuns a toda movimentação:
- Data efetiva não futura (data de São Paulo); padrão = hoje.
- Data efetiva de fechamento `>=` `start_date` do vínculo aberto.
- Data de abertura não pode cair dentro de período existente do mesmo ativo.
- Mudança para o mesmo estado → recusada.

Pessoa desabilitada no Entra pode receber ativo (sinalizar, não bloquear); terceirizado desativado não.

Violação de pré-condição → 409 com ProblemDetails explicando o motivo em pt-BR.

## Consultas derivadas

- **Detentor atual** do ativo: vínculo com `end_date IS NULL`.
- **Ativos atuais da pessoa + detentores anteriores** (FR-029): para cada vínculo aberto da pessoa,
  os demais vínculos do mesmo ativo com `end_reason <> 'correction'`, ordenados por `start_date desc`.
- **Ativos que a pessoa já teve** (FR-030): vínculos fechados da pessoa, exceto `correction`.
- **Linha do tempo** (FR-028): todos os vínculos (inclusive correções e retroativos) + todas as mudanças
  de estado do ativo.
