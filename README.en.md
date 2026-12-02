# Deckard

[Português](README.md) | **English**

**Deckard** — Blade Runner (1982). He tracks units by serial number, checks their *incept date* and retires them.

It is the same logic as ITAM: every asset has a unique tag and serial, enters the inventory on a given date and, at some point, is retired (`retired`, `lost`). The name stuck.

<div align="center">
  <img src="docs/imgs/deckardmovie.png" alt="Deckard on duty" width="480" />
</div>

---

## What it is

<div align="center">
  <img src="docs/imgs/screenshot.png" alt="Deckard screenshot" width="800" />
</div>

Internal **asset, license and access management** system of **Spin Engenharia de Automação**.

It answers questions that today have no single place:

- What has been granted to each person: machines, licenses and accesses?
- Who used this machine before the current employee?
- Which licenses come from a bundle, and what is affected if it is not renewed?
- Which seats are being paid for without an owner?
- When someone leaves, what must be collected, revoked or reduced in the vendor portal?

Deckard **lists, remembers and records**. It does not create or remove accounts in external systems and never writes to Entra ID.

Small scale on purpose: ~30 people, ~40 assets, 1–3 concurrent users. The project optimizes for **simplicity, traceability and low maintenance cost**.

The user interface is in Brazilian Portuguese; screen and button names are quoted in Portuguese below where it helps.

## Main features

- **Role-based access.** Sign-in with Entra ID; `Admin` records, `Viewer` only reads.
- **People.** Employees mirrored from Entra ID (member accounts with a Microsoft license) and contractors registered manually.
- **Asset lifecycle.** Handover, return, transfer and state changes (in stock, in repair, decommissioned, lost) in a single timeline per asset, with append-only history, past periods and who used each machine before the current employee.
- **Licenses with each one's real model.** Per user, per device, per core or shared; with origin (OEM, volume, subscription, partner benefit, Visual Studio subscription), billing model and next billing date. Availability is computed from open grants; over-allocation is allowed and flagged.
- **License bundles.** A bundle contains child licenses that inherit its validity; the bundle screen shows the tree with usage and free seats.
- **Holders and restrictions.** Licenses that depend on a holder (the Visual Studio case) and licenses restricted to development and test.
- **Access to systems** that are not licenses (ERP, VPN, internal systems), with a system catalog maintained by the Admin and revocation history.
- **Offboarding with a checklist.** "Iniciar desligamento" (start offboarding) generates tasks from everything granted to the person (collect asset, remove license, reduce seat in the vendor portal, revoke access, transfer holdership). Each task is marked as done or "não se aplica" (not applicable) with a justification; "Desligar" (offboard) is only accepted once all are resolved and, in a single operation, returns assets to stock, ends licenses and accesses and marks the person as offboarded.
- **Read-only synchronization with Entra ID** for employees and Microsoft 365 licenses.
- **Risk alerts.** A daily routine at 03:00 (Brasília time), which the Admin can also trigger manually, syncs with Entra ID and evaluates the rules: upcoming renewals (60, 30 and 7 days), paid seats without an owner, over-allocation, disabled or offboarded holder, dev/test license on a production server, account disabled in Entra without offboarding, and sync failure. Severities informational, warning and critical; an alert closes by itself when its condition no longer exists. Admin only, with an unread counter on every screen; no e-mail.
- **Themes.** Nord (dark) and Off-white (light), chosen in the header and saved per user. Users who never chose follow the system theme.

## Domain concepts

| Term | Meaning |
|---|---|
| **Person** (*Pessoa*) | Employee or contractor; mirrored from Entra ID when possible |
| **Asset** (*Ativo*) | Trackable physical or virtual item: notebook, server, switch, VM |
| **Assignment** (*Atribuição*) | Period during which an asset was with a person |
| **Entitlement** | License or bundle the company owns |
| **Bundle** (*Pacote*) | Entitlement that contains other licenses, which depend on it |
| **Grant** (*Concessão*) | Period during which a license was with a person or an asset |
| **Holder** (*Titular*) | Person a license depends on (e.g. the Visual Studio subscriber) |
| **System** (*Sistema*) | System without a controlled license (ERP, VPN, internal system), from the Admin's catalog |
| **Access** (*Acesso*) | A person's account in a system |
| **Offboarding** (*Desligamento*) | A person's exit process, with a task checklist |
| **Alert** (*Aviso*) | Risk detected by the daily routine, with severity and per-Admin read state |

Details in each feature's `spec.md` and `data-model.md` under [`specs/`](specs/) (in Portuguese).

## Stack

| Layer | Technology |
|---|---|
| Backend | .NET 10, Minimal APIs, FluentValidation, Serilog, OpenAPI + Scalar |
| Data | SQL Server 2017 (company VM in production; 2017 container in dev and tests), Dapper, DbUp (incremental, immutable SQL scripts) |
| Integration | Microsoft.Graph + Azure.Identity, read-only |
| Scheduling | `BackgroundService` + `PeriodicTimer` |
| Frontend | React 19, TypeScript, Vite, TanStack Query, TanStack Table, react-hook-form + zod, Tailwind CSS v4, shadcn/ui, sonner, date-fns |
| Authentication | Entra ID (OIDC), `Admin` and `Viewer` roles, MSAL on the frontend |
| Tests | xUnit v3, Shouldly, Testcontainers (real SQL Server), Vitest |
| Infra | Backend and frontend in a single Docker image; SQL Server 2017 on the company VM in production (SQL Server in Docker only in dev and tests); Cloudflare Tunnel |

## Folder structure

```
api/
  Deckard.slnx
  src/
    Deckard.Api/              endpoints, contracts, validation, auth
    Deckard.Core/             pure domain, no I/O
    Deckard.Infrastructure/   Dapper, Graph, daily routine, alerts
    Deckard.Migrator/         DbUp console + Scripts/NNNN_*.sql
  tests/
    Deckard.UnitTests/
    Deckard.IntegrationTests/
web/src/                      frontend npm root (code in web/src/src/)
deploy/
  README.md                   production: VM database, login, network, backup and restore
docs/
  sqlserver-vm-sdd.md         input document for spec 002 (database on the VM)
  imgs/
specs/                        Spec Kit artifacts (spec, plan, tasks, quickstart)
.specify/                     Spec Kit constitution and templates
compose.yaml                  dev: SQL Server only
compose.prod.yaml             production: migrator, app and cloudflared
```

## Running in development

Prerequisites: .NET SDK 10, Node 22 and Docker Desktop.

### Entra ID app registration

One registration for the API and the SPA:

- app roles `Admin` and `Viewer`, assigned to users or groups;
- exposed scope `access_as_user`;
- SPA platform with redirect `http://localhost:5173` (and the production URL);
- client secret and **application** permissions `User.Read.All` and `Organization.Read.All`, with
  admin consent.

### Development secrets

The dev SQL Server runs in a container; the `sa` password is in `compose.yaml` (disposable local
container).

```bash
CS="Server=localhost,14330;Database=deckard;User ID=sa;Password=<password from compose.yaml>;Encrypt=True;TrustServerCertificate=True"
dotnet user-secrets --project api/src/Deckard.Api      set "Deckard:Database:ConnectionString" "$CS"
dotnet user-secrets --project api/src/Deckard.Migrator set "Deckard:Database:ConnectionString" "$CS"
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Entra:TenantId"     "<tenant-id>"
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Entra:ClientId"     "<client-id>"
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Entra:ClientSecret" "<secret>"
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Entra:Audience"     "api://<client-id>"
```

Frontend, in `web/src/.env.local`: `VITE_ENTRA_TENANT_ID`, `VITE_ENTRA_CLIENT_ID` and
`VITE_API_SCOPE=api://<client-id>/access_as_user`.

### Start

```bash
docker compose up -d db                              # SQL Server on :14330

dotnet run   --project api/src/Deckard.Migrator      # creates the database (dev) and applies migrations
dotnet watch --project api/src/Deckard.Api           # API on :5080

cd web/src && npm run dev                            # frontend on :5173, proxies /api
```

To query the database, use the VS Code MSSQL extension or SSMS.

Tests (the root `global.json` enables Microsoft.Testing.Platform):

```bash
dotnet test api/Deckard.slnx                         # integration tests use Testcontainers (requires Docker)
cd web/src && npx vitest run
```

Build, test and lint commands in [`CLAUDE.md`](CLAUDE.md). Each feature has its own manual validation
script in `specs/NNN-*/quickstart.md`. Production (VM SQL Server, login, network, backup and restore
test) in [`deploy/README.md`](deploy/README.md).

## Current status

Features 001 to 006 are implemented and covered by automated tests, built and validated in
development with test data. **Not in production yet.**

| Feature | Delivers | Migration | Pending |
|---|---|---|---|
| [001-pessoas-ativos](specs/001-pessoas-ativos/spec.md) | Roles, people (Entra ID and contractors), assets with append-only history, timeline, previous holders, Entra ID sync | `0001_initial_schema.sql` | — |
| [002-sqlserver-vm](specs/002-sqlserver-vm/spec.md) | Production database on the VM's SQL Server 2017 instead of Azure SQL; restricted credential; VM backup | — | Validation against the VM and restore test with the DBA (T022, T024) |
| [003-licencas](specs/003-licencas/spec.md) | Licenses, bundles, metrics, billing, holder, dev/test restriction, Microsoft 365 from Entra ID | `0002_licenses.sql` | — |
| [004-acessos-desligamento](specs/004-acessos-desligamento/spec.md) | System catalog, accesses, offboarding with checklist | `0003_access_offboarding.sql` | Manual script (T059) |
| [005-avisos](specs/005-avisos/spec.md) | Daily routine at 03:00, risk alerts, unread counter | `0004_alerts.sql` | Manual script (T055) |
| [006-temas](specs/006-temas/spec.md) | Per-user Nord and Off-white themes, logo following the theme | `0005_user_preference.sql` | Manual script (T035) |

Development follows **Spec-Driven Development** with Spec Kit.

## Documentation

All project documentation is in Brazilian Portuguese.

| File | Contents |
|---|---|
| `.specify/memory/constitution.md` | Project principles |
| [`specs/NNN-*/`](specs/) | Spec, plan, tasks, data model, contracts and quickstart for each feature (001 to 006) |
| [`docs/sqlserver-vm-sdd.md`](docs/sqlserver-vm-sdd.md) | Constitution, specify and plan inputs for moving the database to the VM (spec 002) |
| [`deploy/README.md`](deploy/README.md) | Production deployment |
| [`CLAUDE.md`](CLAUDE.md) | Guidance for Claude Code |

## Screenshots

<p align="center">
  <img src="docs/imgs/screenshot2.png" alt="Person screen" width="800" /><br />
  <sub>Person: granted assets, licenses and accesses (Off-white theme)</sub>
</p>

<p align="center">
  <img src="docs/imgs/screenshot3.png" alt="License details screen" width="800" /><br />
  <sub>License details, with paid seats without an owner (Nord theme)</sub>
</p>

<p align="center">
  <img src="docs/imgs/screenshot4.png" alt="Offboarding screen" width="800" /><br />
  <sub>Offboarding with checklist (Nord theme)</sub>
</p>
