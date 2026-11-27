# Quickstart: validação da 005 em desenvolvimento

Só ambiente de desenvolvimento, com dados de teste e o tenant de teste. Publicação, compose de
produção, banco de produção, dados reais e a conferência da execução agendada real são da 006.

Aceite: testes automatizados verdes e o roteiro manual abaixo conferido em dev.

## Pré-requisitos

- Docker com o SQL Server de dev; .NET 10 SDK; Node conforme `web/src/package.json`.
- `dotnet user-secrets` da API já configurados (001). Mesmo tenant e app registration, somente
  leitura, com as contas de teste Admin, Viewer e sem papel.

## Subir

```bash
docker compose up -d db
dotnet run   --project api/src/Deckard.Migrator        # aplica 0004_alerts.sql
dotnet watch --project api/src/Deckard.Api             # :5080
cd web/src && npm run dev                              # :5173
```

Conferir no banco de dev: tabelas `alert` e `alert_read`, o índice `ux_alert_open_key` e nenhuma
outra estrutura alterada ([data-model.md](data-model.md)).

Para ver o agendador disparar sem esperar as 03:00, use temporariamente em
`appsettings.Development.json` (não versionar):

```json
{ "Deckard": { "Routine": { "DailyAt": "HH:mm" } } }
```

com `HH:mm` dois minutos à frente do horário de Brasília, e reinicie a API.

## Testes automatizados

```bash
dotnet build api/Deckard.slnx
dotnet test  api/Deckard.slnx
cd web/src && npm run lint && npx tsc --noEmit -p tsconfig.app.json && npx vitest run
```

O que eles cobrem (detalhe em `tasks.md`):

- Unidade, com datas fixas: `RenewalBand` (61, 60, 31, 30, 8, 7, 0 e −3 dias), `RoutineSchedule`
  (antes/depois das 03:00, virada de dia, outro horário configurado), cada regra com um caso
  positivo e um negativo (SC-001), chave de deduplicação com data-alvo.
- Unidade, com `FakeTimeProvider`: o agendador não dispara às 02:59, dispara uma vez às 03:00 e de
  novo às 03:00 do dia seguinte; execução ocupada é pulada sem nova tentativa.
- Integração (Testcontainers.MsSql, `FixedTimeProvider`):
  - avançar o relógio de 61 dias antes até o vencimento, rodando a avaliação por dia → exatamente
    três avisos de renovação, cada um encerrado com `band_changed` no dia da troca (SC-002);
  - dez avaliações seguidas sem mudança → nenhum `INSERT` nem encerramento depois da primeira
    (SC-003);
  - corrigir cada condição e avaliar → aviso encerrado com `resolved` (SC-004);
  - Entra falso falhando → `sync_run` com falha, avaliação completa, aviso `sync_failed`; sucesso
    seguinte o encerra (SC-005);
  - falha simulada numa regra → as outras reconciliam e os avisos abertos da que falhou ficam
    intactos (FR-003);
  - índice `ux_alert_open_key` recusa dois abertos com a mesma chave;
  - nenhum vínculo, concessão, acesso ou desligamento muda pela avaliação (SC-008);
  - `POST /api/routine/run`: 202 para Admin, 409 com execução em andamento, 403 para Viewer;
    `GET /api/routine/status`: `running = true` durante a execução e `false` ao fim (depois da
    avaliação), 403 para Viewer; execução agendada grava `triggered_by = 'scheduler'`; rotas de
    avisos 403 para Viewer; leitura por usuário (dois Admins), `read-all`, 409 ao marcar encerrado.

## Dados de teste

Como Admin, com o relógio real de dev (hoje = data de Brasília):

1. Pacote **PK** com validade daqui a 25 dias e duas filhas sem validade própria, uma concedida.
2. Licença manual por seat **S** com 5 seats, 3 concessões e próxima cobrança daqui a 20 dias.
3. Licença por pessoa **O** com quantidade 1 e 2 concessões.
4. Licença Visual Studio **V**, restrita a dev/teste, com titular a conta de teste **T**, concedida
   a um servidor com ambiente "produção".
5. Pessoa de teste **D** com um notebook entregue.

No Entra de teste: desabilitar **D** e **T**.

## Roteiro manual

| # | Ação | Esperado |
|---|---|---|
| 1 | Entrar como Admin; em **Avisos**, clicar em "Executar rotina" | Aceito na hora; ao terminar, toast com o resumo da sincronização |
| 2 | Conferir o cabeçalho em várias telas | Contador com o total de avisos não lidos |
| 3 | Abrir **Avisos** | Críticos primeiro: dev/teste em produção (V no servidor) e conta desabilitada com itens (D, listando o notebook); depois renovação de PK (atenção, listando as filhas e concessões), seats sem dono de S (2 seats, data, link do portal), sobrealocação de O, titular desabilitado de V |
| 4 | Clicar no aviso de PK | Abre o pacote; o detalhe dele mostra o aviso |
| 5 | Marcar um aviso como lido | Contador cai 1; o aviso continua na lista como lido |
| 6 | "Marcar todos como lidos" | Contador 0; nada encerrado |
| 7 | Executar a rotina de novo | Nenhum aviso novo; os lidos continuam lidos |
| 8 | Reduzir S para 3 seats; iniciar o desligamento de D; executar a rotina | Avisos de S e de D encerrados (`condição resolvida`), visíveis no histórico |
| 9 | Alterar a validade de PK para daqui a 5 dias; executar a rotina | Aviso de 30 dias encerrado (`condição resolvida`, data mudou) e aviso crítico novo, não lido |
| 10 | Derrubar a rede do host (ou usar um segredo inválido em dev) e executar a rotina | Toast de falha da sincronização; aviso "falha na sincronização"; os outros avisos seguem atualizados |
| 11 | Restaurar e executar a rotina | Aviso de falha encerrado |
| 12 | Disparar a rotina duas vezes seguidas, rápido | A segunda é recusada: "Rotina em andamento" |
| 13 | Ajustar `DailyAt` para dois minutos à frente e reiniciar a API | No horário, aparece uma sincronização "agendada" no histórico de execuções |
| 14 | Entrar como Viewer | Sem contador, sem menu Avisos, sem avisos nas telas; "Executar rotina" ausente |
| 15 | Entrar com conta sem papel | Tela "sem acesso" da 001 |

Ao final, reabilitar **D** e **T** no Entra de teste e desfazer o `DailyAt` local.
