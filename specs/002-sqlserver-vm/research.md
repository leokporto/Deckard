# Research: Banco de produção na VM da empresa

Decisões técnicas da feature 002. Substituem, na 001, a R7 (resiliência), a R13 (só nos itens de banco
e backup) e a R14 (Azure SQL gratuito) de
[`specs/001-pessoas-ativos/research.md`](../001-pessoas-ativos/research.md). O resto da 001 vale como
está.

## R1. Versão, imagens e compatibilidade

**Decision**:
- Produção: SQL Server 2017 RTM (14.0.1000.169) na VM. Um banco novo criado nela fica no nível de
  compatibilidade 140.
- Dev e testes: `mcr.microsoft.com/mssql/server:2017-latest` (2017 com o CU mais recente), em
  `compose.yaml` e em `SqlServerFixture`.
- Healthcheck do `compose.yaml`: `/opt/mssql-tools/bin/sqlcmd -S localhost -U sa -P ... -Q "SELECT 1"`,
  sem `-C`. A imagem 2017 só traz as mssql-tools antigas (sem a opção `-C` e sem criptografia
  obrigatória).
- Testcontainers.MsSql 4.16.0: a estratégia de espera procura o binário com
  `find /opt/mssql-tools*/bin/sqlcmd`, o que cobre `/opt/mssql-tools` e `/opt/mssql-tools18`
  (verificado no assembly do pacote). Confirmação final: os testes de integração subirem com a
  imagem 2017.
- O volume `mssqldata` de dev foi criado pela 2025. Arquivos de banco não voltam para uma versão
  anterior: o volume é recriado (`docker compose down -v`). Não há dado de dev a preservar.
- `0001_initial_schema.sql` não muda. Recursos usados, todos disponíveis no 2017: índice único
  filtrado, coluna computada `PERSISTED` com `LOWER/UPPER(LTRIM(RTRIM(...)))`, `datetimeoffset(3)`,
  `CHECK` e `FOREIGN KEY` nomeados. O SQL da aplicação usa `OUTPUT INSERTED` (sem trigger nas tabelas),
  `WITH (UPDLOCK, ROWLOCK)` e `sp_getapplock`, também disponíveis. Nenhum uso de recurso posterior ao
  2017 (`GREATEST`/`LEAST`, `DATETRUNC`, `IS [NOT] DISTINCT FROM`, `STRING_SPLIT` com ordinal,
  collations UTF-8).
- Microsoft.Data.SqlClient 7.1.1 suporta o SQL Server 2017. A prova é a suíte de integração rodando na
  imagem 2017 (constitution XII). Se ela falhar por incompatibilidade, a decisão de versão volta para
  esclarecimento.

**Rationale**: constitution 3.0.0, linha "Dados": mesma versão principal em dev, teste e produção.

**Alternatives considered**: imagem `2017-CU<n>` fixa igual à da VM. Não existe imagem Linux do 2017
RTM; o `2017-latest` é o mais próximo, e a diferença de CU está nos riscos (R9).

## R2. Resiliência e espera no startup

**Decision**: pipeline `sql` em `SqlResilience`, de volta ao desenho original da 001:
- retry: `MaxRetryAttempts = 3` (até 4 execuções no total), `DelayBackoffType.Exponential`,
  `UseJitter = true`, `Delay = 200 ms`, `ShouldHandle` só para `SqlException` transitória (R3);
- timeout: 15 s por tentativa (estratégia interna ao retry). Sai o timeout total de 90 s e o
  `MaxDelay` de 20 s.

Pior caso: 4 × 15 s + atrasos de ~1,4 s ≈ 61 s, abaixo dos 100 s em que o Cloudflare encerra a
requisição. Por isso o timeout total externo deixa de ser necessário.

O uso não muda: leituras envolvem a query; escritas envolvem a transação inteira (constitution IX).
Retries esgotados propagam; o handler global loga e responde 503.

`DatabaseStartup.WaitForDatabaseAsync`: exponencial com jitter, base 1 s, `MaxDelay` 20 s,
`MaxRetryAttempts = 6` (≈ 50 s de atrasos, ~60 s com os tempos de conexão). Continua tratando `10061`
e `0` (servidor ainda subindo) além dos transitórios. A API e o Migrator mantêm a espera: a VM pode
reiniciar junto com o host do Docker.

**Recuperação depois de uma queda (FR-005, SC-004)**: conexões do pool quebradas pela queda falham no
primeiro uso com erro de transporte (`10054`, `233`, `64`), que é transitório; o SqlClient descarta a
conexão quebrada e a nova tentativa abre outra. Nenhum reinício da API. Validado no quickstart (D10).

**Alternatives considered**: manter o retry de ~70 s. Não há mais pausa a cobrir; ele só atrasaria a
mensagem de indisponibilidade quando a VM está fora do ar.

## R3. Erros transitórios e mensagem de indisponibilidade

**Decision**:
- `SqlErrors.Transient` = `1205` (deadlock), `233`, `64`, `10053`, `10054`, `10060`. Saem `40613`,
  `40197`, `40501`, `49918`, `49919`, `49920`, `4221`, `10928`, `10929` (específicos do Azure).
- Continuam fora da lista: timeout de comando (`-2`, numa escrita o commit pode ter acontecido), login
  (`18456`) e qualquer erro de configuração.
- `DatabaseUnavailableException` continua: qualquer falha em `OpenAsync`, esgotadas as tentativas,
  vira 503. Isso cobre VM desligada (`10060`, `53`), porta fechada (`10061`), credencial errada
  (`18456`, sem retry) e banco inexistente (`4060`).
- `GlobalExceptionHandler.DatabaseUnavailable` = "O banco de dados está indisponível no momento. Tente
  novamente." (FR-003). O log continua com o número do erro, que é onde fica o motivo real.
- `SqlErrorsTests`: transitórios `1205` e `10054`; não transitórios `40613` (não é mais tratado),
  `18456`, `-2`, `2601`. Sai o caso `40615`.

**Rationale**: mesma lista on-prem do desenho original, agora com números de SQL Server em vez das
flags do Npgsql.

## R4. Acesso ao banco: login, usuário e rede

**Decision**:
- O DBA cria o banco `deckard` na VM (o Migrator mantém `ensureDatabase` só em Development) e o login:

  ```sql
  CREATE LOGIN deckard WITH PASSWORD = '<senha>', CHECK_POLICY = ON, CHECK_EXPIRATION = OFF,
      DEFAULT_DATABASE = deckard;
  USE deckard;
  CREATE USER deckard FOR LOGIN deckard;
  ALTER ROLE db_owner ADD MEMBER deckard;
  ```

  `db_owner` só em `deckard`, porque o Migrator aplica DDL. Nenhum papel de servidor.
  `CHECK_EXPIRATION = OFF` explícito: senha que expira derrubaria o Deckard sem aviso.
- Autenticação SQL, não Windows: o contêiner Linux não entra no domínio.
- Rede (spec Q2, FR-008): a regra de rede atual da VM não muda. Verifica-se que o host do Deckard
  alcança `VM:1433` e que a porta não está exposta para fora da rede interna. O isolamento dentro da
  rede interna vem do login restrito.
- Verificação do isolamento (US4, SC-006): com o login `deckard`, `USE <outro banco>` e
  `CREATE LOGIN` têm de falhar. Um banco com o usuário `guest` habilitado aceitaria qualquer login: se
  a verificação falhar por isso, a implantação para e a decisão volta ao responsável pelo projeto,
  porque desabilitar o `guest` mexe no acesso dos outros bancos (fora do escopo da spec).
- Servidor na connection string: IP ou nome totalmente qualificado da VM. O contêiner usa o DNS do
  host; um nome curto do Windows (NetBIOS) pode não resolver dentro dele.

**Alternatives considered**: usuário contido (como no Azure). Exige `contained database
authentication` ligado no servidor, uma mudança de configuração da VM sem ganho aqui.

## R5. Connection string e TLS

**Decision**:

```text
Server=<vm>,1433;Database=deckard;User ID=deckard;Password=<senha>;Encrypt=True;TrustServerCertificate=True
```

A conexão é criptografada, mas o certificado da VM não é validado (ela não tem certificado de CA
confiável). Fica em `.env.example` com valores fictícios, e o valor real só em `.env` (permissão 600) ou
user-secrets.

**Risco a verificar na primeira conexão do contêiner com a VM**: sem certificado configurado, o SQL
Server usa um certificado autoassinado gerado na inicialização. O OpenSSL da imagem Linux do .NET
recusa chaves e protocolos fracos (nível de segurança 2, TLS 1.2+). Se o handshake falhar, a
correção é instalar na VM um certificado RSA de 2048 bits ou mais (pode ser autoassinado), e não
afrouxar o OpenSSL da imagem. O passo Q5 do quickstart cobre isso.

**Alternatives considered**: `Encrypt=False`, que manda a senha e os dados em claro pela rede
interna (rejeitado); certificado de CA da empresa, que fica como melhoria se ele existir (R9).

## R6. Backup e teste de restauração

**Decision**:
- O banco `deckard` entra no job de backup que a VM já executa. Se o job seleciona "todos os bancos de
  usuário", ele entra sozinho; se usa lista, o DBA o inclui. Sem `deploy/backup.sh` e sem cron no host
  do Docker.
- Modelo de recuperação: o banco novo herda o do `model`. Ele deve seguir o que o job espera. Se o job
  só faz backup completo ou diferencial, o banco fica em `SIMPLE`; em `FULL` sem backup de log, o log
  de transações cresce sem limite.
- Teste de restauração (FR-007), feito pelo DBA, com pelo menos 1 pessoa, 1 ativo e 1 vínculo gravados
  antes do backup:
  1. Anotar as contagens de `person`, `asset` e `asset_assignment` no banco `deckard`, sem escritas
     entre o backup e a conferência.
  2. `RESTORE DATABASE deckard_restore_test FROM DISK = '<backup mais recente>' WITH MOVE ... , MOVE ...`
     (nomes lógicos obtidos com `RESTORE FILELISTONLY`).
  3. Comparar as mesmas contagens em `deckard_restore_test`.
  4. `DROP DATABASE deckard_restore_test`.
  5. Registrar data, arquivo e contagens em `deploy/README.md` (seção de histórico do teste).

**Rationale**: a rotina existente já é monitorada e retida pela TI; uma segunda rotina para um banco
de ~40 ativos seria infraestrutura nova sem ganho (princípio II).

## R7. Isolamento

**Decision**: `READ COMMITTED` sem `READ_COMMITTED_SNAPSHOT`, que vem desligado num SQL Server
on-prem. A fixture de testes deixa de ligar a opção, para os testes reproduzirem a produção.

A correção da concorrência não depende disso: toda movimentação começa com `UPDLOCK` na linha do ativo
(R4 da 001). Sem a opção, leitores esperam pelos locks de escrita em vez de ler a versão anterior. Com
1–3 usuários e transações curtas, a espera é imperceptível. Um eventual deadlock (`1205`) é
transitório e refaz a transação inteira.

**Alternatives considered**: ligar `READ_COMMITTED_SNAPSHOT` no banco da VM, o que exige
`ALTER DATABASE` com acesso exclusivo e usa `tempdb` compartilhado com os outros bancos. Sem
necessidade na escala do Deckard.

## R8. O que sai do código e da documentação

**Decision**:
- Frontend (FR-001, FR-002): remover `SlowRequestNotice.tsx` e o teste dele; tirar o uso em
  `Layout.tsx`; tirar o `mutationKey: ['sync-entra']` e o comentário em `SyncButton.tsx` (a query
  `['sync-entra', 'last']` continua, porque é a chave da última sincronização); ajustar os comentários
  de `lib/api.ts` e `MovementDialogs.tsx`. O botão desabilitado durante a requisição continua (evita
  envio duplo). O `UnavailableNotice` de `Layout.tsx` continua e passa a citar o FR-003 da 002.
- API: comentários de `HealthEndpoints.cs` (o health check continua sem tocar o banco, porque o
  contêiner não deve ficar unhealthy por uma queda do banco) e de `SqlConnectionFactory.cs`.
- Configuração: `compose.prod.yaml` e `.env.example` sem menção ao Azure.
- Documentação:
  - `deploy/README.md`: reescrito (R4, R5, R6).
  - `specs/001-pessoas-ativos/spec.md`: FR-033, FR-034, FR-035, SC-001, edge cases e premissa de
    escala marcados como alterados pela 002, com link.
  - `specs/001-pessoas-ativos/research.md`: R4 (RCSI), R7, R9, R13 e R14 marcados como substituídos
    pela 002, com link para esta research.
  - `specs/001-pessoas-ativos/quickstart.md`: passo 17 com a mensagem nova; a seção "Produção" aponta
    para o quickstart da 002.
  - `README.md` e `deckard-sdd.md`: "Azure SQL Database" → "SQL Server 2017 na VM da empresa"; no
    SDD, a 002 passa a ser esta feature e licenças, acessos/desligamento e notificações viram 003, 004
    e 005.
- `Azure.Identity` continua: é a autenticação do Microsoft Graph, não do banco.

## R9. Riscos registrados

| Risco | Impacto | Tratamento |
|---|---|---|
| VM no 2017 RTM, sem cumulative update | Falhas de segurança corrigidas desde 2017; testes rodam no CU mais recente, não no RTM | Recomendar ao responsável pela VM aplicar o CU mais recente do 2017. Não bloqueia esta feature |
| `TrustServerCertificate=True` | Conexão criptografada sem validar o servidor: um intermediário na rede interna poderia se passar pela VM | Aceito na rede interna. Revisar se a VM receber certificado de uma CA confiável |
| Certificado autoassinado fraco recusado pelo OpenSSL (R5) | Deckard não conecta | Detectado no passo Q5; correção na VM |
| Usuário `guest` habilitado em outro banco (R4) | Login `deckard` leria esse banco | Detectado no passo Q7; decisão volta ao responsável |
| Modelo de recuperação `FULL` sem backup de log (R6) | Log cresce até encher o disco da VM | Conferido na preparação |
