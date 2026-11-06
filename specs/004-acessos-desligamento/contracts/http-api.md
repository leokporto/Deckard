# Contrato HTTP: 004-acessos-desligamento

Mesmas convenções da [001](../../001-pessoas-ativos/contracts/http-api.md) e da
[003](../../003-licencas/contracts/http-api.md): base `/api`, JSON camelCase, datas `yyyy-MM-dd`,
enums snake_case ([data-model.md](../data-model.md)), `Reader` = Admin ou Viewer, `Admin` = Admin.
400 `ValidationProblem` para entrada inválida, 404/409 `ProblemDetails` pt-BR para regra de negócio;
401, 403, 500 e 503 como na 001. Todo endpoint declara `Results<...>` com `TypedResults`.

## Sistemas de acesso

| Método e rota | Policy | Resultados |
|---|---|---|
| `GET /api/access-systems` | Reader | `Ok<AccessSystemListItem[]>` |
| `GET /api/access-systems/{id}` | Reader | `Ok<AccessSystemDetail>`, `NotFound<ProblemDetails>` |
| `POST /api/access-systems` | Admin | `Created<AccessSystemDetail>`, `ValidationProblem`, `Conflict<ProblemDetails>` |
| `PUT /api/access-systems/{id}` | Admin | `Ok<AccessSystemDetail>`, `NotFound<ProblemDetails>`, `ValidationProblem`, `Conflict<ProblemDetails>` |
| `POST /api/access-systems/{id}/deactivate` | Admin | `Ok<AccessSystemDetail>`, `NotFound<ProblemDetails>`, `Conflict<ProblemDetails>` |
| `POST /api/access-systems/{id}/reactivate` | Admin | `Ok<AccessSystemDetail>`, `NotFound<ProblemDetails>` |

```text
AccessSystemListItem { id, name, description?, isActive, openGrantCount: int }
AccessSystemDetail   { ...AccessSystemListItem, notes?, openGrants: AccessGrant[], createdAt, updatedAt }
SystemRequest        { name, description?, notes? }
```

- 400: nome 1–200; descrição até 500.
- 409: nome já usado (`name_key`).
- Desativar com acesso aberto → 409 e nada é alterado (FR-002); o `ProblemDetails` traz a extensão
  `openGrants: AccessGrant[]` com pessoa e conta de cada acesso a revogar antes. Desativar sistema
  já desativado (ou reativar ativo) é idempotente.

## Acessos

| Método e rota | Policy | Resultados |
|---|---|---|
| `GET /api/persons/{id}/accesses` | Reader | `Ok<AccessGrant[]>`, `NotFound<ProblemDetails>` |
| `POST /api/access-grants` | Admin | `Created<AccessGrant>`, `ValidationProblem`, `NotFound<ProblemDetails>`, `Conflict<ProblemDetails>` |
| `POST /api/access-grants/{id}/revoke` | Admin | `Ok<AccessGrant>`, `NotFound<ProblemDetails>`, `ValidationProblem`, `Conflict<ProblemDetails>` |
| `POST /api/access-grants/{id}/correction` | Admin | `Ok<AccessGrant>`, `NotFound<ProblemDetails>`, `ValidationProblem`, `Conflict<ProblemDetails>` |

```text
AccessGrant          { id, system: { id, name }, person: { id, displayName }, account,
                       startDate, endDate?, endReason?, note?, createdBy, createdAt, closedBy?, closedAt? }
AccessGrantRequest   { systemId, personId, account, startDate?, note? }   // startDate padrão: hoje
RevokeAccessRequest  { endDate?, note? }                                  // motivo = revocation
AccessCorrectionRequest { note: string }                                   // obrigatória
```

- 400: conta 1–200; data de início futura; data de fim futura.
- 404: sistema ou pessoa inexistente.
- 409: sistema desativado; pessoa manual desativada; pessoa desligada; acesso aberto já existente
  (`ux_access_grant_open`); período sobreposto; fim antes do início; acesso já encerrado.
- Pessoa desabilitada no Entra **não** é erro.
- `GET /api/persons/{id}/accesses` devolve abertos e encerrados; os encerrados por `correction` vêm
  marcados e a SPA os mostra à parte, fora do uso real.

## Desligamento

| Método e rota | Policy | Resultados |
|---|---|---|
| `GET /api/persons/{id}/offboardings` | Reader | `Ok<OffboardingSummary[]>`, `NotFound<ProblemDetails>` |
| `POST /api/persons/{id}/offboardings` | Admin | `Created<OffboardingDetail>` (aberto agora), `Ok<OffboardingDetail>` (já havia aberto), `NotFound<ProblemDetails>`, `Conflict<ProblemDetails>` |
| `GET /api/offboardings/{id}` | Reader | `Ok<OffboardingDetail>`, `NotFound<ProblemDetails>` |
| `POST /api/offboardings/{id}/refresh` | Admin | `Ok<OffboardingDetail>`, `NotFound<ProblemDetails>`, `Conflict<ProblemDetails>` |
| `POST /api/offboardings/{id}/complete` | Admin | `Ok<OffboardingDetail>`, `NotFound<ProblemDetails>`, `ValidationProblem`, `Conflict<ProblemDetails>` |
| `POST /api/offboardings/{id}/cancel` | Admin | `Ok<OffboardingDetail>`, `NotFound<ProblemDetails>`, `Conflict<ProblemDetails>` |
| `POST /api/offboarding-tasks/{taskId}/resolve` | Admin | `Ok<OffboardingTask>`, `NotFound<ProblemDetails>`, `ValidationProblem`, `Conflict<ProblemDetails>` |
| `POST /api/offboarding-tasks/{taskId}/reopen` | Admin | `Ok<OffboardingTask>`, `NotFound<ProblemDetails>`, `Conflict<ProblemDetails>` |
| `POST /api/persons/{id}/reinstate` | Admin | `Ok<PersonDetail>`, `NotFound<ProblemDetails>`, `Conflict<ProblemDetails>` |

```text
OffboardingSummary { id, status, effectiveDate?, openedBy, openedAt, closedBy?, closedAt?,
                     reinstatedBy?, reinstatedAt?, resolvedCount: int, taskCount: int }

TaskItem           { kind: "asset_assignment" | "license_grant" | "access_grant" | "license",
                     id: long, label: string,           // ex.: "NB-0042 · Notebook Dell Latitude",
                                                         //      "Claude Team", "ERP · joao.silva"
                     isOpen: bool,                       // vínculo/concessão/acesso ainda aberto; titularidade ainda da pessoa
                     licenseSource?: "manual" | "entra" }   // só em reduce_seat

OffboardingTask    { id, kind, item: TaskItem, dueDate?, status, justification?,
                     resolvedBy?, resolvedAt?, createdAt }

OffboardingDetail  { ...OffboardingSummary, person: { id, displayName },
                     checklistGeneratedAt, tasks: OffboardingTask[],
                     canComplete: bool }                 // todas resolvidas e nenhum item sem tarefa

ResolveTaskRequest    { status: "done" | "not_applicable", justification? }
CompleteRequest       { effectiveDate?: date }           // padrão: hoje
```

Regras:

- `POST /api/persons/{id}/offboardings` abre e gera o checklist (R4) ou devolve o aberto (FR-009).
  409: pessoa já desligada (reativar antes). Nenhum vínculo é alterado (FR-011).
- `refresh` só acrescenta tarefas para itens sem tarefa e atualiza `checklistGeneratedAt`; nunca
  altera tarefa existente (FR-017).
- `resolve` 400: `status` fora do enum; `not_applicable` sem `justification` não vazia (até 1000).
  `resolve` em tarefa já resolvida troca a resolução (autor e momento novos).
- `reopen` volta a `pending` e limpa justificativa, autor e momento (FR-015).
- 409 comum a `refresh`, `complete`, `cancel`, `resolve`, `reopen`: desligamento não está aberto
  (FR-026).
- `complete`:
  - 400: `effectiveDate` futura.
  - 409 **com pendências** quando há tarefa pendente ou item sem tarefa (FR-019). Nada é alterado.
    O `ProblemDetails` traz a extensão:

    ```text
    missing: { pendingTasks: OffboardingTask[],
               itemsWithoutTask: { kind: OffboardingTaskKind, item: TaskItem }[] }
    ```

  - 409: `effectiveDate` anterior ao início de algum item a encerrar (a mensagem cita o item).
  - Sucesso: efeitos do [data-model.md](../data-model.md#efeitos-da-conclusão-research-r5), numa
    única transação (FR-021, FR-022, FR-022a).
- `cancel` não altera vínculo, concessão, acesso nem tarefa (FR-025).
- `reinstate` 409: pessoa não está desligada. Não reabre nada (FR-027).

## Acréscimos em rotas existentes

| Rota | Acréscimo |
|---|---|
| `GET /api/persons` | cada item ganha `offboardedOn?: date` e `hasOpenOffboarding: bool` (FR-032) |
| `GET /api/persons/{id}` | idem, mais `openOffboardingId?: long` |
| `POST /api/assets/{id}/assign`, `.../transfer` | 409 "Pessoa desligada" (FR-030) |
| `POST /api/licenses/{id}/grants` (alvo pessoa) | 409 "Pessoa desligada" (FR-030) |
| `GET /api/persons/{id}/licenses`, `GET /api/assets/{id}/licenses`, `GET /api/assets/{id}/timeline` | `endReason` pode ser `offboarding` |

A sincronização (`POST /api/sync/entra`) não muda de contrato; ela nunca abre, conclui, cancela nem desfaz
desligamentos (FR-028).
