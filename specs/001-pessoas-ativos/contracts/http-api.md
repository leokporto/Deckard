# Contrato HTTP: 001-pessoas-ativos

Base `/api`. JSON em camelCase. Momentos em ISO 8601 UTC (`2026-10-28T13:05:00Z`); datas efetivas em
`yyyy-MM-dd`. Enums como string snake_case (valores em [data-model.md](../data-model.md)).

Autorização: toda rota exige token válido (fallback policy), exceto `/api/health`.
`Reader` = papel Admin ou Viewer. `Admin` = papel Admin.

Erros: `ValidationProblem` (400) para entrada inválida, com `errors` por campo e mensagens pt-BR;
`ProblemDetails` (RFC 9457) para o resto, com `title`/`detail` em pt-BR. 401 e 403 vêm do pipeline de
autenticação e não aparecem nas assinaturas. 503 (dependência indisponível após retries) e 500 vêm do
handler global (research R9).

## Sistema

| Método e rota | Policy | Resultados (`Results<...>`) |
|---|---|---|
| `GET /api/health` | anônima | `Ok<HealthResponse>` |
| `GET /api/me` | autenticado | `Ok<MeResponse>` |

```text
HealthResponse { status: "ok" }
MeResponse     { name: string, username: string, roles: ("Admin" | "Viewer")[] }
```

`roles` vazio ⇒ a SPA mostra a tela de acesso negado com `name` e `username` (FR-003).

## Pessoas

| Método e rota | Policy | Resultados |
|---|---|---|
| `GET /api/persons` | Reader | `Ok<PersonListItem[]>` |
| `GET /api/persons/{id}` | Reader | `Ok<PersonDetail>`, `NotFound<ProblemDetails>` |
| `GET /api/persons/{id}/assets` | Reader | `Ok<PersonAssetsResponse>`, `NotFound<ProblemDetails>` |
| `POST /api/persons` | Admin | `Created<PersonDetail>`, `ValidationProblem`, `Conflict<ProblemDetails>` |
| `PUT /api/persons/{id}` | Admin | `Ok<PersonDetail>`, `NotFound<ProblemDetails>`, `ValidationProblem`, `Conflict<ProblemDetails>` |
| `POST /api/persons/{id}/deactivate` | Admin | `Ok<PersonDetail>`, `NotFound<ProblemDetails>`, `Conflict<ProblemDetails>` |
| `POST /api/persons/{id}/reactivate` | Admin | `Ok<PersonDetail>`, `NotFound<ProblemDetails>`, `Conflict<ProblemDetails>` |

```text
PersonListItem {
  id, source: "entra" | "manual", displayName, email?, jobTitle?, department?,
  accountEnabled?: boolean, isActive: boolean, openAssetCount: number
}
PersonDetail = PersonListItem + { phone?, notes?, entraObjectId?, createdAt, updatedAt }

CreatePersonRequest { displayName, email?, jobTitle?, department?, phone?, notes? }   // sempre manual
UpdatePersonRequest { displayName, email?, jobTitle?, department?, phone?, notes? }

PersonAssetsResponse {
  current: [{
    assignmentId, assetId, assetTag, assetType, model?, status, startDate,
    previousHolders: [{ personId, displayName, startDate, endDate }]   // mais recente primeiro, sem correções
  }],
  past: [{ assignmentId, assetId, assetTag, assetType, model?, startDate, endDate, endReason }]
}
```

Regras:
- `PUT` em pessoa `entra`: só `notes` é aplicado; qualquer outro campo diferente do valor atual →
  `Conflict` ("Campos sincronizados do Entra ID não podem ser editados no Deckard.").
- `deactivate`/`reactivate` em pessoa `entra` → `Conflict`. Desativar terceirizado com ativos em uso é
  permitido (os vínculos permanecem).
- E-mail duplicado → `Conflict` (constraint `ux_person_email`).

## Sincronização

| Método e rota | Policy | Resultados |
|---|---|---|
| `POST /api/sync/entra` | Admin | `Ok<SyncRunResponse>`, `Conflict<ProblemDetails>`, `ProblemHttpResult` (503) |
| `GET /api/sync/entra/last` | Reader | `Ok<LastSyncResponse>` |

```text
SyncRunResponse  { id, startedAt, finishedAt, triggeredBy, status: "succeeded" | "failed",
                   createdCount, updatedCount, disabledCount, errorMessage? }
LastSyncResponse { run: SyncRunResponse | null }
```

- Execução síncrona (dezenas de contas). `Conflict` quando outra sincronização está em andamento.
- Falha do Graph ou do banco após os retries: o serviço registra o erro em log, grava `sync_run` como
  `failed`, não altera nenhum dado de pessoa e o endpoint responde 503 (`TypedResults.Problem`) com o
  `id` da execução em `extensions.syncRunId`. A falha é esperada nesta rota, por isso fica declarada na
  assinatura em vez de depender do handler global.

## Ativos

| Método e rota | Policy | Resultados |
|---|---|---|
| `GET /api/assets` | Reader | `Ok<AssetListItem[]>` |
| `GET /api/assets/{id}` | Reader | `Ok<AssetDetail>`, `NotFound<ProblemDetails>` |
| `GET /api/assets/{id}/timeline` | Reader | `Ok<AssetTimelineResponse>`, `NotFound<ProblemDetails>` |
| `POST /api/assets` | Admin | `Created<AssetDetail>`, `ValidationProblem`, `Conflict<ProblemDetails>` |
| `PUT /api/assets/{id}` | Admin | `Ok<AssetDetail>`, `NotFound<ProblemDetails>`, `ValidationProblem`, `Conflict<ProblemDetails>` |
| `POST /api/assets/{id}/assign` | Admin | `Ok<AssetDetail>`, `NotFound<ProblemDetails>`, `ValidationProblem`, `Conflict<ProblemDetails>` |
| `POST /api/assets/{id}/transfer` | Admin | idem |
| `POST /api/assets/{id}/return` | Admin | idem |
| `POST /api/assets/{id}/status` | Admin | idem |
| `POST /api/assets/{id}/correction` | Admin | idem |
| `POST /api/assets/{id}/past-assignments` | Admin | idem |

```text
AssetListItem {
  id, assetTag, type, status, serialNumber?, manufacturer?, model?,
  currentHolder?: { personId, displayName, startDate }
}
AssetDetail = AssetListItem + {
  purchaseDate?, warrantyEnd?, environment?, cpuCores?,
  host?: { assetId, assetTag }, hostedVms: [{ assetId, assetTag }], notes?, createdAt, updatedAt
}

CreateAssetRequest { assetTag, type, serialNumber?, manufacturer?, model?, purchaseDate?,
                     warrantyEnd?, environment?, cpuCores?, hostAssetId?, notes? }
UpdateAssetRequest = CreateAssetRequest sem `type`   // tipo não muda; estado só pelas operações abaixo

AssignRequest          { personId, effectiveDate?, note? }
TransferRequest        { personId, effectiveDate?, note? }
ReturnRequest          { targetStatus?: "in_stock" | "in_repair" | "retired" | "lost", effectiveDate?, note? }
ChangeStatusRequest    { status, effectiveDate?, note? }
CorrectionRequest      { note }                                   // obrigatório
PastAssignmentRequest  { personId, startDate, endDate, note? }

AssetTimelineResponse {
  assignments: [{ id, personId, displayName, startDate, endDate?, endReason?, note?,
                  createdBy, createdAt, closedBy?, closedAt? }],
  statusChanges: [{ id, fromStatus?, toStatus, effectiveDate, note?, createdBy, createdAt }]
}
```

Regras (detalhe em [data-model.md](../data-model.md#ciclo-de-vida-do-ativo)):
- `effectiveDate` ausente = hoje em America/Sao_Paulo. Data futura → `ValidationProblem`.
- Pré-condição de estado ou de vínculo não atendida, sobreposição de períodos, hospedeiro que não é
  servidor físico, pessoa desativada → `Conflict` com `detail` explicando em pt-BR.
- Etiqueta ou número de série duplicado → `Conflict` (constraints `ux_asset_tag`, `ux_asset_serial_number`).
- Campos de servidor (`environment`, `cpuCores`) em tipo que não é servidor, ou `hostAssetId` em tipo
  que não é `virtual_server` → `ValidationProblem`.

## Rotas da SPA

| Rota | Tela |
|---|---|
| `/` | redireciona para `/ativos` |
| `/ativos`, `/ativos/:id` | lista e detalhe do ativo (com linha do tempo e ações) |
| `/pessoas`, `/pessoas/:id` | lista (com "Sincronizar com o Entra ID") e detalhe da pessoa |
| `/sem-acesso` | conta autenticada sem papel |

Para Viewer, toda ação de escrita aparece desabilitada com tooltip "Requer o papel Admin".
