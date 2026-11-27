# Feature Specification: Avisos de risco

**Feature Branch**: `spec005-notifications`

**Created**: 2026-11-27

**Status**: Draft

**Input**: User description: "005-avisos — Avisos de risco dentro do Deckard, para que o Admin não
precise procurá-los. Uma rotina roda todo dia às 03:00 (horário de Brasília): primeiro sincroniza
pessoas e licenças Microsoft 365 com o Entra ID, depois avalia as regras. O Admin pode disparar a
mesma rotina manualmente. Falha em uma etapa não impede as que não dependem dela. Riscos: renovação
próxima de licença ou pacote (validade efetiva ou próxima cobrança em até 60, 30 e 7 dias, com
gravidade crescente; aviso de pacote lista as licenças afetadas); seats pagos sem dono com cobrança
nos próximos 30 dias; licença concedida acima da quantidade; titular de licença desabilitado no
Entra ou desligado no Deckard; licença restrita a desenvolvimento e teste concedida a servidor de
produção; conta desabilitada no Entra, sem desligamento aberto, ainda com itens concedidos; falha na
última sincronização. Gravidades informativo, atenção, crítico. O mesmo aviso não se repete enquanto
a condição persistir; aviso novo quando o prazo muda de faixa (60 -> 30 -> 7). Condição que deixa de
existir encerra o aviso automaticamente. O usuário marca avisos como lidos, individualmente ou
todos; marcar como lido não encerra. Contador de não lidos em todas as telas. Só na plataforma, sem
e-mail. Construída e validada só em desenvolvimento, com dados de teste; produção e dados reais
ficam para a 006. Em desenvolvimento, a rotina é validada por disparo manual e por testes com
relógio simulado; a execução agendada real é conferida na implantação."

## Clarifications

### Session 2026-11-27

- Q: Quem vê os avisos e quem os marca como lidos? → A: Só o Admin. Avisos, contador e marcação de
  lido existem apenas para contas Admin; o Viewer não vê avisos. O estado de lido é de cada usuário
  Admin (FR-022).
- Q: Pessoa desligada no Deckard que volta a ter item concedido gera aviso (adiado pela 004)? → A:
  Sim. O "Desligar" exige tudo resolvido, mas depois dele a sincronização pode reabrir o Microsoft
  365 que continua atribuído no Entra (004, edge case). Esse caso gera aviso crítico, qualquer que
  seja a situação da conta no Entra (FR-016a); a FR-016 deixa de valer para pessoa desligada, para
  não duplicar.

### Session 2026-11-27 (plan)

- Q: A rotina tem registro próprio de execução com o resultado das duas etapas (FR-004, FR-006)? →
  A: Não. O único registro é a execução de sincronização, que já existe e passa a ter origem
  "agendada". O resultado da avaliação aparece nos próprios avisos, e a falha de uma regra vai para o
  log. O disparo manual é aceito na hora e a rotina roda em segundo plano.
- Q: A troca da data-alvo dentro da mesma faixa gera um aviso novo (FR-019)? → A: Sim. A data entra
  na identidade dos avisos de renovação.

## Relação com as features 001, 003 e 004

Esta feature usa as pessoas, os ativos e a sincronização da
[001-pessoas-ativos](../001-pessoas-ativos/spec.md), as licenças da
[003-licencas](../003-licencas/spec.md) e os desligamentos da
[004-acessos-desligamento](../004-acessos-desligamento/spec.md). Ela só lê esses dados: nenhum
aviso altera, encerra ou bloqueia vínculo, concessão, acesso ou desligamento (constitution V e VI).

| Item existente | Acréscimo nesta feature |
|---|---|
| Sincronização sob demanda (001 FR-010; 003 FR-027 a FR-032) | Passa a rodar também todo dia às 03:00, como primeira etapa da rotina diária; o disparo manual executa a rotina completa (FR-001 a FR-004) |
| Sincronização simultânea recusada (001) | Vale para a rotina inteira: com uma execução em andamento, outra é recusada (FR-005) |
| Sinal de sobrealocação (003 FR-022) | Passa a gerar também um aviso (FR-013) |
| Seat pago sem dono e próxima cobrança (003 FR-023) | Passa a gerar aviso quando a cobrança está próxima (FR-012) |
| Concessão a pessoa desabilitada, licença de dev/teste em produção, titular desabilitado ou desligado (003, edge cases) | "O aviso pertence à 005": FR-014, FR-015 |
| Pessoa desabilitada no Entra com itens, sem desligamento (004, Assumptions) | FR-016 |
| Pessoa desligada com Microsoft 365 reaberto pela sincronização (004, edge case) | FR-016a |

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Ver os riscos sem procurar (Priority: P1)

Ao entrar no Deckard, o Admin vê em qualquer tela quantos avisos não lidos existem. Ao abrir a
lista de avisos, vê cada risco atual com a gravidade, o que foi detectado, desde quando e um link
para o item afetado (licença, pacote, pessoa ou ativo). Depois de ler, marca o aviso como lido, um
por um ou todos de uma vez; o aviso continua na lista enquanto o risco existir.

**Why this priority**: é o valor da feature: o Admin para de garimpar listas e planilhas para
descobrir o que vence, o que sobra e o que ficou para trás.

**Independent Test**: com dados de teste que produzem um aviso de cada regra, disparar a rotina e
conferir o contador em várias telas, a lista, os links, a marcação de lido individual e em massa e
o contador zerado depois disso, com os avisos ainda abertos; entrar com uma conta Viewer e conferir
que não há contador nem lista de avisos.

**Acceptance Scenarios**:

1. **Given** três avisos abertos não lidos, **When** o Admin navega por qualquer tela do Deckard,
   **Then** vê o contador com o valor 3.
2. **Given** a lista de avisos aberta, **When** o Admin a consulta, **Then** vê cada aviso com
   gravidade, título, descrição, data em que surgiu e link para o item afetado, com os críticos
   primeiro.
3. **Given** um aviso não lido, **When** o Admin o marca como lido, **Then** o contador cai 1 e
   o aviso continua na lista de abertos, identificado como lido.
4. **Given** vários avisos não lidos, **When** o Admin marca todos como lidos, **Then** o
   contador vai a 0 e nenhum aviso é encerrado.
5. **Given** um aviso encerrado, **When** o Admin consulta o histórico de avisos, **Then** vê o
   aviso com o momento em que surgiu, o momento em que foi encerrado e o motivo do encerramento.
6. **Given** dois Admins e um aviso não lido, **When** o primeiro o marca como lido, **Then** o
   contador do primeiro cai 1 e o do segundo não muda.
7. **Given** uma conta Viewer, **When** ela navega pelo Deckard, **Then** não vê contador, lista
   nem avisos nas telas de licença, pessoa e ativo; pedidos de consulta ou marcação de avisos fora
   da interface são recusados.

---

### User Story 2 - Rotina diária: sincronizar e avaliar (Priority: P1)

Todo dia às 03:00 (horário de Brasília), o Deckard sincroniza pessoas e licenças Microsoft 365 com o
Entra ID e depois avalia as regras de risco sobre os dados atuais. O Admin pode disparar a mesma
rotina a qualquer momento e vê o resultado de cada etapa. Se a sincronização falhar, a avaliação
roda mesmo assim sobre os dados que o Deckard já tem, e a falha vira um aviso.

**Why this priority**: sem a rotina não há avisos; e a sincronização diária mantém pessoas e
Microsoft 365 em dia sem depender de alguém lembrar de sincronizar.

**Independent Test**: disparar a rotina manualmente com o Entra de teste disponível e conferir o
resumo das duas etapas; repetir com o Entra indisponível e conferir que a avaliação rodou e que o
aviso de falha surgiu; com relógio simulado, conferir que a rotina dispara às 03:00 de Brasília.

**Acceptance Scenarios**:

1. **Given** o relógio simulado às 02:59 de Brasília, **When** ele avança para 03:00, **Then** a
   rotina é executada uma vez, e a sincronização dela fica registrada como agendada.
2. **Given** o Admin na tela de avisos, **When** ele dispara a rotina, **Then** o disparo é aceito
   na hora, a rotina executa a sincronização e depois a avaliação, e em seguida o Admin vê o
   resultado da sincronização (resumo ou falha) e os avisos atualizados.
3. **Given** o Entra ID indisponível, **When** a rotina roda, **Then** a sincronização falha sem
   alterar dados (001 FR-011, 003 FR-032), a avaliação roda normalmente e surge o aviso de falha na
   sincronização.
4. **Given** uma rotina em andamento, **When** alguém dispara outra (manual ou agendada), **Then**
   a segunda é recusada informando que já há uma em andamento.
5. **Given** um usuário Viewer, **When** ele tenta disparar a rotina, **Then** a ação é recusada.

---

### User Story 3 - Avisos de renovação e de seats sem dono (Priority: P1)

O Deckard avisa quando a validade efetiva ou a próxima cobrança de uma licença ou pacote se
aproxima, em três faixas de antecedência (60, 30 e 7 dias) com gravidade crescente. O aviso de um
pacote lista as licenças filhas que deixam de valer junto. Também avisa quando há seats pagos sem
dono numa licença cuja próxima cobrança cai nos próximos 30 dias, para dar tempo de reduzir no
portal do fornecedor.

**Why this priority**: são os custos concretos que motivaram o sistema: renovação perdida e seat
pago sem uso.

**Independent Test**: com relógio simulado, cadastrar um pacote com validade daqui a 61 dias e duas
filhas herdando a validade, e uma licença por seat com 1 seat sem dono e cobrança daqui a 31 dias;
avançar o relógio dia a dia e rodar a rotina, conferindo quando cada aviso surge, troca de faixa e
se encerra.

**Acceptance Scenarios**:

1. **Given** uma licença com validade efetiva daqui a 60 dias, **When** a rotina roda, **Then**
   surge um aviso informativo de renovação, com a data e os dias restantes.
2. **Given** esse aviso aberto e já lido, **When** a rotina roda nos dias seguintes até faltarem 31
   dias, **Then** nenhum aviso novo surge e o aviso continua lido.
3. **Given** o mesmo cenário, **When** faltam 30 dias e a rotina roda, **Then** o aviso de 60 dias
   é encerrado com motivo "mudança de faixa" e surge um aviso novo, de atenção, não lido; aos 7
   dias, o mesmo acontece com gravidade crítica.
4. **Given** um pacote com validade daqui a 30 dias e três licenças filhas, duas herdando a
   validade, **When** a rotina roda, **Then** surge um aviso para o pacote listando as licenças
   filhas afetadas e quantas concessões abertas cada uma tem, e não surge aviso separado para as
   filhas que herdam a validade.
5. **Given** um aviso de renovação aberto, **When** o Admin altera a data (renovou) para daqui a
   um ano e a rotina roda, **Then** o aviso é encerrado com motivo "condição resolvida".
6. **Given** uma licença por seat com 2 seats pagos sem dono e próxima cobrança daqui a 20 dias,
   **When** a rotina roda, **Then** surge um aviso de seats sem dono informando 2 seats, a data da
   cobrança e o link do portal do fornecedor.
7. **Given** esse aviso aberto, **When** o Admin reduz a quantidade (seats todos com dono) e a
   rotina roda, **Then** o aviso é encerrado.

---

### User Story 4 - Avisos de uso irregular e de saída incompleta (Priority: P2)

O Deckard avisa sobre situações que as features anteriores aceitam mas sinalizam: licença
concedida acima da quantidade, titular de licença desabilitado no Entra ou desligado no Deckard,
licença restrita a desenvolvimento e teste concedida a servidor de produção, e conta desabilitada
no Entra, sem desligamento aberto, que ainda tem itens concedidos no Deckard (o caso típico da
terceirizada que desativou a conta sem ninguém recolher o resto).

**Why this priority**: o princípio "sinalizar em vez de bloquear" só funciona se o sinal chegar a
alguém; mas, ao contrário de renovação e seats, essas situações já ficam visíveis nas telas
existentes.

**Independent Test**: com dados de teste que produzem cada situação, rodar a rotina e conferir os
avisos; corrigir cada situação, rodar de novo e conferir os encerramentos.

**Acceptance Scenarios**:

1. **Given** uma licença por pessoa com quantidade 2 e 3 concessões abertas, **When** a rotina
   roda, **Then** surge um aviso de sobrealocação informando quantidade, consumo e excesso.
2. **Given** uma licença ativa cujo titular está desabilitado no Entra ID, **When** a rotina roda,
   **Then** surge um aviso de titular desabilitado, com a licença e os alvos que dependem dela;
   **And Given** o Admin transfere a titularidade, **When** a rotina roda, **Then** o aviso é
   encerrado.
3. **Given** uma licença restrita a desenvolvimento e teste concedida a um servidor com ambiente
   "produção", **When** a rotina roda, **Then** surge um aviso para essa concessão, com a licença e
   o servidor.
4. **Given** uma pessoa desabilitada no Entra ID, sem desligamento aberto, com um notebook e uma
   licença concedidos, **When** a rotina roda, **Then** surge um aviso crítico listando os itens
   concedidos a ela e indicando que é preciso iniciar o desligamento.
5. **Given** esse aviso aberto, **When** o Admin inicia o desligamento da pessoa e a rotina roda,
   **Then** o aviso é encerrado.
6. **Given** uma pessoa desligada no Deckard, habilitada no Entra ID e com um plano Microsoft 365
   ainda atribuído, **When** a sincronização reabre a concessão e a avaliação roda, **Then** surge
   um aviso crítico de pessoa desligada com itens, listando a concessão; **And Given** o plano é
   removido no Entra, **When** a rotina roda, **Then** a sincronização encerra a concessão e o
   aviso é encerrado.
7. **Given** a última sincronização falhou, **When** uma sincronização seguinte tem sucesso,
   **Then** o aviso de falha na sincronização é encerrado na avaliação da mesma rotina.

---

### Edge Cases

- A mesma condição avaliada várias vezes no mesmo dia (rotina agendada e disparos manuais): o
  aviso aberto continua o mesmo; nada se duplica.
- Condição que some e volta (ex.: sobrealocação resolvida e, dias depois, de novo): o aviso
  anterior fica encerrado no histórico e surge um aviso novo, não lido.
- Detalhes de um aviso aberto que mudam sem mudar a condição (ex.: de 2 para 3 seats sem dono; uma
  filha nova no pacote; mais um item concedido à pessoa desabilitada): o aviso continua o mesmo,
  com a descrição atualizada na avaliação, sem voltar a não lido.
- Data de validade ou de cobrança alterada pelo Admin para outra data também dentro de 60 dias: é
  outra renovação; o aviso da data antiga é encerrado e surge um aviso para a data nova na faixa
  correspondente.
- Licença que já passou da data de validade ou de cobrança e continua ativa: permanece na faixa
  de 7 dias (crítico), com a descrição indicando há quantos dias venceu, até o Admin atualizar a
  data ou desativar a licença.
- Data a mais de 60 dias, ou licença sem data: sem aviso de renovação.
- Licença desativada, pacote desativado: não geram avisos; avisos abertos deles são encerrados na
  avaliação seguinte.
- Licença filha com validade própria em pacote com validade: a filha tem aviso próprio pela sua
  data; o aviso do pacote lista apenas as filhas que herdam a validade dele.
- Validade e próxima cobrança da mesma licença na mesma janela: são dois avisos distintos.
- Licença compartilhada: nunca gera aviso de sobrealocação nem de seats sem dono (não há
  disponível).
- Licença por seat sem próxima data de cobrança (possível em licença vinda do Entra): não gera
  aviso de seats sem dono; a falta da data não é, por si, um aviso.
- Seats sem dono em licença de outro modelo de cobrança (pacote, custo fixo): não geram aviso de
  seats sem dono.
- Licença sobrealocada e por seat ao mesmo tempo: pode ter aviso de sobrealocação; nunca terá de
  seats sem dono (disponível negativo).
- Servidor virtual coberto pelo hospedeiro (003 FR-037): a cobertura não é concessão e não gera
  aviso de dev/teste em produção; só concessões diretas contam.
- Servidor sem ambiente registrado: não gera aviso de dev/teste em produção.
- Pessoa desabilitada no Entra com desligamento aberto: sem aviso de conta desabilitada; o
  desligamento já cuida dela. Se o desligamento for cancelado, o aviso surge na avaliação seguinte.
- Pessoa desabilitada no Entra só com concessões de Microsoft 365: conta como itens concedidos;
  costumam ser encerrados pela própria sincronização, e então o aviso não surge ou é encerrado.
- Pessoa removida do Entra ID (tratada como desabilitada pela 001): mesmas regras da desabilitada.
- Pessoa desligada e desabilitada no Entra com item concedido: só o aviso de pessoa desligada com
  itens (FR-016a), nunca também o de conta desabilitada (FR-016).
- Caixa de correio mantida de propósito para pessoa desligada (tarefa marcada "não se aplica"): o
  aviso de FR-016a fica aberto enquanto o plano estiver atribuído; o Admin o marca como lido, mas
  ele não se encerra à mão (FR-021).
- Pessoa manual (terceirizado sem conta no Entra): nunca está "desabilitada no Entra"; não gera
  aviso de conta desabilitada nem de titular desabilitado.
- Item afetado que deixa de estar visível de outra forma (licença desativada, pessoa reativada):
  o aviso é reavaliado como qualquer outro; encerra quando a condição deixa de valer.
- Falha na avaliação de uma regra: as demais regras são avaliadas normalmente; os avisos abertos da
  regra que falhou permanecem como estavam (não são encerrados por falta de avaliação) e a falha
  fica registrada no log da aplicação.
- Servidor fora do ar às 03:00: a execução daquele dia não acontece depois; a próxima é no dia
  seguinte às 03:00, e o Admin pode disparar manualmente.
- Rotina disparada manualmente enquanto a agendada roda (ou o contrário): a segunda é recusada; a
  agendada recusada não é refeita.
- Contagem de dias: feita em dias de calendário no horário de Brasília; "até 7 dias" inclui o dia
  de hoje e o próprio dia do vencimento.

## Requirements *(mandatory)*

### Functional Requirements

**Rotina diária**

- **FR-001**: O sistema MUST executar a rotina todo dia às 03:00 no horário de Brasília, sem ação
  humana.
- **FR-002**: A rotina MUST ter duas etapas, nesta ordem: (1) sincronização de pessoas e licenças
  Microsoft 365 com o Entra ID, a mesma da 001 e da 003; (2) avaliação das regras de risco.
- **FR-003**: Falha na sincronização MUST NOT impedir a avaliação, que roda sobre os dados que o
  Deckard tem. Falha na avaliação de uma regra MUST NOT impedir a avaliação das demais nem desfazer
  a sincronização. Avisos abertos de uma regra cuja avaliação falhou MUST permanecer como estavam.
- **FR-004**: O Admin MUST poder disparar a rotina completa manualmente. O disparo MUST ser aceito
  sem esperar o fim da execução; terminada a rotina, o Admin MUST ver o resumo da sincronização (001
  FR-010, 003 FR-032) ou a falha, e o resultado da avaliação MUST aparecer nos próprios avisos
  (surgidos e encerrados naquela execução).
- **FR-005**: No máximo uma execução da rotina MUST estar em andamento por vez; um disparo, manual
  ou agendado, durante uma execução MUST ser recusado com mensagem, e o recusado não é refeito.
- **FR-006**: Cada sincronização MUST ser registrada com início, fim, origem (agendada, ou manual
  com quem disparou), situação, contagens e mensagem de erro, e o histórico de sincronizações MUST
  ser consultável. Não há registro próprio da avaliação: os avisos guardam quando surgiram e quando
  foram encerrados, e a falha de uma regra MUST ser registrada no log da aplicação.
- **FR-007**: A rotina MUST NOT alterar, encerrar nem bloquear nenhum vínculo, concessão, acesso,
  desligamento ou cadastro além do que a sincronização da 001 e da 003 já faz. A avaliação só cria,
  atualiza e encerra avisos.

**Regras de risco**

- **FR-008**: As regras MUST ser avaliadas apenas sobre licenças e pacotes ativos, e a data de
  referência MUST ser a data corrente no horário de Brasília.
- **FR-009**: Renovação próxima: para cada licença ou pacote com validade efetiva (003 FR-009) a
  60 dias ou menos, inclusive já vencida, MUST existir um aviso de renovação de validade, na faixa
  correspondente: 31 a 60 dias → informativo; 8 a 30 dias → atenção; 7 dias ou menos, inclusive
  vencida → crítico.
- **FR-010**: Pela mesma regra e as mesmas faixas, para cada licença ou pacote com próxima data de
  cobrança a 60 dias ou menos, MUST existir um aviso de renovação de cobrança, distinto do de
  validade.
- **FR-011**: O aviso de renovação de validade de um pacote MUST listar as licenças filhas ativas
  que herdam a validade dele, com o número de concessões abertas de cada uma. Licença filha que
  herda a validade do pacote MUST NOT ter aviso de validade próprio; filha com validade própria
  MUST ter o seu.
- **FR-012**: Seats sem dono: para cada licença com cobrança por seat, disponível maior que zero e
  próxima cobrança a 30 dias ou menos (inclusive vencida), MUST existir um aviso de atenção
  informando a quantidade de seats sem dono, a data da cobrança e o link do portal do fornecedor.
- **FR-013**: Sobrealocação: para cada licença não compartilhada com disponível negativo (003
  FR-021, FR-022), MUST existir um aviso de atenção informando quantidade, consumo e excesso.
- **FR-014**: Titular irregular: para cada licença com titular desabilitado no Entra ID ou
  desligado no Deckard, MUST existir um aviso de atenção com a licença, o titular, a situação dele
  e os alvos das concessões abertas da licença.
- **FR-015**: Dev/teste em produção: para cada concessão aberta de licença restrita a
  desenvolvimento e teste a um servidor com ambiente "produção", MUST existir um aviso crítico com
  a licença e o servidor.
- **FR-016**: Conta desabilitada com itens: para cada pessoa desabilitada no Entra ID, não
  desligada no Deckard e sem desligamento aberto, com ao menos um item concedido (vínculo de ativo, concessão de licença à
  pessoa ou acesso aberto), MUST existir um aviso crítico listando esses itens e indicando que é
  preciso iniciar o desligamento (004 FR-009).
- **FR-016a**: Pessoa desligada com itens: para cada pessoa desligada no Deckard com ao menos um
  item concedido (vínculo de ativo, concessão de licença à pessoa ou acesso aberto), habilitada ou
  não no Entra ID, MUST existir um aviso crítico listando esses itens e, para os vindos do Entra,
  indicando que continuam atribuídos lá. O aviso MUST ser encerrado quando a pessoa não tiver mais
  item concedido ou for reativada (004 FR-027); depois da reativação valem as demais regras.
- **FR-017**: Falha na sincronização: enquanto a execução de sincronização mais recente tiver
  falhado, MUST existir um aviso de atenção com o momento e a mensagem da falha. Ele MUST ser
  encerrado na avaliação da primeira rotina cuja sincronização tenha sucesso.

**Ciclo de vida dos avisos**

- **FR-018**: Cada aviso MUST ter regra, gravidade (informativo, atenção ou crítico), título,
  descrição, item afetado com link, momento em que surgiu e, quando encerrado, momento e motivo do
  encerramento.
- **FR-019**: Um aviso MUST ser identificado pela regra, pelo item afetado e, nos avisos de
  renovação, pela data-alvo e pela faixa. Enquanto existir aviso aberto com a mesma identidade, a
  avaliação MUST NOT criar outro; MUST apenas atualizar a descrição, sem alterar o estado de
  leitura.
- **FR-020**: Quando a condição de um aviso aberto deixa de existir, a avaliação MUST encerrá-lo
  com motivo "condição resolvida". Quando um aviso de renovação passa para outra faixa, o aviso da
  faixa anterior MUST ser encerrado com motivo "mudança de faixa" e um aviso novo, não lido, MUST
  ser criado.
- **FR-021**: Avisos MUST NOT ser apagados nem reabertos; condição que volta a existir gera aviso
  novo. Avisos MUST NOT ser encerrados manualmente: só a avaliação os encerra.

**Consulta e leitura**

- **FR-022**: Avisos, contador, lista e marcação de lido MUST existir apenas para o papel Admin,
  inclusive fora da interface; o Viewer MUST NOT ver avisos. O estado de lido MUST ser de cada
  usuário Admin: a marcação de um Admin não altera o que os outros veem como não lido.
- **FR-023**: O Admin MUST poder marcar como lido um aviso aberto ou, de uma vez, todos os avisos
  abertos que ele ainda não leu. Marcar como lido MUST NOT encerrar o aviso nem alterar sua condição.
- **FR-024**: Um contador dos avisos abertos que o Admin ainda não leu MUST aparecer em todas as
  telas do Deckard e levar à lista de avisos; ele MUST refletir as marcações de lido e as
  avaliações sem que o Admin precise sair do Deckard e entrar de novo.
- **FR-025**: A lista de avisos MUST mostrar os abertos, ordenados por gravidade (crítico primeiro)
  e depois pelo momento em que surgiram, com filtro por gravidade, por regra e por lido/não lido, e
  MUST permitir consultar o histórico de avisos encerrados.
- **FR-026**: Para o Admin, as telas da licença, do pacote, da pessoa e do ativo MUST exibir os avisos abertos
  que se referem a eles.
- **FR-027**: Os avisos MUST existir apenas dentro do Deckard: nenhum e-mail, mensagem ou
  notificação externa.

**Acesso e idioma**

- **FR-028**: Disparar a rotina e consultar o histórico de execuções MUST exigir o papel Admin.
- **FR-029**: Toda a interface desta feature MUST estar em português (pt-BR).

### Key Entities

- **Execução de sincronização**: a da 001 e da 003, agora também com origem "agendada". É o único
  registro da rotina; a avaliação não tem registro próprio.
- **Aviso**: risco detectado. Regra, gravidade, título, descrição, item afetado (licença, pacote,
  concessão, pessoa ou o próprio sistema, no caso da falha de sincronização), data-alvo e faixa (renovação), momento em que
  surgiu, momento da última avaliação que o confirmou, momento e motivo do encerramento (condição
  resolvida, mudança de faixa). Nunca apagado.
- **Leitura de aviso**: registro de que um usuário Admin marcou um aviso como lido, com o momento.
- **Licença**, **Concessão de licença**, **Pessoa**, **Ativo**, **Acesso**, **Desligamento**: os
  das features 001, 003 e 004.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Com os dados de teste carregados, uma execução da rotina produz exatamente um aviso
  aberto para cada situação de risco presente e nenhum para situação ausente (100% das regras
  conferidas com um caso positivo e um negativo cada).
- **SC-002**: Com relógio simulado avançando um dia por vez de 61 dias antes até o vencimento de uma
  licença, a rotina diária produz exatamente três avisos de renovação para ela (60, 30 e 7 dias),
  cada um surgindo no dia da mudança de faixa e cada anterior encerrado no mesmo dia.
- **SC-003**: Dez execuções seguidas da rotina sem mudança nos dados resultam em zero avisos novos e
  zero encerramentos depois da primeira.
- **SC-004**: Em 100% dos casos em que a condição é corrigida no Deckard (ou no Entra de teste), o
  aviso é encerrado na execução seguinte da rotina.
- **SC-005**: Com o Entra ID de teste indisponível, a rotina conclui a avaliação de todas as regras
  e o aviso de falha na sincronização aparece.
- **SC-006**: A partir de qualquer tela, o Admin chega ao item afetado por um aviso em no máximo
  dois cliques (contador → aviso → item).
- **SC-007**: O Admin responde "o que deixa de valer se o pacote X não for renovado" a partir do
  aviso de renovação do pacote, sem abrir outra tela.
- **SC-008**: Nenhuma execução da rotina altera vínculo, concessão, acesso ou desligamento além do
  que a sincronização da 001 e da 003 já faz.

## Assumptions

- Escopo de ambiente: a feature é construída e validada só em desenvolvimento, com dados de teste
  e um Entra ID de teste. Publicação em produção, conferência com dados reais, carga dos dados
  reais e a conferência da execução agendada real pertencem à feature 006. Em desenvolvimento, a
  execução agendada é validada com relógio simulado e a rotina, por disparo manual.
- O disparo manual de sincronização da 001 passa a executar a rotina completa (sincronização e
  avaliação); não há um segundo botão só de sincronização. A rota de sincronização da 001 continua
  existindo por compatibilidade, mas a interface só dispara a rotina.
- A sincronização continua atômica, como na 001 e na 003: pessoas e licenças mudam juntas ou nada
  muda. "Falha em uma etapa" refere-se à sincronização e à avaliação de cada regra.
- Horário de Brasília é America/Sao_Paulo; as faixas de prazo contam dias de calendário nesse fuso.
- Gravidades fixadas por esta spec: renovação 60/30/7 → informativo/atenção/crítico; seats sem
  dono, sobrealocação, titular irregular e falha na sincronização → atenção; dev/teste em produção
  e conta desabilitada ou pessoa desligada com itens → crítico. Não são configuráveis.
- Faixas e prazos (60, 30, 7 e 30 dias para seats) são fixos, não configuráveis.
- Não há execução de recuperação: rotina perdida (servidor fora do ar) não é refeita depois.
- Avisos refletem os dados no momento da avaliação; mudanças feitas entre execuções aparecem na
  próxima execução (agendada ou manual), não no instante da mudança.
- O sinal visual de sobrealocação da 003 continua; o aviso é um acréscimo, não um substituto.
- Não há e-mail, Teams, push nem outro canal fora da plataforma.
- Escala: ~30 pessoas, ~40 ativos, poucas dezenas de licenças, 1–3 usuários; dezenas de avisos
  abertos no máximo; nenhum requisito de desempenho além de respostas imediatas na percepção do
  usuário.
