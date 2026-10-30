# Contrato HTTP: 003-licencas

Mesmas convenções da [001](../../001-pessoas-ativos/contracts/http-api.md): base `/api`, JSON
camelCase, datas `yyyy-MM-dd`, enums snake_case ([data-model.md](../data-model.md)), `Reader` =
Admin ou Viewer, `Admin` = Admin. 400 `ValidationProblem` para entrada inválida, 404/409
`ProblemDetails` pt-BR para regra de negócio; 401, 403, 500 e 503 como na 001.

## Licenças

| Método e rota | Policy | Resultados |
|---|---|---|
| `GET /api/licenses` | Reader | `Ok<LicenseListItem[]>` |
| `GET /api/licenses/{id}` | Reader | `Ok<LicenseDetail>`, `NotFound<ProblemDetails>` |
| `POST /api/licenses` | Admin | `Created<LicenseDetail>`, `ValidationProblem`, `Conflict<ProblemDetails>` |
| `PUT /api/licenses/{id}` | Admin | `Ok<LicenseDetail>`, `NotFound<ProblemDetails>`, `ValidationProblem`, `Conflict<ProblemDetails>` |
| `POST /api/licenses/{id}/deactivate` | Admin | `Ok<LicenseDetail>`, `NotFound<ProblemDetails>`, `Conflict<ProblemDetails>` |
| `POST /api/licenses/{id}/reactivate` | Admin | `Ok<LicenseDetail>`, `NotFound<ProblemDetails>`, `Conflict<ProblemDetails>` |

```text
LicenseUsage      { consumed: int | null, available: int | null, effectiveEndDate: date | null,
                    endDateInherited: bool, overAllocated: bool, unassignedPaidSeats: int }

LicenseListItem   { id, kind, parentId: long | null, name, vendor?, metric?, quantity?, origin?,
                    billing?, nextBillingDate?, devTestOnly, isActive, source, usage: LicenseUsage }

LicenseRef        { id, name }
GrantTarget       { personId?: long, assetId?: long, name: string }   // name = pessoa ou etiqueta
LicenseGrant      { id, licenseId, licenseName, target: GrantTarget, units?, source,
                    startDate, endDate?, endReason?, note?, createdBy, createdAt, closedBy?, closedAt? }

LicenseDetail     { ...LicenseListItem, startDate?, endDate?, cost?, costPeriod?, contract?,
                    portalUrl?, holder: { personId, displayName } | null, notes?, skuPartNumber?,
                    package: LicenseRef | null,
                    children: { license: LicenseListItem, openGrants: LicenseGrant[] }[],  // vazio se não é pacote
                    openGrants: LicenseGrant[], closedGrants: LicenseGrant[],
                    createdAt, updatedAt }

CreateLicenseRequest { kind, parentId?, name, vendor?, metric?, quantity?, origin?, billing?,
                       startDate?, endDate?, nextBillingDate?, cost?, costPeriod?, contract?,
                       portalUrl?, holderPersonId?, devTestOnly, notes? }
UpdateLicenseRequest { mesmos campos, sem kind }
```

Validação (400): nome 1–200; pacote sem `parentId`/`metric`/`quantity`; licença com `metric`;
`quantity` ≥ 0 e obrigatória exceto em `shared`; OEM só `per_device`/`per_core`;
`included_in_package` exige `parentId`; `per_seat` exige `nextBillingDate` em licença `manual` (em `entra` é opcional); `endDate ≥ startDate`;
`cost ≥ 0` com `costPeriod`; `portalUrl` http(s) absoluta.

Conflito (409): `parentId` não é pacote ativo; licença `entra` com campo espelhado alterado
(nome, fornecedor, quantidade, métrica, origem); métrica ou origem alterada com concessão aberta;
`kind` alterado (não existe no `UpdateLicenseRequest`); desativar/reativar licença `entra`; desativar
pacote com filhas ativas; titular inexistente.

Desativar encerra as concessões abertas com `license_deactivated` na mesma transação (FR-025).
Reativar não reabre concessões.

## Concessões

| Método e rota | Policy | Resultados |
|---|---|---|
| `POST /api/licenses/{id}/grants` | Admin | `Created<LicenseGrant>`, `NotFound<ProblemDetails>`, `ValidationProblem`, `Conflict<ProblemDetails>` |
| `POST /api/license-grants/{grantId}/end` | Admin | `Ok<LicenseGrant>`, `NotFound<ProblemDetails>`, `ValidationProblem`, `Conflict<ProblemDetails>` |
| `POST /api/license-grants/{grantId}/correction` | Admin | `Ok<LicenseGrant>`, `NotFound<ProblemDetails>`, `ValidationProblem`, `Conflict<ProblemDetails>` |

```text
GrantRequest      { personId?: long, assetId?: long, units?: int, startDate?: date, note? }
EndGrantRequest   { endDate?: date, note? }          // motivo = removal
CorrectionRequest { note: string }                   // obrigatória
```

- 400: nenhum ou os dois alvos; `units` ausente ou ≤ 0 em `per_core`, presente nas demais; data
  futura.
- 409 (mensagens de `LicenseRules`): alvo incompatível com a métrica; pacote; licença desativada;
  licença `entra`; ativo desativado ou perdido; pessoa manual desativada; OEM presa a outro ativo;
  concessão aberta já existente para o alvo (`ux_license_grant_open_*`); período sobreposto;
  encerramento antes do início; encerrar ou corrigir concessão `entra`; concessão já encerrada.
- Sobrealocação **não** é erro: a concessão é criada e `usage.overAllocated` fica `true`
  (constitution VI).
- Resposta de criação traz a concessão; a SPA invalida licença, lista, pessoa e ativo.

## Pessoas e ativos (acréscimos)

| Método e rota | Policy | Resultados |
|---|---|---|
| `GET /api/persons/{id}/licenses` | Reader | `Ok<PersonLicenses>`, `NotFound<ProblemDetails>` |
| `GET /api/assets/{id}/licenses` | Reader | `Ok<AssetLicenses>`, `NotFound<ProblemDetails>` |

```text
PersonLicenses { open: LicenseGrant[], past: LicenseGrant[],          // past sem correções
                 held: { license: LicenseListItem, openGrants: LicenseGrant[] }[] }   // titular
AssetLicenses  { open: (LicenseGrant & { devTestOnly: bool, metric })[],
                 past: LicenseGrant[],
                 coveredByHost: { host: { id, assetTag }, grants: LicenseGrant[] } | null }
```

`coveredByHost` só para `virtual_server` com hospedeiro; traz as concessões abertas de licenças
`per_core` ao hospedeiro e não altera consumo.

Efeito colateral nas rotas da 001 (sem mudança de assinatura): `POST /api/assets/{id}/status` e
`POST /api/assets/{id}/return` com estado `retired`/`lost` encerram as concessões de licença do ativo
e desativam as licenças OEM dele na mesma transação (research R7).

## Sincronização (acréscimo)

`SyncRunResponse` ganha `licensesCreated`, `licensesUpdated`, `licensesDeactivated`,
`grantsOpened`, `grantsClosed` (todas `int`). Rotas e resultados inalterados.

## Rotas da SPA

| Rota | Tela |
|---|---|
| `/licencas` | Lista em árvore (pacotes expansíveis), busca por nome/fornecedor, filtro ativas/desativadas |
| `/licencas/:id` | Detalhe da licença ou do pacote |
| `/pessoas/:id` | + seção "Licenças" (concedidas, passadas, titular) |
| `/ativos/:id` | + seção "Licenças" (concedidas, passadas, cobertas pelo hospedeiro) |
