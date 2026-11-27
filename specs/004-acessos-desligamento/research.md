# Research: 004-acessos-desligamento

Decisões técnicas da feature. A base técnica da 001 (com os ajustes de banco da 002 e as licenças da
003) vale sem alteração: .NET 10 Minimal APIs, Dapper com SQL em `const string`, DbUp, SQL Server
2017, React + TanStack Query. Nada aqui adiciona pacote, projeto ou infraestrutura.

## R1. Migration aditiva `0003_access_offboarding.sql`

- **Decision**: um script novo, `api/src/Deckard.Migrator/Scripts/0003_access_offboarding.sql`, com:
  - tabelas novas `access_system`, `access_grant`, `offboarding` e `offboarding_task`, com índices;
  - ampliação de dois `CHECK` existentes para aceitar `'offboarding'`:
    `ck_asset_assignment_end_reason` (0001) e `ck_license_grant_end_reason` (0002). No SQL Server,
    ampliar um `CHECK` é `ALTER TABLE ... DROP CONSTRAINT` seguido de `ADD CONSTRAINT` com o
    **mesmo nome** e a lista anterior acrescida do valor novo.
  Nenhuma tabela, coluna ou índice existente é renomeado, removido ou alterado. `0001` e `0002` não
  são tocados (constitution VII).
- **Rationale**: o input exige scripts aditivos para que a 006 publique sem risco. A ampliação do
  `CHECK` foi aprovada pelo responsável em 2026-11-05 como única exceção à lista "tabelas, colunas,
  índices e views": nenhuma linha existente pode violar uma lista que só ganhou um valor, e o nome da
  constraint (usado em `ConstraintMessages`) não muda. As duas instruções rodam na transação do DbUp.
- **Alternatives considered**: usar motivos existentes (`return`, `removal`) e ligar o encerramento
  ao desligamento por outra tabela (rejeitada pelo responsável: o motivo no histórico ficaria
  indireto); `CHECK` novo com outro nome (rejeitada: dois `CHECK` na mesma coluna, e o antigo
  continuaria recusando `offboarding`).

## R2. "Desligada" derivada do desligamento, sem coluna em `person`

- **Decision**: a pessoa está desligada quando existe um `offboarding` dela com `status =
  'completed'` e `reinstated_at IS NULL`. A data efetiva é a `effective_date` desse desligamento. A
  reativação (FR-027) preenche `reinstated_by`/`reinstated_at` nesse registro. Um índice único
  filtrado garante no máximo um desligamento concluído e não reativado por pessoa.
- **Rationale**: a reativação precisa de autor e momento, e o desligamento concluído já é o registro
  natural disso. Evita uma coluna em `person` que teria de ser mantida em sincronia com o
  desligamento, e mantém a migration só com tabelas novas. As consultas de pessoa ganham um
  `OUTER APPLY` (dezenas de linhas, constitution I).
- **Alternatives considered**: coluna `offboarded_on` em `person` (rejeitada: duplica o estado e
  exige outra coluna para o autor da reativação); tabela própria de reativações (rejeitada: um
  registro a mais para o mesmo fato).

## R3. Desligamento e tarefas em tabelas próprias

- **Decision** (fixa do input):
  - `offboarding`: pessoa, `status` (`open`, `completed`, `cancelled`), data efetiva, autor e momento
    de abertura, da última geração do checklist, do fechamento (conclusão ou cancelamento) e da
    reativação. **Um desligamento aberto por pessoa** via
    `UNIQUE INDEX ... (person_id) WHERE status = 'open'`.
  - `offboarding_task`: `kind` (`collect_asset`, `remove_license`, `reduce_seat`, `revoke_access`,
    `transfer_holder`) e **exatamente uma** referência entre `asset_assignment_id`,
    `license_grant_id`, `access_grant_id` e `license_id` (`CHECK` de contagem = 1, e `CHECK` que
    amarra cada `kind` à sua coluna: `reduce_seat` e `remove_license` → `license_grant_id`,
    `transfer_holder` → `license_id`). `due_date` só em `reduce_seat`, copiada de
    `license.next_billing_date` na geração.
  - Estado da tarefa: `pending`, `done`, `not_applicable`. **"Não se aplica" sem justificativa é
    barrado por `CHECK`** (`status <> 'not_applicable' OR LEN(LTRIM(justification)) > 0`) e pelo
    validador da API. `CHECK` de coerência: pendente sem `resolved_by`/`resolved_at`; resolvida com
    ambos.
  - Índices únicos filtrados `(offboarding_id, kind, <coluna>) WHERE <coluna> IS NOT NULL` impedem
    tarefa duplicada para o mesmo item, inclusive sob "Atualizar checklist" concorrente.
- **Rationale**: decisão fixa do input; FKs reais para cada tipo de item em vez de um par
  `(tipo, id)` sem integridade.
- **Alternatives considered**: `item_type` + `item_id` genérico (rejeitada: sem FK); guardar o
  checklist em JSON (rejeitada: sem `CHECK`, sem índice único).

## R4. Geração e atualização do checklist: regra pura em `Deckard.Core/Offboarding`

- **Decision**: `OffboardingChecklist.MissingTasks(openItems, existingTasks)` recebe os itens abertos
  da pessoa e as tarefas existentes e devolve as tarefas que faltam. Itens esperados:
  - cada `asset_assignment` aberto da pessoa → `collect_asset`;
  - cada `license_grant` aberto **à pessoa** (manual ou `entra`) → `remove_license`; se a licença
    tem `billing = 'per_seat'`, também `reduce_seat`;
  - cada `access_grant` aberto → `revoke_access`;
  - cada `license` **ativa** com `holder_person_id` = pessoa → `transfer_holder`.
  Concessões de licença a ativos não entram (seguem o ativo). Abrir o desligamento grava o
  resultado sobre um checklist vazio; "Atualizar checklist" grava o mesmo cálculo sobre as tarefas
  existentes: **só insere, nunca altera** (input). A conclusão usa a mesma função: qualquer tarefa
  faltante é "item sem tarefa".
- **Rationale**: uma única definição de "o que precisa de tarefa" serve à geração, à atualização e
  à verificação da conclusão; é testável sem banco.
- **Nota**: tarefa de item já encerrado continua exigindo marcação (FR-023, FR-029); a função não
  remove nem ignora tarefas.

## R5. Conclusão numa única transação

- **Decision** (fixa do input): `Offboardings.CompleteAsync` roda em `Db.InTransactionAsync`, com o
  retry da transação inteira do pipeline `sql` (constitution IX). Passos, na ordem:
  1. bloqueia o `offboarding` (`UPDLOCK, ROWLOCK`) e exige `status = 'open'`;
  2. lê os itens abertos da pessoa e bloqueia, em ordem de id, as linhas de `asset` e de `license`
     envolvidas (ordem **ativo → licença**, a mesma da 003 R6);
  3. bloqueia a linha da `person` (`UPDLOCK`), lê de novo os itens abertos e as tarefas e calcula
     tarefas pendentes e itens sem tarefa (R4). Havendo qualquer um, devolve **409 com a lista** e
     a transação é desfeita (`commitWhen`);
  4. valida a data efetiva (não futura; não anterior ao início de nenhum item a encerrar) → 409;
  5. encerra com `offboarding` os vínculos de ativo abertos; ativo `in_use` vai para `in_stock` com
     registro em `asset_status_change`; ativo `in_repair` fica `in_repair`, sem detentor;
  6. encerra com `offboarding` todas as concessões de licença abertas da pessoa, inclusive `entra`
     (exceção à 003 FR-030, FR-021);
  7. reduz em 1 a `quantity` da licença `manual` de cada tarefa `reduce_seat` `done` do desligamento
     (via `license_grant_id` → `license_id`), **esteja a concessão encerrada no passo 6 ou antes**
     (FR-022a, achado U1); nunca abaixo de 0; duas tarefas `done` da mesma licença reduzem 2;
  8. encerra com `offboarding` os acessos abertos da pessoa;
  9. marca o desligamento `completed` com data efetiva, autor e momento.
  Itens já encerrados antes não são tocados (`WHERE end_date IS NULL`).
- **Rationale**: "tudo ou nada" vem da transação; a verificação depois do bloqueio da pessoa fecha a
  janela entre "conferir" e "gravar" (R6).
- **Alternatives considered**: verificar fora da transação e gravar depois (rejeitada: item
  concedido no intervalo passaria sem tarefa).

## R6. Concorrência

- **Decision**:
  - Abrir desligamento: lê a pessoa com `UPDLOCK` e recusa com 409 se ela está desligada (R7,
    FR-009); a reativação também bloqueia a pessoa, então abrir e reativar se serializam. O índice
    único filtrado garante um aberto; violação (2601/2627) é tratada como "já existe" e devolve o
    aberto.
  - Marcar, reabrir, atualizar, cancelar e concluir começam bloqueando a linha do `offboarding`; só
    `status = 'open'` aceita alteração (FR-026).
  - Os caminhos que **criam itens para uma pessoa** passam a ler a pessoa com `UPDLOCK` para conferir
    se ela está desligada (FR-030): entrega e transferência de ativo (`AssetMovements`), concessão de
    licença a pessoa (`LicenseGrants`) e concessão de acesso (`AccessGrants`). A pessoa é sempre a
    última linha bloqueada (ativo → licença → pessoa; sistema → pessoa no acesso). Hoje
    `LicenseGrants.GrantAsync` lê a pessoa **antes** de bloquear a `license`: ao ganhar o `UPDLOCK`,
    essa leitura passa para depois do bloqueio da licença (achado I1). Assim a conclusão e esses
    caminhos se serializam pela pessoa; deadlock residual (1205) já é transitório em `SqlErrors` e
    repete a transação inteira.
  - `AssetMovements.AddPastAssignmentAsync` (vínculo retroativo da 001) **não** recusa pessoa
    desligada: registra histórico, não concede item (Edge Cases da spec).
  - A sincronização (applock `deckard:entra-sync`) **não** é bloqueada pela conclusão. Uma concessão
    `entra` aberta pela sincronização logo depois da conclusão é o comportamento esperado para
    pessoa desligada (FR-030: a sincronização continua refletindo o Entra); uma encerrada pela
    sincronização antes do passo 6 simplesmente não é encerrada de novo.
- **Rationale**: mesma estratégia da 001 R4 e da 003 R6, sem lock novo de aplicação.

## R7. Pessoa desligada não recebe itens

- **Decision**: `AssetRules.Assign`/`Transfer`, `LicenseRules.CheckGrant` (alvo pessoa) e
  `AccessRules.CheckGrant` recebem `personIsOffboarded` e recusam com mensagem pt-BR. A
  sincronização M365 não passa por essas regras (003 FR-029 continua valendo). Pessoa com
  desligamento **aberto** continua recebendo itens (a pessoa ainda não saiu); o item fica sem tarefa
  até "Atualizar checklist".
- **Decision** (clarificação de 2026-11-06): `OffboardingRules.CheckOpen` também recebe
  `personIsOffboarded` e recusa abrir desligamento para pessoa desligada, com mensagem pt-BR
  "Pessoa já desligada; reative-a antes de abrir um novo desligamento". Vale inclusive para
  concessão `entra` reaberta pela sincronização depois do "Desligar": ela fica aberta até a
  reativação ou até a feature 005 avisar. Sem essa recusa, o índice
  `ux_offboarding_offboarded` só barraria o segundo "Desligar", com erro de constraint em vez de
  mensagem.
- **Rationale**: FR-030 e Edge Cases da spec. Não é "situação irregular" do princípio VI: é o estado
  decidido pelo próprio Admin no Deckard, como a pessoa manual desativada da 001.

## R8. Acessos a sistemas

- **Decision**: `access_system` (nome único via coluna computada `name_key` normalizada, como a
  etiqueta do ativo na 001) e `access_grant` (pessoa, sistema, conta, período, motivo, autor). Uma
  concessão aberta por pessoa e sistema via `UNIQUE INDEX (system_id, person_id) WHERE end_date IS
  NULL`; sobreposição de períodos conferida na aplicação (como `LicenseGrants.OverlapSql`). Motivos:
  `revocation`, `offboarding`, `correction`; "correção" exige nota (`CHECK`) e usa rota própria,
  como na 003. Desativar o sistema com acesso aberto é **recusado** com 409 e a lista dos acessos
  abertos (FR-002); a conferência é feita com `UPDLOCK` no sistema, que também é o primeiro
  bloqueio da concessão de acesso, então desativar e conceder se serializam.
- **Rationale da recusa**: a constitution V só admite encerramento em massa no desligamento
  (achado C1 do `/speckit-analyze`, decisão do responsável em 2026-11-06).
- **Rationale**: mesmo modelo de vínculo append-only das features anteriores (constitution III).
- **Alternatives considered**: tratar sistemas como licenças `shared` (rejeitada pela spec: não são
  licença controlada e não têm quantidade, cobrança nem métrica).

## R9. API

- **Decision**: rotas em dois arquivos novos, `AccessEndpoints.cs` (`/api/access-systems`,
  `/api/access-grants`) e `OffboardingEndpoints.cs` (`/api/offboardings`, `/api/offboarding-tasks`),
  mais rotas de leitura e ação sob `/api/persons/{id}` em `PersonEndpoints.cs`. A recusa da
  conclusão é `Conflict<ProblemDetails>` com a extensão `missing` (`pendingTasks`,
  `itemsWithoutTask`), para a SPA mostrar o que falta. Contrato em
  [contracts/http-api.md](contracts/http-api.md).
- **Rationale**: constitution VIII; `ProblemDetails` admite extensões sem sair do tipo.

## R10. Frontend

- **Decision**:
  - `web/src/src/features/systems/` (o nome `access` já é usado pela tela de "sem acesso"):
    `SystemListPage` (catálogo com contagem de acessos abertos), `SystemDetailPage` (dados do
    sistema e quem tem acesso, com a conta), `SystemForm`, `AccessDialogs` (conceder, revogar,
    corrigir) e `api.ts`. Rotas `/sistemas` e `/sistemas/:id`; item "Sistemas" no menu.
  - `web/src/src/features/offboarding/`: `OffboardingPage` (checklist, andamento, "Atualizar
    checklist", "Desligar", "Cancelar desligamento", histórico), `ResolveTaskDialog`,
    `CompleteDialog` (data efetiva; mostra a lista de pendências do 409) e `api.ts`. Rota
    `/pessoas/:id/desligamento`.
  - `features/people/`: `PersonAccessSection`, botão "Iniciar desligamento" (Admin, com
    confirmação; abre o desligamento e navega), link "Ver tarefas" só com desligamento aberto (Admin
    e Viewer; só navega), ambos ocultos para pessoa desligada, que mostra "Reativar no Deckard" no lugar, selo "Desligada em dd/mm/aaaa", ação "Reativar no Deckard" e filtro de situação na lista.
  - Depois de concluir, a SPA invalida pessoas, ativos, licenças e sistemas.
- **Rationale**: mesma organização por feature da 001 e da 003; nenhuma dependência nova.

## R11. Ambiente e escopo de entrega

- **Decision**: só desenvolvimento. SQL Server em Docker (`compose.yaml`) e Testcontainers; API e
  SPA no host. Mesmo tenant e app registration, somente leitura, contas de teste Admin, Viewer e sem
  papel. `0003_access_offboarding.sql` aplicado só no banco de dev pelo Migrator. Fora: Dockerfile,
  `compose.prod.yaml`, `deploy/`, banco de produção e dados reais (006). Aceite: `dotnet test`,
  `npx vitest run`, `npm run lint`, `tsc` verdes e o roteiro manual do [quickstart.md](quickstart.md).
- **Rationale**: input do plan e Assumptions da spec.
