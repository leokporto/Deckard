# Contrato HTTP: 005-avisos

Mesmas convenções da [001](../../001-pessoas-ativos/contracts/http-api.md), da
[003](../../003-licencas/contracts/http-api.md) e da
[004](../../004-acessos-desligamento/contracts/http-api.md): base `/api`, JSON camelCase, datas
`yyyy-MM-dd`, momentos ISO 8601 com offset, enums snake_case ([data-model.md](../data-model.md)).
`Admin` = papel Admin; `Reader` = Admin ou Viewer. 401, 403, 500 e 503 como na 001. Todo endpoint
declara `Results<...>` com `TypedResults`.

**Todas as rotas de avisos são `Admin`** (FR-022): o Viewer recebe 403.

## Rotina

| Método e rota | Policy | Resultados |
|---|---|---|
| `POST /api/routine/run` | Admin | `Accepted<RoutineAccepted>`, `Conflict<ProblemDetails>` |
| `GET /api/routine/status` | Admin | `Ok<RoutineStatus>` |

```text
RoutineAccepted { acceptedAt: datetime, triggeredBy: string }
RoutineStatus   { running: bool, startedAt?: datetime, triggeredBy?: string }
```

- `202`: a rotina (sincronização e depois avaliação) começou em segundo plano (research R3). O
  cabeçalho `Location` aponta para `/api/routine/status`; a SPA consulta essa rota até
  `running = false` e então lê `/api/sync/entra/last` (research R9).
- `status`: estado em memória da execução corrente (manual ou agendada); `running = false` depois que
  a avaliação termina. Não é persistido.
- `409`: já há uma execução em andamento, manual ou agendada (FR-005). `ProblemDetails` com título
  "Rotina em andamento" e nada é enfileirado.

## Sincronizações (acréscimos à 001)

| Método e rota | Policy | Resultados |
|---|---|---|
| `GET /api/sync/entra/runs?limit=` | Admin | `Ok<SyncRunResponse[]>`, `ValidationProblem` |
| `GET /api/sync/entra/last` | Reader | sem mudança |
| `POST /api/sync/entra` | Admin | sem mudança (mantida; a SPA não a usa mais, research R3) |

- `runs`: mais recentes primeiro; `limit` 1–100, padrão 30 (FR-006, FR-028).
- `SyncRunResponse` é o da 001/003. `triggeredBy = "scheduler"` identifica a execução agendada; a SPA
  mostra "agendada".

## Avisos

| Método e rota | Policy | Resultados |
|---|---|---|
| `GET /api/alerts` | Admin | `Ok<AlertItem[]>`, `ValidationProblem` |
| `GET /api/alerts/unread-count` | Admin | `Ok<UnreadCount>` |
| `POST /api/alerts/{id}/read` | Admin | `NoContent`, `NotFound<ProblemDetails>`, `Conflict<ProblemDetails>` |
| `POST /api/alerts/read-all` | Admin | `Ok<ReadAllResult>` |

```text
AlertItem {
  id, rule: AlertRule, severity: AlertSeverity,
  band?: 60 | 30 | 7, targetDate?: date,
  licenseId?, personId?, assetId?,
  payload: object,                // forma por regra em data-model.md
  openedAt, lastSeenAt, closedAt?, closeReason?: "resolved" | "band_changed",
  read: bool                      // do usuário que consulta
}
UnreadCount    { count: int }
ReadAllResult  { marked: int }
```

Filtros de `GET /api/alerts` (todos opcionais, combináveis):

| Parâmetro | Valores | Padrão |
|---|---|---|
| `status` | `open`, `closed` | `open` |
| `severity` | `info`, `warning`, `critical` | todos |
| `rule` | um `AlertRule` | todas |
| `read` | `true`, `false` (só com `status=open`) | todos |
| `licenseId`, `personId`, `assetId` | id | — (FR-026) |

- Ordem: `open` → gravidade (`critical`, `warning`, `info`) e depois `openedAt` decrescente;
  `closed` → `closedAt` decrescente, limitado aos 200 mais recentes (constitution I: sem paginação).
- 400: valor de filtro desconhecido; `read` com `status=closed`.
- `POST /{id}/read`: idempotente para aviso aberto já lido (204). 404: aviso inexistente. 409: aviso
  encerrado (FR-023 vale só para abertos).
- `read-all`: marca, para o usuário, todos os abertos ainda não lidos; `marked` é quantos foram
  marcados agora (0 é sucesso).
- Nenhuma rota encerra, reabre ou apaga aviso (FR-021).

## Erros de constraint novos (`ConstraintMessages`)

| Constraint | Status | Mensagem |
|---|---|---|
| `ux_alert_open_key` | não chega à API: a reconciliação trata a corrida e o log registra | — |
| `pk_alert_read` | tratado como leitura já registrada (204) | — |
