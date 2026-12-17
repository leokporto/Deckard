# Deckard

**Português** | [English](README.en.md)

**Deckard** — Blade Runner (1982). Ele rastreia unidades por número de série, consulta a *incept date* e as aposenta.

É a mesma lógica do ITAM: cada ativo tem uma tag e um serial únicos, entra no inventário numa data e, em algum momento, é aposentado (`retired`, `lost`). O nome ficou.

<div align="center">
  <img src="docs/imgs/deckardmovie.png" alt="Deckard em serviço" width="480" />
</div>

---

## O que é

<div align="center">
  <img src="docs/imgs/screenshot.png" alt="Tela do Deckard" width="800" />
</div>

Sistema interno de **gestão de ativos, licenças e acessos** da **Spin Engenharia de Automação**.

Responde a perguntas que hoje não têm um lugar único:

- O que foi concedido a cada pessoa: máquinas, licenças e acessos?
- Quem usou esta máquina antes do colaborador atual?
- Quais licenças vêm de um pacote, e o que é afetado se ele não for renovado?
- Quais seats estão sendo pagos sem dono?
- Quando alguém sai, o que precisa ser recolhido, revogado ou reduzido no portal do fornecedor?

O Deckard **lista, lembra e registra**. Ele não cria nem remove contas em sistemas externos e nunca escreve no Entra ID.

Escala pequena de propósito: ~30 pessoas, ~40 ativos, 1–3 usuários simultâneos. O projeto otimiza para **simplicidade, rastreabilidade e baixo custo de manutenção**.

## Principais funcionalidades

- **Acesso por papéis.** Login com o Entra ID; `Admin` registra, `Viewer` só consulta.
- **Pessoas.** Colaboradores espelhados do Entra ID (contas de membro com licença Microsoft) e terceirizados cadastrados à mão.
- **Ciclo de vida de ativos.** Entrega, devolução, transferência e mudanças de estado (reserva, reparo, desativado, perdido) numa linha do tempo única por ativo, com histórico append-only, períodos anteriores e quem usou cada máquina antes do colaborador atual.
- **Licenças com o modelo real de cada uma.** Por pessoa, por dispositivo, por core ou compartilhada; com origem (OEM, volume, assinatura, benefício de parceiro, Visual Studio subscription), modelo de cobrança e próxima cobrança. Disponibilidade calculada das concessões abertas; sobrealocação é permitida e sinalizada.
- **Pacotes de licenças.** Um pacote contém licenças filhas que herdam a validade dele; a tela do pacote mostra a árvore com uso e seats livres.
- **Titularidade e restrições.** Licenças que dependem de um titular (caso Visual Studio) e licenças restritas a desenvolvimento e teste.
- **Acessos a sistemas** que não são licença (ERP, VPN, sistemas internos), com catálogo de sistemas mantido pelo Admin e histórico de revogações.
- **Desligamento com checklist.** "Iniciar desligamento" gera as tarefas a partir de tudo o que foi concedido à pessoa (recolher ativo, remover licença, reduzir seat no portal, revogar acesso, transferir titularidade). Cada tarefa é marcada como executada ou "não se aplica" com justificativa; "Desligar" só é aceito com todas resolvidas e, numa única operação, devolve os ativos à reserva, encerra licenças e acessos e marca a pessoa como desligada.
- **Sincronização somente leitura com o Entra ID**, para colaboradores e licenças Microsoft 365.
- **Avisos de risco.** Uma rotina diária às 03:00 (horário de Brasília), que o Admin também pode disparar manualmente, sincroniza com o Entra ID e avalia as regras: renovações próximas (60, 30 e 7 dias), seats pagos sem dono, sobrealocação, titular desabilitado ou desligado, licença de dev/teste em servidor de produção, conta desabilitada no Entra sem desligamento e falha de sincronização. Gravidades informativo, atenção e crítico; o aviso se encerra sozinho quando a condição deixa de existir. Só para Admin, com contador de não lidos em todas as telas; sem e-mail.
- **Temas.** Nord (escuro) e Off-white (claro), escolhidos no cabeçalho e gravados por usuário. Quem nunca escolheu segue o tema do sistema.

## Conceitos de domínio

| Termo | Significado |
|---|---|
| **Pessoa** | Colaborador ou terceirizado; espelhada do Entra ID quando possível |
| **Ativo** | Item físico ou virtual rastreável: notebook, servidor, switch, VM |
| **Atribuição** | Período em que um ativo esteve com uma pessoa |
| **Entitlement** | Licença ou pacote que a empresa possui |
| **Pacote** | Entitlement que contém outras licenças, as quais dependem dele |
| **Concessão** | Período em que uma licença esteve com uma pessoa ou um ativo |
| **Titular** | Pessoa da qual uma licença depende (ex.: assinante do Visual Studio) |
| **Sistema** | Sistema sem licença controlada (ERP, VPN, sistema interno), do catálogo do Admin |
| **Acesso** | Conta de uma pessoa num sistema |
| **Desligamento** | Processo de saída de uma pessoa, com checklist de tarefas |
| **Aviso** | Risco detectado pela rotina diária, com gravidade e estado de lido por Admin |

Detalhamento no `spec.md` e no `data-model.md` de cada feature em [`specs/`](specs/).

## Stack

| Camada | Tecnologia |
|---|---|
| Backend | .NET 10, Minimal APIs, FluentValidation, Serilog, OpenAPI + Scalar |
| Dados | SQL Server 2017 (VM da empresa em produção; contêiner 2017 em dev e testes), Dapper, DbUp (scripts SQL incrementais e imutáveis) |
| Integração | Microsoft.Graph + Azure.Identity, somente leitura |
| Agendamento | `BackgroundService` + `PeriodicTimer` |
| Frontend | React 19, TypeScript, Vite, TanStack Query, TanStack Table, react-hook-form + zod, Tailwind CSS v4, shadcn/ui, sonner, date-fns |
| Autenticação | Entra ID (OIDC), papéis `Admin` e `Viewer`, MSAL no front |
| Testes | xUnit v3, Shouldly, Testcontainers (SQL Server real), Vitest |
| Infra | Backend e frontend em imagem Docker única; SQL Server 2017 na VM da empresa em produção (SQL Server em Docker só em dev e testes); Cloudflare Tunnel |

## Estrutura de pastas

```
api/
  Deckard.slnx
  src/
    Deckard.Api/              endpoints, contratos, validação, auth
    Deckard.Core/             domínio puro, sem I/O
    Deckard.Infrastructure/   Dapper, Graph, rotina diária, avisos
    Deckard.Migrator/         console DbUp + Scripts/NNNN_*.sql
  tests/
    Deckard.UnitTests/
    Deckard.IntegrationTests/
web/src/                      raiz npm do frontend (código em web/src/src/)
deploy/
  README.md                   produção: banco na VM, login, rede, backup e restauração
docs/
  sqlserver-vm-sdd.md         documento de entrada da spec 002 (banco na VM)
  imgs/
specs/                        artefatos do Spec Kit (spec, plan, tasks, quickstart)
.specify/                     constitution e templates do Spec Kit
compose.yaml                  dev: só o SQL Server
compose.prod.yaml             produção: migrator, app e cloudflared
```

## Como rodar em desenvolvimento

Pré-requisitos: .NET SDK 10, Node 22 e Docker Desktop.

### Registro do aplicativo no Entra ID

Um registro para a API e a SPA:

- app roles `Admin` e `Viewer`, atribuídos a usuários ou grupos;
- escopo exposto `access_as_user`;
- plataforma SPA com redirect `http://localhost:5173` (e a URL de produção);
- segredo de cliente e permissões de **aplicação** `User.Read.All` e `Organization.Read.All`, com
  consentimento de administrador.

### Segredos de desenvolvimento

O SQL Server de dev roda em contêiner; a senha `sa` está no `compose.yaml` (contêiner local
descartável).

```bash
CS="Server=localhost,14330;Database=deckard;User ID=sa;Password=<senha do compose.yaml>;Encrypt=True;TrustServerCertificate=True"
dotnet user-secrets --project api/src/Deckard.Api      set "Deckard:Database:ConnectionString" "$CS"
dotnet user-secrets --project api/src/Deckard.Migrator set "Deckard:Database:ConnectionString" "$CS"
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Entra:TenantId"     "<tenant-id>"
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Entra:ClientId"     "<client-id>"
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Entra:ClientSecret" "<segredo>"
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Entra:Audience"     "api://<client-id>"
```

Frontend, em `web/src/.env.local`: `VITE_ENTRA_TENANT_ID`, `VITE_ENTRA_CLIENT_ID` e
`VITE_API_SCOPE=api://<client-id>/access_as_user`.

### Subir

```bash
docker compose up -d db                              # SQL Server em :14330

dotnet run   --project api/src/Deckard.Migrator      # cria o banco (dev) e aplica as migrations
dotnet watch --project api/src/Deckard.Api           # API em :5080

cd web/src && npm run dev                            # frontend em :5173, proxy /api
```

Para consultar o banco, use a extensão MSSQL do VS Code ou o SSMS.

Testes (o `global.json` da raiz liga o Microsoft.Testing.Platform):

```bash
dotnet test api/Deckard.slnx                         # integração usa Testcontainers (exige Docker)
cd web/src && npx vitest run
```

Comandos de build, teste e lint em [`CLAUDE.md`](CLAUDE.md). Cada feature tem seu roteiro de validação
manual em `specs/NNN-*/quickstart.md`. Produção (SQL Server da VM, login, rede, backup e teste de
restauração) em [`deploy/README.md`](deploy/README.md).

## Estado atual

Features 001 a 006 implementadas e cobertas por testes automatizados, construídas e validadas em
desenvolvimento com dados de teste. **Ainda não está em produção.**

| Feature | Entrega | Migration | Pendente |
|---|---|---|---|
| [001-pessoas-ativos](specs/001-pessoas-ativos/spec.md) | Papéis, pessoas (Entra ID e terceirizados), ativos com histórico append-only, linha do tempo, detentores anteriores, sincronização com o Entra ID | `0001_initial_schema.sql` | — |
| [002-sqlserver-vm](specs/002-sqlserver-vm/spec.md) | Banco de produção no SQL Server 2017 da VM no lugar do Azure SQL; credencial restrita; backup da VM | — | Validação contra a VM e teste de restauração com o DBA (T022, T024) |
| [003-licencas](specs/003-licencas/spec.md) | Licenças, pacotes, métricas, cobrança, titular, restrição a dev/teste, Microsoft 365 vindo do Entra ID | `0002_licenses.sql` | — |
| [004-acessos-desligamento](specs/004-acessos-desligamento/spec.md) | Catálogo de sistemas, acessos, desligamento com checklist | `0003_access_offboarding.sql` | Roteiro manual (T059) |
| [005-avisos](specs/005-avisos/spec.md) | Rotina diária às 03:00, avisos de risco, contador de não lidos | `0004_alerts.sql` | Roteiro manual (T055) |
| [006-temas](specs/006-temas/spec.md) | Temas Nord e Off-white por usuário, logo acompanhando o tema | `0005_user_preference.sql` | Roteiro manual (T035) |

O desenvolvimento segue **Spec-Driven Development** com o Spec Kit.

## Documentação

| Arquivo | Conteúdo |
|---|---|
| `.specify/memory/constitution.md` | Princípios do projeto |
| [`specs/NNN-*/`](specs/) | Spec, plan, tasks, data model, contratos e quickstart de cada feature (001 a 006) |
| [`docs/sqlserver-vm-sdd.md`](docs/sqlserver-vm-sdd.md) | Entradas de constitution, specify e plan da troca do banco para a VM (spec 002) |
| [`deploy/README.md`](deploy/README.md) | Implantação em produção |
| [`CLAUDE.md`](CLAUDE.md) | Orientação para o Claude Code |

## Screenshots

<p align="center">
  <img src="docs/imgs/screenshot2.png" alt="Tela da pessoa" width="800" /><br />
  <sub>Pessoa: ativos, licenças e acessos concedidos (tema Off-white)</sub>
</p>

<p align="center">
  <img src="docs/imgs/screenshot3.png" alt="Tela do detalhe de licença" width="800" /><br />
  <sub>Detalhe de licença, com seats pagos sem dono (tema Nord)</sub>
</p>

<p align="center">
  <img src="docs/imgs/screenshot4.png" alt="Tela de desligamento" width="800" /><br />
  <sub>Desligamento com checklist (tema Nord)</sub>
</p>
