# Implementation Plan: Banco de produção na VM da empresa

**Branch**: `spec02-sqlsrv-vm` | **Date**: 2026-10-29 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/002-sqlserver-vm/spec.md`

## Summary

Troca o banco de produção do Azure SQL Database gratuito pelo SQL Server 2017 que já roda numa VM da
empresa (constitution 3.0.0, princípio XI e restrição "Dados"). Não há dado a migrar nem mudança de
schema ou de regra de negócio.

Abordagem: desfazer o que existia só por causa da pausa e da cota do Azure e voltar ao desenho original
da 001. O retry do banco volta a ser curto (3 novas tentativas, 15 s cada) e a lista de erros
transitórios perde os números do Azure. O aviso de "banco sendo iniciado" (FR-033 da 001) sai do
frontend e a mensagem de 503 perde a menção à cota. Dev e testes passam para a imagem
`mssql/server:2017-latest`, sem `READ_COMMITTED_SNAPSHOT`. A documentação de implantação passa a
descrever a VM: login próprio, rede interna, job de backup existente e teste de restauração.

## Technical Context

**Language/Version**: C# / .NET 10 (LTS); TypeScript ~6.0 strict (sem mudança)

**Primary Dependencies**: as da 001, sem pacote novo nem removido. Relevantes aqui:
Microsoft.Data.SqlClient 7.1.1, Microsoft.Extensions.Resilience 10.0.0, dbup-sqlserver 7.2.0,
Testcontainers.MsSql 4.16.0

**Storage**: SQL Server 2017 (14.0.1000.169, RTM) na VM da empresa, fora de Docker, em produção;
`mcr.microsoft.com/mssql/server:2017-latest` em Docker em dev (`compose.yaml`) e testes
(Testcontainers)

**Testing**: xUnit v3 (Microsoft.Testing.Platform), Testcontainers.MsSql na imagem 2017; Vitest

**Target Platform**: contêiner Linux (imagem única API + SPA) atrás do Cloudflare Tunnel, conectando
na VM pela rede interna, porta 1433

**Project Type**: aplicação web (API + SPA), mudança de infraestrutura

**Performance Goals**: nenhuma meta além de respostas imediatas na percepção do usuário, sem exceção
(SC-001)

**Constraints**: credencial sem papel de servidor; só rede interna; TLS com
`TrustServerCertificate=True` (a VM não tem certificado de CA, R5); retry curto que caiba nos 100 s do
Cloudflare (R2); dev e teste na mesma versão principal da produção

**Scale/Scope**: ~30 pessoas, ~40 ativos, 1–3 usuários. ~15 arquivos de código e configuração, 6 de
documentação

Nenhum item `NEEDS CLARIFICATION`: as decisões estão em [research.md](research.md).

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

Verificado contra a constitution 3.0.0.

| Princípio | Como o plan atende | Status |
|---|---|---|
| I. Escala pequena | Nenhuma alta disponibilidade, réplica ou pool ajustado | ✅ |
| II. Simplicidade | Remove código e documentação (aviso de 5 s, retry de ~70 s, cota); nada novo além do procedimento de implantação | ✅ |
| III. Histórico imutável | Schema e regras da 001 intactos | ✅ |
| IV. Entra somente leitura | Sem mudança | ✅ |
| V. Nada revogado sem ação humana | Sem mudança | ✅ |
| VI. Sinalizar, não bloquear | Sem mudança | ✅ |
| VII. Schema SQL é a fonte | `0001_initial_schema.sql` não é editado; validado na imagem 2017 (R1) | ✅ |
| VIII. Contratos HTTP explícitos | Só muda o texto do `detail` do 503 ([contracts/http-errors.md](contracts/http-errors.md)) | ✅ |
| IX. Resiliência | Retry exponencial com jitter só em transitórios on-prem, 15 s por tentativa, transação inteira; espera no startup da API e do Migrator; falha logada e propagada (R2, R3) | ✅ |
| X. Segurança por padrão | Login próprio sem papel de servidor, `db_owner` só em `deckard`; senha só em variável de ambiente; conexão criptografada (risco do certificado registrado, R5) | ✅ |
| XI. Deploy em containers | SQL Server em Docker só em `compose.yaml` e Testcontainers; produção na VM fora de Docker | ✅ |
| XII. Testes contra banco real | Testes de integração rodam na imagem 2017, a mesma versão principal da produção | ✅ |
| XIII. Idiomas | Mensagem nova em pt-BR; comentários em inglês | ✅ |
| Restrições de plataforma | "Dados": 2017 na VM, contêiner 2017 em dev/teste, Dapper, DbUp em console | ✅ |

**Re-check pós-design**: research, contrato e quickstart mantêm todos os itens. Complexity Tracking
vazio.

**Desvio em relação ao input do plan**: o input diz "o firewall do Windows da VM libera só esse host".
O `/speckit-clarify` (Q2) decidiu manter a regra de rede atual da VM, porque bloquear a porta 1433
para todos exceto o host do Deckard cortaria os clientes dos outros bancos. O plan segue a spec
(FR-008): garantir que o host do Deckard esteja liberado e que não haja acesso de fora da rede
interna (R4).

## Project Structure

### Documentation (this feature)

```text
specs/002-sqlserver-vm/
├── plan.md              # este arquivo
├── research.md          # decisões R1–R8, riscos R9
├── data-model.md        # sem mudança de schema; objetos de servidor
├── quickstart.md        # validação em dev e contra a VM
├── contracts/
│   └── http-errors.md   # 503 com a mensagem nova
└── tasks.md             # /speckit-tasks
```

### Source Code (repository root)

```text
compose.yaml                                   # imagem 2017; healthcheck com /opt/mssql-tools/bin/sqlcmd sem -C
compose.prod.yaml                              # comentários sem Azure
.env.example                                   # connection string da VM (R5)

api/src/Deckard.Infrastructure/Data/
├── SqlResilience.cs                           # 3 retries, base 200 ms, 15 s por tentativa, sem timeout total (R2)
├── SqlErrors.cs                               # transitórios on-prem (R3)
├── DatabaseStartup.cs                         # espera ~60 s (R2)
└── SqlConnectionFactory.cs                    # sem comentário de Min Pool Size
api/src/Deckard.Api/
├── Errors/GlobalExceptionHandler.cs           # mensagem nova do 503
└── Endpoints/HealthEndpoints.cs               # motivo do "não toca o banco" sem Azure
api/tests/
├── Deckard.UnitTests/Data/SqlErrorsTests.cs   # números on-prem
└── Deckard.IntegrationTests/Infrastructure/SqlServerFixture.cs  # imagem 2017; sem READ_COMMITTED_SNAPSHOT

web/src/src/
├── app/SlowRequestNotice.tsx                  # removido
├── app/SlowRequestNotice.test.tsx             # removido
├── app/Layout.tsx                             # sem SlowRequestNotice; UnavailableNotice continua
├── features/people/SyncButton.tsx             # sem mutationKey ['sync-entra'] e comentário
├── features/assets/MovementDialogs.tsx        # comentário sem FR-033
└── lib/api.ts                                 # comentário sem retomada do banco

deploy/README.md                               # reescrito para a VM (R4–R7)
README.md, deckard-sdd.md                      # Azure → SQL Server 2017 na VM; renumeração 003–005
specs/001-pessoas-ativos/{spec,research,quickstart}.md  # marcados como substituídos por esta feature (R8)
```

**Structure Decision**: mesma estrutura da 001. Nenhum projeto, pasta ou dependência nova. O script de
preparação do servidor (login, usuário) fica como texto em `deploy/README.md`, executado pelo DBA na
VM, não pelo Migrator.

## Complexity Tracking

Nenhuma violação.
