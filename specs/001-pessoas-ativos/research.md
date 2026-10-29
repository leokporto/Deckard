# Research: 001-pessoas-ativos

Decisões técnicas da feature. A stack veio pronta no input do `/speckit-plan`; este documento registra
apenas o que precisou ser resolvido, conferido no scaffold ou detalhado.

**Revisão 2026-10-29**: o banco passou de PostgreSQL para SQL Server — Azure SQL Database (oferta
gratuita) em produção, SQL Server em contêiner em dev e testes (constitution 2.0.0). R1, R3, R4, R5, R7,
R9 e R13 foram reescritas; R14 é nova. Nenhuma task havia sido executada, então não há dado nem
migration a converter.

## R1. Estado real do scaffold

**Decision**: várias correções pedidas no input já estão feitas; outras coisas do scaffold contrariam a
constitution ou o plan e serão removidas nesta feature.

| Item do input | Situação encontrada | Ação |
|---|---|---|
| Renomear `Decard.Migrator.csproj` | Já é `Deckard.Migrator.csproj` | Nenhuma |
| Testes `net8.0` → `net10.0` | Já em `net10.0` | Nenhuma |
| Criar `Directory.Build.props` | Existe em `api/` com Nullable, ImplicitUsings, TreatWarningsAsErrors, InvariantGlobalization=false | Remover propriedades duplicadas dos `.csproj` |
| API em `:5080` | `launchSettings.json` já usa `:5080` | Remover o perfil `https` (7249) |
| `strict` e `@/*` no tsconfig | Já configurados | Nenhuma |
| Tailwind e shadcn/ui | Inicializados (`components.json`, `components/ui/*`) | Nenhuma |

Itens do scaffold **fora do plan** (constitution II; SDD removeu e-mail, SignalR e CSV):

| Item | Onde | Ação |
|---|---|---|
| `CsvHelper` | `Deckard.Api.csproj` | Remover |
| `MailKit`, `Microsoft.Extensions.Caching.Memory` | `Deckard.Infrastructure.csproj` | Remover |
| `@microsoft/signalr`, proxy `/hubs` | `web/src/package.json`, `vite.config.ts` | Remover |
| `next-themes` | `web/src/package.json` | Remover se nenhum componente shadcn depender dele (o `sonner.tsx` gerado usa; trocar por tema fixo) |
| Prefixo `Spin__`, variáveis SMTP e `NOTIFICATION_RECIPIENTS` | `compose.yaml` | Trocar por `Deckard__`; remover SMTP |
| Serviço `db` em `compose.yaml` (produção) | `compose.yaml` | Mover para `compose.override.yaml` (só dev) — princípio XI |
| Template WeatherForecast, `UseHttpsRedirection` | `Program.cs` | Substituir; HTTPS termina no Cloudflare Tunnel |
| `Dockerfile` restaura `Deckard.slnx` sem copiar `tests/` nem `Directory.Build.props` | `Dockerfile` | Copiar `Directory.Build.props` e restaurar/publicar pelos `.csproj` |
| `msw` (devDependency) | `web/src/package.json` | Mantido: os testes de componente com Vitest precisam simular a API; é ferramenta de teste, não infraestrutura |

Troca de banco (revisão 2026-10-29):

| Item | Onde | Ação |
|---|---|---|
| `Npgsql` | `Deckard.Infrastructure.csproj`, `Deckard.IntegrationTests.csproj` | Trocar por `Microsoft.Data.SqlClient` 7.1.x |
| `dbup-postgresql` | `Deckard.Migrator.csproj` | Trocar por `dbup-sqlserver` 7.x |
| `Testcontainers.PostgreSql` | `Deckard.IntegrationTests.csproj` | Trocar por `Testcontainers.MsSql` 4.x (mesma versão do pacote base `Testcontainers`) |
| Serviço `db` (`postgres:17-alpine`), volume `pgdata`, `adminer` | `compose.yaml`, `compose.override.yaml` | `db` vira SQL Server em `compose.override.yaml`; `adminer` sai (ver R13) |

**Rationale**: o plan não pode carregar dependências que a constitution ou o SDD já removeram.

## R2. Script `0001_initial_schema.sql` vazio

**Decision**: o schema desta feature é escrito no próprio `0001_initial_schema.sql`.

**Rationale**: o arquivo está vazio e o `Program.cs` do Migrator é um "Hello, World" — o DbUp nunca rodou,
então o script nunca foi aplicado e a regra "script aplicado não se edita" não é violada. A partir do
primeiro `dotnet run --project api/src/Deckard.Migrator`, vale a regra.

**Alternatives considered**: manter `0001` vazio e criar `0002` — deixaria um script sem conteúdo no
histórico sem ganho algum.

## R3. Enums e tipos com Dapper sobre SQL Server

**Decision**: SQL Server não tem tipo enum. Cada enum vira coluna `nvarchar(30)` com
`CHECK (col IN (...))` listando os valores snake_case (ver [data-model.md](data-model.md)). No C#, os
enums ficam em PascalCase em `Deckard.Core`; a conversão é um `SnakeCaseEnumHandler<T> :
SqlMapper.TypeHandler<T>` registrado para cada enum: `SetValue` grava a string snake_case
(`DbType.String`), `Parse` lê de volta. O texto snake_case é o mesmo valor que a API serializa.

Outros mapeamentos:

| Conceito | SQL Server | C# |
|---|---|---|
| PK | `bigint IDENTITY(1,1)` | `long` |
| Texto curto / longo | `nvarchar(n)` / `nvarchar(max)` (nunca `text`, que é obsoleto) | `string` |
| Booleano | `bit` | `bool` |
| Object id do Entra | `uniqueidentifier` | `Guid` |
| Data efetiva | `date` | `DateOnly` |
| Momento de registro | `datetimeoffset(3)`, sempre com offset `+00:00` | `DateTimeOffset` (UTC) |

`datetimeoffset` em vez de `datetime2`: o valor volta do banco com o offset, e a API serializa
`...+00:00` sem depender de `DateTimeKind`.

A primeira task de dados continua sendo o teste de ida e volta (cada valor de cada enum, `DateOnly` e
`DateTimeOffset`) que prova o mecanismo antes de qualquer store. **Fallback documentado**: se o Dapper
ignorar o handler de algum enum na leitura, os records de linha usam `string` nessas colunas e o store
converte com o mesmo codec; o teste de ida e volta decide.

**Resultado do teste (T025, 2026-10-29)**: o fallback foi aplicado. O Dapper 2.1 envia parâmetro enum
como o inteiro subjacente mesmo com `TypeHandler` registrado, e não suporta `DateOnly` como parâmetro.
Por isso os enums trafegam como texto pelo codec `EnumText` (`EnumText.Of(valor)` nos parâmetros;
colunas de enum lidas como `string` nos records de linha e convertidas com `EnumText.Parse<T>`), e
`DateOnly` tem um `TypeHandler` próprio em `DapperSetup`. `SnakeCaseEnumHandler<T>` não existe.

**Alternatives considered**: enum como inteiro (ilegível no banco e frágil se a ordem mudar); tabela de
domínio por enum com FK (mais tabelas e joins sem ganho para listas fixas e curtas).

## R4. Datas efetivas, sobreposição e concorrência

**Decision**:
- Datas efetivas (`start_date`, `end_date`, `effective_date`) são `date`, interpretadas no calendário de
  America/Sao_Paulo. "Hoje" e a regra "não pode ser futura" usam a data de São Paulo, via `TimeProvider`.
- Momentos de registro (`created_at`, `closed_at`, ...) são `datetimeoffset(3)` em UTC, vindos de
  `TimeProvider.GetUtcNow()` (não de `SYSUTCDATETIME()`), para que os testes controlem o relógio.
- Períodos são semiabertos `[start_date, end_date)`. Transferência no mesmo dia: o vínculo antigo termina
  e o novo começa na mesma data, sem sobreposição. Correção grava `end_date = start_date` (período vazio,
  que nunca se sobrepõe).
- Um vínculo aberto por ativo: índice único **filtrado** `WHERE end_date IS NULL` (decisão fixa do input;
  é o equivalente SQL Server do índice parcial).
- Não sobreposição entre períodos é verificada na aplicação, dentro da transação. Sem `daterange`, a
  condição é escrita por comparação, tratando aberto como `'9999-12-31'` e ignorando períodos vazios:

  ```sql
  start_date < @End
  AND @Start < COALESCE(end_date, '9999-12-31')
  AND (end_date IS NULL OR end_date > start_date)
  ```

  com `@End = COALESCE(@NewEnd, '9999-12-31')`. A última linha reproduz o `daterange` vazio do
  PostgreSQL: uma correção nunca bloqueia outro período.
- Toda operação de movimentação começa com
  `SELECT ... FROM asset WITH (UPDLOCK, ROWLOCK) WHERE id = @Id` dentro da transação. O lock de
  atualização na linha do ativo serializa escritas concorrentes no mesmo ativo, sem concorrência
  otimista.
- *Substituído pela [002-sqlserver-vm](../002-sqlserver-vm/research.md) (R7): `READ_COMMITTED_SNAPSHOT` desligado em produção e nos testes.*
- Isolamento: `READ COMMITTED`. O Azure SQL Database já vem com `READ_COMMITTED_SNAPSHOT ON`; o contêiner
  de teste liga a mesma opção ao criar o banco (R13) para que os testes reproduzam a produção. A correção
  não depende disso: o `UPDLOCK` vem antes da verificação de sobreposição, e cada comando seguinte já vê
  o que a transação anterior confirmou.

**Rationale**: o input descarta exclusion constraint; o lock de linha do ativo é a forma mais simples de
tornar a verificação de sobreposição segura para 1–3 usuários.

## R5. Sincronização com o Entra ID

**Decision**:
- Leitura: `GET /users?$filter=userType eq 'Member'` com `$select=id,displayName,mail,userPrincipalName,
  jobTitle,department,accountEnabled,assignedLicenses`, paginado com `PageIterator`. O filtro "tem pelo
  menos uma licença" é aplicado em código (o filtro por `assignedLicenses/$count` exige consulta avançada
  com `ConsistencyLevel: eventual`; com dezenas de contas, filtrar em memória é mais simples).
- Regras (FR-004a/FR-005): conta com licença e sem pessoa correspondente → cria; pessoa existente →
  atualiza campos espelhados se diferirem, mesmo sem licença; pessoa com `entra_object_id` ausente do
  resultado (conta removida) → `account_enabled = false`.
- Correspondência: por `entra_object_id`; na falta, por e-mail normalizado (`lower(trim(mail ?? upn))`).
  Uma pessoa manual encontrada por e-mail passa a ter origem `entra` e recebe o `entra_object_id`
  (terceirizado que ganhou conta no tenant).
- O cálculo do que muda é uma função pura em `Deckard.Core` (`EntraSyncPlanner`), testada em unidade.
  A gravação acontece numa única transação, com retry da transação inteira (FR-011, princípio IX).
- Sincronizações simultâneas: `sp_getapplock @Resource = 'deckard:entra-sync', @LockMode = 'Exclusive',
  @LockOwner = 'Transaction', @LockTimeout = 0` no início da transação; retorno negativo (lock não
  obtido) → 409. O lock é liberado no commit ou no rollback.
- Cada execução (sucesso ou falha) grava uma linha em `sync_run`, fora da transação de dados, para que a
  falha fique registrada mesmo quando os dados não mudam.
- Idempotência (FR-006): só há `UPDATE` quando algum campo espelhado difere; a segunda execução produz
  contagens zeradas.

**Alternatives considered**: delta query do Graph (estado de token a guardar; desnecessário com ~30
contas); grupo "Colaboradores" (descartado na clarificação 5).

## R6. Microsoft Graph: autenticação e resiliência

**Decision**: `GraphServiceClient` com `ClientSecretCredential` (Azure.Identity), permissões de aplicação
`User.Read.All` e `Organization.Read.All`. O `HttpClient` é criado por `GraphClientFactory.Create` com
`RetryHandlerOption { MaxRetry = 3, Delay = 2 }` explícito (o handler respeita `Retry-After`) e
`HttpClient.Timeout` de 60 s como teto total por chamada. Nenhum pipeline adicional de retry envolve o
Graph. A fronteira é a interface `IEntraDirectoryReader`, única interface do domínio, substituída por
NSubstitute nos testes.

`Organization.Read.All` não é usada nesta feature (servirá a `/subscribedSkus` na 002), mas é concedida
desde já porque o consentimento de administrador do tenant é um passo manual único.

## R7. Resiliência do banco (Azure SQL serverless)

> **Substituído pela [002-sqlserver-vm](../002-sqlserver-vm/research.md)** (R2 e R3): retry curto, só transitórios on-prem, espera de ~1 min no startup.

**Decision**: `services.AddResiliencePipeline("sql", ...)` (Microsoft.Extensions.Resilience; o Polly.Core
entra como dependência transitiva, sem referência direta) com:
- retry: 7 novas tentativas (8 no total), `DelayBackoffType.Exponential`, `UseJitter = true`, base 1 s,
  `MaxDelay` 20 s (≈ 70 s de espera somada), `ShouldHandle` apenas para `SqlException` cujo `Number` está
  na lista de transitórios de `SqlErrors` (classe estática em `Infrastructure/Data`, com teste de
  unidade):
  `40613` (banco indisponível — **é o erro de quem acorda o banco pausado**), `40197`, `40501`, `49918`,
  `49919`, `49920`, `4221`, `10928`, `10929`, `1205` (deadlock), `233`, `64`, `10053`, `10054`, `10060`;
- timeout: 30 s por tentativa (estratégia interna ao retry) e **90 s no total** (estratégia externa,
  envolvendo o retry). O total fica abaixo dos 100 s em que o Cloudflare encerra a requisição com 524;
  sem ele, 8 tentativas de até 30 s somariam mais de 300 s.

O retry dimensionado para ~70 s é o que muda em relação ao PostgreSQL: a oferta gratuita pausa o banco
após 15 min sem sessão, e a primeira conexão depois disso falha com 40613 enquanto ele retoma
("geralmente menos de um minuto", segundo a documentação da Microsoft). A primeira requisição depois da
pausa demora, mas não falha.

Fora da lista de propósito: timeout de comando (`-2`), porque numa escrita o commit pode ter acontecido;
firewall (`40615`) e login (`18456`), que são erro de configuração e não passam com retry.

O retry embutido de comandos do SqlClient (`SqlConfigurableRetryFactory`) não é usado: ele repete o
comando isolado, o que a constitution (IX) proíbe dentro de transação. Fica um mecanismo só.

Uso: leituras chamam o pipeline em volta da query; escritas chamam o pipeline em volta de um delegate que
abre conexão, inicia transação, executa tudo e faz commit (o retry refaz a transação inteira). Retries
esgotados propagam a exceção; o handler global registra em log e responde 503.

No startup, a API executa `SELECT 1` através de um pipeline próprio de espera (exponencial com jitter,
até ~2 min, mesma lista de transitórios) antes de `app.Run()`; esgotado, a aplicação encerra com erro. O
Migrator faz a mesma espera antes do DbUp (referencia `Deckard.Infrastructure` para reusar
`DatabaseStartup` e `SqlErrors`), porque em produção ele quase sempre encontra o banco pausado.

A execução dos scripts pelo DbUp não tem retry automático: cada script roda numa transação
(`WithTransactionPerScript`), uma falha faz rollback daquele script, é logada e encerra o Migrator com
código ≠ 0 (falha propagada, princípio IX). Como o serviço tem `restart: "no"`, roda-se de novo à mão;
scripts já aplicados não são reaplicados.

**Falha ao abrir a conexão**: `Db` lança `DatabaseUnavailableException` (com a `SqlException` original
como `InnerException`) quando, esgotadas as tentativas, a falha aconteceu em `OpenAsync`, seja qual for o
número do erro. Isso cobre o banco de dev parado (10061, 0, 2, 53), firewall (40615), login (18456) e o
banco pausado por cota esgotada, cujo número de erro não foi confirmado na documentação da Microsoft.

**Conexões e pausa**: o pool do SqlClient fecha conexões ociosas depois de alguns minutos; com
`Min Pool Size` no padrão (0), o pool esvazia e o banco pode pausar. **Nunca** configurar
`Min Pool Size > 0`, e `/api/health` **não** toca o banco: o healthcheck do Docker o chama a cada 30 s e,
se consultasse o banco, ele nunca pausaria e a cota acabaria em poucos dias.

## R8. Autenticação, papéis e autor

**Decision**:
- Registro de aplicativo no Entra com app roles `Admin` e `Viewer`, atribuídos a usuários ou grupos;
  chegam na claim `roles` do access token. Escopo exposto `access_as_user`.
- API: `AddMicrosoftIdentityWebApi`. Fallback policy = usuário autenticado (toda rota). Policies
  `Admin` (`RequireRole("Admin")`) e `Reader` (`RequireRole("Admin", "Viewer")`). `/api/health` é
  `AllowAnonymous`. `/api/me` exige só autenticação, para que a tela de acesso negado mostre a conta.
- Autor das escritas: claim `preferred_username`, com fallback para `upn` e depois `oid`.
- Frontend: MSAL React com `loginRedirect`; `acquireTokenSilent` antes de cada chamada.

## R9. Erros HTTP

> **Mensagem do 503 substituída pela [002-sqlserver-vm](../002-sqlserver-vm/research.md)** (R3): "O banco de dados está indisponível no momento. Tente novamente."

**Decision**: `IExceptionHandler` global + `AddProblemDetails`.

| Exceção | Status | Observação |
|---|---|---|
| `SqlException` 2601 (índice único) ou 2627 (constraint única) | 409 | Mensagem pt-BR por nome do índice/constraint (dicionário em `Errors/ConstraintMessages.cs`); nome desconhecido → mensagem genérica |
| `SqlException` 547 (FK ou `CHECK`) | 400 | ProblemDetails (não ValidationProblem: não há campo associado) |
| `DatabaseUnavailableException` (qualquer falha ao abrir a conexão, R7), `SqlException` transitória após retries, `TimeoutRejectedException` | 503 | Detalhe pt-BR da FR-034; log em nível Error, com o número do erro |
| Falha do Graph após retries | 503 | Log em nível Error; `sync_run` registrado como falha |
| Qualquer outra | 500 | Log em nível Error, sem detalhes no corpo |

O nome do índice ou da constraint vem do texto da mensagem (`'ux_asset_tag'`, `"ck_asset_warranty"`),
porque o SqlClient não o expõe em propriedade. A extração é uma regex sobre os prefixos do projeto
(`ux_`, `ck_`, `fk_`, `pk_`), com teste de unidade usando mensagens reais do SQL Server. O idioma da
mensagem é o do login (`us_english` por padrão no Azure SQL e no contêiner), e só o nome é usado.

Regras de negócio violadas (entregar ativo perdido, editar pessoa do Entra) não usam exceção: o endpoint
retorna `TypedResults.Conflict(ProblemDetails)` declarado no `Results<...>`.

## R10. Listas, busca e ordenação

**Decision**: listas de pessoas e ativos devolvem todas as linhas (dezenas). Busca, filtro e ordenação
acontecem no cliente com TanStack Table. Não há ORDER BY dinâmico nesta feature; se surgir, usa lista
branca de colunas (regra do input).

**Rationale**: princípio I — paginação e filtro no servidor não resolvem problema presente.

## R11. Linha do tempo

**Decision**: `GET /api/assets/{id}/timeline` devolve, numa resposta, a lista de vínculos e a lista de
mudanças de estado; a tela intercala as duas por data efetiva e, no empate, por momento de registro
(decisão fixa do input: "a tela junta as duas").

## R12. "Desligada" no Deckard

**Decision**: a separação "desabilitada (espelho do Entra)" × "desligada (do Deckard)" é fixa, mas a
coluna de desligamento só é criada na feature 003, em script novo. Nesta feature existem
`account_enabled` (espelho) e `is_active` (desativação de terceirizado).

**Rationale**: princípio II — nada nesta feature lê ou grava o desligamento.

## R13. Ambientes, deploy e backup

> **Substituído pela [002-sqlserver-vm](../002-sqlserver-vm/research.md)** (R1, R4 a R6): imagem 2017 em dev e testes, fixture sem `READ_COMMITTED_SNAPSHOT`, produção no SQL Server da VM, backup no job da VM.

**Decision**:
- **Arquivos** (revisão 2026-10-29, durante a T012): `compose.yaml` é o de dev e `compose.prod.yaml` o de
  produção. O plano anterior (produção em `compose.yaml` + dev em `compose.override.yaml` com profiles
  `never`) não funciona: o Docker resolve as variáveis `${VAR:?required}` de todos os serviços antes de
  aplicar profiles, e `docker compose up -d db` falhava sem `.env` de produção.
- **Dev** (`compose.yaml`): `db` com
  `mcr.microsoft.com/mssql/server:2025-latest`, `MSSQL_PID=Developer`, `ACCEPT_EULA=Y`, porta
  `14330:1433` (evita colisão com um SQL Server local), volume `mssqldata`, healthcheck com
  `/opt/mssql-tools18/bin/sqlcmd -C ... -Q "SELECT 1"`. Só o `db`. A senha `sa` do override é de um contêiner local descartável; não é segredo de ambiente real.
- **Adminer sai**: o suporte dele a SQL Server é precário. Para consultar o banco usa-se ferramenta no
  host (extensão MSSQL do VS Code ou SSMS), que também serve para o Azure SQL. Menos um contêiner.
- **Criação do banco**: em dev e teste o `MigrationRunner` recebe `ensureDatabase: true` e chama
  `EnsureDatabase.For.SqlDatabase` antes dos scripts. O Migrator liga isso quando
  `DOTNET_ENVIRONMENT=Development` (perfil de `launchSettings.json`). Em produção o banco já existe
  (é criado com a oferta gratuita) e o usuário contido não tem acesso ao `master`, então
  `ensureDatabase` é `false`.
- **Testes**: `MsSqlContainer` (mesma imagem do dev) iniciado uma vez por assembly. A fixture cria o
  banco `deckard`, liga `READ_COMMITTED_SNAPSHOT` (como no Azure, R4) e aplica as migrations. Entre
  testes, `DELETE` em ordem de dependência (`asset_assignment`, `asset_status_change`, `asset`, `person`,
  `sync_run`): o SQL Server não aceita `TRUNCATE` em tabela referenciada por FK. A identity não é
  reiniciada; os testes não dependem de valores de id.
- **Produção** (`compose.prod.yaml`): `migrator` (`restart: "no"`), `app` (depende de
  `migrator: service_completed_successfully`), `cloudflared`. Sem `db` e sem `extra_hosts`: o banco é
  remoto. Nenhuma porta publicada. Variáveis obrigatórias com `${VAR:?required}`; `.env` com
  permissão 600. Produção sobe com `docker compose -f compose.prod.yaml up -d`. Antes
  do servidor definitivo existir, o mesmo `compose.prod.yaml` roda na máquina de desenvolvimento contra o
  Azure SQL; muda só o IP liberado no firewall (R14).
- **Backup**: automático do Azure SQL. Na oferta gratuita com "pausar até o próximo mês", a restauração
  point-in-time cobre 7 dias, com armazenamento localmente redundante e sem retenção de longo prazo.
  `deploy/backup.sh` e o cron saem do plan. O teste de restauração antes da produção continua obrigatório
  e está em `deploy/README.md` (R14).

**Alternatives considered**: SQL Server já existente numa VM da empresa (sem pausa nem cota, rede
interna; descartado pelo responsável do projeto em favor do Azure SQL, também para aprendizado);
Respawn para limpar o banco entre testes (dependência nova para cinco `DELETE`).

## R14. Azure SQL Database gratuito: autenticação, rede e cota

> **Histórico. Substituído pela [002-sqlserver-vm](../002-sqlserver-vm/research.md)** (R4 e R5): o banco de produção é o SQL Server 2017 da VM da empresa.

**Decision**:
- **Oferta**: General Purpose serverless com `--use-free-limit` (até 10 bancos gratuitos por assinatura;
  por banco e por mês: 100.000 vCore-segundos, 32 GB de dados e 32 GB de backup). Sem SLA.
- **Ao esgotar a cota**: `AutoPause` ("pausar até o próximo mês"), que é o padrão da oferta e mantém
  custo zero. Consequência aceita: se a cota acabar, a API responde 503 até a virada do mês. A alternativa
  `BillOverUsage` mantém o banco no ar com cobrança, mas **não tem volta** para `AutoPause`; fica como
  decisão consciente se a cota se mostrar curta.
- **Consumo esperado**: o banco pausa após 15 min sem sessão (fixo na oferta gratuita) e cobra o mínimo
  de computação enquanto está ligado. Cada uso do Deckard custa no mínimo cerca de 20–30 min de banco
  ligado (uso + esvaziamento do pool + 15 min até pausar); a cota comporta algumas dezenas desses usos
  por mês. Os riscos são conexões que não fecham (SSMS aberto, health check no banco, `Min Pool Size`) e,
  a partir da feature 004, rotinas agendadas, que acordam o banco a cada execução. Um alerta do Azure
  Monitor (gratuito) na métrica *Free amount remaining* < 10.000 avisa antes de a cota acabar.
- **Autenticação do Deckard no banco**: usuário **contido** `deckard` com senha
  (`CREATE USER deckard WITH PASSWORD = ...` dentro do banco), membro de `db_owner` só desse banco, para
  o Migrator poder aplicar DDL. É o mesmo desenho do plan anterior: um usuário dono do banco, sem papel de
  servidor. O login de administrador do servidor serve só para essa preparação e não fica em nenhuma
  configuração do Deckard. A senha vai em `Deckard__Database__ConnectionString` (variável de ambiente;
  user-secrets em dev).
  - O SSO por OIDC dos usuários não muda e não chega ao banco: só a API e o Migrator se conectam. A
    pessoa logada aparece no banco apenas como o UPN gravado em `created_by` / `closed_by`.
  - Alternativas: service principal do Entra (`Authentication=Active Directory Service Principal`) —
    também exige segredo e um admin Entra no servidor, sem ganho aqui; identidade gerenciada —
    indisponível, porque o Deckard não roda no Azure.
- **Rede**: o Cloudflare Tunnel só transporta o HTTP de fora até o contêiner `app`. A conexão com o banco
  sai do contêiner direto para `<servidor>.database.windows.net:1433` (TLS obrigatório,
  `Encrypt=True;TrustServerCertificate=False`). O firewall do servidor lógico libera só o IP público de
  saída de quem roda o Deckard: hoje a máquina de desenvolvimento, depois o servidor. "Permitir serviços
  do Azure" fica desligado. Se o IP mudar, a conexão falha com 40615 (503 + log com o IP recusado) até a
  regra ser atualizada; o procedimento está em `deploy/README.md`. A saída TCP 1433 precisa estar
  liberada no firewall da empresa.
- **Connection string de produção**:
  `Server=tcp:<servidor>.database.windows.net,1433;Initial Catalog=deckard;User ID=deckard;Password=<senha>;Encrypt=True;TrustServerCertificate=False;Connect Timeout=30`.
