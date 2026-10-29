# Feature Specification: Pessoas e ativos

**Feature Branch**: `001-pessoas-ativos`

**Created**: 2026-10-28

**Status**: Draft

**Input**: User description: "001-pessoas-ativos — Sistema interno de gestão de ativos de TI para
uma empresa de ~30 colaboradores e ~40 ativos. Hoje não se sabe com certeza com quem está cada
máquina, nem quem a usou antes. Acesso por papéis Admin e Viewer; pessoas sincronizadas do Entra
ID (somente leitura) mais terceirizados cadastrados manualmente; ativos com etiqueta, tipo, estado
e histórico imutável de entregas, devoluções, transferências e mudanças de estado; linha do tempo
do ativo e visão da pessoa com quem usou cada máquina antes."

## Clarifications

### Session 2026-10-28

- Q: Ao mudar o estado de um ativo que está com alguém, o vínculo é encerrado na mesma operação? →
  A: Só para desativado ou perdido. "Em reparo" mantém o vínculo; o ativo volta ao mesmo detentor
  depois do conserto.
- Q: O Admin pode registrar movimentações com data efetiva no passado? → A: Sim, qualquer data
  passada; data futura e períodos sobrepostos no mesmo ativo são recusados.
- Q: Como registrar um período passado já encerrado em ativo que hoje tem outro detentor? → A:
  Operação própria "registrar período anterior" (pessoa, início e fim juntos), aceita só sem
  sobreposição; não altera estado nem detentor atuais.
- Q: Ao corrigir uma transferência errada de A para B, o que acontece com A? → A: A correção só
  encerra o vínculo de B; o ativo vai para "em reserva" e o Admin entrega de novo a A, se for o
  caso, em uma operação separada.
- Q: Quais contas do Entra ID a sincronização traz como pessoas? → A: Só contas de membro (não
  convidadas) com pelo menos uma licença Microsoft atribuída.

### Session 2026-10-29

- Q: Quando alguém abre o Deckard com o banco pausado (o primeiro acesso pode levar até ~1 minuto), o
  que a tela deve mostrar enquanto espera? → A: Indicador de carregamento normal; passados ~5 s, aviso
  "O banco de dados está sendo iniciado, isso pode levar até 1 minuto"; depois a tela carrega
  normalmente.
- Q: Se a cota gratuita mensal do banco acabar antes do fim do mês, o Deckard pode ficar fora do ar
  até o mês virar? → A: Sim. O banco pausa até a virada do mês; as telas mostram mensagem de
  indisponibilidade que cita o limite gratuito como causa possível; um alerta avisa o responsável
  quando restarem 10% da cota.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Entrar no sistema conforme o papel e ver as pessoas (Priority: P1)

Uma pessoa da empresa entra no Deckard com a conta corporativa. Se tiver o papel Admin, consulta e
altera tudo; se tiver o papel Viewer, só consulta. Sem nenhum dos dois, vê uma tela explicando que
não tem acesso, com a identificação da própria conta para pedir acesso. Quem entra vê a lista de
pessoas: os colaboradores sincronizados do Entra ID e os terceirizados cadastrados manualmente.

**Why this priority**: sem acesso controlado e sem pessoas não há a quem entregar ativo. É a base
de todas as outras histórias.

**Independent Test**: com o diretório sincronizado, entrar com uma conta Admin, uma Viewer e uma
sem papel e verificar o que cada uma vê e pode fazer; cadastrar um terceirizado.

**Acceptance Scenarios**:

1. **Given** uma conta sem papel Admin nem Viewer, **When** ela entra no Deckard, **Then** vê
   apenas uma tela informando que não tem acesso, com o nome e o e-mail/identificador da própria
   conta, e nenhum dado do sistema.
2. **Given** uma conta Viewer, **When** ela abre qualquer tela, **Then** vê os dados, mas nenhuma
   ação de alteração está disponível, e qualquer tentativa de alteração é recusada.
3. **Given** uma conta Admin, **When** ela abre a lista de pessoas, **Then** vê colaboradores
   vindos do Entra ID e terceirizados, distinguindo a origem de cada um e se está habilitado.
4. **Given** uma pessoa vinda do Entra ID, **When** o Admin abre o cadastro dela, **Then** os
   campos espelhados do Entra são exibidos como somente leitura.
5. **Given** um terceirizado que não existe no Entra ID, **When** o Admin o cadastra com nome e
   dados de contato, **Then** ele aparece na lista de pessoas e pode receber ativos.

---

### User Story 2 - Cadastrar ativos e registrar com quem estão (Priority: P1)

O Admin cadastra os ativos da empresa e registra cada movimentação: entrega a uma pessoa,
devolução, transferência entre pessoas e mudança de estado (ex.: reserva → reparo). Cada
movimentação guarda quem a registrou e quando. Um lançamento errado não é apagado: é encerrado
como "correção".

**Why this priority**: é o que resolve a pergunta "com quem está cada máquina". Junto com a
história 1, já é um MVP utilizável.

**Independent Test**: cadastrar um notebook, entregá-lo a uma pessoa, transferi-lo a outra,
devolvê-lo e enviá-lo para reparo; verificar o estado e o detentor atual após cada passo.

**Acceptance Scenarios**:

1. **Given** um ativo novo, **When** o Admin o cadastra com etiqueta patrimonial e tipo,
   **Then** ele é criado no estado "em reserva", sem detentor.
2. **Given** um ativo em reserva, **When** o Admin o entrega a uma pessoa, **Then** o ativo
   passa a "em uso", a pessoa passa a ser o detentor atual e a entrega registra autor e data.
3. **Given** um ativo em uso com a pessoa A, **When** o Admin o transfere para a pessoa B,
   **Then** o vínculo com A é encerrado e um vínculo com B é aberto na mesma data, sem intervalo
   e sem sobreposição.
4. **Given** um ativo em uso, **When** o Admin registra a devolução, **Then** o vínculo é
   encerrado com o motivo informado e o ativo volta a "em reserva" (ou ao estado escolhido).
5. **Given** um ativo desativado ou perdido, **When** o Admin tenta entregá-lo, **Then** a
   entrega é recusada com mensagem explicando o motivo.
6. **Given** um ativo já em uso com a pessoa A, **When** o Admin tenta entregá-lo a B sem
   transferência, **Then** a operação é recusada e o Admin é orientado a transferir.
7. **Given** uma entrega registrada para a pessoa errada, **When** o Admin a encerra como
   "correção", **Then** o lançamento permanece no histórico marcado como correção e o ativo vai
   para "em reserva", pronto para ser entregue à pessoa certa.
8. **Given** etiqueta patrimonial ou número de série já usados por outro ativo, **When** o Admin
   tenta cadastrar ou editar, **Then** a operação é recusada indicando o conflito.
9. **Given** um servidor virtual, **When** o Admin informa o servidor físico que o hospeda,
   **Then** só é possível escolher ativos do tipo servidor físico.
10. **Given** um notebook em uso com B desde 2025, **When** o Admin registra um período anterior
    de A de 2023 a 2024, **Then** o período aparece na linha do tempo como registro retroativo e B
    continua detentor; se o período informado se sobrepuser ao de B, o registro é recusado.

---

### User Story 3 - Ver a linha do tempo de um ativo (Priority: P2)

Qualquer usuário com acesso abre um ativo e vê uma linha do tempo única, em ordem cronológica, com
todos os períodos em que esteve com cada pessoa e cada mudança de estado, incluindo quem registrou
e quando, e os lançamentos encerrados como correção.

**Why this priority**: responde "quem já esteve com esta máquina" e serve de auditoria; depende da
história 2 ter dados.

**Independent Test**: com um ativo que passou por entrega, transferência, reparo e devolução,
abrir a linha do tempo e conferir que todos os eventos aparecem na ordem correta.

**Acceptance Scenarios**:

1. **Given** um ativo com várias movimentações, **When** o usuário abre sua linha do tempo,
   **Then** vê cada vínculo (pessoa, início, fim, motivo do fim) e cada mudança de estado
   (de, para, data) intercalados em ordem cronológica, com autor e momento do registro.
2. **Given** um lançamento encerrado como correção, **When** a linha do tempo é exibida,
   **Then** ele aparece identificado como correção, distinguível dos eventos válidos.

---

### User Story 4 - Ver o que uma pessoa tem e quem usou antes (Priority: P2)

Na tela de uma pessoa, o usuário vê os ativos que ela tem hoje e, para cada um, quem o usou antes
e em que período. Também vê os ativos que ela já teve.

**Why this priority**: é a pergunta original que motivou o sistema ("de quem era a máquina que o
colaborador X usa hoje?").

**Independent Test**: com um notebook que passou por A e depois por B, abrir a tela de B e
verificar que o notebook aparece com A como usuário anterior e o período de A.

**Acceptance Scenarios**:

1. **Given** uma pessoa com dois ativos em uso, **When** o usuário abre a tela dela, **Then** vê
   os dois ativos com a data de início de cada vínculo.
2. **Given** um ativo da pessoa que teve outros detentores antes, **When** o usuário abre a tela
   dela, **Then** vê, para esse ativo, cada detentor anterior com início e fim, do mais recente
   para o mais antigo, excluindo lançamentos encerrados como correção.
3. **Given** uma pessoa que já devolveu ativos, **When** o usuário abre a tela dela, **Then** vê
   também os ativos que teve no passado, com os períodos.

---

### User Story 5 - Sincronizar pessoas com o Entra ID sob demanda (Priority: P3)

O Admin dispara a sincronização com o Entra ID e vê o resultado: quantas pessoas foram criadas,
atualizadas e marcadas como desabilitadas, ou o erro, se falhou.

**Why this priority**: a sincronização agendada é tratada na feature 004; aqui basta o disparo
manual, útil quando alguém entra na empresa e precisa receber equipamento no mesmo dia.

**Independent Test**: criar, alterar e desabilitar contas no Entra ID, disparar a sincronização e
conferir o resumo e o estado das pessoas; disparar de novo e verificar que nada muda.

**Acceptance Scenarios**:

1. **Given** uma conta nova no Entra ID, **When** o Admin sincroniza, **Then** a pessoa é criada
   no Deckard como habilitada.
2. **Given** uma pessoa com ativos em uso que foi desabilitada no Entra ID, **When** o Admin
   sincroniza, **Then** ela é marcada como desabilitada e seus vínculos e histórico permanecem
   intactos.
3. **Given** uma sincronização acabou de rodar, **When** o Admin sincroniza de novo sem mudanças
   no Entra ID, **Then** o resumo mostra zero criações, atualizações e desabilitações.
4. **Given** o Entra ID indisponível, **When** o Admin sincroniza, **Then** vê uma mensagem de
   falha, e nenhum dado existente é alterado ou perdido.
5. **Given** uma conta Viewer, **When** ela tenta disparar a sincronização, **Then** a ação é
   recusada.

---

### Edge Cases

- Ativo em uso cujo estado é alterado para desativado ou perdido: o vínculo aberto é encerrado na
  mesma operação, com motivo correspondente (desativação, perda).
- Ativo em uso enviado para reparo: o vínculo com o detentor permanece aberto; ao voltar do
  conserto, o Admin muda o estado para "em uso" (mesmo detentor) ou registra a devolução.
- Ativo em reparo sem detentor (veio da reserva) pode ser entregue diretamente a uma pessoa.
- Estado "em uso" só é alcançado por entrega, transferência ou retorno de reparo de ativo que tem
  vínculo aberto; não pode ser escolhido para ativo sem detentor.
- Transferência de ativo em reparo com vínculo aberto é permitida; o ativo continua em reparo com
  o novo detentor.
- Transferência para a mesma pessoa que já detém o ativo é recusada.
- Entrega a pessoa desabilitada no Entra ID é permitida (sinalizar, não bloquear); o alerta
  correspondente é tratado na feature 004.
- Data efetiva de uma movimentação informada no passado (para registrar o histórico conhecido) é
  aceita; data no futuro é recusada; data que cria sobreposição com outro vínculo do mesmo ativo,
  ou anterior ao início do vínculo que está sendo encerrado, é recusada.
- Pessoa removida do Entra ID (não apenas desabilitada) é tratada como desabilitada; nunca é
  excluída do Deckard.
- Pessoa que perde todas as licenças Microsoft no Entra ID (comum na saída) continua no Deckard e
  continua sendo sincronizada; perder licença não a desabilita nem a remove.
- Pessoa reabilitada no Entra ID volta a constar como habilitada na sincronização seguinte.
- Duas sincronizações disparadas ao mesmo tempo: a segunda é recusada informando que já há uma em
  andamento.
- Servidor físico desativado que ainda hospeda servidores virtuais: a desativação é permitida; os
  virtuais continuam apontando para ele.
- Ativo nunca é excluído; deixar de usá-lo é mudar o estado para "desativado".
- Terceirizado que deixa de prestar serviço é desativado, não excluído; o histórico permanece.
- Primeiro acesso depois de um período sem uso: o banco de dados pode levar até ~1 minuto para
  responder. A tela mostra o carregamento e, passados 5 s, o aviso de que o banco está sendo
  iniciado (FR-033); a operação não falha por causa dessa espera.
  *Alterado pela [002-sqlserver-vm](../002-sqlserver-vm/spec.md): deixa de existir (o banco não
  pausa).*
- Cota gratuita mensal do banco esgotada: o Deckard fica indisponível até o primeiro dia do mês
  seguinte, sem perda de dados; toda tela mostra a mensagem de indisponibilidade de FR-034.
  *Alterado pela [002-sqlserver-vm](../002-sqlserver-vm/spec.md): deixa de existir (não há cota).*

## Requirements *(mandatory)*

### Functional Requirements

**Acesso**

- **FR-001**: O sistema MUST exigir autenticação com a conta corporativa para qualquer tela ou
  operação, exceto a verificação de saúde do serviço.
- **FR-002**: O sistema MUST reconhecer dois papéis: Admin (consulta e alteração) e Viewer (somente
  consulta). Toda operação de alteração MUST ser recusada para quem não é Admin, inclusive quando
  feita fora da interface.
- **FR-003**: Conta autenticada sem nenhum dos dois papéis MUST ver apenas uma tela de acesso
  negado com a identificação da própria conta (nome e e-mail/identificador) e nenhum dado do
  sistema.

**Pessoas**

- **FR-004**: O sistema MUST manter pessoas de duas origens: Entra ID (sincronizadas) e manual
  (terceirizados que não existem no Entra ID).
- **FR-004a**: A sincronização MUST criar pessoas apenas para contas de membro do Entra ID (não
  convidadas) com pelo menos uma licença Microsoft atribuída. Pessoa já existente no Deckard
  continua sendo atualizada pela sincronização mesmo que perca todas as licenças.
- **FR-005**: A sincronização MUST criar pessoas novas, atualizar os campos espelhados de pessoas
  que mudaram e marcar como desabilitadas as contas desabilitadas ou removidas no Entra ID, sem
  alterar vínculos nem histórico.
- **FR-006**: A sincronização MUST ser idempotente: executada duas vezes seguidas sem mudanças no
  Entra ID, a segunda não altera nenhum dado.
- **FR-007**: O sistema MUST NUNCA escrever no Entra ID.
- **FR-008**: Campos espelhados do Entra ID (nome, e-mail, cargo, departamento, situação da conta)
  MUST ser somente leitura no Deckard.
- **FR-009**: O Admin MUST poder cadastrar, editar e desativar pessoas de origem manual. Pessoas
  nunca são excluídas.
- **FR-010**: O Admin MUST poder disparar a sincronização manualmente e ver um resumo do resultado
  (criadas, atualizadas, desabilitadas) ou a mensagem de falha.
- **FR-011**: Falha na sincronização MUST ser registrada e exibida ao Admin, sem alterar
  parcialmente os dados de pessoas.

**Ativos**

- **FR-012**: Cada ativo MUST ter etiqueta patrimonial (obrigatória e única), tipo (obrigatório),
  estado, número de série (opcional, único quando informado), fabricante, modelo, data de compra,
  fim de garantia e observações.
- **FR-013**: Os tipos de ativo MUST incluir: notebook, desktop, servidor físico, servidor virtual,
  equipamento de rede, monitor, telefone e outro.
- **FR-014**: Ativos dos tipos servidor físico e servidor virtual MUST permitir registrar ambiente
  (produção, teste, desenvolvimento) e quantidade de cores.
- **FR-015**: Um servidor virtual MUST poder indicar o servidor físico que o hospeda; só ativos do
  tipo servidor físico podem ser escolhidos como hospedeiro.
- **FR-016**: Os estados de ativo MUST ser: em reserva, em uso, em reparo, desativado, perdido.
  Ativo novo começa em reserva.
- **FR-017**: O Admin MUST poder entregar um ativo a uma pessoa, registrar a devolução, transferir
  para outra pessoa e alterar o estado.
- **FR-018**: Um ativo MUST ter no máximo um vínculo aberto com pessoa a qualquer momento; os
  períodos dos vínculos de um mesmo ativo MUST NOT se sobrepor.
- **FR-019**: Entrega MUST ser recusada para ativo desativado, perdido ou que já tem vínculo
  aberto (nesse caso, usa-se transferência).
- **FR-020**: Vínculo aberto MUST existir somente em ativos nos estados "em uso" ou "em reparo", e
  todo ativo "em uso" MUST ter vínculo aberto. Entrega e transferência levam a "em uso" (exceto
  transferência de ativo em reparo, que permanece em reparo); mudança para "em reparo" mantém o
  vínculo; devolução e mudança para "desativado" ou "perdido" encerram o vínculo aberto na mesma
  operação; "em reserva" só é alcançado por devolução, por correção ou a partir de ativo sem
  detentor.
- **FR-021**: Transferência MUST encerrar o vínculo atual e abrir o novo na mesma data, numa única
  operação: ou as duas mudanças acontecem, ou nenhuma.
- **FR-022**: Toda entrega, devolução, transferência e mudança de estado MUST registrar quem a fez
  e o momento do registro, além da data efetiva informada pelo Admin (padrão: hoje; qualquer data
  passada é aceita; data futura é recusada). A data efetiva de encerramento MUST NOT ser anterior
  ao início do vínculo, e um vínculo retroativo MUST NOT se sobrepor a outro do mesmo ativo.
- **FR-022a**: O Admin MUST poder registrar um período anterior já encerrado de um ativo com uma
  pessoa (pessoa, início, fim, observação), em qualquer estado do ativo. O registro é recusado se
  o fim não for anterior a hoje, se o fim for anterior ao início ou se houver sobreposição com
  outro vínculo do mesmo ativo; ele não altera o estado nem o detentor atuais e aparece na linha
  do tempo identificado como "registro retroativo".
- **FR-023**: Vínculos e mudanças de estado MUST NOT ser apagados nem ter a data de início
  alterada. Encerrar um vínculo é registrar data de fim e motivo.
- **FR-024**: Os motivos de encerramento de vínculo MUST incluir: devolução, transferência,
  desativação, perda, correção e registro retroativo.
- **FR-025**: Encerrar um vínculo aberto como "correção" MUST manter o lançamento no histórico,
  marcado como correção, e levar o ativo a "em reserva", sem reabrir nem alterar nenhum vínculo
  anterior. Se o ativo devia estar com outra pessoa (ex.: transferência errada de A para B), o
  Admin registra uma nova entrega a A em operação separada.
- **FR-026**: Ativos MUST NOT ser excluídos; o fim da vida útil é o estado "desativado".

**Consultas**

- **FR-027**: O sistema MUST exibir a lista de ativos com etiqueta, tipo, estado e detentor atual,
  com busca por etiqueta, número de série, modelo e detentor, e filtro por tipo e estado.
- **FR-028**: O sistema MUST exibir, para cada ativo, uma linha do tempo única em ordem
  cronológica, com os vínculos (pessoa, início, fim, motivo) e as mudanças de estado (de, para,
  data), cada um com autor e momento do registro; correções aparecem identificadas.
- **FR-029**: O sistema MUST exibir, para cada pessoa, os ativos que ela tem hoje e, para cada um,
  os detentores anteriores com início e fim, excluindo lançamentos de correção.
- **FR-030**: O sistema MUST exibir, para cada pessoa, os ativos que ela já teve e os períodos.
- **FR-031**: A lista de pessoas MUST permitir busca por nome e e-mail e filtro por origem e
  situação (habilitada, desabilitada, desativada).

**Idioma**

- **FR-032**: Toda a interface MUST estar em português (pt-BR).

**Disponibilidade**

- **FR-033**: Quando uma tela ou operação demorar 5 s ou mais para responder, a interface MUST
  manter o indicador de carregamento e exibir o aviso "O banco de dados está sendo iniciado, isso
  pode levar até 1 minuto". A sincronização com o Entra ID não dispara esse aviso: ela tem indicador
  próprio e pode demorar por causa do Entra, não do banco. A espera de até ~1 minuto no primeiro acesso após inatividade MUST NOT
  resultar em erro.
  *Alterado pela [002-sqlserver-vm](../002-sqlserver-vm/spec.md): revogado (FR-001 e FR-002 da
  002).*
- **FR-034**: Banco de dados indisponível depois das tentativas (inclusive por cota gratuita mensal
  esgotada) MUST resultar em mensagem pt-BR "O banco de dados está indisponível no momento. Se o
  limite gratuito deste mês tiver sido atingido, ele volta no dia 1º.", sem alterar nem perder dados.
  Ficar indisponível até a virada do mês por cota esgotada é aceito.
  *Alterado pela [002-sqlserver-vm](../002-sqlserver-vm/spec.md): substituído pelo FR-003 da 002
  ("O banco de dados está indisponível no momento. Tente novamente.").*
- **FR-035**: O responsável pelo sistema MUST ser avisado (alerta do provedor do banco) quando
  restarem 10% ou menos da cota gratuita mensal.
  *Alterado pela [002-sqlserver-vm](../002-sqlserver-vm/spec.md): revogado (FR-004 da 002).*

### Key Entities

- **Pessoa**: alguém que pode receber ativos. Origem (Entra ID ou manual), nome, e-mail, cargo,
  departamento, situação (habilitada/desabilitada no Entra; ativa/desativada para manuais) e
  identificador da conta no Entra quando houver.
- **Ativo**: item de TI com etiqueta patrimonial, tipo, estado atual, número de série,
  fabricante, modelo, data de compra, fim de garantia, observações; para servidores, ambiente e
  cores; para servidores virtuais, o servidor físico hospedeiro.
- **Vínculo ativo ↔ pessoa**: período em que um ativo esteve com uma pessoa. Início, fim (vazio
  enquanto aberto), motivo do fim, autor e momento de abertura e de encerramento. Append-only.
- **Mudança de estado do ativo**: registro de transição (estado anterior, novo estado, data
  efetiva, autor, momento do registro). Append-only.
- **Execução de sincronização**: quando ocorreu, quem disparou, resultado (sucesso/falha),
  contagens de criadas/atualizadas/desabilitadas e mensagem de erro.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Para qualquer ativo em uso, um usuário responde "quem usou esta máquina antes e em
  que período" em menos de 30 segundos a partir da tela da pessoa ou do ativo, sem contar a retomada
  do banco no primeiro acesso após inatividade (FR-033).
  *Alterado pela [002-sqlserver-vm](../002-sqlserver-vm/spec.md): ressalva removida (SC-001 da
  002).*
- **SC-002**: Após o cadastro inicial, 100% dos ativos da empresa (~40) têm estado e detentor
  atual registrados no Deckard.
- **SC-003**: 100% das entregas, devoluções, transferências e mudanças de estado têm autor e
  momento do registro; nenhuma pode ser apagada ou ter a data de início alterada.
- **SC-004**: Em nenhum momento um ativo aparece com dois detentores simultâneos.
- **SC-005**: O Admin registra uma entrega ou transferência em menos de 1 minuto.
- **SC-006**: Duas sincronizações seguidas sem mudança no Entra ID resultam em zero alterações na
  segunda.
- **SC-007**: Uma conta sem papel não consegue ver nenhum dado do sistema; uma conta Viewer não
  consegue alterar nenhum dado.

## Assumptions

- A autenticação usa a conta corporativa do Entra ID e os papéis Admin e Viewer são atribuídos
  na própria identidade corporativa, não no Deckard.
- Contas técnicas (serviço, sala, caixa compartilhada) não têm licença Microsoft atribuída e por
  isso ficam fora da sincronização (FR-004a).
- A sincronização agendada diária pertence à feature 004; esta feature entrega apenas o disparo
  manual e a lógica de sincronização de pessoas.
- O histórico anterior à implantação é registrado pelo Admin com a operação "registrar período
  anterior", na medida em que for conhecido; não há importação em lote.
- Ao devolver, o estado padrão do ativo é "em reserva"; o Admin pode escolher "em reparo",
  "desativado" ou "perdido" na mesma operação.
- Pessoa desligada (feature 003), licenças (002) e notificações (004) estão fora do escopo; o
  sinal de "ativo com pessoa desabilitada" será tratado em 004.
- Não há exclusão de nenhum registro; não há importação/exportação CSV.
- Escala: ~30 pessoas, ~40 ativos, 1–3 usuários simultâneos; nenhum requisito de desempenho além
  de respostas imediatas na percepção do usuário, exceto no primeiro acesso após ~15 min sem uso,
  quando o banco de dados (plano gratuito, que pausa sem uso) é retomado e a resposta pode levar até ~1 minuto
  (FR-033).
  *Alterado pela [002-sqlserver-vm](../002-sqlserver-vm/spec.md): ressalva do primeiro acesso
  removida. A numeração das features seguintes também muda: licenças, desligamento e notificações
  passam a ser 003, 004 e 005.*
