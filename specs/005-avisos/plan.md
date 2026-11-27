# Implementation Plan: Avisos de risco

**Branch**: `spec005-notifications` | **Date**: 2026-11-27 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/005-avisos/spec.md`

## Summary

Avisos de risco dentro do Deckard, só para Admin. Uma rotina roda todo dia às 03:00 de Brasília (ou
por disparo manual, que responde `202`): primeiro a sincronização da 001/003, sem mudança; depois a
avaliação de nove regras (renovação de validade e de cobrança em faixas de 60/30/7 dias, seats sem
dono, sobrealocação, titular inativo, dev/teste em produção, conta desabilitada com itens, pessoa
desligada com itens, falha na sincronização). Cada regra é uma função pura sobre um recorte de dados
e reconcilia os seus avisos numa transação própria: cria os novos, atualiza os que persistem e
encerra os que deixaram de valer. A identidade é a chave `regra:entidade:faixa`, com índice único
filtrado nos abertos. O Admin vê um contador de não lidos em todas as telas (refetch de 60 s), a
lista, o histórico e os avisos de cada licença, pessoa e ativo, e marca como lido um ou todos.

Abordagem: base técnica da 001 sem alteração. Uma migration aditiva (`0004_alerts.sql`, tabelas
`alert` e `alert_read`). `BackgroundService` com `PeriodicTimer` e `TimeProvider` em
`Deckard.Infrastructure/Jobs`; regras em `Deckard.Core/Alerts`; avaliação e consultas em
`Deckard.Infrastructure/Notifications`. Sem tabela de controle de execução: o registro é a
`sync_run` existente, com `triggered_by = 'scheduler'` na agendada. Tudo construído e validado só em
desenvolvimento; publicação na 006.

## Technical Context

**Language/Version**: C# / .NET 10 (LTS); TypeScript strict (sem mudança)

**Primary Dependencies**: as da 001, 003 e 004. `BackgroundService` e `PeriodicTimer` vêm do que
`Deckard.Infrastructure` já referencia (`Microsoft.Extensions.Hosting.Abstractions`). Única
dependência nova: `Microsoft.Extensions.TimeProvider.Testing`, só em `Deckard.UnitTests` (research
R2). SPA: TanStack Query (`refetchInterval`), shadcn/ui; nenhum pacote novo

**Storage**: SQL Server 2017 em Docker (`compose.yaml`, porta 14330) em dev e Testcontainers nos
testes. Script novo e aditivo `0004_alerts.sql` aplicado só no banco de dev; produção na 006

**Testing**: xUnit v3 (Microsoft.Testing.Platform), Shouldly, NSubstitute, Testcontainers.MsSql,
WebApplicationFactory com auth de teste e `FixedTimeProvider`; `FakeTimeProvider` para o agendador;
Vitest + Testing Library

**Target Platform**: desenvolvimento local: API (`:5080`) e SPA (`:5173`) no host, banco em Docker.
Mesmo tenant e app registration, somente leitura, contas de teste Admin, Viewer e sem papel

**Project Type**: aplicação web (API + SPA), feature de domínio com rotina em segundo plano

**Performance Goals**: nenhuma meta além de respostas imediatas com dezenas de registros
(constitution I)

**Constraints**: Entra somente leitura; avisos nunca apagados; avaliação não altera vínculo,
concessão, acesso nem desligamento; migration só aditiva; T-SQL do SQL Server 2017; datas no
calendário de São Paulo; interface pt-BR; sem e-mail e sem tempo real

**Scale/Scope**: dezenas de avisos abertos. 1 tela nova (Avisos, com histórico e execuções), 1
contador no cabeçalho, 1 seção de avisos nas telas de licença, pessoa e ativo, 1 script SQL, 2
tabelas, 7 rotas novas, 1 serviço em segundo plano

Nenhum item `NEEDS CLARIFICATION`: as decisões estão em [research.md](research.md). Dois conflitos
entre o input e a spec foram resolvidos com o responsável em 2026-11-27 e a spec foi ajustada
(clarificações "plan"): sem registro próprio da rotina (FR-004, FR-006) e data-alvo na chave dos
avisos de renovação (FR-019).

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

Verificado contra a constitution 3.0.0.

| Princípio | Como o plan atende | Status |
|---|---|---|
| I. Escala pequena | Sem paginação, fila ou cache; semáforo no processo para a concorrência; histórico limitado aos 200 mais recentes | ✅ |
| II. Simplicidade | Sem tabela de controle de execução, sem scheduler de terceiros, sem tempo real; uma dependência só de teste (R2); e-mail e publicação fora | ✅ |
| III. Histórico imutável | `alert` nunca apagado nem reaberto; encerrar é preencher `closed_at` e `close_reason`; `alert_read` append-only | ✅ |
| IV. Entra somente leitura | Nenhuma chamada nova ao Graph; a rotina reusa a sincronização existente | ✅ |
| V. Nada revogado sem ação humana | A avaliação só cria, atualiza e encerra avisos (FR-007, SC-008, teste de integração dedicado) | ✅ |
| VI. Sinalizar, não bloquear | É a feature: sobrealocação, dev/teste em produção e titular inativo viram aviso, nunca recusa | ✅ |
| VII. Schema SQL é a fonte | `0004` novo e só aditivo; `0001`–`0003` intocados (R10) | ✅ |
| VIII. Contratos HTTP explícitos | Rotas novas com `Results<...>`/`TypedResults`; `Accepted` no disparo ([contracts/http-api.md](contracts/http-api.md)) | ✅ |
| IX. Resiliência | Reconciliação com retry da transação inteira pelo pipeline `sql`; falha esgotada vai para o log e sobe até o laço da avaliação (nota 1); a sincronização mantém a política da 001 | ✅ |
| X. Segurança por padrão | Rotas de avisos e disparo sob a policy `Admin`; nenhum segredo novo | ✅ |
| XI. Deploy em containers | Nenhuma mudança de imagem, compose de produção ou `deploy/` (006) | ✅ |
| XII. Testes contra banco real | Índice único filtrado, reconciliação, faixas no tempo e isolamento de falha testados com Testcontainers.MsSql | ✅ |
| XIII. Idiomas | Código e log em inglês; texto dos avisos montado na SPA em pt-BR a partir do payload (R7) | ✅ |
| Restrições de plataforma | Minimal APIs, Dapper com SQL em `const string`, DbUp em console, React strict sem `any` | ✅ |

**Nota 1 (IX)**: "falha registrada e propagada, nunca engolida". A falha de uma regra é registrada
com `LogError` e sobe até o laço da avaliação, que a trata como resultado daquela regra para cumprir
FR-003 ("falha em uma regra não impede as demais"). Não há retry fora do pipeline `sql`. O mesmo vale
para o agendador: ele captura a exceção da rotina, registra com `LogError` e segue para o dia
seguinte, porque um `BackgroundService` que deixa a exceção escapar derruba a aplicação inteira
(.NET 8+). Nos dois casos a falha fica no log, nunca é silenciada. Interpretação aprovada pelo
responsável em 2026-11-27 (achado C1 do `/speckit-analyze`).

**Re-check pós-design**: research, data-model, contrato e quickstart mantêm todos os itens.
Revisado em 2026-11-27 após o `/speckit-analyze` (achados U1, I1, C1, G1, I2, I3, U2, U3, G2, T1
aceitos): referências regravadas na atualização do aviso, estado em memória da rotina
(`GET /api/routine/status`), nota 1 aprovada; nenhum item muda. Complexity Tracking vazio.

## Project Structure

### Documentation (this feature)

```text
specs/005-avisos/
├── spec.md
├── plan.md              # este arquivo
├── research.md          # R1–R10
├── data-model.md        # alert, alert_read, payloads, enums
├── quickstart.md        # validação em dev
├── contracts/
│   └── http-api.md      # rotina, execuções, avisos
├── checklists/
│   └── requirements.md
└── tasks.md             # /speckit-tasks
```

### Source Code (repository root)

```text
api/
├── src/
│   ├── Deckard.Api/
│   │   ├── Contracts/AlertContracts.cs            # novo: AlertItem, UnreadCount, ReadAllResult, AlertQuery
│   │   ├── Contracts/RoutineContracts.cs          # novo: RoutineAccepted
│   │   ├── Endpoints/AlertEndpoints.cs            # novo: /api/alerts, /unread-count, /{id}/read, /read-all
│   │   ├── Endpoints/RoutineEndpoints.cs          # novo: POST /api/routine/run (202/409), GET /api/routine/status
│   │   ├── Endpoints/SyncEndpoints.cs             # + GET /api/sync/entra/runs
│   │   ├── Validation/AlertValidators.cs          # novo: filtros
│   │   ├── appsettings.json                       # Deckard:Routine:DailyAt = "03:00", SchedulerEnabled = true
│   │   └── Program.cs                             # MapAlertEndpoints, MapRoutineEndpoints
│   ├── Deckard.Core/
│   │   └── Alerts/                                # novo
│   │       ├── AlertRule.cs, AlertSeverity.cs, AlertCloseReason.cs
│   │       ├── RenewalBand.cs                     # faixa a partir dos dias restantes
│   │       ├── RoutineSchedule.cs                 # próxima ocorrência no fuso de São Paulo
│   │       ├── DetectedAlert.cs, AlertKey.cs      # chave regra:entidade:faixa[@data]
│   │       ├── AlertReconciliation.cs             # novos / persistentes / encerrados (resolved, band_changed)
│   │       └── Rules/                             # uma função pura por regra + snapshots
│   ├── Deckard.Infrastructure/
│   │   ├── Jobs/DailyRoutine.cs                   # novo: sync → avaliação, semáforo, TryStart/TryRun
│   │   ├── Jobs/DailyRoutineScheduler.cs          # novo: BackgroundService + PeriodicTimer
│   │   ├── Notifications/AlertEvaluator.cs        # novo: laço por regra, isolamento de falha
│   │   ├── Notifications/AlertSnapshots.cs        # novo: uma consulta por regra
│   │   ├── Notifications/AlertStore.cs            # novo: reconciliação, lista, contador, leitura
│   │   ├── Options/RoutineOptions.cs              # novo: DailyAt, SchedulerEnabled
│   │   ├── Data/SyncRunStore.cs                   # + ListAsync(limit)
│   │   └── DependencyInjection.cs                 # registra os novos e AddHostedService
│   └── Deckard.Migrator/Scripts/0004_alerts.sql   # novo
└── tests/
    ├── Deckard.UnitTests/
    │   ├── Alerts/                                # RenewalBand, RoutineSchedule, AlertKey, AlertReconciliation, cada regra
    │   └── Jobs/DailyRoutineSchedulerTests.cs     # FakeTimeProvider
    └── Deckard.IntegrationTests/
        ├── Alerts/                                # reconciliação, faixas no tempo, idempotência, isolamento de falha, só-leitura, endpoints e leitura por usuário
        ├── Routine/                               # 202/409/403, sync falha → avaliação roda, origem scheduler
        ├── Data/TypeMappingTests.cs               # enums novos
        └── Infrastructure/                        # limpeza com alert_read e alert; SchedulerEnabled=false na factory

web/src/src/
├── app/router.tsx, app/Layout.tsx                 # /avisos (RequireAdmin); menu "Avisos" e contador só para Admin
├── lib/format.ts                                  # rótulos pt-BR de regra, gravidade, motivo
├── features/alerts/                               # novo: AlertsPage (abertos, histórico, execuções), AlertCard,
│                                                  #       UnreadBadge, EntityAlerts, RunRoutineButton, messages.ts, api.ts, testes
├── features/people/SyncButton.tsx                 # passa a disparar a rotina (202), acompanhar /api/routine/status e ler /last; mostra "agendada"
├── features/licenses/LicenseDetailPage.tsx        # + EntityAlerts
├── features/people/PersonDetailPage.tsx           # + EntityAlerts
└── features/assets/AssetDetailPage.tsx            # + EntityAlerts
```

**Structure Decision**: mesma estrutura da 001, 003 e 004, sem projeto novo. As pastas
`Infrastructure/Jobs` e `Infrastructure/Notifications`, já previstas no `CLAUDE.md`, passam a
existir. Regras puras em `Deckard.Core/Alerts`; SQL e transações em `Deckard.Infrastructure`.
Nenhuma mudança em `Dockerfile`, `compose.prod.yaml` ou `deploy/` (006).

## Ordem sugerida de implementação

1. `0004_alerts.sql`, enums em Core, `TypeMappingTests`, limpeza dos testes de integração e
   `SchedulerEnabled = false` na factory.
2. Core: `RenewalBand`, `AlertKey`, `AlertReconciliation`, `RoutineSchedule` e as nove regras, com
   testes de unidade.
3. US2 (backend): `AlertSnapshots`, `AlertStore` (reconciliação), `AlertEvaluator`, `DailyRoutine`,
   `DailyRoutineScheduler` com `FakeTimeProvider`, `POST /api/routine/run`, `GET /api/sync/entra/runs`.
4. US3 e US4: testes de integração das regras no banco (faixas no tempo, encerramentos, falha da
   sincronização, isolamento de falha de regra, só-leitura).
5. US1: rotas de avisos e leitura por usuário; SPA: contador, página Avisos, `EntityAlerts`, botão da
   rotina com acompanhamento.
6. Roteiro manual do [quickstart.md](quickstart.md) em dev.

## Complexity Tracking

Sem violações da constitution a justificar.
