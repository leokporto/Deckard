# Quickstart: 003-licencas

Validação da feature **só em desenvolvimento**, com dados de teste. Produção e dados reais: 006.

## Pré-requisitos

- Ambiente da 001 funcionando ([quickstart da 001](../001-pessoas-ativos/quickstart.md)): Docker,
  .NET 10 SDK, Node, user-secrets do Entra configurados.
- App registration da 001 sem mudança: a permissão de aplicação `Organization.Read.All` (já
  consentida) cobre `GET /subscribedSkus`; `User.Read.All` cobre `assignedLicenses` (research R8).
- Contas de teste com papel Admin, Viewer e sem papel.

## Subir

```bash
docker compose up -d db
dotnet run   --project api/src/Deckard.Migrator      # aplica 0002_licenses.sql no banco de dev
dotnet watch --project api/src/Deckard.Api           # :5080
cd web/src && npm run dev                            # :5173
```

## Testes automatizados (critério de aceite)

```bash
dotnet test api/Deckard.slnx
cd web/src && npm run lint && npx tsc --noEmit -p tsconfig.app.json && npx vitest run
```

Cobertura esperada:

- Unidade: `LicenseRules` (alvo × métrica, units, OEM preso, edição, desativação), `LicenseEditRules`,
  `M365SyncPlanner` (criação, atualização só do que difere, SKU sumiu/voltou, abre/encerra concessões,
  segunda execução vazia).
- Integração (SQL Server real): constraints e índices de `0002`; view `v_license_usage` (consumo,
  disponível, sobrealocação, seats sem dono, validade herdada); concessões e encerramentos pela API;
  Viewer recusado; desativar/perder ativo encerra concessões e desativa OEM; sincronização com
  `IEntraDirectoryReader` falso (idempotência, rollback total em falha); licenças da pessoa, do ativo e
  cobertura do hospedeiro.

## Validação manual (mapeada às histórias)

Com o Admin, criar os dados de teste abaixo e conferir:

1. **US1**:
   - licença "Advanced Installer" por pessoa, quantidade 2: conceder a A e B (disponível 0) e a C
     (−1, sinalizada);
   - "Windows Server Datacenter" por core, quantidade 16: conceder a um servidor físico com 16 cores
     (0), depois a outro com 8 (−8);
   - "Freshworks" compartilhada: conceder a 3 pessoas (mostra quem usa, sem disponível);
   - encerrar uma concessão (histórico mantido) e corrigir outra;
   - tentar licença por pessoa num notebook (recusado);
   - notebook com "Windows 11 OEM" e "Bitdefender" por dispositivo: desativar o notebook. As duas
     concessões são encerradas, a OEM fica desativada e o Bitdefender volta a ter 1 livre. Tentar a
     OEM em outro notebook (recusado).
2. **US2**: sincronizar. Planos do tenant viram licenças com quantidade e concessões; abrir uma: nome,
   quantidade e concessões somente leitura. Preencher pacote, custo e próxima cobrança, sincronizar de
   novo: campos mantidos, resumo com zero alterações.
3. **US3**: pacote "Benefícios de parceiro" com validade; filhas "Visual Studio Enterprise" (sem
   validade própria → herda) e outra com validade própria; abrir o detalhe do pacote (licenças → quem
   usa → livres). Tentar conceder o pacote (recusado); tentar pacote dentro de pacote (recusado).
4. **US4**: lista em árvore com pacote expansível; tela de uma pessoa (concedidas + titular); tela de
   um servidor físico (por core, restrição dev/teste) e de uma VM hospedada nele ("coberta pelo
   hospedeiro").
5. **US5**: licença por seat com 5 seats e 5 concessões; encerrar uma → "1 seat pago sem dono" e a
   próxima cobrança; reduzir a quantidade para 4 → sinal some; link do portal visível.
6. **Viewer**: navegar todas as telas; nenhuma ação de alteração disponível; custo e contrato
   visíveis. **Sem papel**: tela de acesso negado.

## Fora deste roteiro

Imagem Docker, `compose.prod.yaml`, migration em produção, conferência dos planos M365 com a
realidade e carga das licenças reais: feature 006.
