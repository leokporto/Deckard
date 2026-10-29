# Quickstart: 002-sqlserver-vm

Validação da troca do banco de produção. Decisões em [research.md](research.md); contrato do 503 em
[contracts/http-errors.md](contracts/http-errors.md). Preparação da VM em `deploy/README.md`.

## Pré-requisitos

- Docker, .NET 10 SDK e Node como na 001 ([quickstart da 001](../001-pessoas-ativos/quickstart.md)).
- Para a parte "Contra a VM": acesso de DBA ao SQL Server da VM, host do Deckard na rede interna e
  `.env` de produção preenchido.

## Dev e testes (imagem 2017)

```bash
docker compose down -v                    # o volume criado pela 2025 não abre na 2017 (R1)
docker compose up -d db
docker compose ps                         # db: healthy
dotnet run --project api/src/Deckard.Migrator
dotnet test api/Deckard.slnx

cd web/src
npm run lint
npx tsc --noEmit -p tsconfig.app.json
npx vitest run
```

| # | Passo | Resultado esperado |
|---|---|---|
| D1 | `docker compose up -d db` | Serviço `db` fica healthy com a imagem `2017-latest` |
| D2 | Migrator em Development | Cria o banco `deckard` e aplica `0001_initial_schema.sql` sem erro |
| D3 | `dotnet test api/Deckard.slnx` | Unitários e integração passam; o Testcontainers sobe a imagem 2017 |
| D4 | `SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = 'deckard'` no banco do teste ou de dev | `0` |
| D5 | Lint, `tsc` e Vitest do frontend | Passam |
| D6 | Buscar `SlowRequestNotice`, `limite gratuito`, `cota`, `quota`, `AutoPause`, `serverless`, `Free amount` e `Azure SQL` no código (`api/src`, `api/tests`, `web/src/src`) e na configuração; buscar `40613` só em `api/src` (em `SqlErrorsTests` ele aparece de propósito como não transitório) | Nenhuma ocorrência |
| D7 | API e frontend em dev; abrir `/ativos` | Carrega sem nenhum aviso de banco |
| D8 | `docker compose stop db`; abrir `/ativos` | Alerta com "O banco de dados está indisponível no momento. Tente novamente."; resposta 503 conforme o contrato; log com o número do erro |
| D9 | Com o banco parado, tentar uma entrega | Mesma mensagem; nada gravado |
| D10 | `docker compose start db`; aguardar healthy; abrir `/ativos` de novo, sem reiniciar a API | Carrega normalmente em até 1 min depois do banco voltar (SC-004) |

## Contra a VM (antes da produção)

Primeiro na máquina de desenvolvimento com `compose.prod.yaml`, depois no servidor definitivo.

```bash
docker compose -f compose.prod.yaml config    # falha se faltar variável obrigatória
docker compose -f compose.prod.yaml up -d     # migrator espera o banco, aplica e termina; app sobe depois
```

| # | Passo | Resultado esperado |
|---|---|---|
| Q1 | Preparação da VM conforme `deploy/README.md` (banco, login, usuário, backup) | Banco `deckard` existe; login sem papel de servidor; modelo de recuperação compatível com o job |
| Q2 | `docker compose -f compose.prod.yaml ps` | `migrator` terminou com código 0; `app` em execução; nenhuma porta publicada |
| Q3 | Rodar o `migrator` de novo | Termina sem aplicar nada |
| Q4 | Abrir `/ativos` pelo Cloudflare Tunnel depois de 30 min sem uso | Carrega de imediato, sem aviso (SC-001, SC-002) |
| Q5 | Primeira conexão do contêiner com a VM | Sem erro de TLS. Se o handshake falhar, corrigir o certificado na VM (research R5) |
| Q6 | Com o login `deckard`: `SELECT IS_SRVROLEMEMBER('sysadmin'), IS_SRVROLEMEMBER('securityadmin')` | `0` e `0` |
| Q7 | Com o login `deckard`: `USE <outro banco>` e `CREATE LOGIN x WITH PASSWORD = '...'` | Os dois recusados (SC-006). Se o `USE` funcionar (usuário `guest`), parar e levar ao responsável (research R4) |
| Q8 | De uma máquina fora da rede interna, testar a porta 1433 da VM | Conexão não estabelecida (FR-008) |
| Q9 | Registrar pelo menos 1 pessoa, 1 ativo e 1 vínculo | Gravados |
| Q10 | Depois do backup diário seguinte: teste de restauração (`deploy/README.md`) | Contagens de `person`, `asset` e `asset_assignment` iguais às do original; `deckard_restore_test` apagado; resultado registrado (SC-005) |
| Q11 | Revisar telas e `deploy/README.md` | Nenhuma menção a limite gratuito, cota ou pausa do banco (SC-007) |

O Deckard só vai para produção com Q1–Q11 conferidos.
