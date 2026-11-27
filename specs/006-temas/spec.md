# Feature Specification: Temas da interface

**Feature Branch**: `spec006-addthemes`

**Created**: 2026-11-27

**Status**: Draft

**Input**: User description: "006-temas — Seleção de tema da interface por usuário, antes da
implantação em produção. Problema: o Deckard tem um único visual claro, sem identidade e sem opção
para quem prefere tema escuro. Dois temas, e só dois: 'Nord' (escuro, inspirado na paleta Nord:
Polar Night, Snow Storm, Frost e Aurora) e 'Off-white' (claro, em tom de papel, sem branco puro).
Dois botões só com ícone no cabeçalho, à direita, logo antes do nome do usuário: sol para
Off-white e lua para Nord, com dica ao passar o mouse ('Tema claro' / 'Tema escuro'); o botão do
tema ativo fica destacado e é anunciado como pressionado para leitores de tela; iguais para Admin e
Viewer. A troca vale na hora, sem recarregar. O logo do cabeçalho acompanha o tema e substitui o
texto 'Deckard': deckardb.png (ciano) no Nord, deckardw.png (grafite) no Off-white. Todas as telas,
diálogos, tabelas, selos e avisos (toasts) legíveis nos dois temas. A escolha é preferência do
usuário, gravada no banco por usuário, identificado pelo id do Entra ID (oid) do token, não pelo
e-mail; o Entra continua somente leitura. Quem nunca escolheu segue o tema do sistema, inclusive
quando ele muda com o Deckard aberto; depois da primeira escolha, vale a escolha. Só Admin e Viewer
gravam preferência; quem não tem papel vê 'sem acesso' no tema do sistema. Falha na gravação volta
ao tema anterior com aviso; falha na leitura abre no tema do sistema e o Deckard funciona
normalmente. Depois do login, o tema errado não pode piscar. A preferência é configuração, não
histórico: atualizada no lugar e nunca apagada; não existe 'voltar a seguir o sistema'. Fora de
escopo: mais de dois temas, outras preferências, tema escolhido pelo Admin para outras pessoas.
Critérios: troca em menos de 1 s; contraste WCAG AA (4,5:1) nos dois temas; a escolha sobrevive a
recarregar e a outro computador; dois usuários não afetam um ao outro."

## Clarifications

### Session 2026-11-27

- Q: O Viewer gravar a própria preferência conflita com o princípio X da constitution ("escrita
  exige o papel Admin")? → A: Esclarecer o princípio X (PATCH 3.0.0 → 3.0.1): a exigência de Admin
  vale para os dados do sistema; a preferência de interface do próprio usuário fica de fora e pode
  ser gravada por qualquer usuário com papel. Nenhuma outra escrita é liberada ao Viewer (FR-015).

## Relação com as features anteriores

Esta feature muda só a aparência das telas das features 001 a 005 e acrescenta a preferência de
tema de cada usuário. Nenhuma regra, dado de negócio ou permissão dessas features muda.

| Item existente | Mudança nesta feature |
|---|---|
| Cabeçalho com o texto "Deckard" e o nome do usuário (001) | O texto vira o logo do tema ativo; os dois botões de tema entram antes do nome (FR-004 a FR-009) |
| Visual claro único em todas as telas | Dois temas, Nord e Off-white, aplicados a todas as telas, diálogos, tabelas, selos e avisos (FR-001 a FR-003) |
| Tela "sem acesso" para quem entra sem papel (001) | Passa a seguir o tema do sistema, sem botões de tema (FR-016) |
| Papéis Admin e Viewer (001) | Os dois gravam a própria preferência de tema (FR-015) |

A implantação em produção, que a 005 atribuía à "006", passa para a feature seguinte; esta feature
também é construída e validada só no ambiente de desenvolvimento.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Escolher o tema e vê-lo valer na hora (Priority: P1)

O usuário (Admin ou Viewer) clica na lua no cabeçalho e o Deckard inteiro passa para o tema Nord,
escuro, na mesma hora, sem recarregar: telas, tabelas, diálogos, selos, avisos e o logo, que passa a
ser o ciano. Clicando no sol, tudo volta para o Off-white, claro em tom de papel, com o logo
grafite. O botão do tema ativo fica destacado.

**Why this priority**: é o problema descrito: hoje não existe opção para quem prefere tema escuro, e
o visual não tem identidade.

**Independent Test**: entrar como Admin e como Viewer, alternar entre os dois temas em cada tela
principal (listas, detalhes, diálogos, avisos) e conferir a troca imediata, o logo correspondente,
o destaque do botão ativo e a legibilidade de todo texto.

**Acceptance Scenarios**:

1. **Given** um usuário com papel no tema Off-white, **When** clica na lua, **Then** todas as partes
   da tela passam para o tema Nord em menos de 1 segundo, sem recarregar a página e sem perder o que
   estava preenchido ou aberto.
2. **Given** o tema Nord ativo, **When** o usuário olha o cabeçalho, **Then** vê o logo ciano no
   lugar do texto "Deckard", a lua destacada e o sol sem destaque.
3. **Given** o tema Off-white ativo, **When** o usuário olha o cabeçalho, **Then** vê o logo
   grafite, o sol destacado e a lua sem destaque.
4. **Given** qualquer um dos temas, **When** o usuário passa o mouse sobre o sol ou a lua, **Then**
   aparece a dica "Tema claro" ou "Tema escuro", respectivamente.
5. **Given** um leitor de tela, **When** o foco chega aos botões de tema, **Then** cada botão é
   anunciado pelo nome ("Tema claro" / "Tema escuro") e o do tema ativo é anunciado como pressionado.
6. **Given** um diálogo, uma tabela, um selo de situação ou um aviso (toast) na tela, **When** o
   tema muda, **Then** o elemento continua legível, com o contraste mínimo de SC-002.
7. **Given** o tema ativo, **When** o usuário clica no botão desse mesmo tema, **Then** nada muda.

---

### User Story 2 - A escolha acompanha o usuário (Priority: P1)

O usuário escolhe o tema uma vez e o Deckard abre sempre nele, ao recarregar a página, em outro
navegador ou em outro computador. Cada pessoa tem a sua escolha; a de uma não muda a de outra.

**Why this priority**: sem guardar a escolha, o usuário teria de trocar o tema a cada acesso, e a
troca da US1 perderia o valor.

**Independent Test**: escolher Nord com um usuário, recarregar a página e entrar em outro navegador
com o mesmo usuário; conferir que abre em Nord nas duas vezes. Entrar com outro usuário que escolheu
Off-white e conferir que cada um continua no seu tema.

**Acceptance Scenarios**:

1. **Given** um usuário que escolheu Nord, **When** recarrega a página, **Then** o Deckard abre em
   Nord.
2. **Given** um usuário que escolheu Nord em um computador, **When** entra no Deckard em outro
   computador ou navegador, **Then** o Deckard abre em Nord.
3. **Given** o usuário A com Nord e o usuário B com Off-white, **When** cada um troca ou mantém o
   seu tema, **Then** a escolha de um nunca muda a do outro, mesmo usando o mesmo computador em
   momentos diferentes.
4. **Given** um usuário que escolheu Nord, **When** o nome ou o e-mail dele muda no Entra ID,
   **Then** a escolha continua valendo.
5. **Given** um usuário que já escolheu um tema, **When** depois do login o Deckard é carregado,
   **Then** nenhuma tela com conteúdo aparece, nem por um instante, num tema diferente do escolhido.

---

### User Story 3 - Seguir o sistema até a primeira escolha (Priority: P2)

Quem nunca escolheu um tema vê o Deckard no tema do sistema operacional ou do navegador: escuro
(Nord) se o sistema está escuro, claro (Off-white) se está claro. Se o sistema muda de tema com o
Deckard aberto, o Deckard muda junto. Depois da primeira escolha, vale a escolha, qualquer que seja
o tema do sistema.

**Why this priority**: dá um bom ponto de partida sem exigir ação, mas o valor principal está nas
US1 e US2.

**Independent Test**: com um usuário sem escolha, alternar o tema do sistema com o Deckard aberto e
conferir que o Deckard acompanha; escolher um tema e alternar o sistema de novo, conferindo que o
Deckard não muda mais.

**Acceptance Scenarios**:

1. **Given** um usuário que nunca escolheu e o sistema em modo escuro, **When** entra no Deckard,
   **Then** vê o tema Nord, com a lua destacada.
2. **Given** um usuário que nunca escolheu e o sistema em modo claro (ou sem preferência declarada),
   **When** entra no Deckard, **Then** vê o tema Off-white, com o sol destacado.
3. **Given** um usuário que nunca escolheu, com o Deckard aberto, **When** o sistema muda de claro
   para escuro, **Then** o Deckard passa para Nord sem recarregar.
4. **Given** um usuário que já escolheu Off-white, **When** o sistema muda para escuro, **Then** o
   Deckard continua em Off-white.

---

### User Story 4 - Falhas não atrapalham o uso (Priority: P2)

Se a escolha não puder ser gravada, o tema volta ao que estava e o usuário é avisado. Se a
preferência não puder ser lida, o Deckard abre no tema do sistema e funciona normalmente.

**Why this priority**: o tema é acessório; uma falha nele nunca pode impedir o trabalho nem deixar o
usuário achando que a escolha foi guardada quando não foi.

**Independent Test**: simular falha na gravação e conferir a volta ao tema anterior com aviso;
simular falha na leitura e conferir que o Deckard abre no tema do sistema e o resto funciona.

**Acceptance Scenarios**:

1. **Given** o tema Off-white ativo, **When** o usuário clica na lua e a gravação falha, **Then** o
   Deckard volta ao Off-white e mostra um aviso dizendo que o tema não pôde ser salvo.
2. **Given** a preferência não pode ser lida ao entrar, **When** o Deckard abre, **Then** usa o tema
   do sistema (e o acompanha, como na US3), e as demais telas e funções continuam disponíveis
   segundo o estado do restante do sistema.
3. **Given** a leitura falhou, **When** o usuário escolhe um tema e a gravação dá certo, **Then** a
   escolha passa a valer como em qualquer outra gravação.

---

### Edge Cases

- **Usuário sem papel**: vê a tela "sem acesso" no tema do sistema, sem os botões de tema; nada é
  gravado para ele (FR-016).
- **Cliques seguidos** (lua, sol, lua antes de as gravações terminarem): o tema na tela e a
  preferência gravada terminam iguais ao último clique; um erro de uma gravação antiga não desfaz uma
  escolha mais nova que deu certo.
- **Gravação falha depois de outra troca**: o tema volta ao último tema gravado com sucesso, não a um
  tema intermediário.
- **Duas abas ou dois computadores abertos ao mesmo tempo**: a troca em um deles não precisa aparecer
  na hora no outro; o outro passa a usar a escolha nova quando a página for carregada de novo. A
  última gravação vale.
- **Tela antes do login e tela de carregamento**: aparecem no tema do sistema (antes do login não se
  sabe quem é o usuário); depois do login, nenhuma tela com conteúdo aparece antes de o tema do
  usuário ser conhecido (FR-012).
- **Imagem do logo indisponível**: o cabeçalho mostra o nome "Deckard" no lugar, como texto
  alternativo do logo.
- **Navegador sem preferência de tema declarada**: conta como sistema claro (Off-white).
- **Usuário que perde o papel depois de escolher**: vê a tela "sem acesso" no tema do sistema; a
  preferência fica guardada e volta a valer se o papel for devolvido.

## Requirements *(mandatory)*

### Functional Requirements

**Temas**

- **FR-001**: O Deckard MUST ter exatamente dois temas: "Nord", escuro, com cores inspiradas na
  paleta Nord (Polar Night para fundos, Snow Storm para texto, Frost para destaques e Aurora para
  sinais de sucesso, atenção e erro); e "Off-white", claro, com fundo em tom de papel e nenhuma
  superfície em branco puro.
- **FR-002**: Todas as telas, cabeçalho, menus, formulários, campos, tabelas, diálogos, selos de
  situação e de gravidade, avisos (toasts), dicas e mensagens de erro MUST seguir o tema ativo e
  ficar legíveis nele, com o contraste de SC-002.
- **FR-003**: Os significados de cor que já existem (por exemplo, gravidades dos avisos da 005 e
  situações de ativos, licenças e desligamentos) MUST continuar distinguíveis entre si nos dois
  temas.

**Cabeçalho**

- **FR-004**: O cabeçalho MUST mostrar o logo do Deckard no lugar do texto "Deckard": a versão ciano
  no tema Nord e a versão grafite no tema Off-white, trocando junto com o tema. O logo MUST ter
  "Deckard" como texto alternativo.
- **FR-005**: O cabeçalho MUST mostrar, à direita e logo antes do nome do usuário, dois botões só
  com ícone: sol (Off-white) e lua (Nord).
- **FR-006**: Cada botão MUST mostrar uma dica ao passar o mouse ou receber o foco: "Tema claro" no
  sol e "Tema escuro" na lua; esse mesmo texto MUST ser o nome do botão para leitores de tela.
- **FR-007**: O botão do tema ativo MUST ficar visualmente destacado e ser anunciado como pressionado
  para leitores de tela; o outro, como não pressionado.
- **FR-008**: Os botões MUST ser acionáveis pelo teclado.
- **FR-009**: Os botões e o logo MUST ser iguais para Admin e Viewer.

**Troca e preferência**

- **FR-010**: Ao clicar no botão do outro tema, o Deckard MUST aplicar o tema na hora, sem recarregar
  a página e sem perder dados preenchidos, diálogos abertos ou a posição na tela, e MUST gravar a
  escolha como preferência do usuário. Clicar no botão do tema ativo não muda nada.
- **FR-011**: A preferência MUST ser guardada no Deckard por usuário, de forma que valha em qualquer
  computador ou navegador em que ele entre.
- **FR-012**: Depois do login, o Deckard MUST abrir no tema da preferência do usuário, sem mostrar
  nenhuma tela com conteúdo em outro tema antes dele.
- **FR-013**: O usuário MUST ser identificado pelo identificador imutável da conta no Entra ID que
  vem com o login, e nunca pelo e-mail ou pelo nome, que podem mudar. O Deckard não escreve nada no
  Entra ID (constitution IV).
- **FR-014**: A preferência MUST ser uma configuração atualizada no lugar: cada escolha substitui a
  anterior, sem histórico de escolhas, e a preferência nunca é apagada. Não há opção de voltar a
  seguir o sistema.
- **FR-015**: Usuários com papel Admin ou Viewer MUST poder gravar a própria preferência, e somente a
  própria; ninguém escolhe o tema de outra pessoa. Essa é a única escrita permitida ao Viewer
  (constitution X, esclarecida na versão 3.0.1).
- **FR-016**: Usuários sem papel MUST ver a tela "sem acesso" no tema do sistema, sem botões de
  tema, e o Deckard MUST recusar gravar preferência para eles.

**Tema do sistema**

- **FR-017**: Enquanto o usuário não tiver escolhido um tema, o Deckard MUST usar Nord se o sistema
  operacional ou o navegador indicar modo escuro, e Off-white em qualquer outro caso; o botão
  correspondente MUST aparecer como ativo.
- **FR-018**: Enquanto o usuário não tiver escolhido, o Deckard MUST acompanhar a mudança de tema do
  sistema com a página aberta, sem recarregar. Depois da primeira escolha, a mudança do sistema MUST
  ser ignorada.

**Falhas**

- **FR-019**: Se a gravação da escolha falhar, o Deckard MUST voltar ao último tema gravado com
  sucesso (ou ao do sistema, se o usuário nunca gravou) e MUST mostrar um aviso dizendo que o tema não
  pôde ser salvo.
- **FR-020**: Se a preferência não puder ser lida, o Deckard MUST abrir no tema do sistema, segui-lo
  como em FR-018 e funcionar normalmente; a falha do tema MUST NOT impedir o uso de nenhuma outra
  tela ou função.
- **FR-021**: Com cliques seguidos, o tema exibido e a preferência gravada MUST terminar iguais à
  última escolha do usuário; a resposta de uma gravação anterior MUST NOT desfazer uma escolha mais
  nova.

### Key Entities *(include if feature involves data)*

- **Preferência de tema**: a escolha de tema de um usuário do Deckard. Atributos: o identificador da
  conta no Entra ID (único; um registro por usuário), o tema escolhido (Nord ou Off-white) e quando
  foi alterada pela última vez. Só existe depois da primeira escolha; a ausência significa "segue o
  sistema". É atualizada no lugar e nunca apagada. Não se liga a pessoas, ativos nem licenças.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Depois do clique no botão de tema, a tela inteira aparece no novo tema em menos de 1
  segundo.
- **SC-002**: Todo texto do Deckard tem contraste de pelo menos 4,5:1 com o fundo (WCAG 2.x nível
  AA) nos dois temas, conferido em todas as telas, diálogos, tabelas, selos, avisos e dicas.
- **SC-003**: Em 100% dos testes, a escolha feita por um usuário continua valendo depois de
  recarregar a página e ao entrar em outro computador ou navegador.
- **SC-004**: Em 100% dos testes com dois usuários, a escolha de um nunca altera a do outro.
- **SC-005**: Em nenhum carregamento depois do login de um usuário com escolha aparece, mesmo por um
  instante, uma tela com conteúdo no tema diferente do escolhido.
- **SC-006**: Com a gravação ou a leitura da preferência indisponível, todas as demais funções do
  Deckard continuam disponíveis e o usuário vê o aviso de FR-019 sempre que uma gravação falha.
- **SC-007**: Nenhum branco puro aparece em superfícies do tema Off-white.

## Assumptions

- O logo nos dois temas usa as imagens já existentes no projeto (ciano para Nord, grafite para
  Off-white); elas têm contraste suficiente sobre o fundo do cabeçalho de cada tema.
- O identificador imutável da conta no Entra ID já vem no login de todo usuário; nenhuma informação
  nova é pedida ao Entra ID.
- A tela antes do login e a tela de carregamento seguem o tema do sistema, porque antes do login não
  se sabe quem é o usuário; só as telas com conteúdo precisam respeitar a escolha (FR-012).
- Não há sincronização ao vivo da escolha entre abas ou computadores abertos ao mesmo tempo; a outra
  aba adota a escolha ao ser carregada de novo.
- A preferência não aparece em nenhuma tela de administração e não é exportada; serve só para abrir
  o Deckard no tema certo.
- Mais de dois temas, outras preferências do usuário e tema escolhido pelo Admin para outras pessoas
  ficam fora de escopo.
- Construída e validada só no ambiente de desenvolvimento, com as contas de teste (Admin, Viewer e
  sem papel); a implantação em produção fica para a feature seguinte.
