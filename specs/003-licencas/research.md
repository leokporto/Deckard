# Research: 003-licencas

Decisões técnicas da feature. A base técnica da 001 (e os ajustes de banco da 002) vale sem
alteração: .NET 10 Minimal APIs, Dapper com SQL em `const string`, DbUp, SQL Server 2017, Graph SDK,
React + TanStack Query. Nada aqui adiciona pacote, projeto ou infraestrutura.

## R1. Migration aditiva `0002_licenses.sql`

- **Decision**: um script novo, `api/src/Deckard.Migrator/Scripts/0002_licenses.sql`, só com
  estruturas novas: tabelas `license` e `license_grant`, a view `v_license_usage`, índices, e
  `ALTER TABLE sync_run ADD` de cinco colunas `int NOT NULL DEFAULT 0` para as contagens de
  licenças. Nada é renomeado, removido ou alterado em tabela existente além dessas colunas novas com
  default. `0001_initial_schema.sql` não é tocado (constitution VII).
- **Rationale**: o input exige scripts aditivos para que a 006 publique em produção sem risco. Colunas
  novas com default não quebram linhas existentes nem o código da 001.
- **Alternatives considered**: tabela separada para as contagens de licenças da sincronização
  (rejeitada: duas tabelas para uma execução, sem ganho); guardar as contagens em JSON (rejeitada:
  sem CHECK e sem tipo).

## R2. Licença e pacote numa só tabela

- **Decision**: `license` guarda produto e licença comprada. `kind` é `license` ou `package`; a
  filha aponta para o pacote por `parent_id`. Garantias:
  - `CHECK`: pacote não tem `parent_id`, métrica, quantidade nem unidades; licença comum tem métrica.
  - "Pai é pacote" e "filha não é pacote" (um nível) são validados na aplicação, porque um `CHECK`
    não enxerga outra linha. `kind` é imutável depois do cadastro (como o tipo do ativo na 001), o que
    impede um pacote com filhas virar licença ou o contrário.
  - `CHECK`: `billing = 'included_in_package'` exige `parent_id`.
- **Rationale**: decisão fixa do input. Um nível dispensa consulta recursiva.
- **Alternatives considered**: tabelas `product` + `entitlement` + `package` (rejeitada pela spec
  anterior: complexidade sem pergunta que a justifique).

## R3. Validade efetiva, consumo e disponibilidade numa view

- **Decision**: `v_license_usage` expõe, por licença: `consumed`, `available`,
  `effective_end_date`, `end_date_inherited`, `over_allocated`, `unassigned_paid_seats`. Nada disso
  é armazenado.
  - `consumed`: concessões abertas (`per_person`, `per_device`, `shared`) ou soma de `units`
    (`per_core`). Em `shared` é só o número de usuários: não entra em `available`.
  - `available`: `quantity - consumed`; `NULL` em `shared` e em pacote.
  - `effective_end_date`: `COALESCE(l.end_date, p.end_date)`.
  - `unassigned_paid_seats`: `available` quando `billing = 'per_seat'` e `available > 0`; senão 0.
  - Concessões encerradas como correção nunca contam (já estão encerradas).
  - Só T-SQL disponível no SQL Server 2017: `COALESCE`, `CASE`, `LEFT JOIN` com agregação. Sem
    `GREATEST`/`LEAST`.
- **Rationale**: decisão fixa do input; garante SC-003 (consumo sempre igual à contagem das
  concessões abertas).
- **Alternatives considered**: contador mantido por trigger ou pela aplicação (rejeitada: pode
  divergir e viola a decisão fixa).

## R4. Concessão: alvo único, uma aberta por alvo, períodos sem sobreposição

- **Decision**:
  - `CHECK ck_license_grant_one_target`: `(CASE WHEN person_id IS NOT NULL THEN 1 ELSE 0 END) +
    (CASE WHEN asset_id IS NOT NULL THEN 1 ELSE 0 END) = 1`.
  - Índices únicos filtrados: `ux_license_grant_open_person (license_id, person_id) WHERE end_date IS
    NULL AND person_id IS NOT NULL` e o equivalente para `asset_id`.
  - Sobreposição de períodos da mesma licença e alvo: verificada na aplicação com a mesma consulta
    semiaberta da 001 (R4 da 001): aberto = `9999-12-31`; períodos vazios (correção, `end = start`)
    nunca se sobrepõem.
  - Correção segue a 001: `end_date = start_date`, observação obrigatória (`CHECK`).
  - Data de início: padrão hoje (calendário de São Paulo, `BusinessCalendar`); passado aceito, futuro
    recusado. Encerramento: não antes do início, não no futuro. Reusa `PeriodRules`.
- **Rationale**: decisões fixas do input; mesmas garantias da 001 para o histórico (constitution III).

## R5. Regras de domínio puras em `Deckard.Core/Licenses`

- **Decision**: `LicenseRules` (estático, sem I/O), testado em unidade, decide:
  - alvo × métrica (FR-004): `per_person` → pessoa; `per_device`/`per_core` → ativo; `shared` → os
    dois;
  - `units` obrigatório e > 0 só em `per_core`; proibido nas outras métricas;
  - concessão recusada para pacote, licença desativada, ativo `retired`/`lost` e pessoa manual
    desativada; aceita para pessoa desabilitada no Entra e licença vencida (FR-019);
  - OEM preso ao ativo (FR-026): recusada a concessão a um ativo diferente do que tem concessão OEM
    anterior não-correção;
  - edição (FR-005a, FR-030): métrica e origem só mudam sem concessão aberta; licença Entra só muda os
    campos editáveis (padrão de `PersonEditRules.CheckUpdate`); OEM exige `per_device` ou `per_core`;
  - desativação: recusada para licença Entra e para pacote com filhas ativas (FR-011).
  As mensagens de recusa são constantes pt-BR na própria classe, como em `AssetRules`.
- **Rationale**: mesmo padrão de `AssetRules`/`PeriodRules`; as regras ficam testáveis sem banco.

## R6. Concorrência e ordem de bloqueio

- **Decision**: toda escrita de licença ou concessão é uma transação que começa com `UPDLOCK,
  ROWLOCK` na linha da licença. Quando o alvo é ativo, a ordem é sempre **ativo → licença**: a
  concessão a ativo bloqueia primeiro a linha do ativo, depois a da licença; a mudança de estado do
  ativo (que já bloqueia o ativo na 001) bloqueia depois as licenças OEM afetadas. A sincronização
  continua sob o `sp_getapplock` da 001.
- **Rationale**: mesma estratégia da 001 (R4), com ordem fixa para não haver deadlock entre
  "conceder licença ao ativo" e "desativar o ativo". Deadlock residual (1205) já é transitório no
  `SqlErrors` e repete a transação inteira (constitution IX).

## R7. Desativar ou perder o ativo encerra as concessões dele

- **Decision**: `AssetMovements.ApplyAsync` (001), quando o novo estado é `retired` ou `lost`,
  chama na mesma transação `LicenseGrants.CloseForAssetAsync`:
  - encerra todas as concessões abertas do ativo com `asset_retired` ou `asset_lost`;
  - `end_date` = data efetiva da mudança de estado ou, se a concessão começou depois dela, a própria
    data de início (período vazio), para nunca violar `end_date >= start_date`;
  - desativa (`is_active = 0`) as licenças de origem `oem` que tinham concessão aberta ao ativo.
  Vale para os dois caminhos da 001 que levam a esses estados: mudança de estado e devolução com
  estado-alvo desativado/perdido. "Em reparo" não mexe nas licenças.
- **Rationale**: FR-024 e FR-026; "ou tudo, ou nada" vem da transação já existente.
- **Alternatives considered**: recusar a mudança de estado com data efetiva anterior ao início de uma
  concessão (rejeitada: bloquearia o registro do estado por causa de um detalhe de licença,
  constitution VI).

## R8. Sincronização Microsoft 365

- **Decision**:
  - `IEntraDirectoryReader` ganha `ListSubscribedSkusAsync` (`GET /subscribedSkus`, campos
    `skuId`, `skuPartNumber`, `prepaidUnits`). `EntraUser` ganha `AssignedSkuIds`
    (`IReadOnlyList<Guid>`); o `$select` atual já traz `assignedLicenses`.
  - Permissão: `Organization.Read.All` (aplicação), que o registro da 001 já tem com consentimento
    (quickstart da 001). Nenhuma mudança no app registration.
  - As duas leituras do Graph acontecem fora da transação, como hoje. Dentro da mesma transação e do
    mesmo `sp_getapplock`, depois de aplicar o plano de pessoas, o serviço carrega as licenças
    `source = 'entra'`, as concessões `source = 'entra'` abertas e o mapa `entra_object_id → person.id`
    (já com as pessoas criadas), e chama `M365SyncPlanner.Plan` (puro, em `Deckard.Core/Sync`).
  - Planejamento por `skuPartNumber` (decisão fixa): cria a licença se não existe (`kind = license`,
    `metric = per_person`, `origin = subscription`, `billing = per_seat`, `vendor = 'Microsoft'`,
    nome amigável); atualiza só `name`, `quantity` (`prepaidUnits.enabled`) e `is_active`, e só quando
    diferem; SKU ausente do tenant → `is_active = 0` e encerra as concessões dela; SKU que reaparece →
    `is_active = 1`.
  - Concessões: `assignedLicenses` traz `skuId`; o mapa `skuId → skuPartNumber` vem de
    `subscribedSkus`. Para cada pessoa do Deckard com conta Entra: abre concessão (`source = entra`,
    início = hoje) nos planos que tem e não tinha; encerra com `sync` (fim = hoje, ou o início se
    abriu hoje) as que deixou de ter. Atribuições de contas que não são pessoa no Deckard e `skuId`
    fora de `subscribedSkus` são ignoradas.
  - Campos manuais (pacote, cobrança, datas, custo, periodicidade, contrato, link, titular,
    restrição, observações) nunca entram no `UPDATE` da sincronização.
  - Nome amigável: dicionário `SkuNames` em `Deckard.Core/Sync` (`O365_BUSINESS_PREMIUM` →
    "Microsoft 365 Business Standard", `SPB` → "Microsoft 365 Business Premium", etc.); sem entrada,
    usa o próprio `skuPartNumber`.
  - Idempotência (FR-031): o planner só gera operação quando algo difere; duas execuções seguidas sem
    mudança no Entra geram plano vazio. Testado em unidade e em integração.
  - Falha em qualquer ponto: a transação inteira desfaz pessoas e licenças juntas; `sync_run` registra
    a falha fora da transação, como hoje (FR-032).
  - `sync_run` ganha `licenses_created`, `licenses_updated`, `licenses_deactivated`,
    `grants_opened`, `grants_closed`.
- **Rationale**: decisão fixa do input ("mesmo serviço de sincronização"); mantém o padrão
  leitura-fora / diff-puro / aplicação-em-transação da 001.
- **Alternatives considered**: sincronização separada de licenças (rejeitada pelo input); chave por
  `skuId` (rejeitada pela decisão fixa; `sku_id` é guardado como dado auxiliar para o mapa).

## R9. Campos e concessões do Entra somente leitura

- **Decision**: `LicenseEditRules.CheckUpdate(source, current, requested)` recusa (409) mudança em
  nome, fornecedor, quantidade, métrica, origem e tipo de licença `entra`. Concessão `source = entra`
  não pode ser encerrada nem corrigida pela API (409), e licença `entra` não recebe concessão manual
  nem é desativada/reativada pela API.
- **Rationale**: constitution IV e FR-030, "inclusive fora da interface"; mesmo padrão de pessoas.

## R10. Cobertura pelo hospedeiro

- **Decision**: a consulta de licenças de um ativo `virtual_server` com `host_asset_id` traz, à parte,
  as concessões abertas de licenças `per_core` ao hospedeiro. Não é concessão e não entra na view de
  consumo.
- **Rationale**: Clarifications (P2 de 2026-10-30); a 001 já guarda o hospedeiro.

## R11. API e listas

- **Decision**: lista de licenças devolve todas as linhas (dezenas) com `parentId`; a SPA monta a
  árvore de um nível e faz busca/filtro no cliente, como as listas da 001 (R10 da 001). Detalhe de
  pacote reaproveita o detalhe da licença, com as filhas e as concessões abertas de cada uma.
- **Rationale**: escala (constitution I); mesmo padrão das telas existentes.

## R12. Frontend

- **Decision**: `web/src/src/features/licenses/` com `LicenseListPage` (árvore com linhas
  expansíveis via `getSubRows`/`getExpandedRowModel` do TanStack Table, que o projeto já usa),
  `LicenseDetailPage` (licença ou pacote), `LicenseForm`, `GrantDialogs` (conceder, encerrar,
  corrigir) e `api.ts` (queries). Seções novas: `PersonLicensesSection` em `PersonDetailPage` e
  `AssetLicensesSection` em `AssetDetailPage`. Rotas `/licencas` e `/licencas/:id`; item "Licenças"
  no menu. O resumo do `SyncButton` passa a mostrar as contagens de licenças. Após mudança de estado
  de ativo, a SPA invalida também as queries de licenças.
- **Rationale**: mesma organização por feature da 001; nenhuma dependência nova.

## R13. Ambiente e escopo de entrega

- **Decision**: só desenvolvimento. SQL Server em Docker (`compose.yaml`, `docker compose up -d db`)
  e Testcontainers; API e SPA no host. Mesmo tenant e app registration, somente leitura, contas de
  teste Admin, Viewer e sem papel. `0002_licenses.sql` aplicado só no banco de dev pelo Migrator.
  Fora: Dockerfile, `compose.prod.yaml`, `deploy/README.md`, banco de produção e dados reais (006).
  Aceite: `dotnet test`, `npx vitest run`, `npm run lint`, `tsc` verdes e o roteiro manual do
  [quickstart.md](quickstart.md).
- **Rationale**: input do plan e Assumptions da spec.
- **Nota**: os planos M365 do tenant de dev são os reais da empresa (mesmo tenant). Ler é permitido
  (somente leitura); a conferência desses números contra a realidade é da 006, não desta feature.
