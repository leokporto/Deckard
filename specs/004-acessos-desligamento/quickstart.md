# Quickstart: validação da 004 em desenvolvimento

Só ambiente de desenvolvimento, com dados de teste. Produção e dados reais são da 006.

## Pré-requisitos

- Docker com o SQL Server de dev; .NET 10 SDK; Node conforme `web/src/package.json`.
- `dotnet user-secrets` da API já configurados (001). Contas de teste do tenant: Admin, Viewer e sem
  papel.

## Subir

```bash
docker compose up -d db
dotnet run   --project api/src/Deckard.Migrator        # aplica 0003_access_offboarding.sql
dotnet watch --project api/src/Deckard.Api             # :5080
cd web/src && npm run dev                              # :5173
```

Conferir no banco de dev: tabelas `access_system`, `access_grant`, `offboarding`,
`offboarding_task`, e `ck_asset_assignment_end_reason`/`ck_license_grant_end_reason` aceitando
`offboarding` ([data-model.md](data-model.md)).

## Testes automatizados (aceite)

```bash
dotnet build api/Deckard.slnx
dotnet test  api/Deckard.slnx
cd web/src && npm run lint && npx tsc --noEmit -p tsconfig.app.json && npx vitest run
```

Tudo verde.

## Dados de teste

Como Admin, preparar uma pessoa de teste **P** com:

1. um notebook entregue (`em uso`) e um desktop entregue e depois enviado a `em reparo`;
2. uma licença manual **por seat** (ex.: "Claude Team", quantidade 5, próxima cobrança no mês que
   vem) concedida a P;
3. uma licença filha de pacote, cobrança "incluída em pacote", concedida a P;
4. P como titular de uma licença Visual Studio concedida a um servidor de teste;
5. sistemas "ERP" e "VPN" no catálogo (menu **Sistemas**) e acesso de P aos dois, com contas.

## Roteiro manual

| # | Ação | Esperado |
|---|---|---|
| 1 | Conceder a P um segundo acesso ao ERP | Recusado: já existe acesso aberto (FR-004) |
| 2 | Revogar o acesso à VPN | Aparece em "acessos passados" com período e motivo |
| 3 | Na tela de P, **Iniciar desligamento** e confirmar | Checklist com 7 tarefas: recolher notebook, recolher desktop, remover Claude, reduzir seat Claude (prazo = próxima cobrança), remover licença de pacote, revogar ERP, transferir titularidade do Visual Studio. Nenhum vínculo mudou |
| 4 | Voltar à tela de P | "Iniciar desligamento" não aparece; **Ver tarefas** mostra o mesmo desligamento (FR-009) |
| 5 | Marcar "não se aplica" sem justificativa | Recusado (FR-013) |
| 6 | Como Viewer, abrir o desligamento | Vê o checklist; nenhuma ação disponível |
| 7 | Resolver todas; conceder a P acesso à VPN de novo; **Desligar** | Recusado; o acesso à VPN aparece como item sem tarefa (FR-019) |
| 8 | **Atualizar checklist** | Uma tarefa nova; as resolvidas continuam iguais (FR-017) |
| 9 | Resolver a nova, marcar "reduzir seat" como **executada**; **Desligar** com data de hoje | Notebook em reserva, desktop em reparo sem detentor, ambos com motivo "desligamento"; licenças e acessos encerrados com "desligamento"; Claude com quantidade 4; licença de pacote com disponível +1; P "Desligada em <hoje>" |
| 10 | Entregar um ativo a P | Recusado: pessoa desligada (FR-030) |
| 10a | Na tela de P, procurar **Iniciar desligamento** e **Ver tarefas**; pedir `POST /api/persons/{id}/offboardings` por fora | Botões ausentes; pedido recusado com 409 "reative-a antes" (FR-009) |
| 11 | Sincronizar com o Entra ID | P continua desligada (FR-028) |
| 12 | **Reativar no Deckard** | P deixa de constar desligada; nada é reaberto (FR-027) |
| 13 | Em outra pessoa, Iniciar desligamento → **Cancelar desligamento** | Vínculos inalterados; desligamento cancelado no histórico (FR-025) |
| 14 | Desativar o sistema "ERP" com acessos abertos; revogar os acessos; desativar de novo | Primeira tentativa recusada com a lista de pessoas e contas, nada alterado; depois da revogação, o sistema fica desativado e recusa novos acessos (FR-002) |

Se o tenant de dev permitir, repetir com uma pessoa de teste que tenha Microsoft 365: remover o plano
no Entra durante o desligamento, sincronizar e conferir que a concessão foi encerrada pela
sincronização e a tarefa continua pendente (FR-029). Se não for possível, esse caso fica coberto
pelo teste de integração com o leitor do Entra simulado.
