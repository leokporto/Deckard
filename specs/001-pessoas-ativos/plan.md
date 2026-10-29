# Implementation Plan: Pessoas e ativos

**Branch**: `001-pessoas-ativos` | **Date**: 2026-10-28 (revisado em 2026-10-29: banco PostgreSQL → Azure SQL Database) | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/001-pessoas-ativos/spec.md`

## Summary

Primeira feature do Deckard e base técnica das seguintes. Entrega acesso por papéis (Admin/Viewer) com
login corporativo, pessoas sincronizadas do Entra ID (somente leitura) mais terceirizados manuais, e o
ciclo de vida de ativos com histórico append-only: entrega, transferência, devolução, mudança de estado,
correção e registro de período anterior. As consultas centrais são a linha do tempo do ativo e, na tela da
pessoa, quem usou antes cada máquina que ela tem hoje.

Abordagem: API Minimal em .NET 10 com Dapper sobre SQL Server — Azure SQL Database (oferta gratuita,
serverless) em produção e SQL Server em contêiner em dev e testes; regras de ciclo de vida e o cálculo da
sincronização como funções puras em `Deckard.Core`; invariantes de histórico garantidas por índice único
filtrado, `CHECK`s e lock de linha do ativo (`UPDLOCK`); SPA React servida pela mesma imagem Docker.
Também limpa o scaffold do que a constitution ou o SDD já removeram (research R1).

## Technical Context

**Language/Version**: C# / .NET 10 (LTS); TypeScript ~6.0 strict

**Primary Dependencies**: ASP.NET Core Minimal APIs, Dapper, Microsoft.Data.SqlClient, DbUp (dbup-sqlserver), FluentValidation,
Microsoft.Extensions.Resilience, Microsoft.Identity.Web, Microsoft.Graph + Azure.Identity, Serilog,
OpenAPI + Scalar (dev); React 19, Vite, React Router, TanStack Query/Table, react-hook-form + zod,
Tailwind v4, shadcn/ui, lucide-react, date-fns (pt-BR), MSAL React

**Storage**: SQL Server — Azure SQL Database, oferta gratuita General Purpose serverless, em produção
(pausa após 15 min sem sessão; 100.000 vCore-segundos/mês; research R14); `mssql/server:2025-latest` em
Docker em dev e teste

**Testing**: xUnit v3 (Microsoft.Testing.Platform), Shouldly, Bogus, NSubstitute, Testcontainers.MsSql,
WebApplicationFactory com handler de autenticação de teste; Vitest + Testing Library (+ msw)

**Target Platform**: contêiner Linux (imagem única API + SPA) atrás de Cloudflare Tunnel; navegadores
desktop atuais

**Project Type**: aplicação web (API + SPA)

**Performance Goals**: nenhuma meta específica (princípio I); telas respondem de forma imediata para o
usuário com dezenas de registros

**Constraints**: histórico imutável; Entra somente leitura; toda rota autenticada; retry com backoff e
jitter só para falhas transitórias, dimensionado para cobrir a retomada do banco pausado (~1 min); nada
mantém conexão aberta com o banco sem uso (health check não consulta o banco); interface em pt-BR; datas
efetivas no calendário de São Paulo

**Scale/Scope**: ~30 pessoas, ~40 ativos, 1–3 usuários; 5 telas (2 listas, 2 detalhes, sem acesso)

Nenhum item `NEEDS CLARIFICATION`: as decisões abertas estão resolvidas em [research.md](research.md).

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Princípio | Como o plan atende | Status |
|---|---|---|
| I. Escala pequena | Sem paginação, cache ou filtro no servidor; listas completas filtradas no cliente (R10) | ✅ |
| II. Simplicidade | Só o que a spec pede; coluna de desligamento adiada para 003 (R12); CSV, e-mail, SignalR e cache removidos do scaffold (R1) | ✅ |
| III. Histórico imutável | `asset_assignment` e `asset_status_change` append-only; único `UPDATE` permitido é fechar vínculo aberto; correção como motivo; sem `DELETE` em nenhuma tabela | ✅ |
| IV. Entra somente leitura | Só `GET` no Graph; permissões `*.Read.All`; campos espelhados recusados no `PUT` (409) | ✅ |
| V. Nada revogado sem ação humana | Todo encerramento de vínculo vem de uma ação do Admin; a sincronização nunca fecha vínculo | ✅ |
| VI. Sinalizar, não bloquear | Pessoa desabilitada no Entra pode receber ativo; terceirizado desativado mantém vínculos | ✅ (ver nota 1) |
| VII. Schema SQL é a fonte | DbUp (`dbup-sqlserver`) + `0001_initial_schema.sql` em T-SQL; sem ORM (R2) | ✅ |
| VIII. Contratos HTTP explícitos | Todo endpoint com `Results<...>` e `TypedResults` ([contracts/http-api.md](contracts/http-api.md)); 400 `ValidationProblem`, demais `ProblemDetails` | ✅ |
| IX. Resiliência | Pipeline `sql` com retry exponencial + jitter só em números de erro transitórios (inclui 40613 da retomada), ~70 s, timeout, retry da transação inteira; Graph com retry nativo + timeout; espera do banco no startup da API e do Migrator; falha logada e propagada (R6, R7) | ✅ |
| X. Segurança por padrão | Fallback policy autenticada em toda rota da API; `/api/health` anônimo; estáticos da SPA públicos (constitution 2.0.1); escrita só `Admin`; `ValidateOnStart` em segredos; user-secrets/variáveis de ambiente; banco com TLS obrigatório, firewall por IP e usuário contido sem papel de servidor (R14) | ✅ |
| XI. Deploy em containers | Imagem multi-estágio; SQL Server em Docker só no `compose.yaml` (dev) e Testcontainers; produção no Azure SQL Database (R13) | ✅ |
| XII. Testes contra banco real | Unicidade do vínculo aberto, sobreposição, transferência e sincronização testadas com Testcontainers.MsSql | ✅ |
| XIII. Idiomas | Código/log em inglês; UI, mensagens de erro e docs em pt-BR | ✅ |
| Restrições de plataforma | .NET 10 Minimal APIs sem controllers/MediatR; SQL Server/Azure SQL com Dapper; DbUp em console; React strict sem `any`; Entra OIDC | ✅ |

**Nota 1**: terceirizado *desativado* não pode receber ativo novo (409). Não é situação irregular a
sinalizar: desativar um cadastro manual é a forma de dizer que ele não deve mais ser usado (princípio III).

**Re-check pós-design**: data-model, contratos e quickstart mantêm todos os itens acima. Nenhuma violação;
Complexity Tracking vazio.

**Re-check após a troca de banco (2026-10-29)**: verificado contra a constitution 2.0.0 (hoje 2.0.1), que passou a
prever Azure SQL Database e SQL Server (IX, XI, XII, Restrições de Plataforma). Contratos HTTP inalterados
(enums continuam strings snake_case; datas no mesmo formato). Nenhuma violação.

## Project Structure

### Documentation (this feature)

```text
specs/001-pessoas-ativos/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── http-api.md
├── checklists/
│   └── requirements.md
└── tasks.md             # gerado por /speckit-tasks
```

### Source Code (repository root)

```text
api/
├── Directory.Build.props                 # existente; .csproj deixam de repetir propriedades
├── src/
│   ├── Deckard.Api/
│   │   ├── Program.cs                    # composição: Serilog, auth, ProblemDetails, OpenAPI, endpoints, SPA fallback
│   │   ├── Auth/                         # policies Admin/Reader, CurrentUser (UPN do token)
│   │   ├── Contracts/                    # records de request/response por área
│   │   ├── Endpoints/                    # HealthEndpoints, MeEndpoints, PersonEndpoints, SyncEndpoints, AssetEndpoints
│   │   ├── Errors/                       # GlobalExceptionHandler, ConstraintMessages (pt-BR)
│   │   └── Validation/                   # validadores FluentValidation + filtro → ValidationProblem
│   ├── Deckard.Core/
│   │   ├── Assets/                       # enums, AssetRules (ciclo de vida puro), PeriodRules
│   │   ├── People/                       # PersonSource, regras de edição por origem
│   │   └── Sync/                         # EntraUser (snapshot), EntraSyncPlanner (diff puro)
│   ├── Deckard.Infrastructure/
│   │   ├── Data/                         # SqlConnectionFactory, DapperSetup, EnumText, SqlErrors,
│   │   │                                 # SqlResilience, Db, DatabaseUnavailableException, DatabaseStartup,
│   │   │                                 # PersonStore, AssetStore, AssetMovements, SyncRunStore (SQL em const string)
│   │   ├── Graph/                        # IEntraDirectoryReader, GraphEntraDirectoryReader, EntraSyncService
│   │   └── Options/                      # DatabaseOptions, EntraOptions (ValidateOnStart)
│   └── Deckard.Migrator/
│       ├── Program.cs                    # espera o banco, depois MigrationRunner
│       ├── MigrationRunner.cs            # DbUp SQL Server; ensureDatabase só em dev/teste (R13)
│       └── Scripts/0001_initial_schema.sql   # T-SQL
└── tests/
    ├── Deckard.UnitTests/                # AssetRules, PeriodRules, EntraSyncPlanner, validadores
    └── Deckard.IntegrationTests/         # fixture MsSqlContainer por assembly, migrations via DbUp,
                                          # DELETE em ordem de FK entre testes, auth de teste, endpoints

web/src/                                  # raiz npm
└── src/
    ├── main.tsx                          # MsalProvider, QueryClientProvider, RouterProvider
    ├── app/                              # router, layout, guarda de papel, auth (MSAL config)
    ├── lib/                              # api.ts (fetch + token + ProblemDetails), format.ts (pt-BR, São Paulo), utils.ts
    ├── features/
    │   ├── access/                       # NoAccessPage, useMe, RequireAdmin (botão desabilitado + tooltip)
    │   ├── people/                       # PeopleListPage, PersonDetailPage, PersonForm, SyncButton, queries
    │   └── assets/                       # AssetListPage, AssetDetailPage, AssetForm, Timeline, diálogos de movimentação, queries
    ├── components/ui/                    # shadcn/ui existente
    └── test/setup.ts

compose.yaml                              # dev: db SQL Server (14330) — `docker compose up -d db`
compose.prod.yaml                         # produção: migrator, app, cloudflared (sem db; banco no Azure)
Dockerfile                                # multi-estágio; corrige cópia de Directory.Build.props e restore por .csproj
deploy/
└── README.md                             # Azure SQL gratuito: criação, firewall, usuário contido, alerta de cota,
                                          # teste de restauração point-in-time
```

**Structure Decision**: aplicação web com backend em `api/` (quatro projetos já existentes, separação
Api → Infrastructure → Core) e SPA em `web/src/`. `Deckard.Core` não referencia nada de I/O e concentra as
regras testáveis em unidade. `Deckard.Migrator` passa a referenciar `Deckard.Infrastructure` para reusar a
espera do banco (research R7). A única interface criada é `IEntraDirectoryReader` (fronteira externa
mockada). `Api/Errors/` é a única pasta além das listadas no CLAUDE.md, para o handler global de erros.

## Ordem sugerida de implementação

1. Limpeza do scaffold (R1), `Directory.Build.props`, Dockerfile, compose.
2. Schema `0001` em T-SQL, Migrator com DbUp, fixture de integração e teste de ida e volta dos enums e
   datas (R3).
3. Infra comum da API: options com `ValidateOnStart`, Serilog, pipeline de resiliência, espera do banco,
   ProblemDetails, autenticação/policies, `/api/health`, `/api/me`.
4. US1: pessoas (lista, detalhe, terceirizados) + SPA com login, layout, tela sem acesso.
5. US2: ativos e movimentações (regras em Core primeiro, depois store e endpoints, depois telas).
6. US3: linha do tempo. US4: tela da pessoa com detentores anteriores.
7. US5: sincronização manual com o Entra.
8. Produção: imagem, `compose.prod.yaml` e `deploy/README.md` (Azure SQL); validação do quickstart.

## Complexity Tracking

Sem violações da constitution a justificar.
