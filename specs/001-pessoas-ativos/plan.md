# Implementation Plan: Pessoas e ativos

**Branch**: `001-pessoas-ativos` | **Date**: 2026-10-28 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/001-pessoas-ativos/spec.md`

## Summary

Primeira feature do Deckard e base técnica das seguintes. Entrega acesso por papéis (Admin/Viewer) com
login corporativo, pessoas sincronizadas do Entra ID (somente leitura) mais terceirizados manuais, e o
ciclo de vida de ativos com histórico append-only: entrega, transferência, devolução, mudança de estado,
correção e registro de período anterior. As consultas centrais são a linha do tempo do ativo e, na tela da
pessoa, quem usou antes cada máquina que ela tem hoje.

Abordagem: API Minimal em .NET 10 com Dapper sobre PostgreSQL 17; regras de ciclo de vida e o cálculo da
sincronização como funções puras em `Deckard.Core`; invariantes de histórico garantidas por índice único
parcial, `CHECK`s e lock de linha do ativo; SPA React servida pela mesma imagem Docker. Também limpa o
scaffold do que a constitution ou o SDD já removeram (research R1).

## Technical Context

**Language/Version**: C# / .NET 10 (LTS); TypeScript ~6.0 strict

**Primary Dependencies**: ASP.NET Core Minimal APIs, Dapper, Npgsql, DbUp, FluentValidation,
Microsoft.Extensions.Resilience, Microsoft.Identity.Web, Microsoft.Graph + Azure.Identity, Serilog,
OpenAPI + Scalar (dev); React 19, Vite, React Router, TanStack Query/Table, react-hook-form + zod,
Tailwind v4, shadcn/ui, lucide-react, date-fns (pt-BR), MSAL React

**Storage**: PostgreSQL 17 (Docker em dev/teste; nativo em produção)

**Testing**: xUnit v3 (Microsoft.Testing.Platform), Shouldly, Bogus, NSubstitute, Testcontainers.PostgreSql,
WebApplicationFactory com handler de autenticação de teste; Vitest + Testing Library (+ msw)

**Target Platform**: contêiner Linux (imagem única API + SPA) atrás de Cloudflare Tunnel; navegadores
desktop atuais

**Project Type**: aplicação web (API + SPA)

**Performance Goals**: nenhuma meta específica (princípio I); telas respondem de forma imediata para o
usuário com dezenas de registros

**Constraints**: histórico imutável; Entra somente leitura; toda rota autenticada; retry com backoff e
jitter só para falhas transitórias; interface em pt-BR; datas efetivas no calendário de São Paulo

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
| VII. Schema SQL é a fonte | DbUp + `0001_initial_schema.sql`; sem ORM (R2) | ✅ |
| VIII. Contratos HTTP explícitos | Todo endpoint com `Results<...>` e `TypedResults` ([contracts/http-api.md](contracts/http-api.md)); 400 `ValidationProblem`, demais `ProblemDetails` | ✅ |
| IX. Resiliência | Pipeline `postgres` com retry exponencial + jitter só em transitórias, timeout, retry da transação inteira; Graph com retry nativo + timeout; espera do banco no startup; falha logada e propagada (R6, R7) | ✅ |
| X. Segurança por padrão | Fallback policy autenticada; `/api/health` anônimo; escrita só `Admin`; `ValidateOnStart` em segredos; user-secrets/variáveis de ambiente | ✅ |
| XI. Deploy em containers | Imagem multi-estágio; Postgres em Docker só no `compose.override.yaml` (dev) e Testcontainers (R13) | ✅ |
| XII. Testes contra banco real | Unicidade do vínculo aberto, sobreposição, transferência e sincronização testadas com Testcontainers | ✅ |
| XIII. Idiomas | Código/log em inglês; UI, mensagens de erro e docs em pt-BR | ✅ |
| Restrições de plataforma | .NET 10 Minimal APIs sem controllers/MediatR; Dapper; DbUp em console; React strict sem `any`; Entra OIDC | ✅ |

**Nota 1**: terceirizado *desativado* não pode receber ativo novo (409). Não é situação irregular a
sinalizar: desativar um cadastro manual é a forma de dizer que ele não deve mais ser usado (princípio III).

**Re-check pós-design**: data-model, contratos e quickstart mantêm todos os itens acima. Nenhuma violação;
Complexity Tracking vazio.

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
│   │   ├── Data/                         # DataSourceSetup (MapEnum, type handlers), PostgresResilience,
│   │   │                                 # PersonStore, AssetStore, SyncRunStore (SQL em const string)
│   │   ├── Graph/                        # IEntraDirectoryReader, GraphEntraDirectoryReader, EntraSyncService
│   │   └── Options/                      # DatabaseOptions, EntraOptions (ValidateOnStart)
│   └── Deckard.Migrator/
│       ├── Program.cs                    # DbUp: lê Deckard:Database:ConnectionString, aplica embedded scripts
│       └── Scripts/0001_initial_schema.sql
└── tests/
    ├── Deckard.UnitTests/                # AssetRules, PeriodRules, EntraSyncPlanner, validadores
    └── Deckard.IntegrationTests/         # fixture Testcontainers por assembly, migrations via DbUp,
                                          # TRUNCATE ... RESTART IDENTITY CASCADE, auth de teste, endpoints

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

compose.yaml                              # produção: migrator, app, cloudflared (sem db)
compose.override.yaml                     # dev: db (5433), adminer (8081)
Dockerfile                                # multi-estágio; corrige cópia de Directory.Build.props e restore por .csproj
deploy/
├── backup.sh                             # pg_dump -Fc diário, retenção 30 dias
└── README.md                             # instalação no host, pg_hba, usuário sem superusuário, teste de restauração
```

**Structure Decision**: aplicação web com backend em `api/` (quatro projetos já existentes, separação
Api → Infrastructure → Core) e SPA em `web/src/`. `Deckard.Core` não referencia nada de I/O e concentra as
regras testáveis em unidade. A única interface criada é `IEntraDirectoryReader` (fronteira externa
mockada). `Api/Errors/` é a única pasta além das listadas no CLAUDE.md, para o handler global de erros.

## Ordem sugerida de implementação

1. Limpeza do scaffold (R1), `Directory.Build.props`, Dockerfile, compose.
2. Schema `0001`, Migrator com DbUp, fixture de integração e teste de ida e volta dos enums (R3).
3. Infra comum da API: options com `ValidateOnStart`, Serilog, pipeline de resiliência, espera do banco,
   ProblemDetails, autenticação/policies, `/api/health`, `/api/me`.
4. US1: pessoas (lista, detalhe, terceirizados) + SPA com login, layout, tela sem acesso.
5. US2: ativos e movimentações (regras em Core primeiro, depois store e endpoints, depois telas).
6. US3: linha do tempo. US4: tela da pessoa com detentores anteriores.
7. US5: sincronização manual com o Entra.
8. Produção: imagem, `compose.yaml`, `deploy/backup.sh` e `deploy/README.md`; validação do quickstart.

## Complexity Tracking

Sem violações da constitution a justificar.
