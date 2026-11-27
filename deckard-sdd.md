# Deckard — Documento base para SDD

Este documento substitui a spec anterior (`docs/spec/`, `BACKLOG.md` e `SETUP.md`). Ele contém as **entradas** para o Spec Kit, não os artefatos: specs, planos, modelos de dados, contratos e tasks são gerados pelos comandos.

| Seção | Comando | Gera |
|---|---|---|
| 1. Constitution | `/speckit.constitution` | `.specify/memory/constitution.md` |
| 2. Specify | `/speckit.specify`, uma vez por feature, seguido de `/speckit.clarify` | `specs/NNN-*/spec.md` |
| 3. Plan | `/speckit.plan`, uma vez por feature | `specs/NNN-*/plan.md`, `data-model.md`, `contracts/` |

Depois de cada plan: `/speckit.tasks` e `/speckit.implement`.

**Features, em ordem de execução:**

| Feature | Escopo | Depende de |
|---|---|---|
| `001-pessoas-ativos` | Acesso ao sistema, pessoas, ciclo de vida de ativos | — |
| `002-sqlserver-vm` | Banco de produção no SQL Server 2017 da VM da empresa | 001 |
| `003-licencas` | Licenças, pacotes, concessões, licenças Microsoft 365 | 001 |
| `004-acessos-desligamento` | Acessos a sistemas, checklist de desligamento | 001, 003 |
| `005-notificacoes` | Rotina diária e notificações de risco | 001, 003, 004 |

---

## 0. Visão geral

Contexto para quem lê. Não é entrada de nenhum comando.

### O problema

A Spin tem ~30 colaboradores, ~40 ativos de TI e um conjunto heterogêneo de licenças. Não existe um lugar único que responda:

- O que foi concedido a cada pessoa: máquinas, licenças e acessos?
- Quem usou uma máquina antes do colaborador atual?
- Quais licenças vêm de um pacote, e o que é afetado se ele não for renovado?
- Quais seats estão sendo pagos sem dono?
- Quando alguém sai, o que precisa ser recolhido, revogado ou reduzido no portal do fornecedor?

A variedade de modelos de licença é o que torna a planilha insuficiente:

| Caso | Vinculada a | Particularidade |
|---|---|---|
| Microsoft 365 (vários planos por perfil) | Pessoa | Vem do Entra ID |
| Windows 11 OEM | Máquina | Morre com o hardware |
| Windows via plano M365 | Pessoa → máquina | Depende de a pessoa manter o plano |
| Windows Server Datacenter | Servidor, por core | Precisa da contagem de cores |
| Visual Studio subscription | Assinante | Só dev/teste; se o assinante sai, os servidores de teste perdem cobertura |
| Pacote de benefícios de parceiro | Pacote | Contém VS, M365, Entra etc.; os filhos dependem da renovação do pacote |
| Freshworks, Advanced Installer | Compartilhada | Uma licença usada por várias pessoas (verificar termos de uso) |
| Claude Team e outros SaaS por seat | Pessoa | Liberar o seat não reduz a cobrança; é preciso agir no portal |

### O que o Deckard é e não é

O Deckard **lista, lembra e registra**: o que a empresa possui, o que foi concedido a quem e desde quando, e o que precisa ser feito quando alguém sai. Quem executa as ações nos sistemas externos é uma pessoa.

Ele não cria nem remove contas em sistemas externos, não atribui licenças no Microsoft 365 e não substitui o Entra ID.

### O que mudou em relação à spec anterior

| Situação | Item |
|---|---|
| **Removido** | Operações em lote com preview e undo, SignalR, envio de e-mail, trilha de auditoria genérica, concorrência otimista, consultas as-of arbitrárias, importação e exportação CSV |
| **Simplificado** | Histórico com índice único parcial em vez de exclusion constraint; produto e entitlement fundidos; rastreabilidade por colunas de autor e data nos vínculos |
| **Novo** | Pacotes de licença, modelos de cobrança, titular de licença, restrição a dev/teste, métricas por core e compartilhada, histórico de status do ativo, acessos a sistemas, desligamento com checklist |
| **Processo** | Spec única e detalhada substituída por SDD: constitution + entradas por feature; o Spec Kit gera os artefatos |

---

## 1. Constitution

> Entrada para `/speckit.constitution`.

### Princípios

**I. Escala pequena é premissa, não limitação.**
O sistema atende ~30 pessoas, ~40 ativos e 1–3 usuários simultâneos. Nenhuma decisão é justificada por performance ou escalabilidade. Complexidade só entra quando resolve um problema real e presente.

**II. Simplicidade antes de completude.**
Uma funcionalidade só entra se responde a uma pergunta que já foi feita na empresa ou previne um custo concreto (licença paga sem uso, acesso esquecido, equipamento perdido). Na dúvida, fica para depois. Não se adiciona infraestrutura "para o futuro".

**III. Histórico é imutável.**
Vínculos (ativo ↔ pessoa, licença ↔ pessoa ou ativo, acesso ↔ pessoa) nunca são apagados nem têm a data de início alterada. Encerrar um vínculo é preencher a data de fim com um motivo. Lançamento errado é encerrado com o motivo `correction`. Cadastros não são excluídos; são desativados.

**IV. O Entra ID é a fonte da verdade da identidade e é somente leitura.**
Pessoas e licenças Microsoft 365 vêm do Entra. O sistema nunca escreve no tenant. Campos espelhados do Entra não são editáveis no Deckard.

**V. Nada é revogado sem ação humana.**
O sistema lista, lembra e registra. Encerramento de vínculos em massa só acontece no desligamento, e só depois que todas as tarefas do checklist forem resolvidas e registradas por uma pessoa.

**VI. Sinalizar em vez de bloquear.**
Situações irregulares (sobrealocação, licença de teste em produção, titular desligado) geram notificação, não erro. Bloquear leva ao contorno por planilha; sinalizar leva à ação.

**VII. O schema SQL é a fonte da verdade.**
Não há ORM nem migration gerada por código. Script de migration aplicado nunca é editado; toda mudança é um script novo.

**VIII. Contratos HTTP explícitos.**
Todo endpoint retorna `TypedResults` e declara na assinatura todos os resultados possíveis com `Results<...>` (ex.: `Results<Ok<AssetResponse>, NotFound<ProblemDetails>, ValidationProblem>`). Erros de validação retornam `ValidationProblem` (400). Todos os demais erros retornam `ProblemDetails` (RFC 9457) com o status HTTP correto. Não se usa `IResult` genérico nem `Results.*` não tipado.

**IX. Resiliência nas dependências externas.**
Toda chamada a dependência externa (banco de dados, Microsoft Graph) tem política de retry com backoff exponencial e jitter, restrita a falhas transitórias, além de timeout. Retry só se aplica a operações idempotentes ou à transação inteira, nunca a um passo isolado dentro de uma transação. Esgotadas as tentativas, a falha é registrada em log e propagada como erro, nunca engolida.

**X. Segurança por padrão.**
Toda rota da API exige autenticação, exceto o health check; os arquivos estáticos da SPA são públicos. Escrita exige o papel `Admin`. Nenhum segredo é versionado. Segredo obrigatório ausente impede a aplicação de iniciar.

**XI. Deploy em containers.**
Backend e frontend são publicados exclusivamente como imagens Docker. O SQL Server roda em Docker somente em desenvolvimento e testes (incluindo Testcontainers); em produção, o banco é o SQL Server da VM da empresa, fora de Docker.

**XII. Testes de integração contra banco real.**
Regras que dependem do banco (unicidade de vínculo aberto, transações do desligamento) são testadas contra SQL Server real, não contra mocks.

**XIII. Idiomas.**
Código, identificadores, comentários e mensagens de log em inglês. Interface e documentação em português (pt-BR).

### Restrições de plataforma

Valem para todas as features. Os planos escolhem versões exatas e bibliotecas dentro destes limites.

| Camada | Restrição |
|---|---|
| Backend | .NET na versão LTS vigente (hoje, .NET 10), ASP.NET Core **Minimal APIs**. Sem controllers, sem MediatR |
| Dados | SQL Server: 2017 na VM da empresa em produção, em contêiner na mesma versão principal em dev/teste; acesso com Dapper; migrations com DbUp em projeto console separado |
| Frontend | React com TypeScript em modo strict, build com Vite. Sem `any` |
| Identidade | Entra ID (OIDC) para autenticação; papéis `Admin` e `Viewer` |
| Entrega | Imagens Docker (princípio XI) |
| Resiliência | Mecanismos nativos do .NET: `Microsoft.Extensions.Resilience` e `Microsoft.Extensions.Http.Resilience`, ou o retry embutido do SDK do cliente. **Sem referência direta ao pacote Polly** |

### Governança

- Esta constitution prevalece sobre specs, plans e tasks. Conflito encontrado ⇒ parar e perguntar.
- Alterações exigem aprovação explícita do responsável pelo projeto e registro da razão.
- Ambiguidade em spec, plan ou task ⇒ parar e perguntar, nunca decidir sozinho e seguir.

---

## 2. Specify

> Um bloco por feature, para colar após `/speckit.specify`. Cada bloco traz o problema, as capacidades esperadas e as regras de negócio já decididas. O Spec Kit gera histórias, requisitos, critérios de aceite e casos-limite; o `/speckit.clarify` resolve as ambiguidades.

### 001-pessoas-ativos

```
Sistema interno de gestão de ativos de TI para uma empresa de ~30 colaboradores e ~40 ativos
(notebooks, desktops, servidores físicos e virtuais, equipamentos de rede, monitores, telefones).

Hoje não se sabe com certeza com quem está cada máquina, nem quem a usou antes. Essa pergunta
("de quem era a máquina que o colaborador X usa hoje?") já foi feita e não teve resposta.

Quem usa:
- Admin (gestão de TI): consulta e altera tudo.
- Viewer (diretoria, auditoria): só consulta.
- Quem não tem nenhum dos dois papéis não acessa nada e vê uma tela explicando isso,
  com a identificação da própria conta para pedir acesso.

Pessoas:
- Os colaboradores vêm do Entra ID da empresa e são sincronizados de lá. O Deckard nunca
  escreve no Entra. Campos vindos do Entra não são editáveis no Deckard.
- A sincronização cria quem é novo, atualiza quem mudou e marca como desabilitado quem foi
  desabilitado no Entra, sem perder vínculos nem histórico.
- Terceirizados que não existem no Entra podem ser cadastrados manualmente.
- O Admin pode disparar a sincronização manualmente.

Ativos:
- Cada ativo tem etiqueta patrimonial única, tipo, estado, número de série (único quando
  informado), fabricante, modelo, data de compra, fim de garantia e observações.
- Servidores têm também ambiente (produção, teste, desenvolvimento) e quantidade de cores.
- Uma máquina virtual pode indicar o servidor físico que a hospeda.
- Estados: em reserva, em uso, em reparo, desativado, perdido.
- O Admin entrega um ativo a uma pessoa, recebe de volta, transfere para outra pessoa,
  e altera o estado (ex.: reserva -> reparo).
- Um ativo nunca está com duas pessoas ao mesmo tempo.
- Ativo desativado ou perdido não pode ser entregue.
- Toda entrega, devolução, transferência e mudança de estado registra quem fez e quando.
  Nada disso é apagado ou reescrito: um lançamento errado é encerrado como "correção".

Consultas que precisam existir:
- Linha do tempo única de cada ativo, juntando quem esteve com ele e cada mudança de estado.
- Para uma pessoa: o que ela tem hoje e, para cada máquina que usa, quem a usou antes e
  em que período.
```

### 003-licencas

```
Gestão das licenças de software da empresa, sobre as pessoas e ativos da feature 001.

O problema é a variedade de modelos de licença, que uma planilha não acompanha:
- Microsoft 365 com vários planos, cada pessoa com o seu.
- Windows OEM, que pertence à máquina e morre com ela.
- Windows Server Datacenter, licenciado por quantidade de cores do servidor.
- Visual Studio subscription, que pertence a uma pessoa (o titular) e só pode ser usada em
  desenvolvimento e teste; servidores de teste dependem dela.
- Pacote de benefícios de parceiro, que contém várias licenças (Visual Studio, M365, Entra...)
  e cuja renovação determina a validade de todas elas.
- Freshworks e Advanced Installer: uma licença compartilhada por várias pessoas.
- SaaS cobrado por seat (ex.: Claude Team): liberar o seat não reduz a cobrança; é preciso
  reduzir a quantidade no portal do fornecedor antes da próxima cobrança.

Regras:
- Uma licença é concedida a uma pessoa ou a um ativo, nunca aos dois.
- Métricas: por pessoa, por dispositivo, por core (a concessão informa quantos cores consome)
  e compartilhada (sem cálculo de disponibilidade; mostra quem usa).
- Um pacote contém licenças filhas, em um único nível. Licença filha sem validade própria
  herda a validade do pacote.
- Modelos de cobrança: incluída em pacote, custo fixo (não muda com o uso) e por seat
  (registra a próxima data de cobrança).
- Uma licença pode ter um titular (pessoa da qual depende) e pode ser restrita a
  desenvolvimento e teste.
- Também se registram origem (OEM, varejo, volume, assinatura, benefício de parceiro,
  Visual Studio subscription), vigência, custo, contrato e link do portal do fornecedor.
- Disponibilidade é sempre calculada a partir das concessões abertas. Conceder além da
  quantidade é permitido e fica sinalizado.
- Concessões seguem a mesma regra de histórico dos ativos: encerrar com motivo, nunca apagar.
- Ao desativar um ativo, as licenças concedidas a ele são encerradas junto.

Microsoft 365:
- Os planos contratados e quem tem cada um vêm do Entra ID, na mesma sincronização das pessoas.
- Quantidade e concessões vindas do Entra não são editáveis; pacote de origem, cobrança,
  datas, custo e observações continuam editáveis.
- Sincronizar duas vezes seguidas não gera nenhuma alteração.

Consultas que precisam existir:
- Lista de licenças em árvore (pacotes expansíveis), com consumo, disponível, validade efetiva
  e próxima cobrança.
- Detalhe de um pacote: licenças -> quem usa -> quantas estão livres.
- Na tela da pessoa: licenças concedidas a ela e licenças das quais ela é titular.
- Na tela do ativo: licenças concedidas a ele.
```

### 004-acessos-desligamento

```
Registro de acessos a sistemas e condução do desligamento de colaboradores, sobre as
features 001 e 003.

Acessos:
- Há sistemas em que a pessoa tem conta, mas que não são licença controlada (ERP, VPN,
  sistemas internos). O Admin mantém um catálogo desses sistemas e registra, por pessoa,
  o acesso concedido e o identificador da conta.
- Acesso revogado mantém o histórico. Uma pessoa tem no máximo um acesso aberto por sistema.

Desligamento — o problema: quando alguém sai, coisas ficam para trás (notebook não
recolhido, acesso não removido, seat pago no mês seguinte, servidores de teste sem titular).

Fluxo:
1. Na tela da pessoa, o Admin clica em "Iniciar desligamento", que abre um desligamento e gera
   um checklist a partir de tudo o que está concedido a ela; enquanto ele está aberto, "Ver
   tarefas" leva ao checklist. Nada é revogado neste momento. Itens gerados:
   - recolher cada ativo;
   - remover cada licença;
   - para licença cobrada por seat, também reduzir o seat no portal do fornecedor até a
     próxima data de cobrança;
   - revogar cada acesso a sistema;
   - transferir a titularidade de cada licença da qual a pessoa é titular.
2. Cada tarefa é marcada como "executada" ou "não se aplica". "Não se aplica" exige
   justificativa (ex.: seat reatribuído a outra pessoa, sistema descontinuado). Registra-se
   quem resolveu e quando.
3. O botão "Desligar" só fica disponível quando todas as tarefas estão resolvidas. A regra
   vale também fora da interface.
4. Se algo foi concedido à pessoa depois de o checklist ser gerado, "Desligar" é recusado e
   o sistema mostra o que falta. "Atualizar checklist" acrescenta as tarefas novas sem perder
   as já resolvidas.
5. "Desligar", numa única operação: devolve os ativos à reserva com motivo "desligamento",
   encerra licenças e acessos, libera os seats de pacote para outros colaboradores e marca a
   pessoa como desligada no Deckard.
6. Um desligamento aberto pode ser cancelado (a pessoa não saiu). Cancelar não altera vínculos.

Regras adicionais:
- Uma pessoa tem no máximo um desligamento aberto.
- "Desligado no Deckard" é independente de "desabilitado no Entra": a sincronização nunca
  desfaz um desligamento, e a pessoa reabilitada no Entra continua desligada até ação do Admin.
- Se o Microsoft 365 da pessoa for removido no Entra durante o desligamento, a sincronização
  encerra a concessão, mas a tarefa ainda precisa ser marcada.
```

### 005-notificacoes

```
Avisos de risco dentro do Deckard, para que o Admin não precise procurá-los.

Uma rotina roda todo dia às 03:00 (horário de Brasília): primeiro sincroniza pessoas e
licenças Microsoft 365 com o Entra ID, depois avalia as regras abaixo. O Admin pode
disparar a mesma rotina manualmente. Falha em uma etapa não impede as que não dependem dela.

Riscos avaliados:
- Renovação próxima de licença ou pacote (validade efetiva ou próxima cobrança em até
  60, 30 e 7 dias, com gravidade crescente). Aviso de pacote lista as licenças afetadas.
- Seats pagos sem dono com cobrança nos próximos 30 dias.
- Licença concedida acima da quantidade.
- Titular de licença desabilitado no Entra ou desligado no Deckard.
- Licença restrita a desenvolvimento e teste concedida a servidor de produção.
- Conta desabilitada no Entra, sem desligamento aberto no Deckard, ainda com itens concedidos
  (caso típico: a terceirizada desativou a conta e ninguém recolheu o resto).
- Falha na última sincronização.

Comportamento dos avisos:
- Gravidades: informativo, atenção, crítico.
- O mesmo aviso não se repete enquanto a condição persistir; um aviso novo surge quando o
  prazo muda de faixa (60 -> 30 -> 7 dias).
- Quando a condição deixa de existir, o aviso é encerrado automaticamente.
- O usuário marca avisos como lidos, individualmente ou todos. Marcar como lido não encerra.
- Um contador de não lidos aparece em todas as telas.
- Avisos só aparecem na plataforma; não há e-mail.
```

---

## 3. Plan

> Entradas para `/speckit.plan`. Trazem só escolhas técnicas e decisões que não devem ser reabertas. Modelo de dados, contratos e endpoints são gerados pelo comando.

### 001-pessoas-ativos (estabelece a base técnica)

```
Stack (dentro das restrições da constitution):
- .NET 10, ASP.NET Core Minimal APIs. Um arquivo de endpoints por área, com
  MapXxxEndpoints(this IEndpointRouteBuilder). Serviços concretos em DI; interface só para
  fronteira externa mockada em teste (leitor do Graph).
- SQL Server 2017 na VM da empresa em produção; contêiner 2017 (mesma versão principal) em
  dev/teste. Dapper com Microsoft.Data.SqlClient; enums gravados como texto snake_case com
  CHECK; DefaultTypeMap.MatchNamesWithUnderscores = true. SQL em const string; nunca
  interpolar valores; ordenação dinâmica por lista branca de colunas. snake_case, PK
  identity, datetimeoffset em UTC.
- DbUp em Deckard.Migrator, scripts NNNN_*.sql como embedded resources.
- FluentValidation; falhas viram TypedResults.ValidationProblem.
- Handler global de exceções em ProblemDetails; SqlException 2601/2627 -> 409 com mensagem
  pt-BR por constraint; 547 -> 400; retries esgotados -> 503.
- Resiliência sem referência direta ao pacote Polly:
  - Banco: Microsoft.Extensions.Resilience, com um pipeline registrado em DI: retry
    exponencial + jitter apenas para SqlException transitória (deadlock 1205 e falhas de
    transporte), 3 novas tentativas com base de 200 ms e timeout de 15 s por tentativa.
    Em escrita, o retry envolve a transação inteira.
  - Microsoft Graph: retry handler nativo do SDK (respeita Retry-After), configurado
    explicitamente, mais timeout total por chamada. Não empilhar um segundo retry.
  - A API aguarda o banco com retry no startup.
- Serilog em JSON no console. OpenAPI nativo + Scalar só em desenvolvimento.
- Microsoft.Graph + Azure.Identity (client credentials), permissões de aplicação
  User.Read.All e Organization.Read.All.
- Microsoft.Identity.Web para validar JWT; policies Admin e Reader (Admin ou Viewer).
- Configuração com prefixo Deckard__, IOptions<T> com ValidateOnStart(); user-secrets em dev.
- Frontend: React 19, Vite, React Router, TanStack Query (dado da API mora nele),
  TanStack Table, react-hook-form + zod, Tailwind CSS v4, shadcn/ui, lucide-react,
  date-fns pt-BR, MSAL React com redirect. Formatação pt-BR centralizada; API em UTC,
  conversão para America/Sao_Paulo só na exibição. Ações de escrita desabilitadas com
  tooltip para Viewer, nunca escondidas.
- Testes: xUnit v3 sobre Microsoft.Testing.Platform, Shouldly, Bogus, NSubstitute,
  Testcontainers.MsSql (uma instância por assembly), WebApplicationFactory com handler
  de autenticação de teste, DELETE de todas as tabelas em ordem de FK entre testes.
  Vitest + Testing Library no frontend.

Decisões fixas de dados:
- Atribuições de ativo em tabela própria, append-only, com data de início, data de fim e
  motivo. Um vínculo aberto por ativo garantido por índice único parcial
  (WHERE data de fim IS NULL), não por exclusion constraint.
- Mudanças de estado do ativo em tabela própria; a tela junta as duas numa linha do tempo.
- Transferência fecha e abre na mesma transação, com o mesmo instante.
- Colunas de autor (UPN do token) e data em toda escrita de vínculo. Sem trilha de
  auditoria genérica, sem concorrência otimista.
- Pessoa: "desabilitada" espelha o Entra; "desligada" é um campo próprio do Deckard.
  Match do sync pelo object id do Entra, com fallback por e-mail normalizado.

Repositório existente (scaffold) e correções a fazer nesta feature:
- Solution em api/Deckard.slnx; projetos Deckard.Api, Deckard.Core,
  Deckard.Infrastructure, Deckard.Migrator; testes Deckard.UnitTests e
  Deckard.IntegrationTests; frontend com raiz npm em web/src.
- Renomear Decard.Migrator.csproj para Deckard.Migrator.csproj.
- Testes de net8.0 para net10.0.
- Criar Directory.Build.props (Nullable, ImplicitUsings, TreatWarningsAsErrors,
  InvariantGlobalization=false).
- Fixar a API em :5080; strict e alias @/* no tsconfig; inicializar Tailwind e shadcn/ui.

Infraestrutura:
- Dev: docker compose com SQL Server (:14330); Migrator e API no host.
- Produção: imagem Docker multi-estágio com API e SPA (wwwroot,
  MapFallbackToFile("index.html")); serviço migrator com restart "no" antes do app;
  cloudflared com Cloudflare Tunnel, sem porta exposta. Banco no SQL Server 2017 da VM, pela
  rede interna, com login próprio sem papel de servidor (db_owner só no banco deckard).
  .env com permissão 600; ${VAR:?required} no compose.
- Backup: job diário que a VM já executa para os outros bancos; restauração testada
  antes da produção.
```

### 003-licencas

```
Usa a base técnica da 001 sem alterações.

Decisões fixas:
- Produto e licença comprada numa única entidade; pacote é a mesma entidade com tipo
  "pacote" e as filhas apontam para ela (parent_id). Um único nível de hierarquia.
- Validade efetiva = validade própria ou, na ausência, a do pacote. Consumo e disponibilidade
  expostos por uma view; nunca armazenados.
- Concessão aponta para pessoa ou ativo, exatamente um (CHECK num_nonnulls = 1), com campo
  de unidades (cores em licença por core). Uma concessão aberta por licença e alvo, via
  índice único parcial.
- Disponível = quantidade - concessões abertas (por pessoa/dispositivo) ou
  quantidade - soma de unidades (por core); null em compartilhada.
- Sync M365 dentro do mesmo serviço de sincronização da 001: /subscribedSkus cria ou atualiza
  a licença por skuPartNumber (quantidade = prepaidUnits.enabled); assignedLicenses de cada
  usuário abre e encerra concessões com motivo de sincronização. O sync nunca altera campos
  manuais. Dicionário skuPartNumber -> nome amigável no código, com fallback.
```

### 004-acessos-desligamento

```
Usa a base técnica da 001 sem alterações.

Decisões fixas:
- Desligamento e tarefas em tabelas próprias. Cada tarefa referencia exatamente um item
  (atribuição de ativo, concessão, acesso ou licença para transferência de titularidade).
  Tarefa de redução de seat tem prazo = próxima cobrança da licença.
- Um desligamento aberto por pessoa, via índice único parcial.
- "Não se aplica" sem justificativa é barrado por CHECK no banco e por validação na API.
- Concluir o desligamento é uma única transação, com retry da transação inteira. Antes de
  gravar, compara os itens abertos da pessoa com as tarefas; qualquer pendência ou item sem
  tarefa -> 409 com a lista.
- Atualizar checklist só insere tarefas para itens sem tarefa; nunca altera as existentes.
```

### 005-notificacoes

```
Usa a base técnica da 001 sem alterações.

Decisões fixas:
- BackgroundService com PeriodicTimer e TimeProvider (testável com relógio falso),
  às 03:00 America/Sao_Paulo. Disparo manual executa o mesmo pipeline e retorna 202.
- Sem tabela de controle de execução: a idempotência vem da deduplicação. Cada execução
  de sincronização é registrada (início, fim, status, contagens, erro) para a tela de admin
  e para a regra de falha de sync.
- Deduplicação por chave regra:entidade:faixa, com índice único parcial sobre avisos não
  encerrados. Ao final de cada execução, avisos cuja condição deixou de valer são encerrados.
- Contador de não lidos com refetch a cada 60 s; sem tempo real.
```
