# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

---

## O que é

**Deckard** — sistema interno de ITAM/SAM (inventário de ativos de TI + gestão de licenças de software) da Spin Engenharia de Automação. Rede interna, ~30 pessoas, ~40 ativos, 1–3 usuários simultâneos. **Escala não é problema e não justifica decisão nenhuma** — otimize para clareza, rastreabilidade e baixo custo de manutenção.

A spec em `docs/spec/` é normativa e foi fechada antes do código existir. Leia sempre antes de implementar:

| Arquivo | Conteúdo |
|---|---|
| `docs/spec/00-decisions.md` | D1–D8: decisões de arquitetura. **Não altere sem confirmação explícita do usuário.** |
| `docs/spec/01-domain.md` | Linguagem ubíqua, entidades, invariantes, regras do job noturno |
| `docs/spec/02-schema.sql` | Retrato autoritativo do schema PostgreSQL (não é executado) |
| `docs/spec/03-api.md` | Endpoints, ProblemDetails, regras de Dapper, cenários de teste obrigatórios |
| `docs/spec/04-frontend.md` | Estrutura React, telas, formatação pt-BR |
| `docs/spec/05-infra.md` | Docker, compose, Entra ID, backup, publicação |
| `docs/spec/BACKLOG.md` | Fatias 0–10. Roteiro de execução. |
| `docs/spec/SETUP.md` | Scaffold inicial (já parcialmente executado) |

---

## Estado atual

O repositório está no **scaffold**, antes da Fatia 0. `Program.cs` da API ainda é o `WeatherForecast` do template; o Migrator é `Hello, World!`. Nenhuma regra de negócio existe.

**A spec usa o nome `Spin.Itam.*`; o código real usa `Deckard.*`.** Ao seguir a spec, traduza os nomes — não renomeie os projetos.

Divergências conhecidas entre o scaffold e a spec, a serem resolvidas na Fatia 0:

- A solution vive em `api/Deckard.slnx`, não na raiz. Os caminhos da spec (`src/...`) na prática são `api/src/...`.
- O csproj do Migrator tem erro de digitação: `api/src/Deckard.Migrator/Decard.Migrator.csproj` (assembly `Decard.Migrator.dll`). Corrigir exige atualizar o `.slnx` e o `Dockerfile`/compose.
- Projetos de teste ainda em `net8.0`; o resto em `net10.0`.
- Não existe `Directory.Build.props` (`TreatWarningsAsErrors`, `InvariantGlobalization=false` — este último é obrigatório para pt-BR e `America/Sao_Paulo`).
- Faltam os pacotes de negócio: Dapper, Npgsql, dbup-postgresql, FluentValidation, Scalar, CsvHelper, Microsoft.Graph, Azure.Identity, MailKit; nos testes: Testcontainers.PostgreSql, Shouldly, Bogus, NSubstitute, Mvc.Testing. Lista completa em `SETUP.md`.
- Testes não referenciam os projetos de `src/`.
- Não existem `Migrator/Scripts/` nem o `<EmbeddedResource Include="Scripts\**\*.sql" />` no csproj.
- Não existem `compose.yaml`, `compose.override.yaml`, `Dockerfile`, `.dockerignore`, `.env.example`, nem `.gitignore` na raiz.
- A API está na porta **5135** (`launchSettings.json`); o proxy do Vite aponta para **5080**. Fixe em 5080.
- O frontend está em **`web/src/`** (a raiz npm), então o código-fonte fica em `web/src/src/`. `tsconfig.app.json` não tem `strict: true` nem o alias `@/*` (o `vite.config.ts` tem). `index.css` ainda é do template — falta `@import "tailwindcss";`. shadcn/ui não foi inicializado. Vitest está instalado mas sem script `test` nem bloco `test:` no `vite.config.ts`.

---

## Comandos

Backend (a partir da raiz do repositório):

```bash
dotnet build api/Deckard.slnx
dotnet test  api/Deckard.slnx
dotnet run     --project api/src/Deckard.Migrator     # aplica as migrations
dotnet watch   --project api/src/Deckard.Api          # API com hot reload
```

Os projetos de teste usam **xUnit v3 sobre Microsoft.Testing.Platform** (`TestingPlatformDotnetTestSupport=true`), então os filtros são flags do MTP passadas após `--`, não `--filter`:

```bash
dotnet test api/tests/Deckard.UnitTests/Deckard.UnitTests.csproj -- --filter-method "*NomeDoTeste*"
dotnet test api/tests/Deckard.UnitTests/Deckard.UnitTests.csproj -- --filter-class  "*NomeDaClasse*"
```

Frontend (raiz npm em `web/src/`):

```bash
cd web/src
npm run dev          # :5173, proxy /api e /hubs → :5080
npm run build        # tsc -b && vite build
npm run lint
npx tsc --noEmit
```

Infra de desenvolvimento:

```bash
docker compose up -d db adminer   # Postgres em :5433, Adminer em :8081
```

Fluxo completo de dev: `docker compose up -d db adminer` → migrator → `dotnet watch` na API → `npm run dev`. Só o Postgres roda em container; a API roda no host.

---

## Arquitetura

**Backend** — .NET 10, Minimal APIs, Dapper. Sem Controllers, sem MediatR, sem repositório genérico, **sem ORM**.

```
api/src/Deckard.Api/              Program.cs encadeia MapXxxEndpoints()
  Endpoints/                      um arquivo por área, método de extensão sobre IEndpointRouteBuilder
  Contracts/                      DTOs (records)
  Validation/                     FluentValidation
  Auth/                           policies, extração do actor
  Hubs/JobsHub.cs
api/src/Deckard.Core/             domínio puro: enums, regras, resultados. Sem I/O.
api/src/Deckard.Infrastructure/   Data/ (Dapper, DbConnectionFactory, type handlers), Graph/, Jobs/, Notifications/
api/src/Deckard.Migrator/         console DbUp + Scripts/*.sql como embedded resources
web/src/src/                      routes/ components/ api/ auth/ hooks/ lib/
```

Serviços são classes concretas registradas em DI e injetadas direto no handler. Interface só quando existe segunda implementação real (`INotificationSender`) ou fronteira externa mockada em teste (`IGraphUserReader`).

**Modelo temporal — é o núcleo do sistema.** `assignment` e `license_allocation` são **append-only**, com intervalo semiaberto `[from, to)` e `to IS NULL` = vínculo corrente. Transferência fecha o registro atual e abre o novo **na mesma transação, com o mesmo instante nos dois lados** — é o que faz a consulta as-of retornar exatamente um titular, sem lacuna nem duplicidade. Sobreposição é impedida por `EXCLUDE USING gist` no banco, não por código.

**Disponibilidade de licença é sempre calculada, nunca armazenada:** `quantity - COUNT(allocations abertas)`. Sobrealocação (`available < 0`) **não é bloqueada** — é sinalizada em vermelho e vira notificação. Métricas `per_core`/`concurrent`/`site` não são calculáveis no MVP: retorne `null`, nunca zero.

**Registros com `source = entra` são read-only.** Tentar editar campo gerenciado devolve `409 read-only-source`. O Graph é somente leitura em todo o sistema — nunca escrevemos licença de volta no tenant.

**Auth** — Entra ID (OIDC), roles `Admin` e `Viewer`. Regra geral: todo `GET` exige `Reader` (= Admin ou Viewer); todo `POST`/`PUT`/`DELETE` exige `Admin`. Exceções: `/api/health` é anônimo e `POST /api/notifications/{id}/read` aceita `Reader`. Sem role ⇒ 403.

**Operação em lote** é o fluxo mais importante da UI e tem duas fases obrigatórias: `preview` (classifica em resolvidos / não encontrados / já possuem / inativos, devolve `previewToken` válido por 15 min em `IMemoryCache`) e `commit` (consome o token e aplica exatamente o que foi mostrado na tela; sem token → `422 batch-preview-required`). Todo lote é reversível por `undo`.

**SignalR** (`/hubs/jobs`) é enfeite, nunca fonte de verdade — só progresso de sync e de lotes com mais de 10 alvos. Se o WebSocket cair, a operação continua e o resultado sai por `GET`.

---

## Regras invioláveis

1. **O schema SQL é a fonte da verdade.** Não existem entidades EF nem migration gerada por código.
2. **Script de migration já aplicado nunca é editado.** Mudança = script novo `NNNN_descricao.sql` em `Deckard.Migrator/Scripts/`, e `docs/spec/02-schema.sql` atualizado no mesmo commit.
3. **Nunca `UPDATE` em `assigned_from` / `allocated_from`.** As tabelas temporais são append-only.
4. **Não existe `DELETE` de cadastro.** Use `status` / `is_active`.
5. **Nenhum segredo versionado.** `dotnet user-secrets` em dev (separador `:`), variáveis de ambiente em produção (separador `__`, prefixo `Spin__`). Se um segredo obrigatório faltar, a aplicação falha no startup com mensagem clara — exceto SMTP, que degrada para `NullNotificationSender` com um warning único.
6. **Uma fatia por vez.** Não adiante trabalho de fatias futuras. Ao terminar, rode os comandos de aceite do `BACKLOG.md` e mostre a saída.
7. **Se a spec estiver ambígua ou errada, pare e pergunte.** Não decida sozinho e siga em frente.
8. **Nunca interpole valores em SQL.** Ordenação dinâmica usa `switch` sobre lista branca de colunas. SQL fica em `const string` na classe de query.
9. **Sem `any` no TypeScript.** Tipo desconhecido é `unknown` com narrowing.

---

## Convenções

| Tema | Regra |
|---|---|
| Banco | snake_case; PK `int GENERATED ALWAYS AS IDENTITY`; `timestamptz` sempre UTC |
| Dapper | `DefaultTypeMap.MatchNamesWithUnderscores = true`; `NpgsqlDataSource` singleton com `MapEnum<T>()` |
| Actor | `SET LOCAL app.actor = @upn` antes de toda transação de escrita, encapsulado em `IDbConnectionFactory.OpenForWriteAsync(actor)` — nunca na mão do handler |
| Rotas | `/api`, kebab-case plural (`/api/software-products`) |
| JSON | camelCase, enums como string |
| Concorrência | `row_version bigint` + header `If-Match`; divergência → `409 concurrency-conflict` |
| Erros | `ProblemDetails` (RFC 9457) em todo 4xx/5xx, centralizado num exception handler que traduz `PostgresException` (`23505`, `23P01`, `23503`, `23514`) — nenhum handler trata isso individualmente |
| Campos variáveis | coluna `attributes jsonb`, nunca EAV |
| Estado no front | se o dado vem da API, mora no TanStack Query. Sem Redux/Zustand/Context de dados. |
| Permissão na UI | elemento de escrita fica **desabilitado com tooltip** para `Viewer`, nunca escondido |
| Formatação | pt-BR centralizada em `lib/format.ts`; conversão UTC ↔ `America/Sao_Paulo` só na exibição |
| CSV | BOM UTF-8, separador `;` (Excel pt-BR), via `?format=csv` na mesma URL |
| Asserts em teste | Shouldly (FluentAssertions v8+ exige licença paga). Não misture bibliotecas de assert. |
| Isolamento de teste | `TRUNCATE ... RESTART IDENTITY CASCADE` entre testes — **não** transação com rollback, que mascara as exclusion constraints |

Os testes de integração são onde está o valor com Dapper: `PostgreSqlContainer` (Testcontainers), DbUp aplicando os mesmos scripts de produção, autenticação substituída por handler de teste. Os 10 cenários obrigatórios estão em `docs/spec/03-api.md`.
