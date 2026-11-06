# Data model: 004-acessos-desligamento

Script novo: `api/src/Deckard.Migrator/Scripts/0003_access_offboarding.sql` (research R1). Mesmas
convenções da 001 e da 003: `bigint IDENTITY`, enums como `nvarchar(30)` snake_case com `CHECK`,
datas `date`, momentos `datetimeoffset(3)`, autor = UPN do token (`nvarchar(320)`).

## access_system (novo)

| Coluna | Tipo | Regra |
|---|---|---|
| id | bigint PK | |
| name | nvarchar(200) | obrigatório, 1–200 |
| name_key | computada `UPPER(LTRIM(RTRIM(name)))` PERSISTED | `UNIQUE` (FR-001) |
| description | nvarchar(500) NULL | |
| notes | nvarchar(max) NULL | |
| is_active | bit, default 1 | desativar é recusado com acesso aberto (FR-002) |
| created_at, updated_at | datetimeoffset(3) | |

## access_grant (novo, append-only)

| Coluna | Tipo | Regra |
|---|---|---|
| id | bigint PK | |
| system_id | bigint FK → access_system | |
| person_id | bigint FK → person | |
| account | nvarchar(200) | obrigatório, 1–200 (FR-003) |
| start_date | date | não futura (aplicação) |
| end_date | date NULL | `>= start_date` |
| end_reason | nvarchar(30) NULL | `revocation`, `offboarding`, `correction` |
| note | nvarchar(max) NULL | obrigatória quando `correction` (`CHECK`) |
| created_by, created_at | | |
| closed_by, closed_at | NULL | `CHECK`: os quatro campos de encerramento juntos |

Índices: `ux_access_grant_open (system_id, person_id) WHERE end_date IS NULL` (FR-004);
`ix_access_grant_person (person_id)`. Sobreposição de períodos conferida na aplicação.
Único `UPDATE` permitido: fechar a concessão aberta (constitution III).

## offboarding (novo)

| Coluna | Tipo | Regra |
|---|---|---|
| id | bigint PK | |
| person_id | bigint FK → person | |
| status | nvarchar(30) | `open`, `completed`, `cancelled` |
| effective_date | date NULL | obrigatória sse `completed` (`CHECK`) |
| opened_by, opened_at | | |
| checklist_generated_at | datetimeoffset(3) | atualizada a cada "Atualizar checklist" (FR-012) |
| closed_by, closed_at | NULL | obrigatórios sse `status <> 'open'` (`CHECK`) |
| reinstated_by, reinstated_at | NULL | só em `completed` (`CHECK`); reativação (FR-027) |

Índices:
- `ux_offboarding_open (person_id) WHERE status = 'open'` — um aberto por pessoa (FR-009).
- `ux_offboarding_offboarded (person_id) WHERE status = 'completed' AND reinstated_at IS NULL` —
  no máximo um desligamento vigente por pessoa.

**Pessoa desligada** (research R2) = existe linha com `status = 'completed' AND reinstated_at IS
NULL`; data efetiva = `effective_date` dessa linha.

### Transições

```text
open ──"Desligar"──▶ completed ──"Reativar no Deckard"──▶ completed + reinstated_at
  └──"Cancelar"────▶ cancelled
```

`completed` e `cancelled` não aceitam mais alteração de tarefas (FR-026). Pessoa desligada nunca
tem desligamento aberto (FR-009), então reativar só exige que ela esteja desligada.

## offboarding_task (novo)

| Coluna | Tipo | Regra |
|---|---|---|
| id | bigint PK | |
| offboarding_id | bigint FK → offboarding | |
| kind | nvarchar(30) | `collect_asset`, `remove_license`, `reduce_seat`, `revoke_access`, `transfer_holder` |
| asset_assignment_id | bigint NULL FK → asset_assignment | só `collect_asset` |
| license_grant_id | bigint NULL FK → license_grant | só `remove_license` e `reduce_seat` |
| access_grant_id | bigint NULL FK → access_grant | só `revoke_access` |
| license_id | bigint NULL FK → license | só `transfer_holder` |
| due_date | date NULL | só `reduce_seat`; cópia de `license.next_billing_date` na geração |
| status | nvarchar(30) | `pending`, `done`, `not_applicable` |
| justification | nvarchar(1000) NULL | obrigatória e não vazia em `not_applicable` (`CHECK`) |
| resolved_by, resolved_at | NULL | nulos sse `pending` (`CHECK`) |
| created_at | datetimeoffset(3) | |

`CHECK`s: exatamente uma das quatro referências preenchida; a referência corresponde ao `kind`;
`due_date` nula fora de `reduce_seat`.

Índices únicos filtrados (sem tarefa duplicada por item):
`(offboarding_id, kind, asset_assignment_id) WHERE asset_assignment_id IS NOT NULL`, e o mesmo para
`license_grant_id`, `access_grant_id` e `license_id`.

### Transições da tarefa

```text
pending ──marcar──▶ done | not_applicable (com justificativa)
done | not_applicable ──reabrir──▶ pending   (só com desligamento aberto, FR-015)
```

Reabrir limpa `justification`, `resolved_by` e `resolved_at`. "Atualizar checklist" nunca altera
tarefa existente (R4).

## Alterações em tabelas existentes (research R1)

| Constraint | Antes | Depois |
|---|---|---|
| `ck_asset_assignment_end_reason` (0001) | `return, transfer, retirement, loss, correction, retroactive` | + `offboarding` |
| `ck_license_grant_end_reason` (0002) | `removal, asset_retired, asset_lost, license_deactivated, sync, correction` | + `offboarding` |

`DROP CONSTRAINT` + `ADD CONSTRAINT` com o mesmo nome. Nenhuma outra estrutura existente muda.

## Enums novos em `Deckard.Core`

| Enum | Valores | Onde |
|---|---|---|
| `AssignmentEndReason` | + `Offboarding` | `Core/Assets` |
| `GrantEndReason` | + `Offboarding` | `Core/Licenses` |
| `AccessEndReason` | `Revocation`, `Offboarding`, `Correction` | `Core/Access` |
| `OffboardingStatus` | `Open`, `Completed`, `Cancelled` | `Core/Offboarding` |
| `OffboardingTaskKind` | `CollectAsset`, `RemoveLicense`, `ReduceSeat`, `RevokeAccess`, `TransferHolder` | `Core/Offboarding` |
| `OffboardingTaskStatus` | `Pending`, `Done`, `NotApplicable` | `Core/Offboarding` |

Ida e volta texto ↔ enum coberta em `TypeMappingTests`, como na 003.

## Efeitos da conclusão (research R5)

| Item aberto da pessoa | Efeito |
|---|---|
| `asset_assignment` | `end_reason = 'offboarding'`; ativo `in_use` → `in_stock` (+ `asset_status_change`); `in_repair` permanece |
| `license_grant` à pessoa (manual ou `entra`) | `end_reason = 'offboarding'` |
| licença `manual` + tarefa `reduce_seat` `done` (concessão encerrada agora ou antes) | `quantity = quantity - 1` por tarefa (mínimo 0) |
| `access_grant` | `end_reason = 'offboarding'` |
| `license` da qual é titular | nada (titular é alterado pelo Admin na edição da licença) |
| `offboarding` | `completed`, `effective_date`, `closed_by`, `closed_at` |

Data de fim dos encerramentos = data efetiva. Itens já encerrados não são tocados.

## Limpeza dos testes de integração

`SqlServerFixture` (`api/tests/Deckard.IntegrationTests/Infrastructure/SqlServerFixture.cs`) passa a apagar, nesta ordem, antes das tabelas da 003 e da 001:
`offboarding_task`, `offboarding`, `access_grant`, `access_system`.
