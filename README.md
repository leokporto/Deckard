# Deckard

**Deckard** — Blade Runner (1982). Ele rastreia unidades por número de série, consulta a *incept date* e as aposenta.

É a mesma lógica do ITAM: cada ativo tem uma tag e um serial únicos, entra no inventário numa data e, em algum momento, é aposentado (`retired`, `lost`). O nome ficou.

<div align="center">
  <img src="docs/imgs/deckardmovie.png" alt="Deckard em serviço" width="480" />
</div>

---

## O que é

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

- **Ciclo de vida de ativos.** Entrega, devolução, transferência e mudanças de estado (reserva, reparo, desativado, perdido) numa linha do tempo única por ativo, incluindo quem usou cada máquina antes do colaborador atual.
- **Licenças com o modelo real de cada uma.** Por pessoa, por dispositivo, por core ou compartilhada; com origem (OEM, volume, assinatura, benefício de parceiro, Visual Studio subscription), modelo de cobrança e próxima cobrança.
- **Pacotes de licenças.** Um pacote contém licenças filhas que herdam a validade dele; a tela do pacote mostra a árvore com uso e seats livres.
- **Titularidade e restrições.** Licenças que dependem de um titular (caso Visual Studio) e licenças restritas a desenvolvimento e teste.
- **Acessos a sistemas** que não são licença (ERP, VPN, sistemas internos).
- **Desligamento com checklist.** As tarefas são geradas a partir de tudo o que foi concedido à pessoa; o desligamento só é concluído quando cada tarefa foi marcada como executada ou justificada como "não se aplica".
- **Sincronização somente leitura com o Entra ID**, para colaboradores e licenças Microsoft 365.
- **Notificações de risco** geradas por uma rotina diária às 03:00: renovações próximas, seats pagos sem dono, sobrealocação, titular inativo, licença de teste em produção, conta desabilitada sem desligamento e falha de sincronização.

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
| **Acesso** | Conta de uma pessoa num sistema sem licença controlada |
| **Desligamento** | Processo de saída de uma pessoa, com checklist de tarefas |

Detalhamento em [`docs/deckard-sdd.md`](docs/deckard-sdd.md).

## Stack

| Camada | Tecnologia |
|---|---|
| Backend | .NET 10, Minimal APIs |
| Dados | SQL Server 2017 (VM da empresa em produção; contêiner 2017 em dev e testes), Dapper, DbUp (scripts SQL incrementais e imutáveis) |
| Integração | Microsoft.Graph + Azure.Identity, somente leitura |
| Agendamento | `BackgroundService` + `PeriodicTimer` |
| Frontend | React 19, TypeScript, Vite, TanStack Query, TanStack Table, react-hook-form + zod, Tailwind CSS v4, shadcn/ui |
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
    Deckard.Infrastructure/   Dapper, Graph, worker, notificações
    Deckard.Migrator/         console DbUp + Scripts/*.sql
  tests/
    Deckard.UnitTests/
    Deckard.IntegrationTests/
web/src/                      raiz npm do frontend (código em web/src/src/)
docs/
  deckard-sdd.md              visão geral, constitution, specify e plan
  imgs/
specs/                        artefatos do Spec Kit (spec, plan, tasks)
.specify/                     constitution e templates do Spec Kit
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
```

Comandos de build, teste e lint em [`CLAUDE.md`](CLAUDE.md). Roteiro de validação em
[`specs/001-pessoas-ativos/quickstart.md`](specs/001-pessoas-ativos/quickstart.md). Produção (SQL Server da VM,
login, rede, backup e teste de restauração) em [`deploy/README.md`](deploy/README.md).

## Estado atual

Feature `001-pessoas-ativos` implementada: acesso por papéis, pessoas (Entra ID e terceirizados),
ativos com histórico append-only, linha do tempo, detentores anteriores e sincronização manual com o
Entra ID. O desenvolvimento segue **Spec-Driven Development** com o Spec Kit, a partir de
[`docs/deckard-sdd.md`](docs/deckard-sdd.md).

## Documentação

| Arquivo | Conteúdo |
|---|---|
| [`docs/deckard-sdd.md`](docs/deckard-sdd.md) | Visão geral, constitution e entradas de specify e plan por feature |
| `.specify/memory/constitution.md` | Princípios do projeto |
| `specs/NNN-*/` | Spec, plan e tasks de cada feature (001 a 005) |
| [`CLAUDE.md`](CLAUDE.md) | Orientação para o Claude Code |
