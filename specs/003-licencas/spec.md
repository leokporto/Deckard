# Feature Specification: Licenças

**Feature Branch**: `spec003-licences`

**Created**: 2026-10-30

**Status**: Draft

**Input**: User description: "003-licencas — Gestão das licenças de software da empresa, sobre as
pessoas e ativos da feature 001. Modelos heterogêneos (Microsoft 365 por plano, Windows OEM preso à
máquina, Windows Server Datacenter por core, Visual Studio subscription com titular e restrita a
dev/teste, pacote de benefícios de parceiro com licenças filhas, licenças compartilhadas, SaaS por
seat). Licença concedida a pessoa ou a ativo, nunca aos dois; métricas por pessoa, dispositivo, core
e compartilhada; pacotes de um nível com validade herdada; cobrança incluída em pacote, custo fixo
ou por seat; titular e restrição a dev/teste; disponibilidade calculada das concessões abertas,
sobrealocação permitida e sinalizada; histórico de concessões imutável; desativar ativo encerra suas
licenças. Microsoft 365 vem do Entra ID na mesma sincronização das pessoas, idempotente. Consultas:
árvore de licenças, detalhe de pacote, licenças na tela da pessoa e do ativo. Construída e validada
só em desenvolvimento, com dados de teste; produção e dados reais ficam para a 006."

## Clarifications

### Session 2026-10-30

- Q: A métrica limita o tipo de alvo da concessão? → A: Sim. Por pessoa → só pessoa; por
  dispositivo e por core → só ativo; compartilhada → pessoa ou ativo. A Visual Studio subscription
  usada em servidores de teste é cadastrada por dispositivo, com a pessoa como titular.
- Q: Licença OEM pode ser concedida a outro ativo depois que a concessão termina? → A: Não. Fica
  presa ao primeiro ativo; quando o ativo é desativado, a licença é desativada junto.
- Q: O que acontece com as licenças de um ativo desativado ou perdido? → A: Depende da licença. Nos
  dois casos as concessões abertas do ativo são encerradas. Licença OEM deixa de existir
  (desativada, fica só no histórico), porque veio com a máquina. As demais (volume, por core,
  antivírus de endpoint, benefício de parceiro) voltam a ficar disponíveis para outro ativo.

### Session 2026-10-30 (clarify)

- Q: Quando um mesmo plano Microsoft 365 tem parte das unidades vindas do pacote de parceiro e
  parte compradas à parte, como o Deckard representa isso? → A: Uma licença por plano; o Admin
  escolhe um único pacote de origem (ou nenhum) e registra a divisão nas observações.
- Q: Um servidor virtual hospedado num servidor físico licenciado por core (ex.: Windows Server
  Datacenter) aparece coberto por essa licença? → A: Sim. Concede-se só ao servidor físico; a tela
  do servidor virtual mostra, à parte, as licenças por core do hospedeiro como "coberta pelo
  hospedeiro", sem consumir nada.
- Q: Depois que uma licença tem concessões abertas, o Admin pode mudar a métrica ou a origem dela?
  → A: Não. Métrica e origem só podem ser alteradas enquanto a licença não tem concessão aberta;
  com concessão aberta, a alteração é recusada com mensagem explicando o motivo.
- Q: Contas Viewer veem custo, contrato e link do portal do fornecedor? → A: Sim. Viewer vê todos
  os campos (regra da 001); só não altera.

### Session 2026-10-30 (analyze)

- Q: Encerrar várias concessões de uma vez fora do desligamento conflita com o princípio V? → A:
  Não. São consequência de uma decisão sobre um único item: desativar uma licença (inclusive
  compartilhada) encerra as concessões dela para todos; desativar ou perder um ativo encerra as
  concessões dele, a OEM deixa de existir e as demais (ex.: antivírus) voltam a ficar disponíveis;
  plano Microsoft 365 descontinuado ou expirado no tenant encerra as concessões de quem o tinha.

## Relação com a feature 001

Esta feature usa as pessoas, os ativos e a sincronização da
[001-pessoas-ativos](../001-pessoas-ativos/spec.md) e acrescenta comportamento a eles. Nenhuma regra
da 001 é revogada:

| Item da 001 | Acréscimo nesta feature |
|---|---|
| Mudança de estado do ativo para "desativado" ou "perdido" (FR-020) | Encerra também as concessões de licença abertas do ativo e desativa as licenças OEM dele, na mesma operação (FR-024, FR-026) |
| Sincronização com o Entra ID (FR-005, FR-006, FR-010, FR-011) | Passa a trazer também os planos Microsoft 365 e quem tem cada um; o resumo inclui as alterações de licenças (FR-027 a FR-032) |
| Tela da pessoa (FR-029, FR-030) | Mostra as licenças concedidas a ela e as licenças das quais é titular (FR-036) |
| Tela do ativo (FR-028) | Mostra as licenças concedidas a ele (FR-037) |

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Cadastrar licenças e conceder a pessoas e ativos (Priority: P1)

O Admin cadastra cada licença que a empresa possui, com a métrica que a rege (por pessoa, por
dispositivo, por core ou compartilhada), a quantidade comprada, a origem, a vigência, o custo e o
modelo de cobrança. Depois concede a licença a quem a usa: uma pessoa ou um ativo. A cada concessão
o sistema mostra quanto foi consumido e quanto ainda está disponível. Conceder além da quantidade é
aceito e fica sinalizado. Encerrar uma concessão exige um motivo; nada é apagado.

**Why this priority**: é o que substitui a planilha. Sem cadastro e concessão não existe consumo,
disponibilidade nem nenhuma das consultas.

**Independent Test**: cadastrar uma licença por pessoa com quantidade 2, uma por core para um
servidor e uma compartilhada; conceder, encerrar e conceder de novo; conferir consumo, disponível,
sinal de sobrealocação e histórico após cada passo.

**Acceptance Scenarios**:

1. **Given** uma licença por pessoa com quantidade 2 e nenhuma concessão, **When** o Admin a
   concede a duas pessoas, **Then** o consumo passa a 2 e o disponível a 0.
2. **Given** a mesma licença com disponível 0, **When** o Admin a concede a uma terceira pessoa,
   **Then** a concessão é registrada, o disponível passa a -1 e a licença aparece sinalizada como
   sobrealocada.
3. **Given** uma licença por core com quantidade 16, **When** o Admin a concede a um servidor
   informando 16 cores, **Then** o consumo passa a 16 e o disponível a 0; concedida a outro
   servidor com 8 cores, o disponível passa a -8 e a licença fica sinalizada.
4. **Given** uma licença compartilhada, **When** o Admin a concede a três pessoas, **Then** a
   licença mostra as três pessoas que a usam e nenhum valor de disponível.
5. **Given** uma concessão aberta, **When** o Admin a encerra com motivo e data, **Then** ela
   continua no histórico com data de fim e motivo, e o disponível volta a subir.
6. **Given** uma concessão aberta da licença L para a pessoa P, **When** o Admin tenta conceder L
   a P de novo, **Then** a operação é recusada indicando a concessão já aberta.
7. **Given** um formulário de concessão, **When** o Admin tenta informar ao mesmo tempo uma pessoa
   e um ativo, ou nenhum dos dois, **Then** a operação é recusada.
8. **Given** uma concessão lançada para o alvo errado, **When** o Admin a encerra como "correção",
   **Then** ela permanece no histórico identificada como correção e deixa de contar no consumo.
9. **Given** uma conta Viewer, **When** ela tenta cadastrar, editar, conceder ou encerrar,
   **Then** a ação é recusada.
10. **Given** uma licença por pessoa, **When** o Admin tenta concedê-la a um notebook, **Then** a
    operação é recusada; o mesmo vale para licença por dispositivo ou por core concedida a pessoa.
11. **Given** um notebook com Windows OEM e antivírus por dispositivo, **When** o Admin o marca
    como desativado ou perdido, **Then** as duas concessões são encerradas com o motivo
    correspondente, a licença OEM é desativada e a de antivírus volta a ter uma unidade
    disponível para outro ativo.
12. **Given** uma licença OEM já concedida ao notebook N1, **When** o Admin tenta concedê-la ao
    notebook N2, **Then** a operação é recusada.

---

### User Story 2 - Licenças Microsoft 365 vindas do Entra ID (Priority: P1)

Na sincronização que já traz as pessoas, o sistema traz também os planos Microsoft 365 contratados
(com a quantidade comprada) e quem tem cada plano. O Admin não edita a quantidade nem as concessões
vindas do Entra, mas completa o que o Entra não sabe: pacote de origem, modelo de cobrança, datas,
custo e observações.

**Why this priority**: o Microsoft 365 é a maior parte das licenças da empresa e mudar quem tem o
quê à mão seria trabalho dobrado e fonte de divergência com o Entra.

**Independent Test**: com planos e atribuições de teste no Entra ID, sincronizar e conferir
licenças e concessões; alterar uma atribuição no Entra e sincronizar de novo; sincronizar uma
terceira vez sem mudanças e verificar que nada foi alterado.

**Acceptance Scenarios**:

1. **Given** um plano contratado no Entra ID que ainda não existe no Deckard, **When** o Admin
   sincroniza, **Then** a licença é criada com nome amigável, quantidade igual à comprada no Entra
   e origem "assinatura", e cada pessoa que tem o plano recebe uma concessão aberta.
2. **Given** uma pessoa que perdeu o plano no Entra ID, **When** o Admin sincroniza, **Then** a
   concessão dela é encerrada com motivo "sincronização" e permanece no histórico.
3. **Given** uma licença vinda do Entra, **When** o Admin abre a edição, **Then** quantidade, nome
   e concessões aparecem somente leitura, e pacote de origem, cobrança, datas, custo e observações
   são editáveis.
4. **Given** o Admin preencheu pacote de origem, custo e próxima cobrança de uma licença vinda do
   Entra, **When** o Admin sincroniza, **Then** esses campos permanecem como estavam.
5. **Given** uma sincronização acabou de rodar, **When** o Admin sincroniza de novo sem mudanças
   no Entra ID, **Then** o resumo mostra zero alterações em pessoas e em licenças e nenhum dado
   muda.
6. **Given** o Entra ID indisponível no meio da sincronização, **When** ela falha, **Then** nem
   pessoas nem licenças são alteradas parcialmente.

---

### User Story 3 - Pacotes e validade efetiva (Priority: P2)

O Admin cadastra um pacote (ex.: benefícios de parceiro) com a sua vigência e coloca dentro dele as
licenças que ele contém. Licença filha sem validade própria passa a valer até a validade do pacote.
O detalhe do pacote mostra, para cada licença filha, quem a usa e quantas estão livres, para que o
Admin saiba o que é afetado se o pacote não for renovado.

**Why this priority**: o pacote decide a validade de várias licenças de uma vez; é a pergunta
"o que para de funcionar se não renovarmos?". Depende da história 1 ter licenças e concessões.

**Independent Test**: cadastrar um pacote com validade, três licenças filhas (uma com validade
própria), conceder duas delas e abrir o detalhe do pacote; alterar a validade do pacote e conferir
a validade efetiva das filhas.

**Acceptance Scenarios**:

1. **Given** um pacote com validade 30/06 e uma licença filha sem validade própria, **When** o
   usuário vê a licença filha, **Then** a validade efetiva exibida é 30/06, identificada como
   herdada do pacote.
2. **Given** uma licença filha com validade própria 31/03, **When** o pacote tem validade 30/06,
   **Then** a validade efetiva da filha é 31/03.
3. **Given** um pacote com licenças filhas concedidas, **When** o usuário abre o detalhe do
   pacote, **Then** vê cada licença filha, quem usa cada uma (pessoa ou ativo, desde quando) e
   quantas estão livres.
4. **Given** uma licença que já é filha de um pacote, **When** o Admin tenta usá-la como pacote
   de outra licença, **Then** a operação é recusada (um único nível).
5. **Given** um pacote, **When** o Admin tenta concedê-lo diretamente a uma pessoa ou ativo,
   **Then** a operação é recusada; concede-se cada licença filha.

---

### User Story 4 - Ver as licenças em árvore, na pessoa e no ativo (Priority: P2)

Qualquer usuário com acesso vê a lista de licenças em árvore, com os pacotes expansíveis, e para
cada licença o consumo, o disponível, a validade efetiva e a próxima cobrança. Na tela da pessoa vê
as licenças concedidas a ela e as licenças das quais ela é titular; na tela do ativo, as licenças
concedidas a ele.

**Why this priority**: são as consultas que respondem "quanto temos, quanto sobra, quando vence"
e "o que esta pessoa ou máquina usa". Dependem das histórias 1 a 3.

**Independent Test**: com licenças avulsas, um pacote com filhas, concessões a pessoas e ativos e
uma licença com titular, abrir a lista, a tela de uma pessoa e a de um ativo e conferir os valores.

**Acceptance Scenarios**:

1. **Given** licenças avulsas e um pacote com filhas, **When** o usuário abre a lista, **Then** vê
   os pacotes recolhidos com as filhas visíveis ao expandir, e para cada licença métrica, consumo,
   disponível, validade efetiva e próxima cobrança.
2. **Given** uma licença sobrealocada, **When** ela aparece na lista, **Then** está sinalizada.
3. **Given** uma pessoa com duas licenças concedidas e titular de uma terceira, **When** o
   usuário abre a tela dela, **Then** vê as duas concessões (com início) e, em seção separada, a
   licença da qual é titular com os alvos que dependem dela.
4. **Given** um servidor com licença por core e licença restrita a desenvolvimento e teste,
   **When** o usuário abre a tela do servidor, **Then** vê as duas, com os cores consumidos e a
   indicação da restrição.
5. **Given** um servidor físico com Windows Server Datacenter concedido e dois servidores
   virtuais hospedados nele, **When** o usuário abre a tela de um dos virtuais, **Then** vê a
   licença Datacenter como "coberta pelo hospedeiro", e o consumo da licença continua sendo só os
   cores do servidor físico.
6. **Given** uma pessoa ou ativo com concessões já encerradas, **When** o usuário abre a tela,
   **Then** vê também as concessões passadas, com período e motivo do fim.

---

### User Story 5 - Licenças cobradas por seat (Priority: P3)

Para SaaS cobrado por seat, o Admin registra a quantidade de seats pagos e a próxima data de
cobrança. Quando um seat é liberado, a lista mostra que há seats pagos sem dono e quando será a
próxima cobrança, porque liberar o seat no Deckard não reduz a cobrança: é preciso reduzir a
quantidade no portal do fornecedor, cujo link fica na licença.

**Why this priority**: evita o custo concreto de pagar seats sem uso, mas é um subconjunto da
história 1 com campos a mais. O aviso automático pertence à feature 005.

**Independent Test**: cadastrar uma licença por seat com 5 seats, conceder a 5 pessoas, encerrar
uma concessão e conferir a lista; reduzir a quantidade para 4 e conferir de novo.

**Acceptance Scenarios**:

1. **Given** uma licença por seat com 5 seats e 5 concessões, **When** o Admin encerra uma
   concessão, **Then** a lista mostra 1 seat pago sem dono e a próxima data de cobrança.
2. **Given** o Admin reduziu a quantidade no portal do fornecedor, **When** ele altera a
   quantidade da licença para 4, **Then** a licença deixa de mostrar seat pago sem dono.
3. **Given** uma licença por seat, **When** o Admin a abre, **Then** vê o link do portal do
   fornecedor.

---

### Edge Cases

- Ativo desativado ou perdido com licenças concedidas: as concessões abertas do ativo são
  encerradas na mesma operação, com motivo "desativação do ativo" ou "perda do ativo". Licenças
  OEM do ativo são desativadas junto; as demais voltam a ficar disponíveis. A mudança de estado
  não é recusada por causa delas.
- Ativo enviado para reparo: as concessões de licença permanecem abertas.
- Ativo perdido que é encontrado: as licenças não-OEM são concedidas de novo pelo Admin; a licença
  OEM, desativada, não volta sozinha (o Admin a reativa, o que a deixa presa ao mesmo ativo).
- Licença OEM cuja concessão foi encerrada por "remoção": não pode ser concedida a outro ativo,
  só ao mesmo. Se a concessão foi encerrada como "correção" (lançada no ativo errado), a licença
  pode ser concedida ao ativo certo, que passa a ser o ativo dela.
- Concessão a alvo de tipo incompatível com a métrica (ex.: licença por pessoa a um notebook):
  recusada.
- Concessão a pessoa desabilitada no Entra ID: permitida (sinalizar, não bloquear); o aviso
  pertence à feature 005.
- Concessão a pessoa manual desativada, ou a ativo desativado ou perdido: recusada.
- Concessão de licença vencida ou de licença desativada: licença vencida pode ser concedida e
  aparece com a validade vencida; licença desativada não pode ser concedida.
- Licença por core concedida a ativo com quantidade de cores registrada: o número de cores é
  sugerido; o Admin pode informar outro valor. Ativo sem cores registradas: o Admin informa.
  Unidades zero ou negativas são recusadas.
- Servidor virtual sem hospedeiro informado, ou com hospedeiro sem licença por core: a seção
  "coberta pelo hospedeiro" fica vazia. Concessão por core feita diretamente ao servidor virtual
  continua permitida e consome normalmente.
- Licença restrita a desenvolvimento e teste concedida a servidor de produção: permitida; o aviso
  pertence à feature 005.
- Titular desabilitado no Entra ID ou desligado: a licença continua com o titular registrado; o
  aviso pertence à feature 005 e a transferência de titularidade no desligamento, à 004.
- Licença filha sem validade própria em pacote sem validade: validade efetiva vazia (sem
  vencimento).
- Métrica ou origem lançada errada em licença que já tem concessões: o Admin encerra as concessões
  como "correção", corrige a licença e concede de novo.
- Quantidade reduzida abaixo do consumo atual: permitida; a licença passa a aparecer sobrealocada.
- Data de concessão no passado: aceita. Data futura: recusada. Encerramento com data anterior ao
  início: recusado. Duas concessões da mesma licença ao mesmo alvo com períodos sobrepostos:
  recusadas.
- Plano Microsoft 365 que deixa de existir no tenant: a licença é desativada pela sincronização e
  suas concessões abertas são encerradas com motivo "sincronização"; o registro e o histórico
  permanecem.
- Plano Microsoft 365 atribuído a conta que não é pessoa no Deckard (ex.: conta convidada): a
  atribuição é ignorada.
- Pessoa reabilitada ou que recebe o plano de novo no Entra ID: a sincronização abre uma concessão
  nova; a anterior, encerrada, não é reaberta.
- Planos gratuitos ou de avaliação que aparecem no tenant são tratados como qualquer outro plano.
- Plano Microsoft 365 com parte das unidades vinda de um pacote e parte comprada à parte: continua
  sendo uma única licença, com um único pacote de origem (ou nenhum) escolhido pelo Admin; a
  divisão fica registrada nas observações.
- Admin tenta editar quantidade, nome ou concessão de licença vinda do Entra, inclusive fora da
  interface: recusado.
- Admin tenta encerrar manualmente uma concessão vinda do Entra: recusado; ela só é encerrada pela
  sincronização.
- Pacote com licenças filhas ativas não pode ser desativado; o Admin desativa ou move as filhas
  antes. Desativar uma licença avulsa ou filha encerra as concessões abertas dela na mesma
  operação, com motivo "desativação da licença" (exceto licenças vindas do Entra, desativadas só
  pela sincronização).
- Licença com cobrança "incluída em pacote" sem pacote informado: recusada.

## Requirements *(mandatory)*

### Functional Requirements

**Cadastro de licenças**

- **FR-001**: O Admin MUST poder cadastrar, editar e desativar licenças. Licenças MUST NOT ser
  excluídas.
- **FR-002**: Cada licença MUST ter nome (obrigatório), fornecedor, tipo (licença ou pacote),
  métrica, quantidade, origem, modelo de cobrança, início e fim de vigência, custo e
  periodicidade do custo, contrato, link do portal do fornecedor, observações, titular
  (opcional) e indicação de restrição a desenvolvimento e teste.
- **FR-003**: As métricas MUST ser: por pessoa, por dispositivo, por core e compartilhada.
  Licença compartilhada não exige quantidade.
- **FR-004**: A métrica MUST definir o tipo de alvo das concessões: por pessoa → só pessoa; por
  dispositivo e por core → só ativo; compartilhada → pessoa ou ativo. Concessão a alvo de outro
  tipo MUST ser recusada.
- **FR-005**: As origens MUST ser: OEM, varejo, volume, assinatura, benefício de parceiro e
  Visual Studio subscription. Licença de origem OEM MUST ter métrica por dispositivo ou por core.
- **FR-005a**: Alterar a métrica ou a origem de uma licença com concessão aberta MUST ser recusado,
  com mensagem explicando que é preciso encerrar as concessões antes. Sem concessão aberta, a
  alteração é aceita.
- **FR-006**: Os modelos de cobrança MUST ser: incluída em pacote, custo fixo e por seat. Licença
  por seat cadastrada manualmente MUST registrar a próxima data de cobrança; na licença vinda do
  Entra ID ela é opcional até o Admin preenchê-la. "Incluída em pacote" MUST exigir um pacote
  informado.
- **FR-007**: O titular, quando informado, MUST ser uma pessoa. Ele indica de quem a licença
  depende e não consome a licença.

**Pacotes**

- **FR-008**: Um pacote MUST poder conter licenças filhas, em um único nível: um pacote não pode
  ser filho de outro pacote, e uma licença comum não pode ter filhas.
- **FR-009**: A validade efetiva de uma licença MUST ser o fim da sua vigência própria ou, se
  vazio, o fim da vigência do pacote ao qual pertence; a interface MUST indicar quando a validade
  é herdada.
- **FR-010**: Um pacote MUST NOT receber concessões diretamente.
- **FR-011**: Um pacote com licenças filhas ativas MUST NOT ser desativado.

**Concessões**

- **FR-012**: O Admin MUST poder conceder uma licença a exatamente um alvo: uma pessoa ou um
  ativo, nunca os dois e nunca nenhum.
- **FR-013**: Concessão de licença por core MUST informar o número de cores consumidos (inteiro
  maior que zero); o sistema MUST sugerir a quantidade de cores registrada no ativo, quando houver.
- **FR-014**: Cada concessão MUST registrar data de início (padrão: hoje; passado aceito; futuro
  recusado), data de fim e motivo quando encerrada, e autor e momento da abertura e do
  encerramento.
- **FR-015**: Uma licença MUST ter no máximo uma concessão aberta por alvo, e concessões da mesma
  licença ao mesmo alvo MUST NOT ter períodos sobrepostos.
- **FR-016**: Concessões MUST NOT ser apagadas nem ter a data de início alterada. Encerrar é
  registrar data de fim (não anterior ao início) e motivo.
- **FR-017**: Os motivos de encerramento de concessão MUST incluir: remoção, desativação do
  ativo, perda do ativo, desativação da licença, sincronização e correção.
- **FR-018**: Concessão encerrada como "correção" MUST permanecer no histórico, identificada como
  correção, e MUST NOT aparecer nas listas de uso passado da pessoa ou do ativo como uso real.
- **FR-019**: Concessão MUST ser recusada para licença desativada, pacote, ativo desativado ou
  perdido e pessoa manual desativada. Concessão a pessoa desabilitada no Entra ID e de licença
  vencida MUST ser aceita.

**Consumo e disponibilidade**

- **FR-020**: O consumo MUST ser calculado sempre a partir das concessões abertas, nunca
  digitado: número de concessões abertas (por pessoa e por dispositivo) ou soma dos cores
  concedidos (por core).
- **FR-021**: O disponível MUST ser quantidade menos consumo; para licença compartilhada não há
  disponível, e o sistema mostra quem a usa.
- **FR-022**: Conceder além da quantidade MUST ser aceito; licença com disponível negativo MUST
  aparecer sinalizada como sobrealocada em todas as consultas que a exibem.
- **FR-023**: Para licença por seat com disponível positivo, a lista MUST mostrar a quantidade de
  seats pagos sem dono junto da próxima data de cobrança.

**Integração com ativos**

- **FR-024**: Mudar o estado de um ativo para "desativado" ou "perdido" MUST encerrar, na mesma
  operação, todas as concessões de licença abertas daquele ativo, com motivo "desativação do
  ativo" ou "perda do ativo"; ou tudo acontece, ou nada. Licenças não-OEM liberadas assim voltam
  a contar como disponíveis.
- **FR-025**: Desativar uma licença MUST encerrar, na mesma operação, as concessões abertas dela,
  com motivo "desativação da licença".
- **FR-026**: Uma licença OEM MUST ficar presa ao primeiro ativo que a recebe: concessão dela a
  outro ativo MUST ser recusada, exceto quando todas as concessões anteriores foram encerradas
  como "correção". Quando o ativo dela é desativado ou perdido, a licença OEM MUST ser desativada
  na mesma operação de FR-024, permanecendo no histórico do ativo e fora da contagem de
  disponíveis.

**Microsoft 365**

- **FR-027**: A sincronização com o Entra ID da 001 MUST trazer, na mesma execução, os planos
  Microsoft 365 contratados no tenant e as atribuições de cada pessoa sincronizada.
- **FR-028**: Para cada plano, a sincronização MUST criar ou atualizar exatamente uma licença (métrica por pessoa), de
  origem "assinatura", com nome amigável (ou o código do plano quando não houver nome conhecido) e
  quantidade igual à comprada no tenant.
- **FR-029**: Para cada pessoa, a sincronização MUST abrir concessão nos planos que ela tem e não
  tinha, e encerrar com motivo "sincronização" as concessões vindas do Entra dos planos que ela
  deixou de ter.
- **FR-030**: Nome, quantidade e concessões de licença vinda do Entra MUST ser somente leitura no
  Deckard, inclusive fora da interface. Pacote de origem, modelo de cobrança, datas, custo,
  periodicidade, contrato, link do portal, titular, restrição e observações MUST continuar
  editáveis e MUST NOT ser alterados pela sincronização.
- **FR-031**: A sincronização MUST ser idempotente: executada duas vezes seguidas sem mudanças no
  Entra ID, a segunda não altera nenhuma licença nem concessão.
- **FR-032**: O resumo da sincronização MUST incluir licenças criadas, atualizadas e desativadas e
  concessões abertas e encerradas. Falha MUST deixar pessoas e licenças sem alteração parcial.
- **FR-033**: O sistema MUST NUNCA escrever no Entra ID.

**Consultas**

- **FR-034**: O sistema MUST exibir a lista de licenças em árvore, com pacotes expansíveis, e para
  cada licença: nome, fornecedor, métrica, modelo de cobrança, quantidade, consumo, disponível,
  validade efetiva, próxima cobrança e sinal de sobrealocação; com busca por nome e fornecedor e
  filtro por ativas/desativadas.
- **FR-035**: O sistema MUST exibir o detalhe de um pacote com cada licença filha, quem usa cada
  uma (pessoa ou ativo e data de início) e quantas estão livres.
- **FR-036**: A tela da pessoa MUST exibir as licenças concedidas a ela (abertas e passadas, com
  períodos e motivo) e, separadamente, as licenças das quais ela é titular, com os alvos das
  concessões abertas de cada uma.
- **FR-037**: A tela do ativo MUST exibir as licenças concedidas a ele (abertas e passadas), com
  cores consumidos quando por core e indicação de restrição a desenvolvimento e teste. Para
  servidor virtual, a tela MUST exibir também, em seção separada, as licenças por core com
  concessão aberta ao servidor físico hospedeiro, identificadas como "coberta pelo hospedeiro";
  essa exibição não é concessão e não altera consumo nem disponível.
- **FR-038**: O detalhe de uma licença MUST exibir todos os seus campos, o pacote ao qual pertence,
  as concessões abertas e o histórico de concessões encerradas.

**Acesso e idioma**

- **FR-039**: Toda alteração (cadastro, edição, desativação, concessão, encerramento) MUST exigir
  o papel Admin. Viewer consulta todos os campos, inclusive custo, contrato e link do portal do
  fornecedor, e não altera nada.
- **FR-040**: Toda a interface desta feature MUST estar em português (pt-BR).

### Key Entities

- **Licença**: produto de software que a empresa possui, ou pacote que agrupa licenças. Nome,
  fornecedor, tipo (licença ou pacote), métrica, quantidade, origem, modelo de cobrança, vigência,
  próxima cobrança, custo e periodicidade, contrato, link do portal, titular, restrição a dev/teste,
  observações, situação (ativa/desativada), procedência (manual ou Entra ID, com o código do plano)
  e pacote ao qual pertence.
- **Concessão de licença**: período em que uma licença esteve concedida a uma pessoa ou a um ativo
  (exatamente um). Unidades (cores, quando por core), início, fim, motivo do fim, procedência
  (manual ou Entra ID), autor e momento da abertura e do encerramento. Append-only.
- **Pessoa** e **Ativo**: os da 001. A pessoa pode ser titular de licenças; o ativo fornece a
  quantidade de cores e o ambiente.
- **Execução de sincronização**: a da 001, acrescida das contagens de licenças e concessões.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Com os dados de teste carregados, um usuário responde "quantas licenças de X estão
  livres e quando vence" em menos de 30 segundos a partir da lista.
- **SC-002**: Para qualquer pacote, um usuário responde "o que deixa de valer e quem é afetado se
  ele não for renovado" em menos de 1 minuto a partir do detalhe do pacote.
- **SC-003**: Em 100% das consultas, consumo e disponível coincidem com a contagem das concessões
  abertas naquele momento.
- **SC-004**: Duas sincronizações seguidas sem mudança no Entra ID resultam em zero alterações de
  licenças e concessões na segunda.
- **SC-005**: Após uma sincronização, 100% das atribuições de planos Microsoft 365 das pessoas
  sincronizadas no ambiente de teste aparecem como concessões abertas, e nenhuma concessão vinda
  do Entra fica aberta sem a atribuição correspondente.
- **SC-006**: 100% das concessões têm autor e momento do registro; nenhuma pode ser apagada ou ter
  a data de início alterada.
- **SC-007**: O Admin registra uma concessão em menos de 1 minuto.
- **SC-008**: Todo ativo desativado ou perdido fica com zero concessões de licença abertas, e
  nenhuma licença OEM dele aparece como disponível.

## Assumptions

- Escopo de ambiente: a feature é construída e validada só em desenvolvimento, com dados de teste
  (inclusive um tenant ou dados de Entra de teste). Publicação em produção, conferência com dados
  reais e carga dos dados reais pertencem à feature de implantação em produção (006), que ainda não
  consta no `deckard-sdd.md`.
- Notificações (renovação próxima, seat pago sem dono, sobrealocação, titular desabilitado ou
  desligado, licença de dev/teste em servidor de produção) pertencem à 005; aqui só há o sinal
  visual de sobrealocação e a exibição dos dados que a 005 vai avaliar.
- Desligamento, tarefas de remoção de licença, redução de seat e transferência de titularidade
  pertencem à 004. O motivo "desligamento" será acrescentado pela 004.
- A sincronização agendada pertence à 005; aqui vale o disparo manual da 001, agora também com
  licenças.
- Licenças vindas do Entra têm, por padrão, modelo de cobrança "por seat"; o Admin ajusta para
  "incluída em pacote" ao informar o pacote de origem.
- A data de início de uma concessão vinda do Entra é a data da sincronização que a detectou; o
  Entra não informa quando o plano foi atribuído.
- Custo é um valor em reais com periodicidade (mensal, anual ou pagamento único); não há
  conversão de moeda, rateio nem relatório de custos.
- Próxima data de cobrança é mantida pelo Admin; o sistema não a avança sozinho.
- O titular é informativo nesta feature: não consome a licença nem restringe concessões.
- Windows obtido via plano Microsoft 365 é representado pela concessão do plano à pessoa; não há
  vínculo automático pessoa → máquina.
- Não há exclusão de nenhum registro, importação nem exportação.
- Escala: ~30 pessoas, ~40 ativos, poucas dezenas de licenças, 1–3 usuários; nenhum requisito de
  desempenho além de respostas imediatas na percepção do usuário.
