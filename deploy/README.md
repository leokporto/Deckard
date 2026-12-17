# Deploy do Deckard

Produção: imagem Docker (API + SPA) com `compose.prod.yaml`, acesso pelo Cloudflare Tunnel, banco no
**SQL Server 2017 da VM da empresa**, fora de Docker, pela rede interna. Decisões em
[`specs/002-sqlserver-vm/research.md`](../specs/002-sqlserver-vm/research.md) (R4 a R6, riscos em R9).

As seções 1 a 3 são feitas pelo DBA da VM. A validação completa está em "Contra a VM" de
[`specs/002-sqlserver-vm/quickstart.md`](../specs/002-sqlserver-vm/quickstart.md).

## 1. Banco

O DBA cria o banco `deckard` na VM. O Migrator só cria o banco em desenvolvimento; em produção ele
apenas aplica a estrutura dentro do banco existente.

```sql
CREATE DATABASE deckard;
ALTER DATABASE deckard SET COMPATIBILITY_LEVEL = 140;
```

- `READ_COMMITTED_SNAPSHOT` fica desligado (padrão do SQL Server). Não ligue: os testes rodam sem ele.
- Modelo de recuperação: o que o job de backup espera (seção 5). Se o job não faz backup de log, use
  `SIMPLE`.

## 2. Login e usuário

Com uma conta de administrador do servidor:

```sql
CREATE LOGIN deckard WITH PASSWORD = '<senha forte>', CHECK_POLICY = ON, CHECK_EXPIRATION = OFF,
    DEFAULT_DATABASE = deckard;
USE deckard;
CREATE USER deckard FOR LOGIN deckard;
ALTER ROLE db_owner ADD MEMBER deckard;
```

- `db_owner` apenas no banco `deckard`: o Migrator precisa criar tabelas. **Nenhum papel de servidor.**
- `CHECK_EXPIRATION = OFF`: uma senha que expira derrubaria o Deckard sem aviso.
- Autenticação SQL, não Windows: o contêiner Linux não entra no domínio.

Confira, conectado **com o login `deckard`**:

```sql
SELECT IS_SRVROLEMEMBER('sysadmin') AS sysadmin, IS_SRVROLEMEMBER('securityadmin') AS securityadmin;
-- esperado: 0 e 0

USE <outro banco da VM>;                          -- esperado: recusado
CREATE LOGIN x WITH PASSWORD = 'Teste_123456!';   -- esperado: recusado
```

Se o `USE <outro banco>` funcionar, aquele banco tem o usuário `guest` habilitado. **Pare a
implantação e leve ao responsável pelo projeto**: desabilitar o `guest` muda o acesso dos outros
bancos da VM.

## 3. Rede

A regra de rede atual da VM não muda: ela já aceita conexões da rede interna. Confira:

- O host do Deckard alcança a VM na porta 1433 (por exemplo,
  `Test-NetConnection <vm> -Port 1433` no Windows ou `nc -vz <vm> 1433` no Linux).
- A porta 1433 da VM **não** responde de fora da rede interna.
- Na connection string, use o IP ou o nome totalmente qualificado da VM. Um nome curto do Windows pode
  não resolver dentro do contêiner.

## 4. Publicar uma versão

### Na máquina de desenvolvimento (Git Bash)

Na primeira vez, crie o repositório `deckard` no Docker Hub como **privado** antes do `push`.

```bash
V=1.0.0
IMG=leokporto/deckard
set -a; . <(tr -d '\r' < web/src/.env.local); set +a
docker build --build-arg VITE_ENTRA_TENANT_ID --build-arg VITE_ENTRA_CLIENT_ID --build-arg VITE_API_SCOPE \
  --build-arg VERSION=$V --build-arg REVISION=$(git rev-parse HEAD) -t $IMG:$V .
docker push $IMG:$V
git tag -a v$V -m "Deckard $V" && git push origin v$V
```

Uma versão publicada nunca é reenviada com o mesmo número; correção é um número novo.

### No servidor de aplicação

Só precisa de Docker. Em `/opt/deckard` ficam `compose.prod.yaml` e `.env` (a partir de `.env.example`,
mais a linha `DECKARD_IMAGE=leokporto/deckard:1.0.0`).

Da segunda publicação em diante, pare o `app` e peça a cópia do banco antes de subir:
`BACKUP DATABASE deckard TO DISK = '<arquivo>' WITH COPY_ONLY, CHECKSUM, INIT;`

```bash
chmod 600 .env
docker login                                   # na primeira vez, com um token só de leitura
docker compose -f compose.prod.yaml pull       # baixa a versão indicada em DECKARD_IMAGE
docker compose -f compose.prod.yaml up -d      # o migrator espera o banco, aplica e termina; o app sobe depois
docker compose -f compose.prod.yaml ps -a      # migrator: Exited (0); app: healthy; cloudflared: Up
```

Só na primeira vez:

- Cloudflare: endereço público do túnel apontando para `http://app:8080`, com "Always Use HTTPS" ligado.
- Entra ID: o mesmo endereço (`https://...`, sem barra no fim) nas URIs de redirecionamento
  *Single-page application* do aplicativo.
- Firewall: saída liberada na porta 7844 (TCP e UDP) para o túnel. Nenhuma porta de entrada.

Connection string:

```text
Server=<vm>,1433;Database=deckard;User ID=deckard;Password=<senha>;Encrypt=True;TrustServerCertificate=True
```

A conexão é criptografada, mas o certificado da VM não é validado (ela não tem certificado de uma CA
confiável). Veja "Riscos".

**Se a primeira conexão falhar por TLS** (erro de handshake no log do `migrator`): o SQL Server está
usando um certificado autoassinado fraco, que o OpenSSL da imagem Linux recusa. A correção é instalar
na VM um certificado RSA de 2048 bits ou mais (pode ser autoassinado) e reiniciar o serviço do SQL
Server. Não afrouxe a configuração de TLS da imagem.

## 5. Backup

O banco `deckard` entra no job de backup diário que a VM já executa para os outros bancos. Nenhum
script nem cron no host do Docker.

- Se o job seleciona "todos os bancos de usuário", o `deckard` entra sozinho. Se usa uma lista, o DBA
  o acrescenta.
- Modelo de recuperação: se o job só faz backup completo ou diferencial, deixe o banco em `SIMPLE`
  (`ALTER DATABASE deckard SET RECOVERY SIMPLE`). Em `FULL` sem backup de log, o log cresce sem limite.
- Falhas do job seguem o tratamento que a TI já usa para os outros bancos; o Deckard não monitora o
  backup.

## 6. Teste de restauração (obrigatório antes da produção)

Pré-condição: pelo menos 1 pessoa, 1 ativo e 1 vínculo ativo ↔ pessoa gravados no Deckard **antes**
do backup testado (podem ser os primeiros registros reais). Não registre nada entre o backup e a
conferência.

1. No banco `deckard`, anote as contagens:

   ```sql
   SELECT (SELECT COUNT(*) FROM dbo.person) AS person,
          (SELECT COUNT(*) FROM dbo.asset) AS asset,
          (SELECT COUNT(*) FROM dbo.asset_assignment) AS asset_assignment;
   ```

2. Descubra os nomes lógicos dos arquivos no backup mais recente:

   ```sql
   RESTORE FILELISTONLY FROM DISK = '<backup mais recente>';
   ```

3. Restaure num banco descartável, com arquivos novos:

   ```sql
   RESTORE DATABASE deckard_restore_test FROM DISK = '<backup mais recente>'
   WITH MOVE '<nome lógico dos dados>' TO '<pasta de dados>\deckard_restore_test.mdf',
        MOVE '<nome lógico do log>' TO '<pasta de log>\deckard_restore_test_log.ldf';
   ```

4. Rode a consulta do passo 1 em `deckard_restore_test`. As três contagens têm de ser iguais às do
   original. Se não forem, o Deckard não vai para produção até a causa ser entendida e uma nova
   restauração ser conferida.
5. Apague o banco de teste: `DROP DATABASE deckard_restore_test;`
6. Registre o resultado abaixo.

### Histórico do teste

| Data | Arquivo de backup | person | asset | asset_assignment | Resultado |
|---|---|---|---|---|---|

## 7. Conferência

Com contas de teste sem licença Microsoft e registros começando com `TESTE`. Nada é apagado: ao final,
tudo é encerrado ou desativado, e reativado na próxima publicação.

- [ ] Pelo celular, fora da rede: Admin vê e altera; Viewer só consulta, sem avisos; conta sem papel vê só a
  tela de acesso negado
- [ ] `https://<endereço>/api/assets` sem login responde 401
- [ ] Executar a rotina: pessoas e planos Microsoft 365 iguais aos do painel; executar de novo: zero alterações
- [ ] `TESTE Pacote` (validade em 45 dias) com `TESTE Licença filha`: conceder e encerrar; consumo acompanha
- [ ] `TESTE Pessoa` (sem e-mail) com `TESTE-001`, licença e `TESTE Sistema`: abrir e cancelar um
  desligamento; abrir outro e concluir
- [ ] Executar a rotina duas vezes: aviso de renovação do `TESTE Pacote` aparece uma vez só
- [ ] Encerrar: licença filha, pacote, sistema, ativo e pessoa; executar a rotina; nenhum aviso `TESTE` aberto
- [ ] Bloquear as contas de teste no Entra ID
- [ ] Na manhã seguinte: execução agendada das 03:00 no histórico de sincronizações

### Histórico de publicações

| Data | Versão | Cópia do banco | Conferência | Observações |
|---|---|---|---|---|

## 8. Voltar à versão anterior

**O `migrator` terminou com 0, mas a versão tem defeito**: troque `DECKARD_IMAGE` no `.env` pela versão
anterior e rode `docker compose -f compose.prod.yaml up -d`. O banco não muda e nada se perde.

**O `migrator` falhou**: o `app` não sobe. Restaure a cópia e suba a versão anterior:

```sql
ALTER DATABASE deckard SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
RESTORE DATABASE deckard FROM DISK = '<arquivo>' WITH REPLACE, CHECKSUM;
ALTER DATABASE deckard SET MULTI_USER;
```

Restaurar apaga o que foi registrado depois da cópia. Não use para limpar dados de teste nem depois de já
haver registro real, salvo decisão do responsável pelo projeto.

## Comportamento esperado

- O banco fica sempre ligado: as telas respondem de imediato a qualquer hora.
- Com a VM ou a rede fora do ar, a tela mostra "O banco de dados está indisponível no momento. Tente
  novamente." Nada é gravado pela metade. Quando o banco volta, o Deckard volta sozinho, sem reiniciar
  a aplicação. O número do erro fica no log da API.
- Se o host e a VM reiniciarem juntos e o SQL Server demorar mais de ~1 min para aceitar conexões, o
  contêiner `app` reinicia sozinho (`restart: unless-stopped`) até o banco responder. O `migrator` não
  roda de novo no reboot, só no próximo `docker compose -f compose.prod.yaml up -d`.
- O health check (`/api/health`) não consulta o banco: uma queda do banco não reinicia o contêiner.

## Riscos

| Risco | Impacto | Tratamento |
|---|---|---|
| VM no SQL Server 2017 RTM, sem cumulative update | Falhas de segurança corrigidas desde 2017 continuam abertas; os testes rodam no CU mais recente, não no RTM | Recomendado ao responsável pela VM aplicar o CU mais recente do 2017. Não bloqueia a implantação |
| `TrustServerCertificate=True` | Conexão criptografada sem validar o servidor: um intermediário na rede interna poderia se passar pela VM | Aceito na rede interna. Revisar se a VM receber certificado de uma CA confiável |
| Certificado autoassinado fraco recusado pelo OpenSSL | O Deckard não conecta | Detectado na primeira subida (seção 4); correção na VM |
| Usuário `guest` habilitado em outro banco | O login `deckard` leria esse banco | Detectado na conferência da seção 2; decisão do responsável pelo projeto |
| Modelo de recuperação `FULL` sem backup de log | O log de transações cresce até encher o disco da VM | Conferido nas seções 1 e 5 |
