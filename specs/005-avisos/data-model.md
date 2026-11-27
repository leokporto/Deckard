# Data Model: Avisos de risco (005)

Script novo: `api/src/Deckard.Migrator/Scripts/0004_alerts.sql`. Ele é **aditivo**: cria duas tabelas,
seus índices e `CHECK`s. Nenhuma tabela, coluna, view ou constraint existente muda (research R10).

## Tabela `alert`

| Coluna | Tipo | Nulo | Regra |
|---|---|---|---|
| `id` | `bigint IDENTITY` | não | PK `pk_alert` |
| `rule` | `nvarchar(50)` | não | `ck_alert_rule`: `license_end`, `license_billing`, `seats_unassigned`, `over_allocated`, `holder_inactive`, `dev_test_in_production`, `disabled_account_with_items`, `offboarded_with_items`, `sync_failed` |
| `severity` | `nvarchar(20)` | não | `ck_alert_severity`: `info`, `warning`, `critical` |
| `dedup_key` | `nvarchar(200)` | não | `regra:entidade:faixa` (research R4) |
| `band` | `int` | sim | `ck_alert_band`: `band IN (60, 30, 7)` |
| `target_date` | `date` | sim | data de validade ou de cobrança avaliada |
| `license_id` | `bigint` | sim | FK `fk_alert_license` → `license(id)` |
| `person_id` | `bigint` | sim | FK `fk_alert_person` → `person(id)` |
| `asset_id` | `bigint` | sim | FK `fk_alert_asset` → `asset(id)` |
| `payload` | `nvarchar(max)` | não | `ck_alert_payload`: `ISJSON(payload) = 1` |
| `opened_at` | `datetimeoffset(3)` | não | momento em que surgiu |
| `last_seen_at` | `datetimeoffset(3)` | não | última avaliação que o confirmou |
| `closed_at` | `datetimeoffset(3)` | sim | momento do encerramento |
| `close_reason` | `nvarchar(30)` | sim | `ck_alert_close_reason`: `resolved`, `band_changed` |

Constraints de linha:

- `ck_alert_closed`: `(closed_at IS NULL AND close_reason IS NULL) OR (closed_at IS NOT NULL AND close_reason IS NOT NULL)`
- `ck_alert_renewal`: `(rule IN ('license_end', 'license_billing') AND band IS NOT NULL AND target_date IS NOT NULL AND license_id IS NOT NULL) OR (rule NOT IN ('license_end', 'license_billing') AND band IS NULL AND target_date IS NULL)`
- `ck_alert_band_changed`: `close_reason <> 'band_changed' OR rule IN ('license_end', 'license_billing')`
- `ck_alert_seen`: `last_seen_at >= opened_at AND (closed_at IS NULL OR closed_at >= opened_at)`

Índices:

- `ux_alert_open_key` UNIQUE em `(dedup_key) WHERE closed_at IS NULL`: no máximo um aviso aberto por
  identidade (FR-019).
- `ix_alert_rule_open` em `(rule) INCLUDE (dedup_key) WHERE closed_at IS NULL`: reconciliação por regra.
- `ix_alert_license`, `ix_alert_person`, `ix_alert_asset`: avisos de um item (FR-026).
- `ix_alert_closed_at` em `(closed_at)`: histórico.

Ciclo de vida (FR-018 a FR-021):

```text
(detectado, chave sem aviso aberto) ──INSERT──▶ aberto
aberto ──detectado de novo──▶ aberto (payload, license_id, person_id, asset_id e last_seen_at atualizados; leitura intacta)
aberto ──não detectado; mesma regra, entidade e data em outra faixa──▶ encerrado (band_changed)
aberto ──não detectado──▶ encerrado (resolved)
encerrado ── nunca reabre; condição que volta gera outro INSERT
```

Não há `DELETE` nem encerramento manual. Regra que falhou na execução não mexe nos seus avisos
abertos (FR-003).

## Tabela `alert_read`

| Coluna | Tipo | Nulo | Regra |
|---|---|---|---|
| `alert_id` | `bigint` | não | FK `fk_alert_read_alert` → `alert(id)` |
| `username` | `nvarchar(320)` | não | `CurrentUser.Username` do Admin |
| `read_at` | `datetimeoffset(3)` | não | |

PK `pk_alert_read (alert_id, username)`. Append-only: marcar de novo é ignorado (inserção só quando
não existe). Só aviso aberto recebe leitura nova (FR-023); a checagem é feita na escrita.

Não lido para o usuário U = `alert.closed_at IS NULL AND NOT EXISTS (alert_read WHERE alert_id = id AND username = U)`.

## Payload por regra

Ids servem aos links da SPA. Os nomes são copiados no momento da avaliação, para a lista e o
histórico não dependerem de outra consulta.

| Regra | Payload |
|---|---|
| `license_end` | `{ licenseName, kind, daysLeft, children: [{ licenseId, name, openGrants }] }` (`children` vazio fora de pacote) |
| `license_billing` | `{ licenseName, kind, daysLeft }` |
| `seats_unassigned` | `{ licenseName, unassignedSeats, nextBillingDate, portalUrl }` |
| `over_allocated` | `{ licenseName, quantity, consumed, excess }` |
| `holder_inactive` | `{ licenseName, holderName, holderDisabled, holderOffboarded, targets: [{ kind: "person"\|"asset", id, name }] }` |
| `dev_test_in_production` | `{ licenseName, grantId, assetTag, assetId }` |
| `disabled_account_with_items` | `{ personName, items: [{ kind: "asset"\|"license"\|"access", id, name }] }` |
| `offboarded_with_items` | `{ personName, offboardedOn, items: [{ kind, id, name, fromEntra }] }` |
| `sync_failed` | `{ syncRunId, startedAt, errorMessage }` |

Nos `items` das regras de pessoa, `id` é o do ativo (`asset`), da licença (`license`) ou do sistema de
acesso (`access`), conforme `kind`, para o link da SPA; `name` é a etiqueta do ativo, o nome da
licença ou "sistema · conta".

## Enums novos em `Deckard.Core/Alerts`

- `AlertRule`, `AlertSeverity` (`Info`, `Warning`, `Critical`), `AlertCloseReason` (`Resolved`,
  `BandChanged`), mapeados para snake_case por `EnumText` como os demais e cobertos por
  `TypeMappingTests`.

## Estruturas existentes usadas (só leitura)

| Origem | Uso |
|---|---|
| `license` + `v_license_usage` (0002) | `effective_end_date`, `end_date_inherited`, `next_billing_date`, `over_allocated`, `unassigned_paid_seats`, `dev_test_only`, `holder_person_id`, `is_active` |
| `license_grant` (0002) | concessões abertas (alvo, licença) |
| `asset` (0001) | `environment`, `asset_tag` |
| `person` (0001) | `source`, `account_enabled`, `display_name` |
| `asset_assignment` (0001), `access_grant` (0003) | itens abertos da pessoa |
| `offboarding` (0003) | desligamento aberto; desligada = `completed` e `reinstated_at IS NULL` |
| `sync_run` (0001/0002) | execução mais recente; `triggered_by = 'scheduler'` marca a origem agendada |

## Testes de integração

`SqlServerFixture` passa a apagar `alert_read` e `alert` antes de `license`, `person` e `asset` (ordem
de FK).
