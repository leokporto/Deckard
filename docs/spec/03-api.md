# 03 — API

.NET 10, Minimal APIs, Dapper. Sem Controllers, sem MediatR, sem repositório genérico.

---

## Estrutura dos projetos

```
src/
  Spin.Itam.Api/
    Program.cs
    Endpoints/            AssetEndpoints.cs, PersonEndpoints.cs, ...
    Contracts/            DTOs de request/response (records)
    Validation/           FluentValidation validators
    Auth/                 Policies, extração de actor, TenantContext
    Hubs/JobsHub.cs
  Spin.Itam.Core/         domínio puro: enums, regras, resultados. Sem I/O
  Spin.Itam.Infrastructure/
    Data/                 DbConnectionFactory, queries Dapper, type handlers
    Graph/                GraphUserReader, GraphLicenseReader
    Jobs/                 NightlyJobService, regras de notificação
    Notifications/        SmtpNotificationSender, NullNotificationSender
  Spin.Itam.Migrator/     console DbUp + Scripts/*.sql (embedded resources)
```

**Organização dos endpoints.** Cada arquivo em `Endpoints/` expõe um método de extensão `MapXxxEndpoints(this IEndpointRouteBuilder)`. `Program.cs` apenas encadeia as chamadas.

**Serviços.** Classes concretas registradas em DI, injetadas diretamente no handler do endpoint. Interface só quando existe uma segunda implementação real (`INotificationSender` tem SMTP e Null) ou quando é fronteira externa mockada em teste (`IGraphUserReader`). Não crie interface para ter interface.

---

## Convenções

| Item | Regra |
|---|---|
| Base path | `/api` |
| Nomes de rota | kebab-case plural: `/api/software-products` |
| JSON | camelCase, enums como **string** (`JsonStringEnumConverter`) |
| Paginação | `?page=1&pageSize=50`; resposta `{ items, page, pageSize, total }` |
| Ordenação | `?sort=field` / `?sort=-field` para descendente |
| Data as-of | `?asOf=2025-03-12T00:00:00Z` (ISO 8601, UTC) |
| Concorrência | header `If-Match: "<rowVersion>"` nos `PUT`; `409` se divergir |
| Erros | `ProblemDetails` RFC 9457 em todo `4xx`/`5xx` |
| OpenAPI | `Microsoft.AspNetCore.OpenApi` nativo + Scalar em `/scalar` (só em dev) |

**ProblemDetails — tipos usados**

| Status | `type` | Quando |
|---|---|---|
| 400 | `validation-error` | falha de FluentValidation; `errors` com campo → mensagens |
| 401 | — | token ausente/inválido |
| 403 | `insufficient-role` | autenticado sem role suficiente |
| 404 | `not-found` | recurso inexistente |
| 409 | `concurrency-conflict` | `row_version` divergente |
| 409 | `invalid-state` | regra de domínio violada (ex.: ativo já atribuído) |
| 409 | `read-only-source` | tentativa de editar registro com `source = entra` |
| 422 | `batch-preview-required` | commit de lote sem preview correspondente |

---

## Autorização

```csharp
options.AddPolicy("Admin",  p => p.RequireRole("Admin"));
options.AddPolicy("Reader", p => p.RequireRole("Admin", "Viewer"));
```

Regra geral: **todo `GET` exige `Reader`; todo `POST`/`PUT`/`DELETE` exige `Admin`.** Exceção: `/api/health` é anônimo, e `POST /api/notifications/{id}/read` aceita `Reader`.

**Actor.** Antes de qualquer transação de escrita, execute `SET LOCAL app.actor = @upn` na mesma conexão, para alimentar o `audit_log`. Encapsule isso em `IDbConnectionFactory.OpenForWriteAsync(actor)` — não deixe na mão de cada handler.

---

## Endpoints

### Health

```
GET  /api/health          → 200 { status, version, database, entraGraph }
```

Anônimo. Checa conexão com o banco. `entraGraph` reporta `configured` / `not-configured` / `error`, sem chamar o Graph a cada request.

### People

```
GET    /api/people?search=&department=&isActive=&page=&pageSize=
GET    /api/people/{id}
GET    /api/people/{id}/assets?asOf=
GET    /api/people/{id}/licenses?asOf=
POST   /api/people                       (source = manual)
PUT    /api/people/{id}
POST   /api/people/{id}/deactivate
```

`PUT` em pessoa com `source = entra` só aceita `costCenter`, `employeeId` e `internalNotes`. Tentar alterar outro campo devolve `409 read-only-source` indicando quais campos são gerenciados pelo Entra.

`GET /api/people/{id}` retorna também o resumo de pendências: contagem de assets e licenças abertas. É o que a tela de offboarding consome.

### Assets

```
GET    /api/assets?search=&type=&status=&assignedTo=&hasWarrantyExpiringInDays=&page=&pageSize=
GET    /api/assets/{id}
POST   /api/assets
PUT    /api/assets/{id}
GET    /api/assets/{id}/assignments          histórico completo, desc
GET    /api/assets/{id}/holder?asOf=         titular naquele instante (ou 204)
POST   /api/assets/{id}/assign               { personId, notes?, effectiveAt? }
POST   /api/assets/{id}/return               { endReason, notes?, effectiveAt? }
POST   /api/assets/{id}/transfer             { toPersonId, notes?, effectiveAt? }
GET    /api/assets/{id}/audit                trilha do audit_log
```

`effectiveAt` é opcional e default `now()`. Só `Admin` pode informar valor retroativo, e apenas se não gerar sobreposição — o banco rejeita e o handler traduz o erro `23P01` (exclusion violation) para `409 invalid-state` com mensagem legível.

`transfer` executa fechar + abrir na **mesma transação**, com o mesmo instante nos dois registros.

Efeito no `status` do asset:

| Operação | Status resultante |
|---|---|
| `assign` | `in_use` |
| `return` com `returned` | `in_stock` |
| `return` com `lost` / `stolen` | `lost` |
| `return` com `disposed` | `retired` |
| `transfer` | permanece `in_use` |

### Relatórios de inventário

```
GET  /api/reports/inventory-as-of?asOf=            quem tinha o quê
GET  /api/reports/assets-unassigned?days=90
GET  /api/reports/warranty-expiring?days=60
GET  /api/reports/shelfware
GET  /api/reports/licenses-expiring?days=30
GET  /api/reports/offboarding-pending
```

Todo relatório aceita `?format=csv` e devolve `text/csv` com BOM UTF-8 e separador `;` (Excel pt-BR).

### Software products

```
GET    /api/software-products?search=&vendor=&metric=&isActive=
GET    /api/software-products/{id}
POST   /api/software-products
PUT    /api/software-products/{id}
```

### Entitlements

```
GET    /api/software-products/{productId}/entitlements
GET    /api/entitlements/{id}                    inclui availability calculada
POST   /api/software-products/{productId}/entitlements
PUT    /api/entitlements/{id}
GET    /api/entitlements/{id}/allocations?asOf=&includeClosed=
```

`PUT` em entitlement com `source = entra` → `409 read-only-source`.

Resposta de `GET /api/entitlements/{id}`:

```json
{
  "id": 12,
  "product": { "id": 3, "vendor": "Microsoft", "name": "Microsoft 365", "edition": "E3",
               "licenseMetric": "perUser" },
  "quantity": 30,
  "allocated": 27,
  "available": 3,
  "isCalculable": true,
  "expiryDate": "2026-11-30",
  "source": "entra",
  "rowVersion": 4
}
```

Quando `isCalculable = false`, `allocated` e `available` vêm `null` — não zero.

### Allocations individuais

```
POST   /api/entitlements/{id}/allocations        { personId? , assetId?, notes? }
POST   /api/allocations/{id}/revoke              { endReason, notes? }
```

Validação: métrica `per_user` exige `personId`; `per_device` exige `assetId`. Pessoa inativa → `409 invalid-state`.

### Operações em lote

```
POST   /api/entitlements/{id}/batch/preview
POST   /api/entitlements/{id}/batch
POST   /api/license-batches/{id}/undo
GET    /api/license-batches?entitlementId=&page=
GET    /api/license-batches/{id}
```

**Preview — request**

```json
{
  "operationType": "assign",
  "targets": {
    "emails":     ["ana@spin.com.br", "BRUNO@SPIN.COM.BR ", ""],
    "personIds":  [14, 15],
    "assetTags":  [],
    "department": null
  }
}
```

Os quatro campos são combináveis e a união é deduplicada. `department` expande para todas as pessoas ativas daquele departamento.

**Preview — response**

```json
{
  "previewToken": "9f2c...",
  "expiresAt": "2026-08-07T14:32:00Z",
  "operationType": "assign",
  "resolved":     [{ "personId": 14, "displayName": "Ana Souza", "email": "ana@spin.com.br" }],
  "notFound":     ["fulano@spin.com.br"],
  "alreadyHeld":  [{ "personId": 15, "displayName": "Bruno Lima" }],
  "inactive":     [],
  "quantity": 30,
  "availableBefore": 3,
  "availableAfter": -2,
  "willOverallocate": true
}
```

**Commit — request**

```json
{ "previewToken": "9f2c...", "note": "Onboarding time de engenharia" }
```

O `previewToken` é obrigatório e vale **15 minutos**. Guarde-o em cache em memória (`IMemoryCache`) junto com a lista resolvida — o commit não reprocessa a entrada, ele aplica exatamente o que foi mostrado na tela. Token expirado ou inexistente → `422 batch-preview-required`.

Sobrealocação **não bloqueia** o commit; retorna `201` com `willOverallocate: true` no corpo e gera notificação.

Toda a gravação em uma transação. Se qualquer item falhar, tudo desfaz.

**Undo.** Só permitido se nenhuma allocation do lote foi modificada após `performed_at`. Caso contrário `409` com a lista de conflitos. Lote já desfeito → `409 invalid-state`.

Lotes com mais de 10 targets emitem progresso no SignalR. Abaixo disso, resposta síncrona basta.

### Sync com o Entra

```
POST   /api/sync/entra/users            → 202 { syncRunId }
POST   /api/sync/entra/licenses         → 202 { syncRunId }
GET    /api/sync/runs?source=&page=
GET    /api/sync/runs/{id}
```

`202` com `syncRunId`; o progresso vai pelo hub. Se já houver um sync `running` da mesma origem → `409 invalid-state`.

### Notificações

```
GET    /api/notifications?unreadOnly=true&severity=&page=
POST   /api/notifications/{id}/read
POST   /api/notifications/read-all
GET    /api/notifications/unread-count
```

---

## SignalR — `/hubs/jobs`

Autenticado. Token via `access_token` na query string (padrão do SignalR para WebSocket); configure o `JwtBearerEvents.OnMessageReceived` de acordo. Restrito à policy `Reader`.

**Servidor → cliente**

```csharp
JobStarted(string jobId, string jobType, int? totalSteps)
JobProgress(string jobId, int current, int total, string message)
JobCompleted(string jobId, string status, string? summary)
JobFailed(string jobId, string error)
NotificationCreated(int id, string severity, string title)
```

**Grupos.** Todos os clientes autenticados entram no grupo `jobs`. Não há necessidade de grupo por usuário neste volume.

**O hub não substitui a resposta HTTP.** Se o WebSocket cair, a operação continua e o resultado é obtido por `GET /api/sync/runs/{id}` ou `GET /api/license-batches/{id}`. O frontend deve tratar o hub como enfeite, nunca como fonte de verdade.

---

## Dapper — regras de uso

```csharp
// Program.cs, uma única vez
DefaultTypeMap.MatchNamesWithUnderscores = true;
SqlMapper.AddTypeHandler(new JsonbTypeHandler<Dictionary<string, object>>());
```

- Enums do PostgreSQL: mapeie com `NpgsqlDataSourceBuilder.MapEnum<T>()` no data source. Isso resolve ida e volta sem cast manual.
- Use `NpgsqlDataSource` singleton, não `new NpgsqlConnection(...)` avulso.
- SQL fica em **const string** dentro da classe de query, não em arquivo `.sql` separado nem em string interpolada.
- **Nunca** interpole valores na query. Ordenação dinâmica usa `switch` sobre lista branca de colunas.
- Transação explícita em toda operação multi-tabela (`assign`/`transfer`/batch/undo).

**Tradução de erros do PostgreSQL**

| SQLSTATE | Resposta |
|---|---|
| `23505` unique_violation | `409 invalid-state`, com o nome do constraint traduzido para mensagem em pt-BR |
| `23P01` exclusion_violation | `409 invalid-state` — "o ativo já possui atribuição nesse período" |
| `23503` foreign_key_violation | `400 validation-error` |
| `23514` check_violation | `400 validation-error` |

Centralize em um `ExceptionHandler` global que converte `PostgresException` em `ProblemDetails`. Nenhum handler deve tratar isso individualmente.

---

## Configuração

Chaves com prefixo `Spin__`. Duplo underscore separa nível.

```
Spin__Database__ConnectionString
Spin__Entra__TenantId
Spin__Entra__ClientId
Spin__Entra__ClientSecret          (secret)
Spin__Entra__Audience
Spin__Jobs__NightlyEnabled          true|false
Spin__Jobs__NightlyTime             03:00
Spin__Jobs__TimeZone                America/Sao_Paulo
Spin__Notifications__Smtp__Host
Spin__Notifications__Smtp__Port
Spin__Notifications__Smtp__User
Spin__Notifications__Smtp__Password (secret)
Spin__Notifications__Smtp__From
Spin__Notifications__Recipients      lista separada por ;
Spin__Cors__AllowedOrigins           lista separada por ;
```

Bind com `IOptions<T>` e `ValidateOnStart()`. **Se um segredo obrigatório faltar, a aplicação deve falhar no startup com mensagem clara**, não degradar silenciosamente. Exceção: SMTP ausente é válido — cai para `NullNotificationSender` e loga um warning único no startup.

---

## Testes

**Integração** (`Spin.Itam.IntegrationTests`) é onde está o valor com Dapper.

- `PostgreSqlContainer` via Testcontainers, uma instância por assembly (`IAssemblyFixture` do xUnit v3).
- DbUp roda no fixture, aplicando os mesmos scripts de produção.
- Isolamento entre testes: `TRUNCATE ... RESTART IDENTITY CASCADE` das tabelas de dados antes de cada teste. Não use transação com rollback — ela mascara o comportamento das exclusion constraints.
- `WebApplicationFactory` com autenticação substituída por um handler de teste que injeta as claims da role desejada.
- Bogus para gerar dados; NSubstitute só para `IGraphUserReader` e `INotificationSender`.

**Cenários que precisam existir**, independentemente da cobertura:

1. Assign → transfer → return, com verificação as-of em três instantes distintos
2. Assign duplo no mesmo ativo → `409`
3. Assign retroativo sobrepondo intervalo existente → `409`
4. Preview de lote com e-mail inexistente, pessoa inativa e pessoa já alocada
5. Commit de lote → undo → saldo volta ao valor original
6. Undo de lote com allocation modificada depois → `409`
7. `PUT` em entitlement `source = entra` → `409 read-only-source`
8. `PUT` com `If-Match` desatualizado → `409 concurrency-conflict`
9. Sync de usuários: criação, atualização e desativação de quem sumiu do tenant
10. Job noturno idempotente: duas execuções no mesmo dia geram um `job_run` só

**Unitários** (`Spin.Itam.UnitTests`): regras de notificação, parser de e-mails do preview, cálculo de disponibilidade, agendador do job noturno com `TimeProvider` fake.
