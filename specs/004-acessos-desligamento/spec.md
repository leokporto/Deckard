# Feature Specification: Acessos e desligamento

**Feature Branch**: `spec004-acessos-desligamento`

**Created**: 2026-11-05

**Status**: Draft

**Input**: User description: "004-acessos-desligamento — Registro de acessos a sistemas e condução
do desligamento de colaboradores, sobre as features 001 e 003. Acessos: catálogo de sistemas que
não são licença controlada (ERP, VPN, sistemas internos) mantido pelo Admin; acesso por pessoa com
identificador da conta; acesso revogado mantém o histórico; no máximo um acesso aberto por pessoa e
sistema. Desligamento: 'Ver tarefas' abre um desligamento e gera um checklist (recolher ativo,
remover licença, reduzir seat no portal até a próxima cobrança, revogar acesso, transferir
titularidade) sem revogar nada; cada tarefa é marcada 'executada' ou 'não se aplica' (com
justificativa), com autor e momento; 'Desligar' só com todas resolvidas, também fora da interface;
item concedido depois do checklist recusa 'Desligar' e mostra o que falta; 'Atualizar checklist'
acrescenta tarefas novas sem perder as resolvidas; 'Desligar' numa única operação devolve ativos à
reserva com motivo 'desligamento', encerra licenças e acessos, libera seats de pacote e marca a
pessoa como desligada; desligamento aberto pode ser cancelado sem alterar vínculos. Um desligamento
aberto por pessoa. 'Desligado no Deckard' independe de 'desabilitado no Entra'. Microsoft 365
removido no Entra durante o desligamento: a sincronização encerra a concessão, mas a tarefa ainda
precisa ser marcada. Construída e validada só em desenvolvimento, com dados de teste; produção e
dados reais ficam para a 006."

## Clarifications

### Session 2026-11-05

- Q: O "Desligar" também encerra as concessões de Microsoft 365 vindas do Entra ID (somente
  leitura pela 003 FR-030)? → A: Sim. O Deckard nunca desativa nada nos serviços externos (Entra
  ID, marketplace, portais de fornecedor); quem remove é o gerente de TI, manualmente, em cada
  serviço, e registra isso nas tarefas. O "Desligar" só altera o registro do próprio Deckard e
  encerra todas as concessões da pessoa, inclusive as vindas do Entra. O efeito depende do tipo de
  licença: licença de pacote (ex.: Microsoft 365 do pacote de parceiro) não é desativada, volta a
  ficar disponível para novos colaboradores; licença comprada por seat (ex.: Microsoft 365 do
  marketplace, Claude) tem o seat removido pelo gerente no portal, o que reduz a quantidade
  comprada.
- Q: Licença por seat cadastrada manualmente: a quantidade comprada cai no "Desligar"? → A: Sim.
  Com a tarefa "reduzir seat" marcada como executada, o "Desligar" reduz em 1 a quantidade da
  licença manual. Com "não se aplica" (ex.: seat repassado a outra pessoa), a quantidade não muda e
  o seat fica disponível. Para licença vinda do Entra ID a quantidade continua vindo da
  sincronização.

### Session 2026-11-06

- Q: O que "Ver tarefas" faz para uma pessoa já desligada no Deckard (ex.: Microsoft 365 reaberto
  pela sincronização depois do "Desligar")? → A: Não é oferecido; pedido fora da interface é
  recusado. Para abrir um novo desligamento, o Admin reativa a pessoa antes (FR-027).
- Q: Desativar um sistema com acessos abertos os encerra em massa (conflito com a constitution V)?
  → A: Não. A desativação é recusada enquanto houver acesso aberto e lista os acessos; o Admin
  revoga cada um antes (FR-002). O motivo "desativação do sistema" deixa de existir.
- Q: A redução de seat de licença manual por seat vale quando a concessão já foi encerrada antes do
  "Desligar"? → A: Sim. É uma operação em dois passos: a tarefa "reduzir seat" avisa o Admin de
  quais seats remover; ele os remove no portal do fornecedor e marca a tarefa como executada; o
  "Desligar" então reduz a quantidade no Deckard, qualquer que seja a situação da concessão. Licença
  do Entra ID: a quantidade vem da sincronização; pacote e custo fixo: não há tarefa de seat
  (FR-022a).

### Session 2026-11-27

- Q: O que abre o desligamento: ver as tarefas ou uma ação própria? → A: Uma ação explícita do
  Admin, "Iniciar desligamento", com confirmação. "Ver tarefas" só existe enquanto há desligamento
  aberto e apenas mostra o checklist, até o desligamento ser concluído ou cancelado; ver nunca abre
  nada (FR-009).

## Relação com as features 001 e 003

Esta feature usa as pessoas, os ativos e a sincronização da
[001-pessoas-ativos](../001-pessoas-ativos/spec.md) e as licenças da
[003-licencas](../003-licencas/spec.md), e acrescenta comportamento a eles. Nenhuma regra dessas
features é revogada:

| Item existente | Acréscimo nesta feature |
|---|---|
| Motivos de encerramento de vínculo de ativo (001 FR-024) | Inclui "desligamento" (FR-024) |
| Motivos de encerramento de concessão de licença (003 FR-017) | Inclui "desligamento" (FR-024) |
| Entrega de ativo (001 FR-019) e concessão de licença (003 FR-019) | Recusadas para pessoa desligada no Deckard (FR-030) |
| Concessões vindas do Entra ID somente leitura (003 FR-030) | Exceção única: o "Desligar" encerra também essas concessões, com motivo "desligamento" (FR-021) |
| Quantidade de licença manual editada pelo Admin (003) | O "Desligar" reduz em 1 a quantidade de licença manual por seat cujo seat foi removido (FR-022a) |
| Sincronização com o Entra ID (001 FR-005; 003 FR-027 a FR-032) | Nunca desfaz um desligamento; encerrar Microsoft 365 durante o desligamento não resolve a tarefa (FR-028, FR-029) |
| Tela da pessoa (001 FR-029, FR-030; 003 FR-036) | Mostra os acessos a sistemas, o botão "Iniciar desligamento", o "Ver tarefas" do desligamento aberto e os passados, e a situação "desligada" (FR-008, FR-031) |
| Lista de pessoas (001 FR-031) | Filtro e indicação de pessoa desligada (FR-032) |

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Registrar os acessos de cada pessoa a sistemas (Priority: P1)

O Admin mantém um catálogo dos sistemas em que as pessoas têm conta mas que não são licença
controlada (ERP, VPN, sistemas internos). Para cada pessoa, registra a que sistemas ela tem acesso
e com qual conta. Quando o acesso é removido, o Admin o revoga com data e motivo; o registro
continua no histórico.

**Why this priority**: sem o registro dos acessos, o checklist de desligamento não tem como lembrar
de revogá-los; "acesso esquecido" é um dos custos que o sistema existe para prevenir.

**Independent Test**: cadastrar dois sistemas, conceder acesso a uma pessoa em cada um, revogar um
deles e conferir a tela da pessoa e o histórico.

**Acceptance Scenarios**:

1. **Given** o catálogo vazio, **When** o Admin cadastra o sistema "ERP" com descrição, **Then** ele
   aparece no catálogo como ativo.
2. **Given** o sistema "ERP" ativo, **When** o Admin concede acesso a uma pessoa informando a conta
   "joao.silva" e a data de início, **Then** a tela da pessoa mostra o acesso aberto ao ERP com a
   conta e a data.
3. **Given** uma pessoa com acesso aberto ao ERP, **When** o Admin tenta conceder outro acesso ao
   ERP à mesma pessoa, **Then** a concessão é recusada com mensagem explicando que já existe acesso
   aberto.
4. **Given** um acesso aberto, **When** o Admin o revoga com data e motivo, **Then** ele continua
   na tela da pessoa como acesso passado, com período e motivo, e a pessoa pode receber um novo
   acesso ao mesmo sistema.
5. **Given** um sistema com acessos abertos, **When** o Admin tenta desativar o sistema, **Then** a
   desativação é recusada, nada é alterado e o sistema lista os acessos abertos (pessoa e conta) a
   revogar antes; **And Given** o sistema sem acessos abertos, **When** o Admin o desativa, **Then**
   ele deixa de aceitar novos acessos.

---

### User Story 2 - Conduzir o desligamento por um checklist (Priority: P1)

Quando alguém vai sair, o Admin abre a tela da pessoa e clica em "Iniciar desligamento". O sistema
abre um desligamento e gera um checklist com tudo o que está concedido a ela: cada ativo a recolher, cada
licença a remover (e, para licença cobrada por seat, a redução do seat no portal do fornecedor até
a próxima cobrança), cada acesso a revogar e cada licença da qual ela é titular, cuja titularidade
precisa ser transferida. Nada é revogado neste momento. O Admin executa as tarefas fora do sistema
e marca cada uma como "executada" ou "não se aplica", com justificativa neste caso. Enquanto o
desligamento está aberto, "Ver tarefas" na tela da pessoa leva ao checklist para conferir o que já
foi feito.

**Why this priority**: é o problema que motiva a feature: notebook não recolhido, acesso não
removido, seat pago no mês seguinte, servidor de teste sem titular.

**Independent Test**: com uma pessoa que tem um notebook, uma licença por seat, uma licença de
pacote, um acesso ao ERP e uma licença da qual é titular, clicar em "Iniciar desligamento" e conferir que o
checklist tem as seis tarefas esperadas e que nenhum vínculo mudou; marcar tarefas e conferir
autor e momento.

**Acceptance Scenarios**:

1. **Given** a pessoa descrita no teste independente, sem desligamento aberto, **When** o Admin
   clica em "Iniciar desligamento" e confirma, **Then** um desligamento é aberto com as tarefas: recolher o notebook
   (com a etiqueta), remover a licença por seat, reduzir o seat no portal do fornecedor até a
   próxima data de cobrança da licença, remover a licença de pacote, revogar o acesso ao ERP (com a
   conta) e transferir a titularidade da licença da qual é titular; e todos os vínculos da pessoa
   continuam abertos.
2. **Given** uma pessoa com desligamento aberto, **When** o usuário abre a tela da pessoa,
   **Then** "Iniciar desligamento" não é oferecido e "Ver tarefas" mostra o desligamento existente;
   nenhum segundo desligamento é aberto, nem por pedido fora da interface.
3. **Given** uma tarefa pendente, **When** o Admin a marca como "executada", **Then** ela aparece
   resolvida com o nome de quem marcou e o momento.
4. **Given** uma tarefa pendente, **When** o Admin a marca como "não se aplica" sem justificativa,
   **Then** a marcação é recusada; com justificativa (ex.: "seat reatribuído a Maria"), ela é
   aceita e a justificativa fica registrada.
5. **Given** uma tarefa resolvida por engano num desligamento aberto, **When** o Admin a reabre,
   **Then** ela volta a pendente.
6. **Given** um usuário Viewer, **When** ele abre a tela da pessoa com desligamento aberto,
   **Then** vê o checklist e o andamento, mas não consegue abrir, marcar, atualizar, concluir nem
   cancelar.

---

### User Story 3 - Concluir o desligamento numa única operação (Priority: P1)

Com todas as tarefas resolvidas, o botão "Desligar" fica disponível. Ao clicar, o sistema, numa
única operação, devolve os ativos à reserva com motivo "desligamento", encerra as licenças e os
acessos da pessoa, libera os seats de pacote que ela usava e marca a pessoa como desligada no
Deckard. Se algo foi concedido à pessoa depois de o checklist ser gerado, "Desligar" é recusado e
o sistema mostra o que falta; "Atualizar checklist" acrescenta as tarefas novas sem perder as já
resolvidas.

**Why this priority**: sem a conclusão, o checklist é só uma lista; é a conclusão que deixa o
registro coerente com a realidade (nada aberto em nome de quem saiu).

**Independent Test**: com o checklist da história 2 todo resolvido, conceder um acesso novo à
pessoa, tentar "Desligar" (recusado, com o item listado), "Atualizar checklist", resolver a tarefa
nova e "Desligar"; conferir vínculos encerrados, ativo em reserva, disponível da licença de pacote
e pessoa desligada.

**Acceptance Scenarios**:

1. **Given** um desligamento com alguma tarefa pendente, **When** o usuário vê a tela, **Then** o
   botão "Desligar" fica indisponível; **And When** a conclusão é pedida por fora da interface,
   **Then** ela é recusada com a lista das tarefas pendentes.
2. **Given** um desligamento com todas as tarefas resolvidas e um acesso concedido à pessoa depois
   da geração do checklist, **When** o Admin clica em "Desligar", **Then** a operação é recusada,
   nada é alterado e o sistema lista o acesso novo como item sem tarefa.
3. **Given** a situação anterior, **When** o Admin clica em "Atualizar checklist", **Then** é
   acrescentada uma tarefa para o acesso novo e as tarefas já resolvidas continuam resolvidas, com
   o mesmo autor, momento e justificativa.
4. **Given** um desligamento com todas as tarefas resolvidas e nenhum item sem tarefa, **When** o
   Admin clica em "Desligar", **Then**, numa única operação: cada ativo com a pessoa tem o vínculo
   encerrado com motivo "desligamento" e vai para "em reserva"; cada concessão de licença e cada
   acesso aberto da pessoa é encerrado com motivo "desligamento"; a licença de pacote que ela usava
   volta a contar como disponível; a pessoa passa a constar como desligada; e o desligamento passa
   a concluído, com autor e momento.
5. **Given** que qualquer parte da conclusão falha, **When** a operação termina, **Then** nada foi
   alterado: nenhum vínculo encerrado, pessoa não desligada, desligamento ainda aberto.

---

### User Story 4 - Cancelar um desligamento e reativar uma pessoa desligada (Priority: P2)

Se a pessoa não sai, o Admin cancela o desligamento aberto; nenhum vínculo é alterado e o checklist
fica no histórico. Se uma pessoa desligada volta à empresa, o Admin a reativa no Deckard; isso não
acontece sozinho, nem quando a conta dela é reabilitada no Entra ID.

**Why this priority**: são situações reais, mas menos frequentes que o desligamento em si.

**Independent Test**: abrir e cancelar um desligamento e conferir vínculos inalterados; desligar
outra pessoa, reabilitá-la no Entra ID, sincronizar, conferir que continua desligada e reativá-la.

**Acceptance Scenarios**:

1. **Given** um desligamento aberto com tarefas resolvidas, **When** o Admin o cancela, **Then** o
   desligamento passa a cancelado, com autor e momento, os vínculos da pessoa permanecem como
   estavam e o checklist continua visível no histórico de desligamentos da pessoa.
2. **Given** uma pessoa com desligamento cancelado, **When** o Admin clica em "Iniciar desligamento"
   de novo, **Then** um novo desligamento é aberto com checklist gerado a partir do que está concedido
   naquele momento.
3. **Given** uma pessoa desligada no Deckard e desabilitada no Entra ID, **When** a conta é
   reabilitada no Entra ID e a sincronização roda, **Then** a pessoa aparece habilitada no Entra e
   continua desligada no Deckard.
4. **Given** uma pessoa desligada, **When** o Admin a reativa, **Then** ela deixa de constar como
   desligada, volta a poder receber ativos, licenças e acessos, e nenhum vínculo encerrado é
   reaberto.

---

### Edge Cases

- Item encerrado entre a geração do checklist e a conclusão (ex.: o Admin já registrou a devolução
  do notebook, ou a sincronização encerrou o Microsoft 365 removido no Entra): a tarefa continua no
  checklist e ainda precisa ser marcada; na conclusão, esse item não é encerrado de novo.
- Microsoft 365 atribuído à pessoa no Entra depois da geração do checklist: a sincronização abre a
  concessão; o item fica sem tarefa e "Desligar" é recusado até "Atualizar checklist".
- Pessoa sem nada concedido: o checklist é gerado vazio e "Desligar" fica disponível de imediato.
- Ativo com a pessoa em estado "em reparo": a tarefa é "recolher o ativo"; na conclusão o vínculo é
  encerrado com motivo "desligamento" e o ativo permanece "em reparo", sem detentor.
- Licença concedida a um ativo da pessoa (ex.: OEM do notebook): não gera tarefa; ela segue o ativo.
- Licença de pacote (cobrança "incluída em pacote"): gera só "remover a licença"; não há seat a
  reduzir no fornecedor. Licença de custo fixo: idem.
- Licença por seat sem próxima data de cobrança registrada (possível em licença vinda do Entra): a
  tarefa de reduzir o seat é gerada sem prazo e indicada como "sem data de cobrança".
- Licença compartilhada concedida à pessoa: gera "remover a licença", como as demais.
- Microsoft 365 encerrado pelo "Desligar" mas ainda atribuído no Entra ID (ex.: tarefa marcada
  "não se aplica" para manter a caixa de correio): a próxima sincronização abre a concessão de novo
  para a pessoa desligada, refletindo o tenant; o aviso pertence à feature 005.
- Microsoft 365 do marketplace com seat removido: o "Desligar" não altera a quantidade; ela cai
  quando a sincronização trouxer a nova quantidade comprada.
- Licença manual por seat com quantidade já reduzida pelo Admin antes do "Desligar" e tarefa
  marcada "executada": a quantidade cai mais 1. Para evitar isso, o Admin não edita a quantidade
  antes da conclusão; o checklist avisa disso na tarefa de reduzir seat.
- Licença manual por seat cuja concessão o Admin encerrou à mão antes do "Desligar", com a tarefa
  "reduzir seat" marcada "executada": a quantidade cai 1 na conclusão, como se a concessão tivesse
  sido encerrada por ela (FR-022a).
- Pessoa titular de licença desativada: não gera tarefa de transferência; só licenças ativas geram.
- Tarefa de transferência marcada "executada": o sistema não confere se o titular mudou; a marcação
  é o registro de que alguém a executou. Marcada "não se aplica" (ex.: licença será cancelada), a
  pessoa continua titular e o aviso de titular desligado pertence à feature 005.
- Nova concessão, entrega ou acesso à pessoa durante o desligamento aberto: aceita (a pessoa ainda
  não saiu); gera item sem tarefa, que bloqueia "Desligar" até "Atualizar checklist".
- Entrega de ativo, concessão de licença ou acesso a pessoa desligada: recusados com mensagem.
- Abertura de desligamento para pessoa já desligada (ex.: com Microsoft 365 reaberto pela
  sincronização): recusada; o Admin reativa a pessoa antes de abrir um novo desligamento.
- Acesso a pessoa desabilitada no Entra ID: aceito (sinalizar, não bloquear).
- Acesso a sistema desativado ou a pessoa manual desativada: recusado.
- Desativação de sistema com acesso aberto de pessoa em desligamento aberto: recusada como qualquer
  outra (FR-002); o Admin revoga o acesso antes, e a tarefa "revogar o acesso" continua exigindo
  marcação.
- Registro de período passado de ativo (001, vínculo retroativo) para pessoa desligada: aceito; é
  histórico, não item concedido, e não é alcançado pela recusa de FR-030.
- Duas pessoas tentando abrir desligamento para a mesma pessoa ao mesmo tempo: só um desligamento
  aberto resulta.
- Tentativa de marcar, atualizar, concluir ou cancelar um desligamento já concluído ou cancelado:
  recusada.
- Data de início de acesso no futuro, ou revogação com data anterior ao início: recusadas.
- Acesso lançado errado: revogado com motivo "correção"; permanece no histórico identificado como
  correção e fora do uso passado da pessoa.
- Pessoa removida do Entra ID durante o desligamento (tratada como desabilitada pela 001): o
  desligamento continua normalmente.

## Requirements *(mandatory)*

### Functional Requirements

**Catálogo de sistemas**

- **FR-001**: O Admin MUST poder cadastrar, editar e desativar sistemas de acesso, com nome
  (obrigatório e único entre os sistemas), descrição e observações. Sistemas MUST NOT ser
  excluídos.
- **FR-002**: Desativar um sistema com acessos abertos MUST ser recusado, inclusive fora da
  interface, com a lista desses acessos (pessoa e conta); o Deckard MUST NOT encerrar acessos em
  massa na desativação (constitution V). Sistema desativado MUST NOT receber novos acessos e MUST
  poder ser reativado.

**Acessos**

- **FR-003**: O Admin MUST poder conceder a uma pessoa acesso a um sistema ativo, informando o
  identificador da conta (obrigatório) e a data de início (padrão: hoje; passado aceito; futuro
  recusado), e observações.
- **FR-004**: Uma pessoa MUST ter no máximo um acesso aberto por sistema, inclusive fora da
  interface, e acessos da mesma pessoa ao mesmo sistema MUST NOT ter períodos sobrepostos.
- **FR-005**: O Admin MUST poder revogar um acesso aberto com data de fim (não anterior ao início,
  não futura) e motivo. Os motivos MUST ser: revogação, desligamento e correção.
- **FR-006**: Acessos MUST NOT ser apagados nem ter a data de início alterada. Cada acesso MUST
  registrar autor e momento da concessão e da revogação. Acesso revogado como "correção" MUST
  permanecer no histórico, identificado como correção, e MUST NOT aparecer como uso real.
- **FR-007**: Concessão de acesso MUST ser recusada para sistema desativado, pessoa manual
  desativada e pessoa desligada no Deckard (esta última, regra geral de FR-030), e MUST ser aceita
  para pessoa desabilitada no Entra ID.
- **FR-008**: A tela da pessoa MUST exibir os acessos dela, abertos e passados, com sistema, conta,
  período e motivo. O catálogo MUST exibir, para cada sistema, quantos acessos abertos ele tem e
  quem os tem.

**Abertura do desligamento e checklist**

- **FR-009**: Na tela da pessoa sem desligamento aberto, o Admin MUST abrir o desligamento por uma
  ação explícita, "Iniciar desligamento", com confirmação. Com desligamento aberto, "Iniciar
  desligamento" MUST NOT ser oferecido e "Ver tarefas" MUST levar ao checklist, para Admin e Viewer,
  até o desligamento ser concluído ou cancelado; ver o checklist MUST NOT abrir desligamento. Uma
  pessoa MUST ter no máximo um desligamento aberto, inclusive fora da interface e sob pedidos
  simultâneos (o pedido de abertura com um desligamento aberto devolve o existente). Para pessoa
  desligada no Deckard, nem "Iniciar desligamento" nem "Ver tarefas" MUST ser oferecidos e a
  abertura de desligamento MUST ser recusada, inclusive fora da interface, com mensagem indicando
  reativar a pessoa antes (FR-027).
- **FR-010**: Ao abrir o desligamento, o sistema MUST gerar uma tarefa para cada item concedido à
  pessoa naquele momento:
  - "Recolher o ativo" para cada vínculo de ativo aberto, com etiqueta, tipo e modelo;
  - "Remover a licença" para cada concessão de licença aberta à pessoa;
  - "Reduzir o seat no portal do fornecedor", adicional, para cada concessão de licença com
    cobrança por seat, com prazo igual à próxima data de cobrança da licença (ou sem prazo, quando
    a licença não a tem);
  - "Revogar o acesso" para cada acesso aberto, com sistema e conta;
  - "Transferir a titularidade" para cada licença ativa da qual a pessoa é titular.
- **FR-011**: Abrir o desligamento, gerar ou atualizar o checklist e resolver tarefas MUST NOT
  encerrar, alterar nem criar nenhum vínculo, concessão ou acesso.
- **FR-012**: O desligamento MUST registrar autor e momento da abertura e o momento da última
  geração do checklist.

**Resolução das tarefas**

- **FR-013**: Cada tarefa MUST estar pendente, executada ou "não se aplica". "Não se aplica" MUST
  exigir justificativa não vazia, inclusive fora da interface.
- **FR-014**: Cada resolução MUST registrar quem resolveu e quando.
- **FR-015**: O Admin MUST poder reabrir uma tarefa resolvida enquanto o desligamento estiver
  aberto; ela volta a pendente.
- **FR-016**: O checklist MUST exibir, para cada tarefa, o tipo, o item referenciado, o prazo
  quando houver, a situação, a justificativa, o autor e o momento da resolução, e se o item
  referenciado ainda está aberto; e MUST exibir o andamento (resolvidas / total). A tarefa de
  reduzir seat de licença manual MUST avisar que a quantidade será reduzida no "Desligar" e não
  deve ser editada antes.

**Atualização do checklist**

- **FR-017**: "Atualizar checklist" MUST acrescentar tarefas para os itens concedidos à pessoa que
  ainda não têm tarefa (segundo as regras de FR-010) e MUST NOT alterar, remover nem reabrir
  nenhuma tarefa existente.

**Conclusão ("Desligar")**

- **FR-018**: "Desligar" MUST ficar disponível na interface somente quando todas as tarefas estão
  resolvidas.
- **FR-019**: A conclusão MUST ser recusada, inclusive fora da interface, quando houver tarefa
  pendente ou item concedido à pessoa sem tarefa correspondente; a recusa MUST listar as tarefas
  pendentes e os itens sem tarefa, e MUST NOT alterar nada.
- **FR-020**: A conclusão MUST registrar a data efetiva do desligamento (padrão: hoje; futuro
  recusado; não anterior ao início de nenhum item a encerrar).
- **FR-021**: A conclusão MUST, numa única operação em que tudo acontece ou nada acontece:
  - encerrar cada vínculo de ativo aberto da pessoa com motivo "desligamento" e levar o ativo a
    "em reserva" (o ativo "em reparo" permanece "em reparo", sem detentor);
  - encerrar cada concessão de licença aberta à pessoa com motivo "desligamento", inclusive as
    vindas do Entra ID (única exceção à 003 FR-030);
  - reduzir a quantidade das licenças manuais por seat conforme FR-022a;
  - encerrar cada acesso aberto da pessoa com motivo "desligamento";
  - marcar a pessoa como desligada no Deckard, com a data efetiva;
  - marcar o desligamento como concluído, com autor e momento.
- **FR-022**: Licenças liberadas pela conclusão MUST voltar a contar como disponíveis, inclusive as
  de pacote; nenhuma licença MUST ser desativada pela conclusão.
- **FR-022a**: Para cada tarefa "reduzir seat" do desligamento marcada como executada, de licença
  por seat cadastrada manualmente, a conclusão MUST reduzir em 1 a quantidade da licença (nunca
  abaixo de 0), **mesmo que a concessão já tenha sido encerrada antes da conclusão**: o que dispara
  a redução é a marcação da tarefa, não o encerramento da concessão. Com "não se aplica", a
  quantidade MUST NOT mudar. A quantidade de
  licença vinda do Entra ID MUST NOT ser alterada pela conclusão; ela continua vindo da
  sincronização.
- **FR-022b**: O Deckard MUST NUNCA alterar nada fora do próprio registro: nenhuma remoção em Entra
  ID, marketplace ou portal de fornecedor. Essas ações são do gerente de TI e são registradas nas
  tarefas.
- **FR-023**: Itens já encerrados antes da conclusão MUST NOT ser alterados por ela; as tarefas
  deles continuam exigindo resolução.
- **FR-024**: "Desligamento" MUST ser motivo de encerramento de vínculo de ativo, de concessão de
  licença e de acesso.

**Cancelamento e reativação**

- **FR-025**: O Admin MUST poder cancelar um desligamento aberto. O cancelamento MUST registrar
  autor e momento e MUST NOT alterar nenhum vínculo, concessão, acesso nem tarefa.
- **FR-026**: Desligamento concluído ou cancelado MUST NOT aceitar mais nenhuma alteração.
- **FR-027**: O Admin MUST poder reativar uma pessoa desligada. A reativação MUST registrar autor e
  momento e MUST NOT reabrir nenhum vínculo, concessão ou acesso.

**Sincronização com o Entra ID**

- **FR-028**: A situação "desligada no Deckard" MUST ser independente da situação "desabilitada no
  Entra ID": a sincronização MUST NOT desfazer um desligamento nem abrir, concluir ou cancelar
  desligamentos, e a pessoa reabilitada no Entra ID MUST continuar desligada até a reativação
  (FR-027).
- **FR-029**: Concessão de Microsoft 365 encerrada pela sincronização durante um desligamento
  aberto MUST NOT resolver a tarefa correspondente; ela continua exigindo marcação.

**Regras sobre pessoa desligada e consultas**

- **FR-030**: Entrega de ativo, concessão de licença e concessão de acesso a pessoa desligada MUST
  ser recusadas, inclusive fora da interface, com mensagem explicando o motivo. A sincronização
  continua refletindo o Entra ID para ela (003 FR-029).
- **FR-031**: A tela da pessoa MUST exibir se ela está desligada (com a data efetiva), o
  desligamento aberto, quando houver, e os desligamentos concluídos e cancelados, com seus
  checklists.
- **FR-032**: A lista de pessoas MUST indicar as pessoas desligadas e as que têm desligamento
  aberto, e MUST permitir filtrar por essas situações.

**Acesso e idioma**

- **FR-033**: Toda alteração desta feature MUST exigir o papel Admin. Viewer consulta catálogo,
  acessos e desligamentos e não altera nada.
- **FR-034**: Toda a interface desta feature MUST estar em português (pt-BR).

### Key Entities

- **Sistema de acesso**: sistema em que pessoas têm conta e que não é licença controlada. Nome
  (único), descrição, observações, situação (ativo/desativado).
- **Acesso**: período em que uma pessoa teve conta num sistema. Pessoa, sistema, identificador da
  conta, observações, início, fim, motivo do fim, autor e momento da concessão e da revogação.
  Append-only.
- **Desligamento**: processo de saída de uma pessoa. Pessoa, situação (aberto, concluído,
  cancelado), data efetiva (quando concluído), autor e momento da abertura, da última geração do
  checklist, da conclusão ou do cancelamento.
- **Tarefa de desligamento**: item do checklist. Tipo (recolher ativo, remover licença, reduzir
  seat, revogar acesso, transferir titularidade), referência a exatamente um item (vínculo de
  ativo, concessão de licença, acesso ou licença da qual a pessoa é titular), prazo (reduzir seat),
  situação (pendente, executada, não se aplica), justificativa, autor e momento da resolução.
- **Pessoa**: a da 001, acrescida da situação "desligada no Deckard" e da data efetiva.
- **Vínculo de ativo**, **Concessão de licença**, **Licença**: os das features 001 e 003.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Com os dados de teste carregados, para uma pessoa com ativos, licenças, acessos e
  titularidades, 100% dos itens concedidos a ela aparecem como tarefa no checklist gerado.
- **SC-002**: Depois de "Desligar", a pessoa tem zero ativos, licenças e acessos abertos no
  Deckard, e cada licença manual por seat com seat removido tem a quantidade reduzida em 1.
- **SC-003**: Em 100% das tentativas de concluir com tarefa pendente ou item sem tarefa, pela
  interface ou fora dela, nada é alterado e o usuário vê a lista do que falta.
- **SC-004**: O Admin conduz o desligamento de uma pessoa típica (até 10 itens), da abertura à
  conclusão, registrando as marcações, em menos de 10 minutos de uso do sistema (sem contar o tempo
  das ações fora dele).
- **SC-005**: Um usuário responde "a que sistemas a pessoa X tem acesso, com qual conta" em menos
  de 30 segundos a partir da lista de pessoas.
- **SC-006**: Para qualquer desligamento concluído, um usuário responde "quem resolveu cada tarefa,
  quando e por quê, quando não se aplicou" a partir da tela da pessoa.

## Assumptions

- A feature é construída e validada apenas no ambiente de desenvolvimento, com dados de teste.
  Publicação em produção, conferência e carga dos dados reais ficam para a feature 006.
- "Licença cobrada por seat" é a licença com modelo de cobrança "por seat" da 003 (FR-006); só ela
  gera a tarefa adicional de reduzir o seat. Licenças "incluída em pacote" e "custo fixo" geram só
  "remover a licença", e o seat de pacote é liberado pelo encerramento da concessão.
- Tarefas são registros de ações feitas pelo gerente de TI fora do sistema (portal do fornecedor,
  marketplace, Entra ID, ERP); o Deckard não executa nada em sistemas externos e não confere se a
  ação foi feita.
- "Executada" na tarefa de transferência de titularidade significa que o Admin já alterou o
  titular na licença (pela edição da 003); a conclusão não altera titularidade.
- Licenças concedidas a ativos (inclusive os que estão com a pessoa) não geram tarefa; seguem o
  ativo.
- A reativação de pessoa desligada é uma ação simples do Admin, sem checklist de readmissão.
- A pessoa desligada continua aparecendo nas listas e nos históricos; desligar não desativa nem
  exclui a pessoa.
- Avisos sobre titular desligado e sobre conta desabilitada no Entra sem desligamento aberto
  pertencem à feature 005.
- Escala: ~30 pessoas, ~40 ativos, 1–3 usuários; nenhum requisito de desempenho além de respostas
  imediatas na percepção do usuário.
