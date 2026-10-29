---

description: "Task list for 002-sqlserver-vm"
---

# Tasks: Banco de produção na VM da empresa

**Input**: Design documents from `specs/002-sqlserver-vm/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/http-errors.md, quickstart.md

**Tests**: só o necessário. A constitution (XII) exige que a suíte de integração rode contra o SQL
Server real, agora na imagem 2017 (T003). Os testes existentes de `SqlErrors` são atualizados, e um
teste novo fixa a mensagem do 503 (FR-003). O resto é validado pelo quickstart.

**Organization**: tarefas agrupadas por história de usuário (spec.md).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: pode rodar em paralelo (arquivos diferentes, sem dependência de tarefa incompleta)
- **[Story]**: história de usuário (US1–US4)

## Path Conventions

- Backend: `api/src/Deckard.*/`, testes em `api/tests/Deckard.*Tests/`
- Frontend: raiz npm em `web/src/`, código em `web/src/src/`
- Referências: R# = research.md, CT = contracts/http-errors.md, Q#/D# = quickstart.md

---

## Phase 1: Setup (imagem 2017 em dev)

**Purpose**: dev na mesma versão principal da produção (R1).

- [X] T001 Em `compose.yaml`: trocar a imagem do serviço `db` para `mcr.microsoft.com/mssql/server:2017-latest` e o healthcheck para `["CMD-SHELL", "/opt/mssql-tools/bin/sqlcmd -S localhost -U sa -P \"$$MSSQL_SA_PASSWORD\" -Q \"SELECT 1\" || exit 1"]` (sem `-C`; manter `interval: 10s`, `retries: 10`, `start_period: 30s`). Recriar o volume de dev (`docker compose down -v`, depois `docker compose up -d db`), porque o volume criado pela 2025 não abre na 2017, e confirmar `healthy` com `docker compose ps` (D1)
- [X] T002 Rodar `dotnet run --project api/src/Deckard.Migrator` contra o contêiner 2017 e confirmar que cria o banco `deckard` e aplica `0001_initial_schema.sql` sem erro, sem editar o script (D2, constitution VII)

---

## Phase 2: Foundational (testes na imagem 2017)

**Purpose**: provar a compatibilidade do schema, do SQL da aplicação e do Microsoft.Data.SqlClient 7.1.1 com o SQL Server 2017 (R1) antes de mexer em comportamento.

**⚠️ CRITICAL**: se a suíte falhar por incompatibilidade com o 2017, parar e levar a decisão de versão ao responsável pelo projeto (plan, R1).

- [X] T003 Em `api/tests/Deckard.IntegrationTests/Infrastructure/SqlServerFixture.cs`: trocar a imagem para `mcr.microsoft.com/mssql/server:2017-latest`; remover o bloco que executa `ALTER DATABASE deckard SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE` e o comentário sobre o Azure (R7). Se a conexão `master` ficar sem uso, removê-la; manter `ConnectionString` com `InitialCatalog = "deckard"`. Rodar `dotnet test api/Deckard.slnx` e confirmar que tudo passa com a imagem 2017 (D3)

**Checkpoint**: base em 2017 funcionando; as histórias podem começar.

---

## Phase 3: User Story 1 - Usar o Deckard sem espera de retomada do banco (Priority: P1) 🎯 MVP

**Goal**: nenhum aviso de "banco sendo iniciado"; só o indicador de carregamento (FR-001, FR-002, FR-004).

**Independent Test**: com API e frontend em dev, abrir `/ativos` e fazer uma operação; nenhum aviso de banco aparece, nem depois de 5 s (D7). Nenhum arquivo referencia `SlowRequestNotice`.

- [X] T004 [P] [US1] Apagar `web/src/src/app/SlowRequestNotice.tsx` e `web/src/src/app/SlowRequestNotice.test.tsx`; em `web/src/src/app/Layout.tsx`, remover o `import { SlowRequestNotice } from './SlowRequestNotice'` e o `<SlowRequestNotice />`, mantendo `<UnavailableNotice />`
- [X] T005 [P] [US1] Em `web/src/src/features/people/SyncButton.tsx`: remover a linha `mutationKey: ['sync-entra'],` e o comentário acima dela ("Excluded from the 'database is starting' notice..."). Manter `lastSyncKey = ['sync-entra', 'last']`, que é a chave da query da última sincronização
- [X] T006 [P] [US1] Em `web/src/src/lib/api.ts`: trocar o comentário de `apiFetch` por "Calls the API with the user's token." (sem a explicação de ausência de timeout por causa da retomada do banco). Não acrescentar timeout no cliente
- [X] T007 [P] [US1] Em `web/src/src/features/assets/MovementDialogs.tsx` (linha ~168): trocar o comentário por `{/* Disabled while pending to avoid double submission. */}`, mantendo o botão desabilitado durante a requisição (R8)
- [X] T008 [P] [US1] Em `api/src/Deckard.Api/Endpoints/HealthEndpoints.cs`: trocar o comentário por um que diga que o health check nunca consulta o banco, para o contêiner não ficar unhealthy (e ser reiniciado) por uma queda do banco; sem mencionar Azure, pausa ou cota. Comportamento inalterado (CT `/api/health`)
- [X] T009 [P] [US1] Em `api/src/Deckard.Infrastructure/Data/SqlConnectionFactory.cs`: remover o comentário sobre `Min Pool Size` e Azure SQL
- [ ] T010 [US1] Em `web/src/`: rodar `npm run lint`, `npx tsc --noEmit -p tsconfig.app.json` e `npx vitest run`; todos passam (D5). Com API e frontend em dev, executar D7: `/ativos` carrega sem nenhum aviso de banco
  - Resultado (2026-10-29): lint, `tsc` e Vitest (7 testes) passam. D7 pendente: exige login no Entra pelo navegador, feito pelo responsável

**Checkpoint**: US1 entregue; a interface não mostra mais o aviso.

---

## Phase 4: User Story 2 - Saber que o banco está fora do ar sem perder nada (Priority: P1)

**Goal**: mensagem nova no 503, retry curto só para transitórios on-prem e recuperação sem reiniciar a API (FR-003, FR-005).

**Independent Test**: com o banco parado, `/ativos` e uma entrega mostram "O banco de dados está indisponível no momento. Tente novamente." e nada é gravado; com o banco de volta, a tela carrega sem reiniciar a API (D8–D10).

- [X] T011 [P] [US2] Criar `api/tests/Deckard.IntegrationTests/Api/GlobalExceptionHandlerTests.cs`: para `DatabaseUnavailableException` e para `TimeoutRejectedException`, `GlobalExceptionHandler.TryHandleAsync` (com `DefaultHttpContext` e um `IProblemDetailsService` substituto que captura o `ProblemDetailsContext`) produz status 503, `Title` "Banco de dados indisponível" e `Detail` exatamente "O banco de dados está indisponível no momento. Tente novamente." (CT); o teste falha antes da T013
- [X] T012 [P] [US2] Em `api/tests/Deckard.UnitTests/Data/SqlErrorsTests.cs`: `Transient_numbers_are_retried` com `1205` e `10054` (sai `40613`); `Configuration_timeout_and_constraint_errors_are_not_transient` com `40613`, `18456`, `-2` e `2601` (sai `40615`) (R3); o teste falha antes da T014
- [X] T013 [US2] Em `api/src/Deckard.Api/Errors/GlobalExceptionHandler.cs`: `DatabaseUnavailable = "O banco de dados está indisponível no momento. Tente novamente."` (FR-003). Mapeamento de exceções inalterado
- [X] T014 [US2] Em `api/src/Deckard.Infrastructure/Data/SqlErrors.cs`: `Transient` = `{ 1205, 233, 64, 10053, 10054, 10060 }`; trocar os comentários por: deadlock (1205) e falhas de transporte são transitórios; timeout de comando (-2) e login (18456) não são (R3). Remover a menção a 40613 e ao serverless
- [X] T015 [US2] Em `api/src/Deckard.Infrastructure/Data/SqlResilience.cs`: remover o `.AddTimeout(TimeSpan.FromSeconds(90))` externo; retry com `MaxRetryAttempts = 3`, `BackoffType = DelayBackoffType.Exponential`, `UseJitter = true`, `Delay = TimeSpan.FromMilliseconds(200)`, sem `MaxDelay`; timeout interno `.AddTimeout(TimeSpan.FromSeconds(15))`; manter `ShouldHandle` e o log de `OnRetry`. Comentário do método: até 4 execuções de 15 s, abaixo dos 100 s do Cloudflare (R2)
- [X] T016 [US2] Em `api/src/Deckard.Infrastructure/Data/DatabaseStartup.cs`: `MaxRetryAttempts = 6` (≈ 50 s de atrasos com base 1 s e `MaxDelay` 20 s, ~60 s no total); comentário: espera o banco ao iniciar (VM reiniciando junto com o host, contêiner de dev subindo); erros de login não são repetidos. Sem menção ao Azure (R2)
- [X] T017 [US2] Em `web/src/src/app/Layout.tsx`: trocar o comentário de `UnavailableNotice` de "FR-034" para "FR-003 (002)" (o comportamento não muda)
- [ ] T018 [US2] Rodar `dotnet test api/Deckard.slnx` (T011 e T012 passam) e executar D8, D9 e D10 do `specs/002-sqlserver-vm/quickstart.md` em dev: com `docker compose stop db`, 503 com a mensagem nova e nada gravado; com `docker compose start db`, `/ativos` volta sem reiniciar a API
  - Resultado (2026-10-29): `dotnet test` com 130 testes aprovados na imagem 2017 (T011 e T012 incluídos). D8–D10 pendentes: as rotas exigem login no Entra pelo navegador, feito pelo responsável

**Checkpoint**: US1 e US2 entregues; o comportamento visível da 002 está completo em dev.

---

## Phase 5: User Story 4 - Acesso ao banco restrito ao Deckard (Priority: P2)

**Goal**: configuração e documentação para o Deckard acessar a VM pela rede interna com login próprio sem papel de servidor (FR-008, FR-009, FR-010).

**Independent Test**: Q5–Q8 do quickstart contra a VM.

> Vem antes da US3 porque a US3 precisa do Deckard já gravando na VM.

- [X] T019 [P] [US4] Em `compose.prod.yaml`: trocar o comentário do topo por "Production only: `docker compose -f compose.prod.yaml up -d`. The database is SQL Server 2017 on the company VM (internal network)." e o comentário do healthcheck do `app` por "/api/health never touches the database." Nenhuma mudança de serviço, porta ou variável
- [X] T020 [P] [US4] Em `.env.example` (raiz do repositório): remover as menções ao Azure SQL e deixar como exemplo da connection string `Server=<vm>,1433;Database=deckard;User ID=deckard;Password=<senha>;Encrypt=True;TrustServerCertificate=True` (R5), sem senha real. Ler o arquivo exige liberar a regra de permissão que hoje bloqueia a leitura dele; se continuar bloqueado, parar e pedir ao responsável
- [X] T021 [US4] Reescrever `deploy/README.md` (pt-BR), seções 1–4, removendo tudo de oferta gratuita, cota, AutoPause/BillOverUsage, alerta "Free amount remaining", firewall por IP público, usuário contido e "feche a conexão para o banco pausar":
  1. **Banco**: o DBA cria `deckard` na VM (nível de compatibilidade 140; `READ_COMMITTED_SNAPSHOT` desligado, padrão; modelo de recuperação conforme o job de backup, R6).
  2. **Login e usuário**: o script de R4 (`CREATE LOGIN deckard WITH PASSWORD = '<senha>', CHECK_POLICY = ON, CHECK_EXPIRATION = OFF, DEFAULT_DATABASE = deckard`; `CREATE USER deckard FOR LOGIN deckard`; `ALTER ROLE db_owner ADD MEMBER deckard`), "nenhum papel de servidor", e as verificações Q6 e Q7 com a regra "se `USE <outro banco>` funcionar (usuário `guest`), parar e levar ao responsável".
  3. **Rede**: a regra de rede atual da VM não muda; conferir que o host do Deckard alcança `<vm>:1433` e que a porta não está exposta fora da rede interna (Q8); usar IP ou nome totalmente qualificado da VM (R4).
  4. **Variáveis e subida**: `.env` a partir de `.env.example`, `chmod 600 .env`, a connection string de R5, `docker compose -f compose.prod.yaml config` e `up -d`; o que fazer se a primeira conexão falhar por TLS (certificado RSA ≥ 2048 bits na VM, R5).

  Acrescentar a seção **Riscos** com a tabela de R9 (CU do 2017 RTM, `TrustServerCertificate=True`, certificado fraco, `guest`, modelo de recuperação)
- [ ] T022 [US4] Executar Q1–Q8 do `specs/002-sqlserver-vm/quickstart.md` contra a VM a partir da máquina de desenvolvimento com `compose.prod.yaml`, e registrar o resultado nesta tarefa (sub-bullet "Resultado"). Q1 e Q6–Q8 dependem do DBA da VM

**Checkpoint**: o Deckard roda contra a VM com acesso restrito.

---

## Phase 6: User Story 3 - Recuperar os dados a partir do backup (Priority: P2)

**Goal**: banco no backup diário existente e restauração conferida antes da produção (FR-006, FR-007).

**Independent Test**: Q9–Q10 do quickstart.

- [X] T023 [US3] Em `deploy/README.md`, acrescentar as seções 5 e 6:
  5. **Backup**: o banco `deckard` entra no job que a VM já executa (incluído sozinho se o job pega "todos os bancos de usuário"; senão o DBA o acrescenta); modelo de recuperação `SIMPLE` se o job não faz backup de log (R6); sem script nem cron no host do Docker.
  6. **Teste de restauração (obrigatório antes da produção)**: pré-condição de pelo menos 1 pessoa, 1 ativo e 1 vínculo gravados antes do backup (FR-007); os passos 1–5 de R6 (`RESTORE FILELISTONLY`, `RESTORE DATABASE deckard_restore_test ... WITH MOVE`, consulta de contagens de `specs/002-sqlserver-vm/data-model.md`, `DROP DATABASE deckard_restore_test`), e uma subseção "Histórico do teste" com data, arquivo de backup e contagens.

  Seção final **Comportamento esperado**: sem pausa nem cota; com a VM fora do ar, a tela mostra "O banco de dados está indisponível no momento. Tente novamente." e volta sozinha quando o banco volta; se o host e a VM reiniciarem juntos e o SQL Server demorar mais de ~1 min, o contêiner `app` reinicia sozinho (`restart: unless-stopped`) até o banco responder, e o `migrator` não roda de novo no reboot
- [ ] T024 [US3] Executar Q9–Q10 do `specs/002-sqlserver-vm/quickstart.md` com o DBA (registrar 1 pessoa, 1 ativo e 1 vínculo; aguardar o backup diário; restaurar, comparar as contagens, apagar `deckard_restore_test`) e preencher o "Histórico do teste" em `deploy/README.md`

**Checkpoint**: todas as histórias entregues.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: documentação da 001 e do projeto coerente com a 002 (FR-012, FR-013, R8).

- [X] T025 [P] Em `specs/001-pessoas-ativos/spec.md`: acrescentar abaixo de FR-033, FR-034, FR-035 e SC-001 a nota "Alterado pela [002-sqlserver-vm](../002-sqlserver-vm/spec.md)" com o novo efeito (revogado / substituído pelo FR-003 da 002 / ressalva removida); marcar da mesma forma os dois edge cases de banco (primeiro acesso após inatividade, cota esgotada) e a premissa de escala com a exceção do primeiro acesso. Não apagar o texto original
- [X] T026 [P] Em `specs/001-pessoas-ativos/research.md`: acrescentar no topo de R7 e R14, e nos itens de banco de R4 (RCSI), R9 (mensagem do 503) e R13 (imagem, fixture, produção, backup), a nota "Substituído pela [002-sqlserver-vm](../002-sqlserver-vm/research.md)" com a R correspondente da 002 (R1–R7)
- [X] T027 [P] Em `specs/001-pessoas-ativos/quickstart.md`: no passo 17, trocar a referência à FR-034 pela mensagem "O banco de dados está indisponível no momento. Tente novamente." (FR-003 da 002); trocar o aviso e o conteúdo da seção "Produção (validação antes do go-live)" por um link para a seção "Contra a VM" de `specs/002-sqlserver-vm/quickstart.md`
- [X] T028 [P] Em `README.md`: linha "Dados" da tabela de stack → "SQL Server 2017 (VM da empresa em produção; contêiner 2017 em dev e testes), Dapper, DbUp (scripts SQL incrementais e imutáveis)"; linha "Infra" → "...; SQL Server 2017 na VM da empresa em produção (SQL Server em Docker só em dev e testes); Cloudflare Tunnel"; no parágrafo de produção (linha ~142), trocar "Azure SQL" por "SQL Server da VM" e apontar para `deploy/README.md`
- [X] T029 [P] Em `deckard-sdd.md`: princípio XI e linha "Dados" iguais à constitution 3.0.0; no plan da 001, trocar as menções a Azure SQL (banco, retry "do Azure SQL" com 40613 e ~1 min, infraestrutura com firewall por IP e usuário contido, backup point-in-time) pelo desenho on-prem desta feature; renumerar as features seguintes na tabela e nos títulos: `002-licencas` → `003-licencas`, `003-acessos-desligamento` → `004-acessos-desligamento`, `004-notificacoes` → `005-notificacoes` (incluindo as referências cruzadas "features 001 e 002" etc.), e acrescentar `002-sqlserver-vm` na tabela de features
- [X] T030 Executar D6 do `specs/002-sqlserver-vm/quickstart.md`: buscar `SlowRequestNotice`, `limite gratuito`, `cota`, `quota`, `AutoPause`, `serverless`, `Free amount` e `Azure SQL` em `api/src`, `api/tests`, `web/src/src`, `compose*.yaml`, `.env.example` e `deploy/`, e `40613` só em `api/src`; nenhuma ocorrência (as de `specs/001-*` marcadas como substituídas e o `40613` de `SqlErrorsTests` são esperados)
  - Resultado (2026-10-29): nenhuma ocorrência. A busca também achou e corrigiu comentários antigos em `DatabaseUnavailableException.cs` e `Deckard.Migrator/Program.cs`, e a frase "não pausa nem tem cota" em `deploy/README.md`
- [X] T031 Executar Q11 e rodar a validação final: `dotnet test api/Deckard.slnx`, `npm run lint`, `npx tsc --noEmit -p tsconfig.app.json`, `npx vitest run`; registrar o resultado nesta tarefa
  - Resultado (2026-10-29): `dotnet test` 130/130 na imagem 2017; lint, `tsc` e Vitest (7/7) passam. Q11: busca no código do frontend, na API e em `deploy/README.md` sem menção a limite gratuito, cota ou pausa

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: sem dependência.
- **Foundational (Phase 2)**: depende da Phase 1; bloqueia todas as histórias. Falha por incompatibilidade com o 2017 → parar e perguntar.
- **US1 (Phase 3)** e **US2 (Phase 4)**: dependem só da Phase 2; independentes entre si, exceto `Layout.tsx` (T004 antes de T017).
- **US4 (Phase 5)**: depende da Phase 2. Para ir à VM (T022), US1 e US2 devem estar prontas, porque a validação contra a VM é do comportamento final.
- **US3 (Phase 6)**: depende da US4 (T022): o teste de restauração precisa do Deckard gravando na VM. T023 depende de T021 (mesmo arquivo).
- **Polish (Phase 7)**: T025–T029 podem começar depois da Phase 2; T030 e T031 por último.

### Within Each User Story

- Testes (T011, T012) antes da implementação (T013, T014) e falhando primeiro.
- Tarefas de execução/validação (T010, T018, T022, T024) no fim de cada história.

### Parallel Opportunities

- US1: T004–T009 em paralelo (arquivos diferentes).
- US2: T011 e T012 em paralelo; depois T013–T016 (arquivos diferentes, mas T015 e T016 usam `SqlErrors` da T014).
- US4: T019 e T020 em paralelo; T021 depois.
- Polish: T025–T029 em paralelo.

---

## Parallel Example: User Story 1

```text
Task: "T004 [US1] Remover SlowRequestNotice e o uso em Layout.tsx"
Task: "T005 [US1] Remover mutationKey ['sync-entra'] em SyncButton.tsx"
Task: "T006 [US1] Comentário de apiFetch em lib/api.ts"
Task: "T007 [US1] Comentário em MovementDialogs.tsx"
Task: "T008 [US1] Comentário em HealthEndpoints.cs"
Task: "T009 [US1] Comentário em SqlConnectionFactory.cs"
```

## Parallel Example: User Story 2

```text
Task: "T011 [US2] GlobalExceptionHandlerTests (503 com a mensagem nova)"
Task: "T012 [US2] SqlErrorsTests com números on-prem"
```

---

## Implementation Strategy

### MVP First (User Story 1)

1. Phase 1 e Phase 2: dev e testes em 2017, suíte verde.
2. Phase 3 (US1): o aviso sai da interface.
3. Validar D7 e parar para revisar.

### Incremental Delivery

1. Setup + Foundational → base em 2017.
2. US1 → sem aviso de retomada.
3. US2 → mensagem nova, retry curto, recuperação sozinha. Comportamento da 002 completo em dev.
4. US4 → Deckard contra a VM com login restrito.
5. US3 → backup e restauração conferidos. Só então produção.
6. Polish → documentação da 001 e do projeto.

---

## Notes

- Nenhuma migration nova; `0001_initial_schema.sql` não é editado (constitution VII).
- Nenhum pacote adicionado ou removido; `Azure.Identity` continua (Graph).
- T022 e T024 dependem do DBA da VM e de tempo real (backup diário); não são automatizáveis.
- Commit depois de cada tarefa ou grupo lógico.
