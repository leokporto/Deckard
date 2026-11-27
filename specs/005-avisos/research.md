# Research: Avisos de risco (005)

Base técnica da 001, sem alteração. As decisões fixadas pelo responsável no input do `/speckit-plan`
estão marcadas como **(fixada)**. Nenhum item `NEEDS CLARIFICATION` ficou aberto.

## R1. Agendamento: `BackgroundService` + `PeriodicTimer` + `TimeProvider` (fixada)

- **Decision**: `DailyRoutineScheduler : BackgroundService` em `Deckard.Infrastructure/Jobs`. Cria um
  `PeriodicTimer(TimeSpan.FromMinutes(1), timeProvider)`. Na partida, calcula a próxima ocorrência com
  a função pura `RoutineSchedule.NextOccurrence(nowUtc, dailyAt, zone)` (`Deckard.Core/Alerts`). A cada
  tique, se `now >= next`, executa a rotina com origem `scheduler` e recalcula `next`. O horário vem
  de `Deckard:Routine:DailyAt` (padrão `03:00`) e o fuso é `America/Sao_Paulo`, o mesmo do
  `BusinessCalendar`. `Deckard:Routine:SchedulerEnabled` (padrão `true`) permite desligar o agendador
  nos testes de integração que não tratam dele.
- **Rationale**: o `PeriodicTimer` aceita `TimeProvider` (.NET 8+). Com `FakeTimeProvider`, o teste
  avança o relógio e o tique dispara sem esperar. A função pura cobre fuso, virada de dia e horário
  inválido em teste de unidade. O tique de 1 minuto dá precisão de sobra para uma rotina diária.
- **Sem recuperação** (spec, Assumptions): o próximo horário é calculado a partir de "agora" na
  partida. Se a aplicação sobe depois das 03:00, a próxima execução é no dia seguinte. Não há
  registro persistente de "última execução agendada".
- **Alternatives considered**: `Task.Delay` até a próxima ocorrência (um único atraso longo; perde a
  cadência se o relógio do host mudar); Hangfire/Quartz (dependência e tabelas novas, contra o
  princípio II e contra a decisão fixada); cron do sistema chamando a API (infraestrutura fora do
  container, papel da 006).

## R2. Relógio falso nos testes: `Microsoft.Extensions.TimeProvider.Testing`

- **Decision**: acrescentar `Microsoft.Extensions.TimeProvider.Testing` (linha 10.x, a mesma dos
  demais `Microsoft.Extensions.*`) **somente** em `Deckard.UnitTests`. É a única dependência nova da
  feature e não vai para a imagem.
- **Rationale**: o `FixedTimeProvider` dos testes de integração só fixa `GetUtcNow()`; não dispara
  timers. O `FakeTimeProvider` da Microsoft implementa `CreateTimer` e `Advance`, que é o que o input
  pede ("testável com relógio falso").
- **Alternatives considered**: escrever um `TimeProvider` próprio com timers (reimplementa o pacote
  oficial); testar só a função pura (não prova que o serviço dispara às 03:00, cenário 1 da US2).

## R3. A rotina e o disparo manual (fixada: mesmo pipeline, `202`)

- **Decision**: `DailyRoutine` (singleton, `Deckard.Infrastructure/Jobs`) com
  `RunAsync(origin, ct)`: (1) `EntraSyncService.RunAsync(origin)`; (2) `AlertEvaluator.EvaluateAsync()`.
  A etapa 1 nunca interrompe a 2: falha e "já em andamento" da sincronização são registradas e a
  avaliação roda assim mesmo (FR-003). Um `SemaphoreSlim(1)` garante uma execução por vez no processo
  (FR-005).
  - Agendada: o agendador chama `TryRunAsync("scheduler")`; ocupado → log de aviso e nada mais (o
    recusado não é refeito).
  - Manual: `POST /api/routine/run` chama `TryStart(username)`, que tenta o semáforo **de forma
    síncrona**. Obtido, a execução segue numa `Task` com o token `ApplicationStopping` e a rota
    responde `202 Accepted`. Ocupado → `409`. A SPA acompanha o fim por `GET /api/routine/status`
    (R9).
  - Estado em memória: `DailyRoutine` expõe `Status` (`Running`, `StartedAt?`, `Origin?`), lido do
    próprio semáforo. Não é persistido: reiniciar a API zera o estado, o que basta para saber quando
    a execução corrente terminou (sincronização **e** avaliação). Não é tabela de controle.
- **Origem**: gravada no `triggered_by` que já existe em `sync_run`: o username de quem disparou ou o
  literal `scheduler` (exibido como "agendada"). Sem coluna nova (FR-006).
- **Rationale**: o input fixa "sem tabela de controle de execução". O semáforo resolve a concorrência
  do processo único (constitution I); entre processos, o `sp_getapplock` da sincronização (já
  existente) e o da avaliação (R5) mais o índice único de R4 impedem efeito duplicado.
- **`POST /api/sync/entra` (001) continua existindo**, sem mudança de contrato: os testes da 001, 003
  e 004 dependem dele e removê-lo não traz nada. A SPA deixa de chamá-lo; o botão passa a disparar a
  rotina (spec, Assumptions).
- **Alternatives considered**: tabela `routine_run` (rejeitada pela decisão fixada e pela
  clarificação de 2026-11-27); `Channel` entre a rota e o `BackgroundService` (mais peças para o mesmo
  efeito); resposta síncrona `200` (o input fixa `202`).

## R4. Deduplicação por chave (fixada) e identidade do aviso

- **Decision**: coluna `dedup_key` no formato `regra:entidade:faixa`, com índice único filtrado
  `WHERE closed_at IS NULL`.
  - `entidade` = `tipo/id` (`license/42`, `license_grant/77`, `person/5`) ou `system` (falha de
    sincronização).
  - `faixa` = `-` nas regras sem faixa. Nos avisos de renovação, `faixa@data-alvo`
    (`30@2027-01-31`), para que a troca de data dentro da mesma faixa gere aviso novo (FR-019,
    clarificação de 2026-11-27).
  - Exemplos: `license_end:license/42:30@2027-01-31`, `seats_unassigned:license/9:-`,
    `dev_test_in_production:license_grant/77:-`, `sync_failed:system:-`.
- **Rationale**: a chave é a identidade de FR-019 e o índice impede dois avisos abertos iguais mesmo
  sob execuções concorrentes. A idempotência da rotina vem daí (SC-003), sem controle de execução.
- **Alternatives considered**: chave composta em várias colunas (mesmo efeito, índice mais largo e
  menos legível no log); hash (opaco na depuração).

## R5. Avaliação: regras puras, reconciliação por regra

- **Decision**:
  1. Para cada regra (R6), uma consulta Dapper própria lê o recorte de dados de que ela precisa e
     monta um *snapshot* tipado.
  2. A função pura da regra (`Deckard.Core/Alerts/Rules`) recebe o snapshot e a data de hoje
     (`BusinessCalendar.Today`) e devolve os avisos detectados: chave, gravidade, referências
     (`license_id`, `person_id`, `asset_id`) e payload.
  3. A reconciliação roda numa transação por regra, sob
     `sp_getapplock 'deckard:alerts'`, com retry da transação inteira (pipeline `sql`):
     - chave detectada e sem aviso aberto → `INSERT`;
     - chave detectada e com aviso aberto → atualiza `payload`, `license_id`, `person_id`, `asset_id`
       e `last_seen_at`; leitura intacta. As referências são regravadas porque podem mudar sem mudar
       a chave (ex.: `holder_inactive` da licença 42 passa do titular A para o titular B, ambos
       inativos), e a FR-026 depende delas;
     - aviso aberto da regra cuja chave não foi detectada → encerra. O motivo é `band_changed`
       quando, na mesma execução, a mesma regra detectou a mesma entidade com a mesma data-alvo e
       outra faixa; senão, `resolved`.
  4. Exceção numa regra (leitura ou transação) → `LogError` com o nome da regra e passa à próxima;
     os avisos abertos dela ficam intactos, porque a reconciliação dela não chegou a rodar (FR-003).
- **Rationale**: a regra pura é testada em unidade com datas fixas (faixas, bordas de 60/30/7,
  vencido). A transação por regra isola falhas e mantém o "ao final de cada execução, avisos cuja
  condição deixou de valer são encerrados" do input, regra a regra.
- **Alternatives considered**: uma transação para todas as regras (uma falha anularia tudo, contra
  FR-003); regras em SQL puro com `MERGE` (lógica de faixa difícil de testar; `MERGE` com índice
  filtrado tem armadilhas conhecidas no SQL Server).

## R6. As regras

| Regra (`rule`) | Gravidade | Condição (só licenças ativas) | Referências |
|---|---|---|---|
| `license_end` | 60 → info, 30 → warning, 7 → critical | Validade efetiva ≤ hoje+60 (inclusive vencida). Filha que herda a validade (`end_date_inherited = 1`) não gera; o aviso do pacote a lista | license |
| `license_billing` | idem | `next_billing_date` ≤ hoje+60 (inclusive vencida) | license |
| `seats_unassigned` | warning | `billing = per_seat`, `unassigned_paid_seats > 0`, `next_billing_date` ≤ hoje+30 | license |
| `over_allocated` | warning | `over_allocated = 1` (a view já exclui compartilhada e pacote) | license |
| `holder_inactive` | warning | Titular com `account_enabled = 0` ou desligado no Deckard | license, person |
| `dev_test_in_production` | critical | Concessão aberta de licença `dev_test_only = 1` a ativo com `environment = 'production'` | license, asset |
| `disabled_account_with_items` | critical | Pessoa `entra` com `account_enabled = 0`, não desligada, sem desligamento aberto, com vínculo de ativo, concessão de licença à pessoa ou acesso abertos | person |
| `offboarded_with_items` | critical | Pessoa desligada (concluído e não reativado) com qualquer item aberto (FR-016a) | person |
| `sync_failed` | warning | A `sync_run` mais recente (`started_at DESC, id DESC`) tem `status = 'failed'` | — |

- Faixa: `RenewalBand.For(daysLeft)`: `daysLeft ≤ 7` → 7; `≤ 30` → 30; `≤ 60` → 60; senão nenhuma.
  `daysLeft = targetDate − hoje` em dias de calendário de São Paulo; negativo cai em 7.
- "Desligada" é a mesma derivação da 004 (R2 de lá): desligamento `completed` com `reinstated_at IS
  NULL`. Pessoa manual nunca tem `account_enabled = 0` (é `NULL`), logo não entra em
  `disabled_account_with_items` nem em `holder_inactive` por conta desabilitada.
- Servidor virtual coberto pelo hospedeiro não é concessão e não entra em `dev_test_in_production`.

## R7. Texto do aviso: payload JSON, texto montado na SPA

- **Decision**: o aviso guarda `rule`, `severity` e um `payload` JSON com os dados variáveis (nomes,
  datas, contagens, listas de itens com ids). Título e descrição em pt-BR são montados na SPA, por
  regra, em `features/alerts/messages.ts`. O SQL Server 2017 valida com `ISJSON`.
- **Rationale**: a regra de idiomas (constitution XIII) fica limpa: o backend não gera frase de
  interface. As listas do payload viram links (filhas do pacote, itens da pessoa). Atualizar a
  "descrição" (FR-019) é atualizar o payload.
- **Alternatives considered**: frases pt-BR geradas em `Deckard.Core` (texto de interface fora da
  interface); tabelas filhas para as listas (mais schema por um dado só de exibição).

## R8. Lido por usuário Admin, append-only

- **Decision**: tabela `alert_read (alert_id, username, read_at)` com chave primária
  `(alert_id, username)`. "Marcar todos" é um `INSERT ... SELECT` dos abertos ainda sem leitura do
  usuário. O contador é a contagem dos abertos sem linha do usuário. O username vem de
  `CurrentUser.Username`, o mesmo usado em `created_by`.
- **Rationale**: FR-022 (lido por Admin) e FR-023 sem `UPDATE` nem `DELETE`. Nada desmarca leitura;
  a spec não pede isso.
- **Alternatives considered**: coluna `read_at` em `alert` (leitura compartilhada, contra FR-022).

## R9. Contador e acompanhamento na SPA (fixada: refetch a cada 60 s)

- **Decision**: `useUnreadAlertCount` com `refetchInterval: 60_000`, só montado para Admin
  (`useIsAdmin`). Marcar como lido invalida o contador e a lista. Depois do `202`, o botão da rotina
  consulta `GET /api/routine/status` a cada 2 s até `running = false` (limite de 2 minutos), o que só
  acontece depois da avaliação. Então lê `/api/sync/entra/last`: se a execução tem `startedAt` ≥
  `acceptedAt` do `202` (relógio do servidor, não do navegador), mostra o resumo ou a falha; senão
  (a sincronização da rotina encontrou outra em andamento e não gravou execução), mostra "Avisos
  atualizados; a sincronização não rodou porque outra estava em andamento". Em todos os casos
  invalida pessoas, licenças e avisos.
- **Consultas só para Admin**: os hooks de avisos recebem `enabled: isAdmin`, para o Viewer não
  disparar chamadas que voltariam com 403.
- **Rationale**: FR-024 sem tempo real; o polling curto só existe durante um disparo manual.
- **Alternatives considered**: SignalR/SSE (rejeitado pelo input).

## R10. Schema aditivo e T-SQL 2017

- **Decision**: `0004_alerts.sql` só cria duas tabelas, seus índices e `CHECK`s. Nada é renomeado,
  removido ou ampliado em estrutura existente. Sem `GREATEST`/`LEAST`/`DATETRUNC`; JSON validado com
  `ISJSON` (SQL Server 2016+).
- **Rationale**: decisão fixada no input, para que a publicação na 006 seja segura.
