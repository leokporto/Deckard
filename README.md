<div align="center">
  <img src="docs/imgs/deckardlogo.png" alt="Deckard ITAM" width="480" />
</div>

# Deckard

**Deckard** — Blade Runner (1982). Ele rastreia unidades por número de série, consulta a *incept date* e as aposenta.

É a mesma lógica do ITAM: cada ativo tem uma tag e um serial únicos, entra no inventário numa data e, em algum momento, é aposentado (`retired`, `lost`, `disposed`). O nome ficou.

<div align="center">
  <img src="docs/imgs/deckardmovie.png" alt="Deckard em serviço" width="480" />
</div>

---

## O que é

Sistema interno de **ITAM/SAM** (inventário de ativos de TI + gestão de licenças de software) da **Spin Engenharia de Automação**.

Rede interna, ~30 pessoas, ~40 ativos, 1–3 usuários simultâneos ao mesmo tempo. Escala pequena e estável de propósito — nenhuma decisão de arquitetura aqui é justificada por performance. O projeto otimiza para **clareza, rastreabilidade e baixo custo de manutenção**, não para escalar.

## Principais funcionalidades

- **Inventário de ativos com histórico temporal completo.** Atribuir, devolver e transferir um ativo (notebook, servidor, switch, VM...) gera uma linha do tempo consultável — "quem estava com o ativo X em determinada data" tem resposta exata, sem lacuna nem duplicidade.
- **Gestão de licenças de software.** Entitlements (lotes comprados), allocation individual e **em lote** (colar e-mails, selecionar pessoas ou filtrar por departamento), com fluxo de duas fases — preview antes de gravar, commit depois — e **undo** reversível. Disponibilidade é sempre calculada, nunca armazenada; sobrealocação não é bloqueada, é **sinalizada**.
- **Sincronização somente leitura com o Entra ID.** Usuários e licenças Microsoft 365 são espelhados do tenant; o sistema nunca escreve licença de volta.
- **Job noturno de notificações.** Oito regras rodando às 03:00 (vencimento de licença, sobrealocação, shelfware, offboarding pendente, garantia vencendo, ativo parado, falha de sync...), com deduplicação.
- **Relatórios exportáveis** em CSV pt-BR (separador `;`, BOM UTF-8) e progresso em tempo real (SignalR) para sincronizações e lotes grandes — sempre como complemento, nunca como fonte de verdade da operação.
- **Auditoria e controle de acesso.** Toda escrita em cadastro é rastreada (`audit_log`); acesso por role via Entra ID (`Admin` / `Viewer`).

## Conceitos de domínio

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

Detalhamento completo, invariantes e regras de negócio em [`docs/spec/01-domain.md`](docs/spec/01-domain.md).

## Arquitetura e stack

### Backend — `api/`

.NET 10 com Minimal APIs. Sem Controllers, sem MediatR, sem ORM.

| Camada | Tecnologia |
|---|---|
| Runtime | .NET 10, Minimal APIs |
| Acesso a dados | Dapper — **sem EF**, schema SQL é a fonte da verdade |
| Banco | PostgreSQL 17 (exclusion constraints garantem o histórico temporal no banco, não na aplicação) |
| Migrations | DbUp, scripts `.sql` incrementais e imutáveis |
| Validação | FluentValidation |
| Logs | Serilog (JSON no console) |
| API docs | OpenAPI nativo + Scalar (dev) |
| Tempo real | SignalR (`/hubs/jobs`) — só progresso, nunca fonte de verdade |
| Integração Entra | Microsoft.Graph + Azure.Identity (somente leitura) |
| E-mail | MailKit (degrada para `NullNotificationSender` sem SMTP) |
| CSV | CsvHelper |
| Testes | xUnit v3 sobre Microsoft.Testing.Platform, Shouldly, Bogus, NSubstitute, Testcontainers (Postgres real nos testes de integração) |

### Frontend — `web/src/`

React 19 + TypeScript, desktop-first, alto volume de tabela e formulário.

| Camada | Tecnologia |
|---|---|
| Build | Vite |
| Roteamento | React Router v7 |
| Estado de servidor | TanStack Query — se o dado vem da API, mora aqui, nunca em `useState` |
| Tabelas | TanStack Table (headless) |
| Formulários | react-hook-form + zod |
| Estilo | Tailwind CSS v4 |
| Componentes | shadcn/ui |
| Ícones | lucide-react |
| Autenticação | @azure/msal-browser + @azure/msal-react |
| Tempo real | @microsoft/signalr |
| Datas | date-fns (locale pt-BR) |
| Testes | Vitest + Testing Library + MSW |

### Autenticação e infraestrutura

- **Entra ID (OIDC)**, roles `Admin` e `Viewer`. Todo `GET` exige `Reader` (Admin ou Viewer); toda escrita exige `Admin`.
- **Produção:** uma única imagem Docker (API + SPA), VM Ubuntu, Postgres em container, exposta via **Cloudflare Tunnel** — sem nginx, sem porta pública.
- **Desenvolvimento:** só o Postgres roda em container; API roda no host com `dotnet watch`, frontend com `npm run dev` e proxy do Vite para `/api` e `/hubs`.

## Decisões de arquitetura

Fechadas antes do início do desenvolvimento, normativas — ver [`docs/spec/00-decisions.md`](docs/spec/00-decisions.md) para o raciocínio completo:

- **D1** — PostgreSQL 17 em todos os ambientes (dev, prod, testes de integração via Testcontainers). Recursos específicos do Postgres (`EXCLUDE USING gist`, `jsonb`, triggers) são aceitos conscientemente.
- **D2** — Dapper + DbUp. Sem ORM, sem migration gerada por código. `docs/spec/02-schema.sql` é o retrato autoritativo do schema.
- **D3** — Temporalidade: `assignment` e `license_allocation` são append-only, intervalo semiaberto `[from, to)`. Transferência fecha o vínculo atual e abre o novo na mesma transação, com o mesmo instante nos dois lados.
- **D4** — Entra ID como única fonte de autenticação; Graph é somente leitura em todo o sistema.
- **D5** — Publicação como imagem única via Cloudflare Tunnel, sem exposição pública direta.
- **D6** — SignalR e job noturno (`BackgroundService` + `PeriodicTimer`, sem Quartz/Hangfire) exclusivamente para progresso e notificações, nunca como fonte de verdade.
- **D7** — Convenções transversais: `row_version` + `If-Match` para concorrência, `ProblemDetails` (RFC 9457) em todo erro, sem `DELETE` de cadastro (só `status`/`is_active`), `attributes jsonb` para campos variáveis.
- **D8** — Fora do escopo do MVP: anexos, workflow de aprovação, integração com helpdesk, escrita de licença no M365, cálculo de licenciamento por core/CPU virtualizado, multi-tenant, app mobile.

## Estrutura de pastas

```
api/
  src/
    Deckard.Api/              Program.cs, Endpoints/, Contracts/, Validation/, Auth/, Hubs/
    Deckard.Core/             domínio puro — enums, regras, resultados, sem I/O
    Deckard.Infrastructure/   Data/ (Dapper), Graph/, Jobs/, Notifications/
    Deckard.Migrator/         console DbUp + Scripts/*.sql (embedded resources)
  tests/
    Deckard.UnitTests/
    Deckard.IntegrationTests/
web/
  src/                        raiz npm — código-fonte fica em web/src/src/
    src/
      routes/  components/  api/  auth/  hooks/  lib/
docs/
  spec/                       especificação normativa (ver mapa abaixo)
```

## Como rodar em desenvolvimento

```bash
docker compose up -d db adminer          # Postgres em :5433, Adminer em :8081

dotnet run   --project api/src/Deckard.Migrator     # aplica as migrations
dotnet watch --project api/src/Deckard.Api          # API em :5080, hot reload

cd web/src && npm run dev                             # frontend em :5173, proxy /api e /hubs
```

Comandos completos de build, teste e lint estão em [`CLAUDE.md`](CLAUDE.md).

## Estado atual

O repositório está no **scaffold**: solution, projetos, pacotes, `Directory.Build.props`, Docker/compose e shadcn/ui já configurados — mas **nenhuma regra de negócio existe ainda**. O trabalho segue em fatias verticais, uma por vez, descritas em [`docs/spec/BACKLOG.md`](docs/spec/BACKLOG.md), começando pela Fatia 0 (esqueleto ponta a ponta).

## Mapa da documentação

| Arquivo | Conteúdo |
|---|---|
| [`CLAUDE.md`](CLAUDE.md) | Stack, convenções, comandos e regras invioláveis para quem for tocar o código |
| [`docs/spec/00-decisions.md`](docs/spec/00-decisions.md) | D1–D8: decisões de arquitetura normativas |
| [`docs/spec/01-domain.md`](docs/spec/01-domain.md) | Linguagem ubíqua, entidades, invariantes, regras do job noturno |
| [`docs/spec/02-schema.sql`](docs/spec/02-schema.sql) | Retrato autoritativo do schema PostgreSQL |
| [`docs/spec/03-api.md`](docs/spec/03-api.md) | Endpoints, ProblemDetails, regras de Dapper, cenários de teste obrigatórios |
| [`docs/spec/04-frontend.md`](docs/spec/04-frontend.md) | Estrutura React, telas, formatação pt-BR |
| [`docs/spec/05-infra.md`](docs/spec/05-infra.md) | Docker, compose, Entra ID, backup, publicação |
| [`docs/spec/BACKLOG.md`](docs/spec/BACKLOG.md) | Fatias 0–10, roteiro de execução |
| [`docs/spec/SETUP.md`](docs/spec/SETUP.md) | Scaffold inicial do repositório |
