# Feature Specification: Implantação em produção

**Feature Branch**: `spec007-implantacao-producao` (a criar)

**Created**: 2026-12-17

**Status**: Draft

**Input**: User description: "Publicar o Deckard no ambiente de produção da Spin, com as
funcionalidades de pessoas e ativos (001), licenças (003), acessos e desligamento (004) e notificações
(005), e conferir que funcionam com os dados reais da empresa. Por quê: o Deckard nunca apaga
registros; todo teste em produção fica no histórico para sempre. A publicação e a conferência precisam
ser planejadas, feitas com dados de teste identificados, e registradas como roteiro reutilizável.
Ambiente: um servidor de aplicação dedicado na rede da empresa; o banco no servidor de banco de dados
já existente; acesso de fora da empresa por um túnel seguro, sem abrir portas. Antes de publicar:
cópia de segurança do banco, porque mudanças de estrutura não têm volta automática; cada versão
publicada é identificada e é possível voltar à anterior; interrupção curta, combinada e fora do
horário de uso. Conferência em produção: acesso pelo endereço público com contas de teste Admin,
Viewer e sem papel; licenças Microsoft 365 batem com o painel da Microsoft e sincronizar de novo não
gera alterações; licenças manuais com pacote de teste e licença filha, concedida e encerrada;
desligamento com ciclo completo de pessoa de teste (ativo, licença e acesso de teste) e outro
desligamento aberto e cancelado; notificações com disparo manual gerando os avisos esperados, rotina
agendada executando na primeira madrugada e segunda execução sem repetir avisos. Dados de teste: só
com contas de teste e registros com prefixo 'TESTE', todos encerrados ao final (correção, desativação
ou cancelamento); nada é apagado. Carga inicial dos dados reais: pacotes e licenças atuais, catálogo
de sistemas e acessos; pode ser feita em etapas; a conferência com dados reais de cada funcionalidade
só vale depois da carga correspondente. Ao final: roteiro de implantação registrado e reutilizável."

## Clarifications

### Session 2026-12-17

- Q: Os ativos entram na carga inicial dos dados reais, embora o pedido cite só pacotes, licenças,
  sistemas e acessos? → A: Sim. São a primeira etapa da carga, com os detentores atuais (FR-030).
- Q: O inventário de equipamentos que a empresa já tem serve como fonte de comparação dos ativos? → A:
  Não como está: as informações estão incompletas ou desatualizadas, e esse é um dos motivos do
  Deckard. Ele serve só como ponto de partida; a fonte é a lista depois de conferida com a realidade
  (FR-031).
- Q: As validações manuais das features anteriores estão pendentes? → A: Não. O responsável pelo projeto
  confirmou que tudo até a 006 está feito, inclusive os testes manuais (FR-001, FR-004).
- Q: A primeira publicação espera a noite? → A: Não. Ninguém usa o Deckard ainda, então não há uso a
  interromper; ela pode ser feita a qualquer hora (FR-008).
- Q: A liberação espera a rotina das 03:00? → A: Não. A conferência e o encerramento dos dados de teste
  são feitos no mesmo dia; a rotina agendada é só verificada na manhã seguinte (FR-020, FR-027).

## Termos usados nesta spec

- **Publicação**: pôr uma versão identificada do Deckard para funcionar no ambiente de produção.
- **Conferência**: verificar em produção, item por item, que a versão publicada se comporta como
  esperado, e registrar o resultado.
- **Volta**: retornar à versão publicada anterior.
- **Liberação para uso**: só na primeira implantação, a decisão registrada, depois da conferência com
  dados de teste, de que os dados reais podem ser carregados e o Deckard pode ser usado no dia a dia.
  Nas publicações seguintes, o uso é retomado no fim da janela (FR-028a).
- **Dados de teste**: registros criados só para a conferência, identificados pelo prefixo "TESTE".
- **Responsável pela implantação**: pessoa da TI que conduz o roteiro e registra os resultados.

## Relação com as features anteriores

Esta feature leva para produção o que já foi construído e validado em desenvolvimento. Ela não muda
nenhuma regra, tela ou permissão das features anteriores.

| Item existente | Situação nesta feature |
|---|---|
| "Produção e dados reais ficam para a 006" (003, 004 e 005) | A 006 passou a ser a de temas; essas referências devem ser lidas como **007** |
| Banco de produção, credencial, backup diário e teste de restauração (002, FR-006 a FR-010) | As validações contra o servidor de banco real que ficaram abertas na 002 são executadas aqui e são condição para a liberação para uso (FR-004, FR-027) |
| Temas da interface (006) | Faz parte da versão publicada, porque já está incorporada ao sistema; recebe uma conferência curta (FR-022) |
| Execução agendada real da rotina diária (005, Assumptions) | Conferida aqui, na primeira madrugada (FR-020) |
| 100% dos ativos com estado e detentor registrados (001, SC-002) | Atingido pela carga inicial de ativos (FR-030) |

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Publicar uma versão identificada, com volta garantida (Priority: P1)

O responsável pela implantação combina uma janela fora do horário de uso, confirma a cópia de
segurança do banco, publica uma versão identificada do Deckard no servidor de produção e confirma que
ela está no ar. Se algo der errado, volta à versão anterior dentro da mesma janela, sem perder dado
real.

**Why this priority**: sem publicação não há o que conferir; e sem cópia e sem volta, um erro na
mudança de estrutura do banco atingiria um histórico que não pode ser refeito.

**Independent Test**: publicar a versão na janela combinada, conferir que a identificação da versão no
ar é a registrada e que a tela de entrada abre pelo endereço público; antes disso, ensaiar fora de
produção uma publicação seguida de volta à versão anterior.

**Acceptance Scenarios**:

1. **Given** uma versão pronta e uma janela combinada, **When** o responsável vai publicar, **Then**
   só prossegue depois de confirmar que a cópia de segurança do banco foi concluída sem erro, e
   registra qual é a cópia.
2. **Given** a publicação concluída, **When** o responsável consulta qual versão está no ar, **Then**
   obtém uma identificação única, igual à do registro da publicação.
3. **Given** uma falha ao aplicar a mudança de estrutura do banco, **When** a publicação é
   interrompida, **Then** a versão nova não é posta em uso e o responsável executa a volta.
4. **Given** uma versão publicada com falha que impede o uso, **When** o responsável decide voltar
   ainda na janela, **Then** a versão anterior volta a funcionar com os dados de antes da publicação e
   a volta fica registrada com o motivo.
5. **Given** a primeira publicação, em que não há versão anterior, **When** ela falha, **Then** o
   Deckard é tirado do ar, o banco volta à situação da cópia e a publicação é refeita em outra janela.
6. **Given** uma publicação com o Deckard já em uso, **When** a janela começa, **Then** os usuários já
   foram avisados do horário e da duração, e a interrupção não passa do combinado.

---

### User Story 2 - Conferir o acesso e os papéis pelo endereço público (Priority: P1)

De fora da rede da empresa, o responsável entra no Deckard pelo endereço público com três contas de
teste (Admin, Viewer e sem papel) e confirma que cada uma vê e faz só o que deve. Confirma também que
nem o servidor de aplicação nem o de banco aceitam conexão direta de fora.

**Why this priority**: o Deckard fica alcançável pela internet a partir da publicação; uma falha de
acesso expõe os dados da empresa e tem de ser descoberta antes de haver dados reais carregados.

**Independent Test**: com a versão publicada e o banco ainda sem carga, entrar com as três contas a
partir de uma rede externa e tentar as ações permitidas e as proibidas de cada uma.

**Acceptance Scenarios**:

1. **Given** uma rede fora da empresa, **When** a conta de teste Admin entra pelo endereço público,
   **Then** consulta as telas e as ações de alteração estão disponíveis.
2. **Given** a conta de teste Viewer, **When** ela entra, **Then** consulta as telas, não vê ações de
   alteração nem avisos, e uma tentativa de alteração feita fora da interface é recusada.
3. **Given** a conta de teste sem papel, **When** ela entra, **Then** vê só a tela de acesso negado,
   com a identificação da própria conta, e nenhum dado do sistema.
4. **Given** ninguém autenticado, **When** se pede qualquer dado do sistema pelo endereço público,
   **Then** o pedido é recusado.
5. **Given** uma máquina fora da rede da empresa, **When** ela tenta conectar diretamente ao servidor
   de aplicação ou ao de banco, sem passar pelo túnel, **Then** a conexão não é estabelecida.

---

### User Story 3 - Conferir as funcionalidades com dados de teste e encerrá-los (Priority: P1)

Com a conta de teste Admin, o responsável percorre as funcionalidades em produção usando só registros
"TESTE": um pacote com licença filha, concedida e encerrada; um desligamento aberto e cancelado; um
desligamento completo de uma pessoa de teste com ativo, licença e acesso; e o disparo manual da rotina
de avisos. Ao final, encerra todos os registros de teste. Nada é apagado, e quem consultar o histórico
depois reconhece de imediato o que foi teste.

**Why this priority**: é a prova de que as regras funcionam em produção antes de qualquer dado real
depender delas, e o histórico permanente obriga a fazê-la de forma controlada.

**Independent Test**: executar o roteiro de conferência do começo ao fim com o conjunto de teste e, ao
final, listar os registros "TESTE" e confirmar que nenhum está ativo ou aberto e que nenhum registro
real foi tocado.

**Acceptance Scenarios**:

1. **Given** um pacote "TESTE" com uma licença filha sem validade própria, **When** a licença filha é
   concedida à pessoa de teste e depois encerrada, **Then** consumo e disponível acompanham cada passo,
   a validade aparece como herdada do pacote e a concessão continua no histórico com período e motivo.
2. **Given** a pessoa de teste com um ativo, uma licença e um acesso de teste, **When** um
   desligamento é aberto e cancelado, **Then** os três itens continuam com ela e o desligamento
   aparece como cancelado no histórico.
3. **Given** a mesma pessoa e os mesmos itens, **When** outro desligamento é aberto, **Then** o
   checklist tem uma tarefa para cada item e "Desligar" só fica disponível com todas resolvidas;
   **And When** é concluído, **Then** a pessoa consta como desligada, o ativo volta à reserva e a
   licença e o acesso aparecem encerrados com motivo "desligamento".
4. **Given** a lista de avisos esperados, escrita antes do disparo, **When** o Admin de teste dispara
   a rotina, **Then** os avisos abertos são exatamente os da lista, nem a mais nem a menos.
5. **Given** a conferência terminada, **When** o responsável encerra os dados de teste e dispara a
   rotina de novo, **Then** nenhum registro "TESTE" fica ativo ou aberto e nenhum aviso aberto se
   refere a eles.
6. **Given** qualquer passo da conferência, **When** ele é executado, **Then** nenhuma pessoa, ativo,
   licença ou sistema real recebe vínculo, concessão, acesso ou desligamento de teste.

---

### User Story 4 - Conferir pessoas e licenças Microsoft 365 com o painel da Microsoft (Priority: P1)

O responsável dispara a primeira sincronização em produção e compara o resultado com o painel da
Microsoft: os colaboradores trazidos, a quantidade comprada de cada plano e quem tem cada plano.
Sincroniza de novo em seguida e confirma que nada muda.

**Why this priority**: são os primeiros dados reais a entrar e acontecem sem carga manual; se vierem
errados, todo o resto (licenças, desligamentos, avisos) herda o erro.

**Independent Test**: sincronizar, comparar plano a plano e pessoa a pessoa com o painel da Microsoft
consultado no mesmo momento, e sincronizar outra vez.

**Acceptance Scenarios**:

1. **Given** a primeira sincronização concluída, **When** o responsável compara cada plano com o
   painel, **Then** a quantidade comprada e as pessoas com o plano são as mesmas, e toda diferença tem
   uma explicação prevista nas regras da 001 e da 003 (ex.: atribuição a conta convidada, que não é
   pessoa no Deckard).
2. **Given** a primeira sincronização concluída, **When** o responsável compara a lista de pessoas,
   **Then** estão nela todas as contas de membro com licença Microsoft, e nenhuma conta de teste.
3. **Given** nenhuma mudança na Microsoft desde então, **When** sincroniza de novo, **Then** o resumo
   mostra zero alterações em pessoas, licenças e concessões.
4. **Given** uma diferença sem explicação, **When** ela é encontrada, **Then** a liberação para uso
   fica suspensa até a causa ser entendida.

---

### User Story 5 - Conferir a rotina agendada na primeira madrugada (Priority: P2)

Na manhã seguinte à publicação, o responsável confirma que a rotina das 03:00 rodou sozinha e que ela
não repetiu os avisos que já estavam abertos.

**Why this priority**: a execução agendada só foi validada com relógio simulado; sem ela os avisos
dependeriam de alguém lembrar de disparar a rotina. O disparo manual (história 3) já cobre o valor
principal.

**Independent Test**: anotar os avisos abertos no fim do dia da publicação, não mexer no sistema e, na
manhã seguinte, conferir o histórico de sincronizações e a lista de avisos.

**Acceptance Scenarios**:

1. **Given** o Deckard no ar às 03:00 (horário de Brasília), **When** o responsável consulta o
   histórico de sincronizações pela manhã, **Then** há uma execução de origem agendada, iniciada às
   03:00 e concluída com sucesso.
2. **Given** avisos abertos na véspera cujas condições não mudaram, **When** a rotina agendada roda,
   **Then** cada um continua sendo um único aviso aberto, com o mesmo momento de surgimento e o mesmo
   estado de leitura.
3. **Given** a rotina agendada não rodou ou falhou, **When** isso é constatado, **Then** a causa é
   investigada e a conferência é repetida na madrugada seguinte à correção.

---

### User Story 6 - Carregar os dados reais em etapas e conferi-los (Priority: P2)

Depois da liberação para uso, o Admin registra no Deckard os dados reais da empresa, uma etapa por
vez: ativos e com quem estão; pacotes e licenças atuais, com as concessões; catálogo de sistemas e os
acessos de cada pessoa. Ao terminar cada etapa, compara o Deckard com a fonte de onde os dados vieram
e registra a funcionalidade como conferida com dados reais.

**Why this priority**: é o que faz o Deckard substituir as planilhas, mas depende de todas as
conferências anteriores e pode avançar no ritmo do Admin.

**Independent Test**: concluir uma etapa, comparar 100% dos itens dela com a fonte e verificar que a
funcionalidade correspondente responde às perguntas para as quais foi feita.

**Acceptance Scenarios**:

1. **Given** a etapa de ativos concluída, **When** o responsável compara com a fonte, **Then** todos
   os ativos da empresa estão no Deckard com estado e, quando em uso, detentor atual corretos.
2. **Given** a etapa de licenças concluída, **When** o responsável compara com a fonte, **Then** cada
   pacote e licença tem quantidade, validade, cobrança e concessões corretas, e os planos Microsoft
   365 têm pacote de origem, cobrança e datas preenchidos.
3. **Given** os planos Microsoft 365 completados pelo Admin, **When** a sincronização roda, **Then**
   os campos preenchidos continuam como estavam.
4. **Given** a etapa de sistemas e acessos concluída, **When** o responsável compara com a fonte,
   **Then** cada pessoa tem no Deckard os acessos que tem de fato, com a conta correta.
5. **Given** todas as etapas concluídas, **When** o responsável abre a tela de uma amostra de pessoas
   reais, **Then** os itens concedidos a cada uma são os que um desligamento teria de recolher, sem
   que nenhum desligamento real seja aberto para conferir.
6. **Given** uma etapa ainda incompleta, **When** surgem avisos causados pelos dados que faltam,
   **Then** eles não contam como defeito; a conferência dos avisos com dados reais só é feita depois
   da etapa concluída.

---

### User Story 7 - Reutilizar o roteiro nas próximas publicações (Priority: P2)

Quem for publicar a próxima versão abre o roteiro, segue os passos na ordem, usa os mesmos registros
de teste e acrescenta um novo registro de publicação. Não precisa ter participado da primeira.

**Why this priority**: todas as versões futuras passam pelo mesmo risco de histórico permanente; o
roteiro evita planejar tudo de novo e depender de uma pessoa só.

**Independent Test**: outra pessoa da TI lê o roteiro e descreve, sem ajuda, o que faria em cada passo
da próxima publicação, inclusive a volta.

**Acceptance Scenarios**:

1. **Given** a primeira implantação concluída, **When** se abre o roteiro, **Then** ele contém
   preparação, publicação, conferência, encerramento dos dados de teste, volta e critérios de
   liberação, corrigidos com o que se aprendeu na execução.
2. **Given** uma publicação seguinte, **When** a conferência exige dados de teste, **Then** os
   registros "TESTE" existentes são reativados e reutilizados, em vez de se criarem outros.
3. **Given** o registro de uma publicação passada, **When** alguém o consulta, **Then** sabe qual
   versão foi publicada, quando, por quem, com qual cópia de segurança, o resultado de cada item da
   conferência e quais registros de teste foram usados.

---

### Edge Cases

**Publicação e volta**

- Cópia de segurança falha ou não pode ser confirmada: a publicação não começa; nova janela é
  combinada.
- Mudança de estrutura falha no meio: a versão nova não entra em uso; o banco volta à situação da
  cópia antes de qualquer nova tentativa.
- Falha percebida depois de já haver registro real feito na versão nova: restaurar a cópia apagaria
  esse histórico (constitution III). A volta com restauração deixa de ser automática; a saída normal é
  publicar uma correção. Só o responsável pelo projeto pode decidir pela restauração, com o que será
  perdido listado e registrado.
- Versão anterior compatível com a estrutura nova do banco: a volta pode ser feita sem restaurar a
  cópia, e nada se perde.
- Vontade de usar a restauração para "limpar" dados de teste: não é permitido; a restauração serve só
  para publicação que falhou.
- Janela que se aproxima das 03:00 ou do backup diário: a publicação não começa se não puder terminar
  antes deles.
- A publicação demora mais do que o combinado: ao fim do prazo, o responsável volta à versão anterior
  ou combina a extensão com os usuários antes de continuar.

**Conferência**

- A conferência não termina antes das 03:00: a rotina roda assim mesmo e traz pessoas e licenças reais
  da Microsoft. Por isso a conferência de acesso (história 2) é feita primeiro, na própria janela; se
  ela falhar, o Deckard sai do ar antes da madrugada.
- Item da conferência falha: se envolve acesso, permissão, sincronização, perda ou alteração indevida
  de dado, a liberação para uso é recusada (nas publicações seguintes, volta-se à versão anterior ou
  publica-se a correção, conforme FR-012); nos demais casos, o responsável decide e registra. A
  correção vira uma nova versão, publicada pelo mesmo roteiro.
- Registro de teste lançado errado (pessoa ou licença trocada): é encerrado como "correção" e refeito;
  continua no histórico.
- Registro de teste criado sem o prefixo "TESTE": o nome é corrigido na hora, e o desvio fica no
  registro da publicação.
- Aviso aberto sobre registro de teste: não pode ser encerrado à mão (005, FR-021); por isso os
  registros de teste são encerrados primeiro e a rotina é disparada depois.
- Pacote de teste com licença filha ativa não pode ser desativado, nem sistema de teste com acesso
  aberto: o encerramento segue a ordem acesso e concessões → licença filha → pacote → sistema → ativo
  → pessoa.
- Aviso novo na segunda execução porque o prazo mudou de faixa ou porque um dado mudou entre as
  execuções: não é repetição; é conferido contra a data do item.
- Riscos que só poderiam ser provocados mexendo em contas ou sistemas reais (conta desabilitada na
  Microsoft, falha de sincronização, banco fora do ar): não são provocados em produção; valem as
  validações de desenvolvimento.
- Alguém muda uma licença no painel da Microsoft entre a sincronização e a comparação: a diferença é
  conferida com uma nova sincronização.
- Conta de teste com licença Microsoft: seria trazida como pessoa e ficaria para sempre na lista. As
  contas de teste não podem ter licença Microsoft.

**Carga**

- Dado real lançado errado: corrigido pela edição do cadastro ou, em vínculo, concessão e acesso, pelo
  encerramento como "correção"; nunca apagado.
- Pessoa real sem conta na Microsoft (terceirizada): cadastrada manualmente na etapa de ativos, antes
  de receber itens.
- A fonte está desatualizada ou contradiz a realidade: vale a realidade conferida; a divergência é
  resolvida antes de a etapa ser dada como concluída.
- Data de início desconhecida de um vínculo, concessão ou acesso: usa-se a data da carga, com a
  observação "data de início desconhecida", porque a data de início não pode ser alterada depois.
- Licença por dispositivo ou OEM cujo ativo ainda não foi cadastrado: a concessão espera a etapa de
  ativos.

## Requirements *(mandatory)*

### Functional Requirements

**Preparação**

- **FR-001**: Antes da primeira publicação, as validações manuais em desenvolvimento das features 004,
  005 e 006 MUST estar concluídas e registradas, sem divergência em aberto.
- **FR-002**: O servidor de aplicação MUST ser dedicado ao Deckard e estar na rede interna da empresa;
  o banco MUST ficar no servidor de banco de dados já existente (002).
- **FR-003**: O acesso de fora da empresa MUST ser feito somente pelo túnel seguro, por um endereço
  público com conexão cifrada. Nenhuma porta MUST ser aberta para a internet, nem no servidor de
  aplicação, nem no de banco, nem na rede da empresa.
- **FR-004**: As validações da 002 contra o servidor de banco real (credencial restrita, rede, backup
  diário, conexão cifrada) MUST ser executadas no servidor definitivo e registradas.
- **FR-005**: Nenhum segredo (senha, chave, credencial do túnel ou das contas de teste) MUST constar
  do repositório, do roteiro ou dos registros de publicação; o roteiro indica só onde cada um é
  guardado e quem tem acesso.

**Publicação**

- **FR-006**: Cada versão publicada MUST ter uma identificação única e imutável, ligada ao conteúdo
  exato que foi publicado. O responsável MUST conseguir verificar, no ambiente de produção, qual
  versão está no ar.
- **FR-007**: Antes de toda publicação, uma cópia de segurança do banco MUST ser feita e ter a
  conclusão sem erro confirmada; sem essa confirmação a publicação MUST NOT começar.
- **FR-008**: A publicação MUST ocorrer em janela combinada com os usuários e com o responsável pelo
  servidor de banco, fora do horário de uso e sem coincidir com a rotina das 03:00 nem com o backup
  diário. A interrupção MUST durar no máximo 30 minutos. A primeira publicação, sem usuários, pode ser
  feita a qualquer hora.
- **FR-009**: Se a mudança de estrutura do banco falhar, a versão nova MUST NOT entrar em uso.

**Volta à versão anterior**

- **FR-010**: O roteiro MUST descrever a volta à versão anterior, com e sem restauração da cópia do
  banco, e dizer quando cada uma se aplica. A versão anterior MUST continuar disponível para uso
  imediato até a publicação seguinte.
- **FR-011**: A decisão entre seguir e voltar MUST ser tomada e registrada antes do fim da janela, com
  base em: estrutura do banco aplicada sem erro, versão no ar igual à registrada e conferência de
  acesso (FR-015) aprovada. Entre a cópia de segurança e essa decisão, os usuários MUST NOT registrar
  dado real.
- **FR-012**: A restauração da cópia MUST ser usada somente quando a publicação falhou e nenhum registro
  real foi feito depois da cópia. Fora disso, MUST depender de decisão do responsável pelo projeto, com
  a lista do que será perdido. A restauração MUST NOT ser usada para remover dados de teste.
- **FR-013**: A volta MUST ter sido ensaiada, do começo ao fim, fora do ambiente de produção, antes da
  primeira liberação para uso.

**Conferência em produção**

- **FR-014**: A conferência MUST seguir uma lista escrita de itens, cada um com o passo e o resultado
  esperado definidos antes da execução; o resultado obtido, o momento e quem conferiu MUST ser
  registrados para cada item.
- **FR-015**: Acesso: com contas de teste Admin, Viewer e sem papel, a partir de uma rede externa e
  pelo endereço público, MUST ser conferido que cada uma vê e faz só o que a 001 (FR-001 a FR-003) e a
  005 (FR-022) definem, inclusive por pedidos fora da interface. Esta MUST ser a primeira conferência.
- **FR-016**: Microsoft 365: para cada plano contratado, a quantidade e as pessoas com o plano MUST
  ser iguais às do painel da Microsoft, salvo diferenças previstas nas regras da 001 e da 003, que
  MUST ser listadas. Uma segunda sincronização, sem mudança na Microsoft, MUST resultar em zero
  alterações.
- **FR-017**: Licenças manuais: MUST ser conferido o ciclo de um pacote de teste com uma licença
  filha, da criação à concessão e ao encerramento, com consumo, disponível, validade herdada e
  histórico corretos.
- **FR-018**: Desligamento: com uma pessoa de teste que tem ativo, licença e acesso de teste, MUST ser
  conferido um desligamento aberto e cancelado, sem mudança nos itens, e outro conduzido até a
  conclusão, com todos os itens encerrados.
- **FR-019**: Avisos, disparo manual: a lista de avisos esperados MUST ser escrita antes do disparo, a
  partir dos dados presentes, e MUST incluir ao menos um aviso de renovação do pacote de teste que
  liste a licença filha. Os avisos abertos MUST coincidir com essa lista.
- **FR-020**: Avisos, rotina agendada: na primeira madrugada após a publicação, MUST ser conferido que
  a rotina das 03:00 rodou sozinha e teve sucesso.
- **FR-021**: Avisos, repetição: depois de uma segunda execução da rotina, todo aviso cuja condição
  não mudou MUST continuar sendo um único aviso aberto, sem voltar a não lido.
- **FR-022**: Temas: MUST ser conferido, com duas contas de teste, que cada uma escolhe um tema e o
  reencontra ao entrar de novo, sem afetar a outra.

**Dados de teste**

- **FR-023**: A conferência com dados de teste MUST usar somente contas de teste e registros cujo nome
  (ou etiqueta, no ativo) começa com "TESTE". Registro de teste MUST NOT ser vinculado a registro
  real, nem o contrário.
- **FR-024**: As contas de teste MUST NOT ter licença Microsoft, para não serem trazidas como pessoas
  pela sincronização. A pessoa de teste do desligamento MUST ser cadastrada manualmente.
- **FR-025**: Ao final da conferência, todo registro de teste MUST estar encerrado: vínculos,
  concessões e acessos com data de fim; desligamentos concluídos ou cancelados; pessoa, ativo,
  licenças, pacote e sistema desativados. Depois disso, a rotina MUST ser disparada para que os avisos
  sobre eles se encerrem. Nada MUST ser apagado.
- **FR-026**: Ao final da conferência, as contas de teste MUST perder o acesso ao Deckard (por ação da
  TI no Entra ID, nunca pelo Deckard) até a conferência seguinte. Em publicações seguintes, os
  registros de teste existentes MUST ser reativados e reutilizados.

**Liberação para uso**

- **FR-027**: Na primeira implantação, o Deckard MUST ser liberado para uso somente quando: todos os
  itens de FR-015 a FR-022, menos o FR-020, tiverem resultado registrado; nenhuma falha de acesso, permissão,
  sincronização ou integridade dos dados estiver em aberto; os dados de teste estiverem encerrados; e o
  teste de restauração da 002 (FR-007 daquela spec) tiver sido feito e conferido. A decisão MUST ser
  registrada com autor e momento.
- **FR-028**: Até a liberação para uso, os únicos dados reais no Deckard MUST ser os trazidos pela
  sincronização com o Entra ID.
- **FR-028a**: Nas publicações seguintes, o uso MUST ser retomado no fim da janela, depois da decisão de
  seguir (FR-011). Os demais itens da conferência MUST ser executados com o Deckard já em uso, até o
  fim do dia útil seguinte, e falha encontrada neles MUST ser tratada conforme FR-012 e FR-037.

**Carga inicial dos dados reais**

- **FR-029**: A carga MUST ser feita por contas Admin reais, nunca pelas de teste, com as funções já
  existentes do Deckard, para que autor, momento e regras valham como em qualquer registro.
- **FR-030**: A carga MUST ter três etapas, nesta ordem: (1) ativos e detentores atuais, incluindo o
  cadastro dos terceirizados; (2) pacotes e licenças atuais, com as concessões, e os campos dos planos
  Microsoft 365 que o Entra não informa; (3) catálogo de sistemas e acessos de cada pessoa. Cada etapa
  pode ser concluída e conferida em data diferente.
- **FR-031**: Cada etapa MUST ter uma fonte de comparação indicada antes de começar. Lista já existente
  MUST ser conferida com a realidade (o equipamento, quem o usa, o painel do fornecedor) antes de valer
  como fonte. A etapa MUST ser dada como concluída somente quando 100% dos itens da fonte estiverem no
  Deckard com os valores corretos.
- **FR-032**: Uma funcionalidade MUST ser registrada como "conferida com dados reais" somente
  depois da etapa correspondente: pessoas e planos Microsoft 365, após a primeira sincronização;
  ativos, após a etapa 1; licenças, após a 2; acessos, após a 3; desligamento e avisos, após as três.
- **FR-033**: Nenhum desligamento MUST ser aberto para pessoa real só para conferência; a conferência
  do desligamento com dados reais é feita comparando os itens concedidos na tela da pessoa.

**Roteiro e registro**

- **FR-034**: O roteiro MUST ficar registrado junto da documentação de implantação já existente do
  projeto, como documento único, em português, cobrindo preparação, publicação, conferência,
  encerramento dos dados de teste, volta e liberação para uso; e MUST ser corrigido ao final da
  primeira implantação com os desvios encontrados.
- **FR-035**: Cada publicação MUST gerar um registro com: versão publicada e anterior, data e duração
  da interrupção, quem conduziu, cópia de segurança usada, resultado de cada item da conferência,
  registros de teste usados e como foram encerrados, desvios, e a decisão de liberar ou voltar. O
  registro MUST NOT conter dados pessoais de colaboradores.
- **FR-036**: O roteiro MUST distinguir o que se repete em toda publicação do que é só da primeira
  (preparo dos servidores, teste de restauração, liberação para uso e carga inicial).

**Limites**

- **FR-037**: Esta feature MUST NOT acrescentar nem mudar regra de negócio, tela ou permissão.
  Defeito encontrado na conferência MUST ser registrado e corrigido em nova versão, publicada pelo
  mesmo roteiro.

### Key Entities

Nenhuma entidade de dados nova no Deckard. Os itens abaixo são documentos e registros da implantação:

- **Versão publicada**: conteúdo exato do Deckard posto em produção. Identificação única, data, versão
  anterior.
- **Cópia de segurança pré-publicação**: cópia do banco feita imediatamente antes de publicar.
  Identificação, momento, confirmação de conclusão. Distinta do backup diário da 002.
- **Roteiro de implantação**: documento reutilizável com os passos, os itens de conferência e os
  critérios de liberação e de volta.
- **Registro de publicação**: o que aconteceu em uma publicação (FR-035).
- **Conjunto de teste**: contas de teste (Admin, Viewer, sem papel) e registros "TESTE" (uma pessoa,
  um ativo, um pacote, uma licença filha, um sistema), reutilizados a cada publicação.
- **Etapa de carga**: grupo de dados reais a registrar, com a fonte de comparação, a situação
  (pendente, concluída) e o resultado da conferência.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Na primeira implantação, 100% dos itens da conferência, menos a rotina agendada, têm resultado, momento e autor
  registrados antes da liberação para uso, sem falha em aberto de acesso, permissão, sincronização ou
  integridade.
- **SC-002**: A interrupção de cada publicação dura no máximo 30 minutos e ocorre inteira dentro da
  janela combinada.
- **SC-003**: No ensaio, a volta à versão anterior é concluída em até 30 minutos a partir da decisão,
  com 100% dos dados anteriores à publicação preservados.
- **SC-004**: 100% das tentativas de consultar ou alterar dados além do papel da conta são recusadas, e
  nenhuma conexão direta de fora da rede chega ao servidor de aplicação ou ao de banco.
- **SC-005**: 100% dos planos Microsoft 365 têm quantidade e pessoas iguais às do painel da Microsoft,
  descontadas as diferenças previstas e listadas; a segunda sincronização mostra zero alterações.
- **SC-006**: Ao final da conferência, zero registros "TESTE" estão ativos ou abertos, zero avisos
  abertos se referem a eles e zero registros reais foram criados ou alterados pelos testes.
- **SC-007**: A rotina agendada roda às 03:00 da primeira madrugada, sem ação humana, e gera zero
  avisos repetidos.
- **SC-008**: Concluídas as etapas da carga, 100% dos ativos, pacotes, licenças, sistemas e acessos das
  fontes de comparação estão no Deckard com os valores corretos.
- **SC-009**: Uma pessoa da TI que não participou da primeira implantação explica, só com o roteiro,
  todos os passos da próxima publicação e da volta, sem perguntas em aberto.

## Assumptions

- **Versão publicada**: é a versão atual do sistema, que inclui também a 002 (banco no servidor da
  empresa) e a 006 (temas), além das funcionalidades citadas no pedido; não há publicação parcial.
- **Primeira publicação**: o Deckard nunca esteve em produção; o banco de produção está vazio e não há
  versão anterior para a qual voltar.
- **Períodos anteriores de uso dos ativos**: registrados pelo Admin na medida em que forem conhecidos
  (001, Assumptions); não são condição para concluir a etapa de ativos.
- **Forma da carga**: manual, pelas telas. São ~40 ativos, ~30 pessoas e poucas dezenas de licenças;
  não se constrói importação.
- **Janela e duração**: "fora do horário de uso" é fora de 8h às 18h em dias úteis; "curta" é até 30
  minutos. A primeira publicação não interrompe ninguém, mas a janela é combinada com o responsável
  pelo servidor de banco, que é compartilhado com outros sistemas.
- **Teste de restauração da 002**: pode usar a pessoa, o ativo e o vínculo de teste, já que aquela spec
  exige só que existam registros; é feito com o backup diário da primeira noite.
- **Contas de teste**: as três existem, ou são criadas pela TI, na mesma organização Microsoft usada em
  produção; papéis e bloqueio são dados pela TI no Entra ID, que o Deckard só lê.
- **Servidores, endereço público e túnel** são providenciados pela TI; a compra ou criação deles não
  faz parte desta feature.
- **Fim da feature**: a implantação termina quando as três etapas da carga estiverem conferidas e o
  roteiro, revisado. O Deckard já pode ser usado desde a liberação para uso.
- **Fora de escopo**: publicação automática, ambiente de homologação permanente, monitoramento, alta
  disponibilidade e importação de dados.
