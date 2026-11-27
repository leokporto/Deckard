# Implementation Plan: Acessos e desligamento

**Branch**: `spec004-acessos-desligamento` | **Date**: 2026-11-05 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/004-acessos-desligamento/spec.md`

## Summary

Catálogo de sistemas e registro dos acessos de cada pessoa (append-only, um aberto por pessoa e
sistema), e o desligamento conduzido por checklist: "Iniciar desligamento" abre o desligamento e gera uma
tarefa por item concedido à pessoa (ativo, licença, seat, acesso, titularidade) sem revogar nada; o
Admin marca cada tarefa como executada ou "não se aplica", com justificativa; "Desligar" só passa com
tudo resolvido e nenhum item sem tarefa e, numa transação, encerra tudo com motivo "desligamento",
devolve os ativos à reserva, reduz o seat das licenças manuais por seat e marca a pessoa como
desligada.

Abordagem: base técnica da 001 sem alteração. Uma migration (`0003_access_offboarding.sql`) cria
`access_system`, `access_grant`, `offboarding` e `offboarding_task` e amplia dois `CHECK` de motivo
para aceitar `offboarding` (R1, aprovado pelo responsável). "Desligada" é derivada do desligamento
concluído e não reativado, sem coluna nova em `person` (R2). A regra do checklist é uma função pura
em `Deckard.Core/Offboarding` usada na geração, na atualização e na verificação da conclusão (R4).
A SPA ganha o catálogo de sistemas, a seção de acessos e a tela do desligamento. Tudo é construído e
validado só em desenvolvimento; a publicação é da 006.

## Technical Context

**Language/Version**: C# / .NET 10 (LTS); TypeScript strict (sem mudança)

**Primary Dependencies**: as da 001 e da 003, sem pacote novo. Relevantes: Dapper,
Microsoft.Data.SqlClient, dbup-sqlserver, FluentValidation, Microsoft.Extensions.Resilience; React
19, TanStack Query/Table, react-hook-form + zod, shadcn/ui

**Storage**: SQL Server 2017 em Docker (`compose.yaml`, porta 14330) em dev e Testcontainers nos
testes. Script novo `0003_access_offboarding.sql` (research R1); produção fica para a 006

**Testing**: xUnit v3 (Microsoft.Testing.Platform), Shouldly, NSubstitute, Testcontainers.MsSql,
WebApplicationFactory com auth de teste; Vitest + Testing Library

**Target Platform**: desenvolvimento local: API (`:5080`) e SPA (`:5173`) no host, banco em Docker.
Mesmo tenant e app registration, somente leitura

**Project Type**: aplicação web (API + SPA), feature de domínio

**Performance Goals**: nenhuma meta além de respostas imediatas com dezenas de registros
(constitution I)

**Constraints**: vínculos append-only; Entra somente leitura; conclusão atômica com retry da
transação inteira; migration aditiva (exceção única: ampliar dois `CHECK`); T-SQL do SQL Server
2017; interface pt-BR; datas no calendário de São Paulo

**Scale/Scope**: ~30 pessoas, poucos desligamentos por ano. 2 telas novas (sistemas, desligamento),
1 seção nova (acessos na pessoa), 1 script SQL, 4 tabelas, 19 rotas novas

Nenhum item `NEEDS CLARIFICATION`: as decisões estão em [research.md](research.md).

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

Verificado contra a constitution 3.0.0.

| Princípio | Como o plan atende | Status |
|---|---|---|
| I. Escala pequena | Sem paginação; "desligada" calculada por consulta (R2); sem fila, job ou cache | ✅ |
| II. Simplicidade | Nenhum pacote, projeto ou infraestrutura nova; uma função de checklist para três usos (R4); notificações (005) e publicação (006) fora | ✅ |
| III. Histórico imutável | `access_grant` append-only; encerramentos do desligamento preenchem fim e motivo; sistemas desativados, nunca excluídos; desligamento cancelado fica no histórico | ✅ |
| IV. Entra somente leitura | Nenhuma chamada nova ao Graph; a sincronização não muda; o Deckard não remove nada em serviço externo (FR-022b) | ✅ |
| V. Nada revogado sem ação humana | O único encerramento em massa da feature é o "Desligar", que exige todas as tarefas resolvidas por uma pessoa e é verificado na transação, inclusive fora da interface (R5). Desativar sistema com acesso aberto é recusado, sem encerrar nada (FR-002, R8) | ✅ |
| VI. Sinalizar, não bloquear | Itens concedidos durante o desligamento aberto são aceitos; acesso a pessoa desabilitada no Entra é aceito; avisos ficam na 005. Recusas para pessoa desligada: ver nota 1 | ✅ |
| VII. Schema SQL é a fonte | `0003` novo; `0001` e `0002` intocados; ampliação de `CHECK` por `DROP`/`ADD` com o mesmo nome (nota 2) | ✅ |
| VIII. Contratos HTTP explícitos | Todo endpoint novo com `Results<...>`/`TypedResults`; pendências da conclusão como extensão do `ProblemDetails` ([contracts/http-api.md](contracts/http-api.md)) | ✅ |
| IX. Resiliência | Pipeline `sql` existente; conclusão com retry da transação inteira; ordem de bloqueio ativo → licença → pessoa (R6) | ✅ |
| X. Segurança por padrão | Rotas sob a policy autenticada; escrita só `Admin`; nenhum segredo novo | ✅ |
| XI. Deploy em containers | Nenhuma mudança de imagem ou compose de produção (006) | ✅ |
| XII. Testes contra banco real | Um desligamento aberto, tarefa única por item, `CHECK` de justificativa, acesso aberto único e a transação da conclusão testados com Testcontainers.MsSql | ✅ |
| XIII. Idiomas | Código/log em inglês; rótulos, mensagens e docs em pt-BR | ✅ |
| Restrições de plataforma | Minimal APIs, Dapper, DbUp em console, React strict sem `any` | ✅ |

**Nota 1**: recusar entrega, concessão e acesso a pessoa desligada (FR-030) não é bloquear uma
"situação irregular": é o estado que o próprio Admin decidiu no Deckard, como a pessoa manual
desativada da 001. A sincronização continua refletindo o Entra para ela.

**Nota 2**: o input pede scripts só com tabelas, colunas, índices e views. Ampliar
`ck_asset_assignment_end_reason` e `ck_license_grant_end_reason` exige `DROP CONSTRAINT` + `ADD
CONSTRAINT`; foi aprovado pelo responsável em 2026-11-05 como exceção, porque nenhuma linha existente
pode violar a lista ampliada e o nome da constraint não muda (research R1).

**Nota 3**: encerrar concessões `entra` no "Desligar" é a exceção à 003 FR-030 decidida na spec
(clarificação de 2026-11-05). O Deckard só altera o próprio registro; quem removeu a licença no
Entra foi o gerente de TI, e a próxima sincronização reabre a concessão se ela ainda existir no
tenant.

**Re-check pós-design**: research, data-model, contrato e quickstart mantêm todos os itens.
Revisado em 2026-11-06 após a clarificação sobre pessoa já desligada (R6, R7, R10): nenhum item
muda. Revisado de novo em 2026-11-06 após o `/speckit-analyze`: a desativação de sistema deixou de
encerrar acessos em massa (achado C1, princípio V) e a ordem de bloqueio da concessão de licença a
pessoa foi corrigida (achado I1, R6).
Complexity Tracking vazio.

## Project Structure

### Documentation (this feature)

```text
specs/004-acessos-desligamento/
├── spec.md
├── plan.md              # este arquivo
├── research.md          # R1–R11
├── data-model.md        # access_system, access_grant, offboarding, offboarding_task, CHECKs ampliados
├── quickstart.md        # validação em dev
├── contracts/
│   └── http-api.md      # rotas novas e acréscimos
├── checklists/
│   └── requirements.md
└── tasks.md             # /speckit-tasks
```

### Source Code (repository root)

```text
api/
├── src/
│   ├── Deckard.Api/
│   │   ├── Contracts/AccessContracts.cs          # novo
│   │   ├── Contracts/OffboardingContracts.cs     # novo
│   │   ├── Contracts/PersonContracts.cs          # + offboardedOn, hasOpenOffboarding, openOffboardingId
│   │   ├── Endpoints/AccessEndpoints.cs          # novo: /api/access-systems, /api/access-grants
│   │   ├── Endpoints/OffboardingEndpoints.cs     # novo: /api/offboardings, /api/offboarding-tasks
│   │   ├── Endpoints/PersonEndpoints.cs          # + /accesses, /offboardings, /reinstate
│   │   ├── Errors/ConstraintMessages.cs          # + constraints de 0003
│   │   ├── Validation/AccessValidators.cs        # novo
│   │   ├── Validation/OffboardingValidators.cs   # novo
│   │   └── Program.cs                            # MapAccessEndpoints, MapOffboardingEndpoints
│   ├── Deckard.Core/
│   │   ├── Access/                               # novo: AccessEndReason, AccessRules
│   │   ├── Offboarding/                          # novo: enums, OffboardingChecklist, OffboardingRules
│   │   ├── Assets/                               # AssignmentEndReason.Offboarding; AssetRules recusa pessoa desligada
│   │   └── Licenses/                             # GrantEndReason.Offboarding; LicenseRules recusa pessoa desligada
│   ├── Deckard.Infrastructure/
│   │   ├── Data/AccessStore.cs                   # novo: catálogo e consultas de acessos
│   │   ├── Data/AccessGrants.cs                  # novo: conceder, revogar, corrigir, desativar sistema
│   │   ├── Data/Offboardings.cs                  # novo: abrir, atualizar, resolver, reabrir, concluir, cancelar, reativar
│   │   ├── Data/OffboardingStore.cs              # novo: leitura do checklist e itens abertos da pessoa
│   │   ├── Data/AssetMovements.cs                # pessoa lida com UPDLOCK e conferida (R6, R7)
│   │   ├── Data/LicenseGrants.cs                 # idem para alvo pessoa
│   │   ├── Data/PersonStore.cs                   # estado de desligamento na lista e no detalhe
│   │   └── DependencyInjection.cs                # registra as classes novas
│   └── Deckard.Migrator/Scripts/0003_access_offboarding.sql   # novo
└── tests/
    ├── Deckard.UnitTests/Offboarding/            # OffboardingChecklist, OffboardingRules
    ├── Deckard.UnitTests/Access/                 # AccessRules
    └── Deckard.IntegrationTests/
        ├── Access/                               # catálogo, acesso aberto único, revogar, corrigir, desativar sistema
        ├── Offboarding/                          # abrir (concorrente; recusa pessoa desligada), gerar, atualizar, resolver, concluir, rollback, cancelar, reativar
        ├── Sync/                                 # sincronização não desfaz; M365 encerrado mantém tarefa pendente
        ├── Data/TypeMappingTests.cs              # enums novos
        └── Infrastructure/                       # limpeza com as tabelas novas (ordem de FK)

web/src/src/
├── app/router.tsx, app/Layout.tsx                # /sistemas, /sistemas/:id, /pessoas/:id/desligamento; item "Sistemas"
├── lib/format.ts                                 # rótulos pt-BR dos enums novos
├── features/systems/                             # novo: SystemListPage, SystemDetailPage, SystemForm, AccessDialogs, api.ts, testes
├── features/offboarding/                         # novo: OffboardingPage, ResolveTaskDialog, CompleteDialog, api.ts, testes
└── features/people/                              # PersonAccessSection, "Iniciar desligamento"/"Ver tarefas", selo e reativação, filtro na lista
```

**Structure Decision**: mesma estrutura da 001 e da 003, sem projeto novo. Regras puras em
`Deckard.Core` (`Access/`, `Offboarding/`); SQL e transações em `Deckard.Infrastructure/Data`. Nenhuma
mudança em `Dockerfile`, `compose.prod.yaml` ou `deploy/` (006).

## Ordem sugerida de implementação

1. `0003_access_offboarding.sql`, enums em Core, `TypeMappingTests`, `ConstraintMessages` e limpeza
   dos testes de integração com as tabelas novas.
2. `AccessRules`, `OffboardingChecklist`, `OffboardingRules` com testes de unidade.
3. US1: catálogo e acessos (`AccessStore`, `AccessGrants`, endpoints, `features/systems`,
   `PersonAccessSection`).
4. US2: abrir desligamento, gerar checklist, resolver e reabrir tarefas, tela do desligamento.
5. US3: atualizar checklist e concluir (transação de R5, 409 com pendências, redução de seat);
   recusa de itens para pessoa desligada (R7); testes de sincronização (FR-028, FR-029).
6. US4: cancelar e reativar; estado de desligamento na lista e no detalhe da pessoa.
7. Roteiro manual do [quickstart.md](quickstart.md) em dev.

## Complexity Tracking

Sem violações da constitution a justificar.
