# Research: 001-pessoas-ativos

Decisões técnicas da feature. A stack veio pronta no input do `/speckit-plan`; este documento registra
apenas o que precisou ser resolvido, conferido no scaffold ou detalhado.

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

**Rationale**: o plan não pode carregar dependências que a constitution ou o SDD já removeram.

## R2. Script `0001_initial_schema.sql` vazio

**Decision**: o schema desta feature é escrito no próprio `0001_initial_schema.sql`.

**Rationale**: o arquivo está vazio e o `Program.cs` do Migrator é um "Hello, World" — o DbUp nunca rodou,
então o script nunca foi aplicado e a regra "script aplicado não se edita" não é violada. A partir do
primeiro `dotnet run --project api/src/Deckard.Migrator`, vale a regra.

**Alternatives considered**: manter `0001` vazio e criar `0002` — deixaria um script sem conteúdo no
histórico sem ganho algum.

## R3. Enums do PostgreSQL com Dapper

**Decision**: enums nativos do PostgreSQL mapeados com `NpgsqlDataSourceBuilder.MapEnum<T>()` (tradutor
snake_case padrão). Como o Dapper converte parâmetros `enum` para o inteiro subjacente antes de chegarem
ao Npgsql, registra-se um `SqlMapper.TypeHandler<T>` genérico por enum que atribui o valor CLR ao
`NpgsqlParameter` sem conversão. A primeira task de dados é um teste de integração de ida e volta
(gravar e ler cada enum) que prova o mecanismo antes de qualquer repositório.

**Alternatives considered**: colunas `text` + `CHECK` (perde o tipo no banco; descartado porque o input
fixa `MapEnum<T>()`); passar enums como string com cast `::tipo` no SQL (espalha casts por todas as
queries).

## R4. Datas efetivas, sobreposição e concorrência

**Decision**:
- Datas efetivas (`start_date`, `end_date`, `effective_date`) são `date`, interpretadas no calendário de
  America/Sao_Paulo. "Hoje" e a regra "não pode ser futura" usam a data de São Paulo, via `TimeProvider`.
- Momentos de registro (`recorded_at`, `closed_at`) são `timestamptz` em UTC.
- Períodos são semiabertos `[start_date, end_date)`. Transferência no mesmo dia: o vínculo antigo termina
  e o novo começa na mesma data, sem sobreposição. Correção grava `end_date = start_date` (período vazio,
  que nunca se sobrepõe).
- Um vínculo aberto por ativo: índice único parcial `WHERE end_date IS NULL` (decisão fixa do input).
- Não sobreposição entre períodos (fechados e retroativos) é verificada na aplicação, dentro da
  transação, com `daterange(start_date, end_date, '[)') && daterange(@start, @end, '[)')`.
- Toda operação de movimentação começa com `SELECT ... FROM asset WHERE id = @id FOR UPDATE`, o que
  serializa escritas concorrentes no mesmo ativo sem exclusion constraint e sem concorrência otimista.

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
- Sincronizações simultâneas: `pg_try_advisory_xact_lock` no início da transação; sem lock → 409.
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

## R7. Resiliência do PostgreSQL

**Decision**: `services.AddResiliencePipeline("postgres", ...)` (Microsoft.Extensions.Resilience; o
Polly.Core entra como dependência transitiva, sem referência direta) com:
- retry: 3 tentativas, `DelayBackoffType.Exponential`, `UseJitter = true`, base 200 ms,
  `ShouldHandle` apenas para `NpgsqlException { IsTransient: true }`;
- timeout: 15 s por tentativa.

Uso: leituras chamam o pipeline em volta da query; escritas chamam o pipeline em volta de um delegate que
abre conexão, inicia transação, executa tudo e faz commit (o retry refaz a transação inteira). Retries
esgotados propagam a exceção; o handler global registra em log e responde 503.

No startup, a API executa `SELECT 1` através de um pipeline próprio de espera (exponencial com jitter,
até ~60 s) antes de `app.Run()`; esgotado, a aplicação encerra com erro.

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

**Decision**: `IExceptionHandler` global + `AddProblemDetails`.

| Exceção | Status | Observação |
|---|---|---|
| `PostgresException` 23505 | 409 | Mensagem pt-BR por nome de constraint (dicionário em `Errors/ConstraintMessages.cs`); constraint desconhecida → mensagem genérica |
| `PostgresException` 23503, 23514 | 400 | ProblemDetails (não ValidationProblem: não há campo associado) |
| `NpgsqlException` transitória após retries, `TimeoutRejectedException` | 503 | Log em nível Error |
| Falha do Graph após retries | 503 | Log em nível Error; `sync_run` registrado como falha |
| Qualquer outra | 500 | Log em nível Error, sem detalhes no corpo |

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

## R13. Produção e backup

**Decision**:
- `compose.yaml` (produção): `migrator` (`restart: "no"`), `app` (depende de
  `migrator: service_completed_successfully`), `cloudflared`. `extra_hosts:
  ["host.docker.internal:host-gateway"]` em `migrator` e `app`. Nenhuma porta publicada. Todas as
  variáveis obrigatórias com `${VAR:?required}`; `.env` com permissão 600.
- `compose.override.yaml` (dev, carregado automaticamente): `db` (postgres:17-alpine, porta 5433) e
  `adminer` (8081); `migrator`, `app` e `cloudflared` no perfil `never`. Produção sobe com
  `docker compose -f compose.yaml up -d`, que ignora o override.
- PostgreSQL 17 nativo no host, `pg_hba.conf` aceitando só a sub-rede da bridge Docker e localhost,
  usuário `deckard` dono do banco, sem superusuário.
- Backup: `deploy/backup.sh` com `pg_dump -Fc` diário via cron do host, retenção de 30 dias
  (`find -mtime +30 -delete`); `deploy/README.md` (pt-BR) descreve instalação e o teste de restauração
  com `pg_restore` num banco descartável, obrigatório antes da produção.
- A senha do Postgres de desenvolvimento no `compose.override.yaml` é de container local descartável;
  não é segredo de ambiente real.
