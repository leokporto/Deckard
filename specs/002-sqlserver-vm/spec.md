# Feature Specification: Banco de produção na VM da empresa

**Feature Branch**: `002-sqlserver-vm`

**Created**: 2026-10-29

**Status**: Draft

**Input**: User description: "sqlserver-vm — Banco de produção do Deckard no SQL Server da VM da
empresa, no lugar do Azure SQL Database gratuito. Mudança de infraestrutura que altera o
comportamento visível definido na feature 001. Sem espera de retomada do banco; some o aviso de
banco sendo iniciado (revoga FR-033 da 001); banco indisponível mostra 'O banco de dados está
indisponível no momento. Tente novamente.' (substitui FR-034 da 001); sem cota nem alerta de cota
(revoga FR-035 da 001). O banco entra no backup diário da VM, a restauração é testada antes da
produção e o Deckard acessa o banco só pela rede interna, com credencial própria que não administra
o servidor. Fora de escopo: alta disponibilidade, réplicas, migração de dados, mudança de regra de
negócio da 001."

## Clarifications

### Session 2026-10-29

- Q: Quando o teste de restauração for feito antes da produção, o banco precisa já ter dados
  registrados? → A: Sim: pelo menos 1 pessoa, 1 ativo e 1 vínculo registrados antes do backup
  testado (podem ser os primeiros registros reais).
- Q: De quais máquinas o SQL Server da VM pode aceitar conexões? → A: Mantém a regra de rede atual
  da VM (rede interna); só se garante que o host do Deckard está liberado e que não há acesso de
  fora da rede interna. O isolamento do banco do Deckard vem da credencial restrita (FR-009).

## Relação com a feature 001

Esta feature altera requisitos da [001-pessoas-ativos](../001-pessoas-ativos/spec.md). Nenhuma regra
de negócio da 001 muda; só o comportamento ligado ao banco de dados:

| Item da 001 | Situação nesta feature |
|---|---|
| FR-033 (aviso "banco sendo iniciado" após 5 s) | Revogado (FR-001 e FR-002) |
| FR-034 (mensagem de indisponibilidade citando o limite gratuito) | Substituído (FR-003) |
| FR-035 (alerta de cota gratuita) | Revogado (FR-004) |
| SC-001 (ressalva da retomada do banco) | Ressalva removida (SC-001) |
| Edge cases "primeiro acesso após inatividade" e "cota esgotada" | Deixam de existir |
| Premissa de escala "exceto no primeiro acesso após ~15 min sem uso" | Ressalva removida |

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Usar o Deckard sem espera de retomada do banco (Priority: P1)

Um usuário (Admin ou Viewer) abre o Deckard a qualquer hora, inclusive depois de horas ou dias sem
ninguém usar, e as telas respondem de imediato. Não aparece mais nenhum aviso de que o banco está
sendo iniciado.

**Why this priority**: é o efeito visível da troca para quem usa o sistema todo dia e elimina a
única exceção ao requisito de resposta imediata da 001.

**Independent Test**: com o Deckard apontando para o banco da VM, deixar o sistema sem uso por mais
de 15 minutos, abrir a lista de ativos e verificar que ela carrega de imediato e que nenhum aviso
de "banco sendo iniciado" aparece, nem nessa tela nem em uma operação que demore 5 s ou mais.

**Acceptance Scenarios**:

1. **Given** o Deckard ficou sem uso por mais de 15 minutos, **When** um usuário abre qualquer
   tela, **Then** ela responde de forma imediata na percepção do usuário, sem aviso de retomada.
2. **Given** uma tela ou operação demora 5 s ou mais por qualquer motivo, **When** o usuário
   aguarda, **Then** a interface mantém o indicador de carregamento e não exibe o aviso "O banco de
   dados está sendo iniciado, isso pode levar até 1 minuto".
3. **Given** o fim de um mês com uso normal, **When** começa o mês seguinte, **Then** nada muda no
   funcionamento: não há cota, limite mensal nem alerta de cota.

---

### User Story 2 - Saber que o banco está fora do ar sem perder nada (Priority: P1)

Quando o banco não responde (VM desligada, rede fora, credencial errada), o usuário vê uma mensagem
clara em português e pode tentar de novo depois. Nada do que já estava registrado se altera ou se
perde, e nenhuma operação fica gravada pela metade.

**Why this priority**: com o banco num servidor da empresa, a falha passa a ser uma queda e não uma
pausa ou cota; a mensagem antiga, que fala de limite gratuito, ficaria errada e induziria o usuário
a esperar até o dia 1º.

**Independent Test**: com o banco inacessível, abrir uma tela e tentar registrar uma entrega;
verificar a mensagem nova nas duas situações; religar o banco e verificar que os dados estão
intactos e que a entrega não foi gravada.

**Acceptance Scenarios**:

1. **Given** o banco está inacessível, **When** o usuário abre qualquer tela que depende de dados,
   **Then** vê a mensagem "O banco de dados está indisponível no momento. Tente novamente.".
2. **Given** o banco está inacessível, **When** o Admin tenta uma operação de escrita, **Then** vê a
   mesma mensagem, a operação não é gravada nem parcialmente, e nada do que já existia é alterado.
3. **Given** o banco volta a responder, **When** o usuário tenta de novo, **Then** a tela carrega
   normalmente com todos os dados anteriores à queda.
4. **Given** qualquer situação de indisponibilidade, **When** a mensagem é exibida, **Then** ela não
   menciona limite gratuito, cota nem data de retorno.

---

### User Story 3 - Recuperar os dados a partir do backup (Priority: P2)

O responsável pelo sistema sabe que o banco do Deckard é copiado todos os dias junto com os outros
bancos da VM e, antes de colocar o Deckard em produção, comprova que uma cópia pode ser restaurada
e tem os mesmos dados do original.

**Why this priority**: o valor do Deckard é o histórico ("quem estava com o quê, e quando"); um
backup nunca restaurado não garante esse histórico. Não afeta o uso diário, por isso P2.

**Independent Test**: depois do backup diário, restaurar a cópia mais recente num banco descartável,
comparar as contagens de pessoas, ativos e vínculos com o banco original e descartar a cópia.

**Acceptance Scenarios**:

1. **Given** o banco do Deckard está em produção, **When** o backup diário da VM roda, **Then** o
   banco do Deckard está entre os bancos copiados.
2. **Given** existe um backup recente gerado com pelo menos 1 pessoa, 1 ativo e 1 vínculo, **When** ele é restaurado num banco descartável, **Then** as
   contagens de pessoas, ativos e vínculos ativo ↔ pessoa são iguais às do banco original no momento
   do backup.
3. **Given** a restauração foi conferida, **When** o teste termina, **Then** o banco descartável é
   removido e o banco de produção não foi tocado.

---

### User Story 4 - Acesso ao banco restrito ao Deckard (Priority: P2)

O Deckard acessa o banco da VM apenas pela rede interna e com uma credencial própria, que só tem
poder sobre o banco do Deckard e não administra o servidor nem os outros bancos.

**Why this priority**: a VM hospeda outros bancos da empresa; um vazamento da credencial do Deckard
não pode afetá-los. Não muda o uso diário, por isso P2.

**Independent Test**: com a credencial do Deckard, tentar acessar outro banco da VM e executar uma
ação administrativa do servidor; as duas tentativas são recusadas. Tentar conectar a partir de uma
máquina fora da rede interna; a conexão não é estabelecida.

**Acceptance Scenarios**:

1. **Given** a credencial do Deckard, **When** ela é usada para ler outro banco da VM, **Then** o
   acesso é recusado.
2. **Given** a credencial do Deckard, **When** ela é usada para uma ação de administração do
   servidor (criar login, alterar configuração do servidor), **Then** a ação é recusada.
3. **Given** uma máquina fora da rede interna da empresa, **When** ela tenta conectar ao banco,
   **Then** a conexão não é estabelecida.
4. **Given** a credencial do Deckard, **When** a aplicação aplica a estrutura do banco e opera
   normalmente, **Then** todas as funcionalidades da 001 funcionam.

---

### Edge Cases

- VM reinicia enquanto o Deckard está no ar: as requisições durante a queda mostram a mensagem de
  indisponibilidade; quando a VM volta, o Deckard volta a responder sem ser reiniciado.
- VM e host do Deckard ligam ao mesmo tempo (queda de energia, por exemplo): o Deckard aguarda o
  banco por um tempo limitado antes de aplicar a estrutura do banco; se o banco não aparecer, a
  inicialização falha com registro em log, sem aplicar estrutura pela metade.
- Falha passageira de rede ou deadlock durante uma operação: o sistema tenta de novo
  automaticamente (princípio IX da constitution); só mostra a mensagem se as tentativas se esgotarem.
- Credencial errada ou expirada: tratada como banco indisponível para o usuário; o motivo real fica
  no log do servidor.
- Aplicação iniciando com o banco fora do ar ou com credencial errada: ela não começa a responder
  até conseguir conectar; nesse intervalo o usuário vê a página de erro do acesso externo, não a
  mensagem de FR-003. A aplicação reinicia sozinha e volta quando o banco responder; com credencial
  errada, só depois de a credencial ser corrigida.
- Backup diário falha numa noite: o tratamento é o mesmo já usado pela rotina de backup da VM para
  os outros bancos; o Deckard não monitora o backup.
- Restauração cujas contagens não batem: o Deckard não vai para produção até a causa ser entendida e
  uma nova restauração ser conferida.

## Requirements *(mandatory)*

### Functional Requirements

**Comportamento visível**

- **FR-001**: A interface MUST NOT exibir o aviso "O banco de dados está sendo iniciado, isso pode
  levar até 1 minuto" em nenhuma situação. Revoga o FR-033 da 001.
- **FR-002**: Quando uma tela ou operação demorar, a interface MUST manter o indicador de carregamento
  já existente, sem aviso adicional ligado ao banco.
- **FR-003**: Com a aplicação no ar, banco de dados indisponível depois das tentativas automáticas (servidor desligado,
  rede fora, credencial inválida) MUST resultar na mensagem pt-BR "O banco de dados está indisponível
  no momento. Tente novamente.", sem alterar nem perder dados e sem gravar operação pela metade.
  Substitui o FR-034 da 001.
- **FR-004**: O sistema MUST NOT ter cota, limite mensal de uso do banco nem alerta de cota. Revoga o
  FR-035 da 001.
- **FR-005**: Depois de uma indisponibilidade do banco, o sistema MUST voltar a responder sozinho
  assim que o banco voltar, sem reinício manual da aplicação.

**Operação**

- **FR-006**: O banco de produção do Deckard MUST ser incluído na rotina de backup diário que a VM já
  executa para os outros bancos.
- **FR-007**: Antes de o Deckard entrar em produção, o backup mais recente MUST ser restaurado num
  banco descartável e conferido. O backup testado MUST ter sido gerado com pelo menos 1 pessoa,
  1 ativo e 1 vínculo ativo ↔ pessoa registrados (podem ser os primeiros registros reais). Conferência: contagens de pessoas, ativos e vínculos ativo ↔ pessoa iguais às do
  banco original. O banco descartável MUST ser removido ao final. O resultado é registrado.
- **FR-008**: O Deckard MUST acessar o banco somente pela rede interna da empresa. O servidor de
  banco MUST NOT aceitar conexões vindas de fora da rede interna, e o host do Deckard MUST estar
  liberado para conectar. A regra de rede da VM para os demais clientes internos não muda; o
  isolamento do banco do Deckard dentro da rede interna é garantido pela credencial (FR-009).
- **FR-009**: O Deckard MUST usar uma credencial própria, com poder apenas sobre o banco do Deckard
  (incluindo aplicar a estrutura do banco) e sem nenhum poder de administração do servidor ou acesso
  a outros bancos.
- **FR-010**: A credencial do banco MUST NOT ser versionada; ausência dela impede a aplicação de
  iniciar (princípio X da constitution).
- **FR-011**: Os ambientes de desenvolvimento e de testes MUST usar a mesma versão principal do
  servidor de banco usada em produção, para que os testes reflitam o comportamento de produção.

**Documentação**

- **FR-012**: As instruções de implantação MUST descrever o preparo do banco na VM (criação da
  credencial, liberação de rede, inclusão no backup, teste de restauração) e MUST NOT conter mais
  instruções sobre oferta gratuita, cota, pausa automática ou firewall por IP público.
- **FR-013**: Os documentos da 001 que descrevem a retomada do banco, a cota e o Azure MUST ser
  atualizados ou marcados como substituídos por esta feature.

### Key Entities

Nenhuma entidade de dados nova ou alterada. A estrutura do banco definida na 001 é mantida.

- **Backup do banco do Deckard**: cópia diária gerada pela rotina existente da VM; usada no teste de
  restauração.
- **Credencial do Deckard no banco**: identidade própria do Deckard no servidor de banco, restrita ao
  banco do Deckard.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Para qualquer ativo em uso, um usuário responde "quem usou esta máquina antes e em que
  período" em menos de 30 segundos a partir da tela da pessoa ou do ativo, sem exceção, inclusive no
  primeiro acesso do dia. Substitui o SC-001 da 001.
- **SC-002**: Em 100% dos acessos após 15 minutos ou mais sem uso, a primeira tela carrega sem aviso
  de retomada do banco.
- **SC-003**: Com o banco inacessível, 100% das telas e operações testadas mostram a mensagem de
  FR-003, e 0 registros são alterados ou perdidos.
- **SC-004**: O Deckard volta a responder em até 1 minuto depois que o banco volta, sem intervenção
  na aplicação.
- **SC-005**: A restauração do backup é feita e conferida antes da produção, com 100% de igualdade
  nas contagens de pessoas, ativos e vínculos.
- **SC-006**: 100% das tentativas de usar a credencial do Deckard fora do banco do Deckard (outro
  banco ou administração do servidor) são recusadas.
- **SC-007**: Nenhuma tela, mensagem ou documento de implantação menciona limite gratuito, cota ou
  pausa do banco.

## Assumptions

- O servidor de banco da VM fica ligado continuamente; paradas são eventuais (manutenção, queda) e
  não programadas pelo Deckard.
- A VM já tem uma rotina de backup diário funcionando para os outros bancos; esta feature só inclui
  o banco do Deckard nela, sem criar rotina nova, sem monitorar o backup e sem mudar retenção.
- O banco de produção do Deckard é criado na VM pelo responsável pelo servidor; o Deckard só aplica a
  estrutura dentro dele.
- Produção ainda não tem dados; não há migração. O mínimo de dados exigido para o teste de
  restauração está em FR-007.
- O host onde o Deckard roda está na mesma rede interna da VM.
- Esta feature não altera quem já acessa os outros bancos da VM.
- Alta disponibilidade, réplicas e failover estão fora de escopo; durante uma parada da VM, o
  Deckard fica indisponível e isso é aceito.
- Nenhuma regra de negócio, tela, papel ou dado da 001 muda além do que está listado em "Relação com
  a feature 001".
- O health check da aplicação continua sem depender do banco, como na 001.
- A numeração das features seguintes muda: licenças, desligamento e notificações passam a ser 003,
  004 e 005; as referências a "002", "003" e "004" na 001 devem ser lidas com esse deslocamento.
