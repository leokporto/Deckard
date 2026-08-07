# 01 — Domínio

Linguagem ubíqua, entidades e invariantes. O schema em `02-schema.sql` é a materialização deste documento; em caso de divergência, **este documento descreve a intenção e o SQL descreve a verdade** — corrija o que estiver errado, não ignore a diferença.

---

## Glossário

| Termo | Significado |
|---|---|
| **Asset** | Item físico ou virtual rastreável: notebook, servidor, switch, VM |
| **Person** | Colaborador. Espelhado do Entra ID quando possível |
| **Assignment** | Vínculo temporal entre um asset e uma person |
| **SoftwareProduct** | Um produto licenciável: "Microsoft 365 E3", "Claude Team", "AutoCAD" |
| **LicenseEntitlement** | Um lote comprado de um produto: quantidade, vigência, custo, contrato |
| **LicenseAllocation** | Vínculo temporal entre uma entitlement e uma person **ou** um asset |
| **BatchOperation** | Uma atribuição/revogação em lote, tratada como unidade reversível |
| **Shelfware** | Licença paga e alocada, mas sem uso comprovado |
| **As-of query** | Consulta que responde "como estava em determinada data" |

---

## Person

Representa um colaborador. Duas origens possíveis (`source`):

- `entra` — criado/atualizado pelo sync. Campos vindos do Entra são **read-only na UI**: `display_name`, `email`, `department`, `job_title`, `is_active`.
- `manual` — cadastrado no sistema. Usado para terceirizados, estagiários ou contas de serviço que não existem no tenant.

Campos próprios do sistema, sempre editáveis: `cost_center`, `internal_notes`.

**Invariantes**

- `email` é único e obrigatório.
- `entra_object_id` é único quando presente. É a chave de correlação com o Entra — o match do sync é feito por ele, com fallback para `email` na primeira execução.
- Pessoa inativa (`is_active = false`) não pode receber novas assignments nem novas allocations. Os vínculos existentes **não** são fechados automaticamente — eles viram pendências de offboarding.

**Regra de offboarding.** Quando o sync detecta que uma pessoa passou de ativa para inativa e ela ainda possui assignments ou allocations abertas, o sistema gera uma notificação `offboarding_pending` listando os itens. Nada é fechado sem ação humana.

---

## Asset

**`asset_type`** (enum): `notebook`, `desktop`, `physical_server`, `virtual_server`, `firewall`, `router`, `switch`, `access_point`, `monitor`, `phone`, `other`.

**`status`** (enum): `in_stock`, `in_use`, `in_repair`, `retired`, `lost`.

**Hierarquia.** `parent_asset_id` (auto-relacionamento, opcional) modela host físico → VM. Um `virtual_server` normalmente aponta para o `physical_server` que o hospeda. Um monitor pode apontar para a estação. Sem ciclos.

**`attributes jsonb`.** Campos que variam por tipo, sem virar coluna: `{"cpu": "Xeon E-2288G", "ram_gb": 64, "os": "Ubuntu 24.04", "ip": "10.0.1.15", "vcpu": 4}`. A UI renderiza pares chave/valor livres; não há schema fixo no MVP.

**Invariantes**

- `asset_tag` é único e obrigatório (patrimônio interno, ex.: `SPIN-NB-014`).
- `serial_number` é único quando informado.
- Um asset tem **no máximo uma** assignment aberta em qualquer instante — garantido por exclusion constraint.
- `status = in_use` ⟺ existe assignment aberta. O status é derivado na transição: atribuir move para `in_use`; devolver move para `in_stock` (ou o status indicado pelo motivo de encerramento).
- Asset com `status = retired` ou `lost` não aceita nova assignment.

---

## Assignment — o coração do histórico

```
assignment (asset_id, person_id, assigned_from, assigned_to, end_reason)
```

Intervalo **semiaberto** `[assigned_from, assigned_to)`. `assigned_to IS NULL` = vínculo corrente.

**`end_reason`** (enum, obrigatório ao fechar): `returned`, `transferred`, `lost`, `stolen`, `disposed`, `correction`.

`correction` existe para o caso de lançamento errado. É o único motivo que permite ajuste retroativo, e ele deve gerar registro no `audit_log`.

**Operações**

| Operação | Efeito |
|---|---|
| **Assign** | Insere assignment com `assigned_from = now()`. Falha se já existe aberta. |
| **Return** | Fecha a assignment aberta com `assigned_to = now()` e `end_reason`. |
| **Transfer** | Em uma transação: fecha a atual (`transferred`) e abre a nova, com o mesmo instante nos dois lados. |

O mesmo instante nos dois lados é intencional: o intervalo semiaberto garante que a consulta as-of retorne exatamente um titular, sem lacuna nem duplicidade.

**Consultas as-of**

```sql
-- Quem estava com o ativo em :as_of
SELECT p.*
FROM assignment a
JOIN person p ON p.id = a.person_id
WHERE a.asset_id = :asset_id
  AND a.assigned_from <= :as_of
  AND (a.assigned_to IS NULL OR a.assigned_to > :as_of);

-- Inventário completo naquela data
SELECT ast.*, p.display_name
FROM assignment a
JOIN asset ast ON ast.id = a.asset_id
JOIN person p ON p.id = a.person_id
WHERE a.assigned_from <= :as_of
  AND (a.assigned_to IS NULL OR a.assigned_to > :as_of);
```

---

## SoftwareProduct

Identifica o produto, não a compra.

**`license_metric`** (enum): `per_user`, `per_device`, `per_core`, `concurrent`, `site`, `free`.

No MVP, apenas `per_user` e `per_device` têm reconciliação real. `per_core`, `concurrent` e `site` são registrados e exibidos, mas a disponibilidade não é calculada automaticamente — a UI mostra "não calculado" em vez de um número errado.

**`entra_sku_part_number`** (opcional): correlaciona com o SKU do tenant (ex.: `SPE_E3`, `POWER_BI_PRO`). Quando preenchido, este produto passa a ser **gerenciado pelo sync** e suas entitlements não são editáveis manualmente.

---

## LicenseEntitlement

Um lote comprado. Um produto pode ter várias entitlements (compras em datas diferentes, contratos diferentes).

Campos: `quantity`, `start_date`, `expiry_date`, `contract_ref`, `unit_cost`, `currency`, `auto_renew`, `source` (`manual` | `entra`).

**Invariantes**

- `quantity > 0`.
- `expiry_date IS NULL` significa perpétua.
- Entitlement com `source = entra` é **read-only**: quantidade e vigência vêm do `subscribedSkus`. Editar dispara `409`.
- **Disponibilidade é sempre calculada, nunca armazenada:**

```
available = quantity - COUNT(allocations com allocated_to IS NULL)
```

Overallocation (`available < 0`) **não é bloqueada** — é registrada e sinalizada. Bloquear geraria contorno via planilha; sinalizar gera ação. A UI mostra o valor negativo em vermelho e o job noturno emite notificação `overallocated`.

---

## LicenseAllocation

```
license_allocation (entitlement_id, person_id?, asset_id?, allocated_from, allocated_to, batch_operation_id?)
```

**Invariantes**

- `person_id IS NOT NULL OR asset_id IS NOT NULL` (CHECK).
- Métrica `per_user` ⇒ deve ter `person_id`. Métrica `per_device` ⇒ deve ter `asset_id`. Validado na aplicação.
- A mesma person não pode ter duas allocations abertas da mesma entitlement — exclusion constraint.
- Mesma semântica temporal de assignment: append-only, `[from, to)`.

---

## BatchOperation

Atribuição ou revogação em lote de uma entitlement, tratada como unidade.

```
license_batch_operation (entitlement_id, operation_type, performed_by, performed_at,
                         target_count, succeeded_count, note, undone_at, undone_by)
```

**Fluxo em duas fases**, obrigatório:

1. **Preview** — recebe a lista de targets (e-mails, IDs ou asset tags) e devolve, sem gravar nada:
   - resolvidos com sucesso
   - não encontrados
   - já possuem allocation aberta (serão ignorados)
   - inativos (serão ignorados)
   - saldo antes e depois, com aviso se ficar negativo
2. **Commit** — grava tudo em uma transação, vinculando cada allocation ao `batch_operation_id`.

**Undo.** Reverte o lote inteiro:

- Lote de `assign`: fecha as allocations criadas com `end_reason = correction`.
- Lote de `revoke`: reabre as allocations fechadas por ele (nova linha, `allocated_from = now()`).

Undo só é permitido se nenhuma das allocations do lote foi alterada depois. Caso contrário, `409` com a lista dos itens conflitantes. Um lote já desfeito (`undone_at IS NOT NULL`) não pode ser desfeito de novo.

**Entrada aceita no preview:** lista colada de e-mails (um por linha ou separados por `;`), seleção múltipla na UI, ou filtro por departamento. O parser tolera espaços, maiúsculas e linhas vazias.

---

## Sincronização com o Entra ID

Sempre **somente leitura**, sempre registrada em `sync_run`.

### Usuários (`/users`)

Filtro `accountEnabled eq true` na primeira carga; nas seguintes, traz todos para detectar desativações.

Match: `entra_object_id` → fallback `email` (lower, trim).

- Não existe localmente ⇒ INSERT com `source = entra`
- Existe ⇒ UPDATE apenas dos campos vindos do Entra
- Existe localmente, sumiu do Entra ⇒ marca `is_active = false` e **não** deleta

### Licenças (`/subscribedSkus` + `assignedLicenses`)

- `subscribedSkus` → cria/atualiza `software_product` (por `skuPartNumber`) e a entitlement correspondente com `quantity = prepaidUnits.enabled`.
- `assignedLicenses` de cada usuário → reconcilia allocations: quem tem no tenant e não tem aqui, abre; quem tem aqui e não tem lá, fecha com `correction`.

O nome amigável do SKU não vem completo da API. Mantenha um dicionário `sku_part_number → nome` no código, com fallback para o próprio part number.

### Uso / shelfware

`signInActivity.lastSignInDateTime` requer licença Entra ID P1 e a permissão `AuditLog.Read.All`. **Se não estiver disponível, o relatório de shelfware do MVP se baseia apenas em `is_active = false` com licença aberta.** Não invente heurística de uso.

---

## Regras do job noturno

Executa às 03:00 (America/Sao_Paulo). Cada regra gera notificações com `dedup_key` para não repetir alerta já em aberto.

| Regra | Condição | Severidade |
|---|---|---|
| `license_expiring` | `expiry_date` em ≤ 30 dias | `warning` (≤ 7 dias: `critical`) |
| `license_expired` | `expiry_date` no passado, com allocations abertas | `critical` |
| `overallocated` | `available < 0` | `critical` |
| `shelfware` | pessoa inativa com allocation aberta | `warning` |
| `offboarding_pending` | pessoa inativa com assignment aberta | `warning` |
| `warranty_expiring` | `warranty_end` em ≤ 60 dias, asset não `retired` | `info` |
| `asset_unassigned_long` | asset `in_stock` há > 90 dias | `info` |
| `sync_failed` | último `sync_run` com `status = failed` | `critical` |

Notificação já lida ou resolvida não é reemitida enquanto a condição persistir; `dedup_key` é reciclada só depois que a condição deixa de valer.
