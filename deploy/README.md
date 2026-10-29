# Deploy do Deckard

Produção: imagem Docker (API + SPA) com `compose.prod.yaml`, acesso pelo Cloudflare Tunnel, banco no
**Azure SQL Database** na oferta gratuita. Decisões em
[`specs/001-pessoas-ativos/research.md`](../specs/001-pessoas-ativos/research.md) (R13 e R14).

Os comandos `az` estão em uma linha cada, para funcionar igual no PowerShell e no Bash.

## 1. Criar o banco gratuito

Pré-requisito: Azure CLI autenticado (`az login`) na assinatura certa e um grupo de recursos.

```bash
az sql server create --name <servidor> --resource-group <grupo> --location brazilsouth --admin-user <admin> --admin-password <senha-admin>
az sql db create --name deckard --server <servidor> --resource-group <grupo> --edition GeneralPurpose --family Gen5 --capacity 2 --compute-model Serverless --use-free-limit true --free-limit-exhaustion-behavior AutoPause
```

- `--use-free-limit true` é o que torna o banco gratuito. Sem ele, o banco é serverless **cobrado**.
- `AutoPause`: se a cota mensal (100.000 vCore-segundos) acabar, o banco pausa até o dia 1º do mês
  seguinte e o Deckard mostra a mensagem de indisponibilidade (FR-034). A alternativa `BillOverUsage`
  mantém o banco no ar com cobrança e **não pode ser desfeita** depois.
- O login de administrador do servidor (`<admin>`) serve só para a preparação abaixo. Ele **não** vai
  para nenhuma configuração do Deckard.

## 2. Firewall

O banco aceita conexões só dos IPs liberados. Libere o IP público de saída de onde o Deckard roda:
primeiro a máquina de desenvolvimento, depois o servidor definitivo.

```bash
curl https://ifconfig.me
az sql server firewall-rule create --name deckard-host --server <servidor> --resource-group <grupo> --start-ip-address <ip> --end-ip-address <ip>
```

- Mantenha **desligado** "Permitir que serviços e recursos do Azure acessem este servidor".
- A rede da empresa precisa permitir saída TCP na porta 1433.
- **Quando o IP mudar**, o Deckard responde "banco indisponível" e o log da API mostra o erro `40615`
  com o IP recusado. Atualize a regra:
  `az sql server firewall-rule update --name deckard-host --server <servidor> --resource-group <grupo> --start-ip-address <novo-ip> --end-ip-address <novo-ip>`

## 3. Usuário do Deckard

Conecte-se ao banco `deckard` (não ao `master`) como administrador do servidor, pelo editor de consultas
do portal, pela extensão MSSQL do VS Code ou pelo SSMS, e crie o usuário contido:

```sql
CREATE USER deckard WITH PASSWORD = '<senha forte>';
ALTER ROLE db_owner ADD MEMBER deckard;
```

`db_owner` apenas neste banco: o Migrator precisa criar tabelas. O usuário não tem papel no servidor.

**Feche a conexão ao terminar.** Uma sessão aberta (inclusive o Object Explorer do SSMS) impede o banco
de pausar e consome a cota.

## 4. Variáveis e subida

Copie `.env.example` (na raiz do repositório) para `.env`, preencha e proteja:

```bash
chmod 600 .env
docker compose -f compose.prod.yaml config    # falha se faltar variável obrigatória
docker compose -f compose.prod.yaml up -d     # o migrator espera o banco acordar, aplica e termina; o app sobe depois
```

Connection string:

```text
Server=tcp:<servidor>.database.windows.net,1433;Initial Catalog=deckard;User ID=deckard;Password=<senha>;Encrypt=True;TrustServerCertificate=False;Connect Timeout=30
```

Não acrescente `Min Pool Size`: conexões que nunca fecham impedem a pausa do banco.

## 5. Alerta de cota (FR-035)

No portal: banco `deckard` → **Alertas** → **Criar regra de alerta**.

- Sinal: métrica **Free amount remaining**.
- Condição: menor que **10.000** (10% da cota mensal).
- Ação: grupo de ações que envia e-mail ao responsável pelo Deckard.

O consumo também aparece em **Visão geral** → *Free monthly vCore amount*.

## Comportamento esperado

- O banco pausa depois de 15 minutos sem conexão (fixo na oferta gratuita).
- O primeiro acesso depois disso pode levar até cerca de 1 minuto. Passados 5 s, a tela avisa que o
  banco está sendo iniciado (FR-033). A API repete a tentativa enquanto o banco retoma (erro `40613` no
  log, em nível Warning).
- O health check (`/api/health`) não consulta o banco, por isso não impede a pausa.

## 6. Teste de restauração (obrigatório antes da produção)

O Azure guarda backups automáticos e permite restaurar qualquer ponto dos últimos 7 dias. Para
comprovar que funciona:

1. Portal → banco `deckard` → **Restaurar** → ponto no tempo de cerca de 1 hora atrás → nome
   `deckard-restore-test`.
2. Compare as contagens nos dois bancos:

   ```sql
   SELECT (SELECT COUNT(*) FROM person) AS person,
          (SELECT COUNT(*) FROM asset) AS asset,
          (SELECT COUNT(*) FROM asset_assignment) AS asset_assignment;
   ```

3. **Apague `deckard-restore-test` logo em seguida**: o banco restaurado não entra na oferta gratuita
   e é cobrado enquanto existir.
