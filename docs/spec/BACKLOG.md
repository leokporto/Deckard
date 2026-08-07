# Backlog — Spin ITAM

Execução em **fatias verticais**. Cada fatia atravessa schema → API → UI → teste e termina em algo demonstrável.

## Como trabalhar

1. Leia `docs/spec/00-decisions.md` e `docs/spec/01-domain.md` antes de qualquer fatia.
2. Uma fatia por vez, um PR/commit por fatia. **Não adiante trabalho de fatias futuras.**
3. Ao terminar, execute os comandos de aceite e cole a saída. Só então siga.
4. Se a spec estiver ambígua ou errada, **pare e pergunte**. Não decida sozinho e siga em frente.
5. Mudança de schema = script novo em `Migrator/Scripts/`, nunca edição de script já aplicado. Atualize `docs/spec/02-schema.sql` no mesmo commit.

Legenda: `[ ]` pendente · `[~]` em andamento · `[x]` aceito

---

## Fatia 0 — Esqueleto ponta a ponta

**Objetivo:** provar o encanamento. Nenhuma regra de negócio.

- [ ] Solution, projetos e referências conforme `03-api.md`
- [ ] `compose.yaml` + `compose.override.yaml`; `docker compose up -d db adminer` sobe o Postgres
- [ ] Migrator com DbUp, script `0001_initial_schema.sql` criando extensões, enums e funções de infra
- [ ] API com Serilog, ProblemDetails global, OpenAPI + Scalar em dev, `GET /api/health` anônimo verificando o banco
- [ ] `NpgsqlDataSource` singleton, `MatchNamesWithUnderscores`, mapeamento dos enums
- [ ] Frontend Vite rodando, proxy `/api` funcionando, layout base (shell + sidebar) com shadcn/ui
- [ ] Fixture de integração com `PostgreSqlContainer` + DbUp; um teste chamando `/api/health`
- [ ] `.env.example`, `web/.env.example`, `.gitignore`, `.dockerignore`

**Aceite**

```bash
docker compose up -d db && dotnet run --project src/Spin.Itam.Migrator
dotnet test                                    # verde
curl -s localhost:5080/api/health | jq         # status ok, database ok
cd web && npm run build && npx tsc --noEmit    # sem erro
```

---

## Fatia 1 — Autenticação Entra ID

**Objetivo:** ninguém entra sem role.

- [ ] `Microsoft.Identity.Web` validando JWT; policies `Admin` e `Reader`
- [ ] `GET /api/me` devolvendo nome, e-mail e roles do token
- [ ] `IDbConnectionFactory.OpenForWriteAsync(actor)` aplicando `SET LOCAL app.actor`
- [ ] Handler de autenticação de teste (`TestAuthHandler`) para os testes de integração
- [ ] MSAL React com redirect, `useRole()`, tela de "sem permissão" com UPN visível
- [ ] `api/client.ts` com token, `ApiError` e tratamento de ProblemDetails
- [ ] Header mostrando usuário logado e badge da role

**Aceite:** requisição sem token → 401; com token sem role → 403; login real no tenant funciona no browser; testes cobrindo 401/403/200.

---

## Fatia 2 — Pessoas + sync do Entra (leitura)

**Objetivo:** dado real no sistema já na segunda semana.

- [ ] Script `0002` com `person` + triggers + `audit_log`
- [ ] CRUD de pessoa manual; `PUT` respeitando campos read-only quando `source = entra`
- [ ] `GraphUserReader` com `ClientSecretCredential`, paginação, `Select` explícito
- [ ] Script `0003` com `sync_run`
- [ ] `POST /api/sync/entra/users` → 202, executa em background, grava `sync_run`
- [ ] Lógica de match (`entra_object_id` → fallback e-mail), criação, atualização, desativação de ausentes
- [ ] Tela de listagem e detalhe de pessoa; botão de sync na área admin
- [ ] Testes: sync com `IGraphUserReader` mockado cobrindo criar / atualizar / desativar; `PUT` em campo gerenciado → 409

**Aceite:** sync real contra o tenant traz os ~30 colaboradores; segunda execução não duplica; `audit_log` registra as inserções.

---

## Fatia 3 — Ativos e histórico temporal

**Objetivo:** o núcleo do ITAM. É a fatia mais importante do projeto.

- [ ] Script `0004` com `asset`, `assignment`, exclusion constraint, views e funções as-of
- [ ] CRUD de ativo, incluindo `attributes jsonb` e `parentAssetId`
- [ ] `assign` / `return` / `transfer` transacionais, com transição de `status`
- [ ] `GET /api/assets/{id}/holder?asOf=` e `GET /api/reports/inventory-as-of?asOf=`
- [ ] Tradução de `23P01` para 409 com mensagem em pt-BR
- [ ] Suporte a `effectiveAt` retroativo (só `Admin`)
- [ ] Lista de ativos com filtros; detalhe com abas Dados / Histórico / Filhos
- [ ] Timeline formatada com duração e badge de motivo
- [ ] `AsOfDatePicker` + banner quando a data não é hoje
- [ ] Testes: os cenários 1, 2 e 3 de `03-api.md`

**Aceite**

```
# cenário manual reproduzível
assign(NB-01 → Ana) em T1
transfer(NB-01 → Bruno) em T2
return(NB-01, returned) em T3

GET holder?asOf=T1+1h  → Ana
GET holder?asOf=T2+1h  → Bruno
GET holder?asOf=T3+1h  → 204
```

---

## Fatia 4 — Software, entitlements e allocation individual

- [ ] Script `0005` com `software_product`, `license_entitlement`, `license_allocation`, exclusion constraints, view de disponibilidade
- [ ] CRUD de produto e entitlement; bloqueio de edição quando `source = entra`
- [ ] Allocation e revoke individuais, com validação de métrica × alvo
- [ ] Disponibilidade sempre calculada; `null` quando métrica não é calculável
- [ ] Sobrealocação permitida e sinalizada
- [ ] Telas de software, entitlement e allocation; barra de ocupação
- [ ] Concorrência com `If-Match` / `row_version` nos `PUT`
- [ ] Testes: cenários 7 e 8; alocação de pessoa inativa → 409

**Aceite:** cadastro manual de um produto não-Microsoft (ex.: Claude Team, 20 licenças), alocação para 3 pessoas, disponível = 17; `PUT` com `If-Match` velho → 409.

---

## Fatia 5 — Operações em lote

**Objetivo:** a funcionalidade que economiza tempo de verdade.

- [ ] Script `0006` com `license_batch_operation` e a FK em `license_allocation`
- [ ] Parser de alvos: e-mails colados, IDs, tags, departamento — união deduplicada, tolerante a espaço e caixa
- [ ] `POST /batch/preview` com classificação em quatro grupos e `previewToken` em `IMemoryCache` (15 min)
- [ ] `POST /batch` transacional consumindo o token; `422` se ausente/expirado
- [ ] `POST /license-batches/{id}/undo` com verificação de alterações posteriores
- [ ] Página de lote em três passos, com checkbox de ciência na sobrealocação
- [ ] Histórico de lotes com ação de desfazer; lote desfeito riscado
- [ ] Testes: cenários 4, 5 e 6

**Aceite:** colar 20 e-mails (com 1 inexistente, 1 inativo, 1 já alocado) → preview mostra 17/1/1/1; commit cria 17 allocations; undo devolve o saldo ao valor original.

---

## Fatia 6 — Sync de licenças M365

- [ ] `GraphLicenseReader` lendo `/subscribedSkus` e `assignedLicenses`
- [ ] Dicionário `skuPartNumber` → nome amigável, com fallback
- [ ] Upsert de produtos e entitlements com `source = entra`
- [ ] Reconciliação de allocations: abre o que existe no tenant, fecha o que sumiu (`correction`)
- [ ] `POST /api/sync/entra/licenses`, registrado em `sync_run`
- [ ] Relatório de shelfware (`GET /api/reports/shelfware`)
- [ ] Testes: reconciliação com reader mockado cobrindo abrir, fechar e no-op

**Aceite:** após o sync, os SKUs do tenant aparecem com quantidade e alocação batendo com o admin center; segunda execução não gera movimento.

---

## Fatia 7 — SignalR

- [ ] `JobsHub` autenticado, token via query string, grupo `jobs`
- [ ] Eventos emitidos pelos syncs e por lotes com mais de 10 alvos
- [ ] `useJobHub` com reconexão automática e degradação silenciosa
- [ ] Barras de progresso na tela de admin e no passo 3 do lote
- [ ] `JobCompleted` invalidando as queries afetadas

**Aceite:** disparar sync manual com a aba aberta mostra progresso ao vivo; matar o WebSocket não interrompe a operação, e o resultado aparece via `GET`.

---

## Fatia 8 — Job noturno e notificações

- [ ] Script `0007` com `notification` e `job_run`
- [ ] `NightlyJobService` com `PeriodicTimer` + `TimeProvider`, guarda de idempotência em `job_run`
- [ ] As 8 regras de `01-domain.md`, com `dedup_key` e resolução automática
- [ ] `INotificationSender`: SMTP (MailKit) e Null; warning único no startup se não configurado
- [ ] Endpoints de notificação; sino com contador no header
- [ ] Tela de notificações agrupada por severidade
- [ ] Testes: cenário 10; cada regra com dado sintético; dedup não reemite

**Aceite:** com um vencimento a 15 dias e uma pessoa inativa com licença, a execução manual do job gera exatamente 2 notificações; rodar de novo não gera mais nenhuma.

---

## Fatia 9 — Relatórios, exportação e carga inicial

- [ ] Todos os relatórios de `03-api.md` com `?format=csv` (BOM UTF-8, separador `;`)
- [ ] Página de relatórios com cartões e botão de exportar
- [ ] Dashboard com os cartões-resumo
- [ ] Importador CSV de ativos e de produtos/entitlements: preview com validação linha a linha antes de gravar
- [ ] Tela de auditoria com filtros (só `Admin`)

**Aceite:** importar a planilha atual de ativos via CSV, conferir contagem e exportar o inventário as-of de hoje.

---

## Fatia 10 — Publicação

- [ ] Dockerfile multi-estágio construindo web + api numa imagem
- [ ] `MapFallbackToFile("index.html")` na API
- [ ] `compose.yaml` completo validado localmente com `--build`
- [ ] Túnel Cloudflare configurado; redirect URI de produção no Entra
- [ ] Cron de backup + **restauração testada em ambiente separado**
- [ ] `README.md` com setup de dev, publicação e rotina de troubleshooting

**Aceite:** sistema acessível pela URL de produção, login com Entra, sync noturno agendado, dump restaurado com sucesso em outra instância.

---

## Depois do MVP

Não iniciar sem conversa prévia:

- GitHub Actions: build, teste, push para GHCR, deploy por SSH
- Federated credential no lugar do client secret
- Uso real de licença (`signInActivity`, exige Entra ID P1)
- Anexos: nota fiscal e contrato em PDF
- Etiquetas QR/código de barras para conferência de inventário
- Ciclo de vida: alerta de renovação de equipamento, depreciação
- Integração com o helpdesk da terceirizada
