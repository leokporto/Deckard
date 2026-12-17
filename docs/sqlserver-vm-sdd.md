# Deckard — banco de produção em SQL Server na VM

Documento de entrada para a spec que troca o banco de produção do **Azure SQL Database (oferta
gratuita)** pelo **SQL Server já existente numa VM da empresa**. Traz os textos prontos para colar em
`/speckit-constitution`, `/speckit-specify` e `/speckit-plan`, no mesmo formato de
`deckard-sdd.md` (documento já removido; o conteúdo vive em `specs/`).

## 1. Contexto

Na revisão de 2026-10-29 da feature 001, o banco de produção passou a ser o Azure SQL Database gratuito
(General Purpose serverless). Essa oferta impôs limitações que geraram trabalho específico:

- pausa automática após 15 min sem conexão, com o primeiro acesso levando até ~1 min;
- cota mensal de 100.000 vCore-segundos, com o banco pausado até o mês seguinte se acabar;
- firewall por IP público de saída;
- backup só pela restauração point-in-time do Azure.

O banco de produção passa a ser a instância SQL Server que já roda numa VM da empresa:

| Item | Valor |
|---|---|
| Versão | 14.0.1000.169 = **SQL Server 2017 RTM** (sem cumulative update) |
| Acesso | rede interna, a partir do host Docker do Deckard |
| Backup | job de backup que a VM já executa para os outros bancos |

Nada foi para produção ainda: o banco `deckard` só existe no contêiner de desenvolvimento. Não há dados
a migrar, e o `0001_initial_schema.sql` não precisa mudar.

Consequência: **saem** os itens criados só por causa das limitações do Azure (FR-033, FR-034 e FR-035
da 001, o retry de ~70 s, a documentação de cota e firewall) e o desenvolvimento e os testes passam a
usar a mesma versão principal da produção (2017).

## 2. Ordem dos comandos

1. `/speckit-constitution` com a entrada da seção 3 (versão 3.0.0, exige aprovação explícita).
2. `/speckit-specify` com a entrada da seção 4. Nome curto sugerido: `sqlserver-vm`.
3. `/speckit-clarify` (opcional).
4. `/speckit-plan` com a entrada da seção 5.
5. `/speckit-tasks`, `/speckit-analyze` e `/speckit-implement`.

> **Numeração:** o script vai criar `specs/002-sqlserver-vm`. O `deckard-sdd.md` reservava `002` para
> licenças; as features seguintes (licenças, desligamento, notificações) passam a ser 003, 004 e 005.
> Atualize o SDD junto com esta spec.

## 3. Entrada do `/speckit-constitution`

```
Alterar a constitution para a versão 3.0.0 (MAJOR: redefine o princípio XI e a restrição "Dados").

- XI. Deploy em containers: "O SQL Server roda em Docker somente em desenvolvimento e testes
  (incluindo Testcontainers); em produção, o banco é o SQL Server da VM da empresa, fora de Docker."
- Restrições de Plataforma, linha Dados: "SQL Server: 2017 na VM da empresa em produção, em contêiner
  na mesma versão principal em dev/teste; acesso com Dapper; migrations com DbUp em projeto console
  separado."
- IX e XII não mudam de texto (já falam em "banco de dados" e "SQL Server real").

Razão: o Azure SQL Database gratuito impõe pausa automática, cota mensal e firewall por IP, sem ganho
para ~30 pessoas e 1–3 usuários; a VM da empresa já tem SQL Server e rotina de backup. Aprovado pelo
responsável pelo projeto.
```

## 4. Entrada do `/speckit-specify`

```
<sqlserver-vm> — Banco de produção do Deckard no SQL Server da VM da empresa, no lugar do Azure SQL
Database gratuito. Mudança de infraestrutura que altera o comportamento visível definido na feature 001.

Contexto: a 001 previa um banco que pausa sem uso e tem cota mensal. Por isso a interface avisava que
"o banco está sendo iniciado" depois de 5 s de espera (FR-033), a mensagem de indisponibilidade citava
o limite gratuito do mês (FR-034) e havia alerta de cota (FR-035). Com o banco numa VM sempre ligada,
nada disso se aplica.

O que muda para quem usa:
- Não existe mais espera de retomada do banco. As telas voltam a responder de forma imediata na
  percepção do usuário, sem exceção (SC-001 da 001 sem a ressalva da retomada).
- Some o aviso "O banco de dados está sendo iniciado, isso pode levar até 1 minuto" (revoga FR-033).
- Banco indisponível (VM desligada, rede fora, credencial errada) mostra a mensagem pt-BR "O banco de
  dados está indisponível no momento. Tente novamente.", sem alterar nem perder dados (substitui
  FR-034).
- Não há cota nem alerta de cota (revoga FR-035).

Operação:
- O banco `deckard` entra no job de backup diário que a VM já executa para os outros bancos.
- Antes da produção, uma restauração do backup mais recente num banco descartável é feita e conferida
  (contagens de pessoas, ativos e vínculos iguais às do banco original).
- O Deckard acessa o banco só pela rede interna, com uma credencial própria que não administra o
  servidor.

Fora de escopo: alta disponibilidade, réplicas, migração de dados (produção ainda não tem dados),
mudança de qualquer regra de negócio da 001.
```

## 5. Entrada do `/speckit-plan`

```
Base técnica da 001, com o banco de produção trocado. Decisões fixas:

Versão e ambientes
- Produção: SQL Server 2017 (14.0.1000.169, RTM) na VM da empresa, fora de Docker.
- Dev e testes na mesma versão principal: imagem mcr.microsoft.com/mssql/server:2017-latest no
  compose.yaml (serviço db) e em api/tests/Deckard.IntegrationTests/Infrastructure/SqlServerFixture.cs.
  O healthcheck do compose passa a usar /opt/mssql-tools/bin/sqlcmd, sem -C (a imagem 2017 não traz
  as mssql-tools18). Confirmar que o Testcontainers.MsSql 4.16 sobe a imagem 2017.
- A compatibilidade do Microsoft.Data.SqlClient 7.1 com o SQL Server 2017 é provada pelos testes de
  integração rodando na imagem 2017 (constitution XII). Se falharem, a decisão de versão volta para
  esclarecimento.
- Schema: 0001_initial_schema.sql não muda. Ele só foi aplicado no banco de dev e usa recursos
  disponíveis no 2017 (índice único filtrado, coluna computada persistida, datetimeoffset,
  OUTPUT INSERTED, sp_getapplock). Validar aplicando-o no contêiner 2017.
- Isolamento: o SQL Server on-prem vem com READ_COMMITTED_SNAPSHOT OFF. Remover da fixture de testes o
  ALTER DATABASE ... SET READ_COMMITTED_SNAPSHOT ON, para os testes espelharem a produção. A correção
  da concorrência não depende disso (UPDLOCK na linha do ativo, research R4 da 001).

Resiliência (voltar ao desenho original, sem a retomada do serverless)
- api/src/Deckard.Infrastructure/Data/SqlResilience.cs: retry com 3 tentativas, exponencial com
  jitter, base 200 ms, timeout de 15 s por tentativa. Sai o timeout total de 90 s.
- api/src/Deckard.Infrastructure/Data/SqlErrors.cs: transitórios on-prem 1205 (deadlock), 233, 64,
  10053, 10054, 10060. Saem os números específicos do Azure (40613, 40197, 40501, 49918, 49919, 49920,
  4221, 10928, 10929). Atualizar api/tests/Deckard.UnitTests/Data/SqlErrorsTests.cs.
- api/src/Deckard.Infrastructure/Data/DatabaseStartup.cs: espera de startup de ~60 s (era ~2 min). O
  Migrator mantém a espera antes do DbUp, porque a VM pode reiniciar junto com o host.
- Mantém DatabaseUnavailableException (falha ao abrir conexão → 503): continua útil para VM fora do
  ar ou credencial errada. Em api/src/Deckard.Api/Errors/GlobalExceptionHandler.cs a mensagem passa a
  ser "O banco de dados está indisponível no momento. Tente novamente."

Remover do frontend (FR-033 revogado)
- web/src/src/app/SlowRequestNotice.tsx e web/src/src/app/SlowRequestNotice.test.tsx.
- O uso de SlowRequestNotice em web/src/src/app/Layout.tsx (o alerta de 503 continua).
- Em web/src/src/features/people/SyncButton.tsx: o mutationKey ["sync-entra"] e o comentário sobre o
  aviso de 5 s.
- Em web/src/src/lib/api.ts: o comentário sobre ausência de timeout por causa da retomada do banco.

Comentários e configuração que citam Azure
- api/src/Deckard.Api/Endpoints/HealthEndpoints.cs: o health check continua sem tocar o banco, mas o
  motivo deixa de ser a pausa do Azure (o desenho original já era esse).
- api/src/Deckard.Infrastructure/Data/SqlConnectionFactory.cs: tirar o comentário sobre Min Pool Size.
- compose.prod.yaml e .env.example: tirar as menções a Azure. Formato da connection string:
  Server=<vm>,1433;Database=deckard;User ID=deckard;Password=<senha>;Encrypt=True;TrustServerCertificate=True

Acesso ao banco
- Login SQL de servidor `deckard` (CREATE LOGIN deckard WITH PASSWORD = '...', CHECK_POLICY = ON) e
  usuário no banco `deckard` com db_owner (o Migrator aplica DDL). Nenhum papel de servidor.
  Autenticação do Windows não é viável a partir de contêiner Linux.
- O banco `deckard` de produção é criado pelo DBA na VM. O Migrator continua com ensureDatabase só em
  Development.
- Rede: o host Docker alcança a VM na porta 1433 pela rede interna; o firewall do Windows da VM libera
  só esse host (máquina de desenvolvimento agora, servidor definitivo depois).
- TLS: a VM não tem certificado de CA confiável. Encrypt=True com TrustServerCertificate=True: a conexão
  é criptografada, mas o certificado não é validado. Registrar como risco a revisar se a VM receber
  certificado de CA.

Backup
- O banco `deckard` entra no job de backup existente da VM (o mesmo dos outros bancos). Sem
  deploy/backup.sh e sem cron no host do Docker.
- Teste de restauração obrigatório antes da produção: RESTORE DATABASE deckard_restore_test FROM
  <backup mais recente> WITH MOVE ... num banco descartável, conferir contagens de person, asset e
  asset_assignment, e apagar o banco de teste.

Riscos a registrar
- A VM está no 2017 RTM, sem cumulative update. Recomendar aplicar o CU mais recente do 2017, por
  segurança e para igualar a versão usada nos testes (imagem 2017-latest).
- TrustServerCertificate=True (acima).

Documentação a reescrever
- deploy/README.md: tirar oferta gratuita, cota, AutoPause/BillOverUsage, alerta de "Free amount
  remaining", firewall por IP público e restauração point-in-time; incluir criação do login e do
  usuário, liberação de rede, inclusão no job de backup, teste de restauração e subida com
  docker compose -f compose.prod.yaml up -d.
- specs/001-pessoas-ativos/quickstart.md: os passos P3–P7 (pausa, retomada, firewall do Azure,
  restauração point-in-time, alerta de cota) viram passos on-prem; o passo 17 cita a mensagem nova.
- specs/001-pessoas-ativos/research.md: R7, R9 e R13 voltam ao desenho on-prem; R14 (Azure SQL
  gratuito) passa a histórico, marcado como substituído por esta feature.
- README.md e deckard-sdd.md: trocar "Azure SQL Database" por "SQL Server 2017 na VM" e remover a
  regra de 100 s do Cloudflare ligada à retomada do banco.

Validação esperada
- cd api && dotnet test --solution Deckard.slnx passa com a imagem 2017.
- docker compose up -d db fica healthy com a imagem 2017; o Migrator aplica o 0001 nela.
- Com o banco parado, /api/assets responde 503 com a mensagem nova.
- Nenhum arquivo do frontend referencia SlowRequestNotice; npm run lint, npx tsc --noEmit -p
  tsconfig.app.json e npx vitest run passam.
- Contra a VM (máquina de desenvolvimento com compose.prod.yaml): migrator termina, app sobe, nenhuma
  porta publicada, restauração conferida.
```
