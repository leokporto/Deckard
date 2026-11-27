<!--
Sync Impact Report
==================
Version change: 3.0.0 → 3.0.1
Bump rationale: PATCH. Esclarecimento do princípio X: "escrita exige o papel Admin" vale para os dados
do sistema; a preferência de interface do próprio usuário (ex.: tema) pode ser gravada por qualquer
usuário com papel (Admin ou Viewer), somente para si mesmo. Nenhuma outra escrita é liberada ao Viewer.

Razão registrada (aprovada pelo responsável pelo projeto em 2026-11-27, spec 006-temas, Q1: A): a 006
grava a preferência de tema por usuário no banco para acompanhar a pessoa em qualquer computador.

Princípios modificados:
  X. Segurança por padrão: a regra de escrita passa a nomear "dados do sistema" e ganha a exceção da
     preferência de interface do próprio usuário.

Seções adicionadas/removidas: nenhuma.

Artefatos dependentes: nenhum muda de comportamento; specs/006-temas/spec.md (FR-015) já cita a 3.0.1.
Os templates (.specify/templates/*) não citam o princípio X: sem alteração.

Histórico anterior:

Version change: 2.0.1 → 3.0.0
Bump rationale: MAJOR. O banco de produção deixa de ser o Azure SQL Database (serviço gerenciado) e passa
a ser o SQL Server 2017 da VM da empresa, fora de Docker. Redefine de forma incompatível o princípio XI e
a restrição de plataforma "Dados".

Razão registrada (aprovada pelo responsável pelo projeto em 2026-10-29): a oferta gratuita do Azure SQL
Database impõe pausa automática, cota mensal e firewall por IP, sem ganho para ~30 pessoas e 1–3
usuários; a VM da empresa já tem SQL Server e rotina de backup.

Princípios modificados:
  XI. Deploy em containers: banco de produção "Azure SQL Database, serviço gerenciado" → "SQL Server da
      VM da empresa", ainda fora de Docker; SQL Server em Docker continua só em dev e testes
  IX e XII: sem mudança de texto (já falam em "banco de dados" e "SQL Server real").

Seções modificadas:
  - Restrições de Plataforma, linha "Dados": SQL Server 2017 na VM em produção; contêiner na mesma
    versão principal em dev/teste.

Seções adicionadas/removidas: nenhuma.

Artefatos dependentes a revisar (não alterados por este comando):
  - README.md, deckard-sdd.md, deploy/README.md, compose.prod.yaml: menções a Azure SQL Database.
  - specs/001-pessoas-ativos/{plan,research,data-model,quickstart,tasks}.md: R7, R13, R14 e
    referências a Azure SQL.
  - compose.yaml e tests/.../SqlServerFixture.cs usam `mssql/server:2025-latest`: passam a violar a
    linha "Dados" (mesma versão principal da produção, 2017). Recursos de T-SQL posteriores ao 2017
    (ex.: GREATEST/LEAST, DATETRUNC, IS [NOT] DISTINCT FROM) não podem ser usados.
  - Comentários de código que justificam decisões pela pausa do Azure SQL (HealthEndpoints,
    DatabaseStartup, SqlConnectionFactory, SqlServerFixture/READ_COMMITTED_SNAPSHOT).
  Esse trabalho pertence à spec de `sqlserver-vm-sdd.md`, não a este comando.

Histórico anterior:

Version change: 2.0.0 → 2.0.1
Bump rationale: PATCH. Esclarecimento do princípio X: a exigência de autenticação vale para as rotas da
API; os arquivos estáticos da SPA (incluindo o fallback para index.html) são públicos, porque a SPA
precisa carregar antes do login. Achado C1 do /speckit-analyze, aprovado pelo responsável pelo projeto
em 2026-10-29. Nenhum artefato dependente muda de comportamento.

Histórico anterior:

Version change: 1.0.0 → 2.0.0
Bump rationale: MAJOR. O banco de dados deixa de ser PostgreSQL e passa a ser SQL Server (Azure SQL
Database em produção, SQL Server em contêiner em desenvolvimento e testes). Redefine de forma incompatível
os princípios IX, XI e XII e a restrição de plataforma "Dados".

Razão registrada (aprovada pelo responsável pelo projeto em 2026-10-29): usar a oferta gratuita do Azure
SQL Database (General Purpose serverless, 100.000 vCore-segundos/mês) como banco de produção, sem servidor
de banco a manter e com backup gerenciado. Nenhuma task da 001 havia sido executada; não há dado nem
migration aplicada a migrar.

Princípios modificados:
  IX. Resiliência nas dependências externas: "PostgreSQL" → "banco de dados"
  XI. Deploy em containers: banco de produção é o Azure SQL Database (serviço gerenciado); SQL Server em
      Docker só em desenvolvimento e testes
  XII. Testes de integração contra banco real: "PostgreSQL real" → "SQL Server real"

Seções modificadas:
  - Restrições de Plataforma, linha "Dados"

Seções adicionadas/removidas: nenhuma.

Artefatos dependentes atualizados: CLAUDE.md, README.md, deckard-sdd.md,
  specs/001-pessoas-ativos/{plan,research,data-model,quickstart}.md.
Pendente: specs/001-pessoas-ativos/tasks.md ainda descreve PostgreSQL; regenerar com /speckit-tasks.
-->

# Deckard Constitution

## Core Principles

### I. Escala pequena é premissa, não limitação

O sistema atende ~30 pessoas, ~40 ativos e 1–3 usuários simultâneos.

- Nenhuma decisão DEVE ser justificada por performance ou escalabilidade.
- Complexidade só entra quando resolve um problema real e presente.

### II. Simplicidade antes de completude

- Uma funcionalidade só entra se responde a uma pergunta que já foi feita na empresa ou previne
  um custo concreto (licença paga sem uso, acesso esquecido, equipamento perdido).
- Na dúvida, a funcionalidade fica para depois.
- NÃO se adiciona infraestrutura "para o futuro".

### III. Histórico é imutável

- Vínculos (ativo ↔ pessoa, licença ↔ pessoa ou ativo, acesso ↔ pessoa) NUNCA são apagados nem
  têm a data de início alterada.
- Encerrar um vínculo é preencher a data de fim com um motivo.
- Lançamento errado é encerrado com o motivo `correction`.
- Cadastros NÃO são excluídos; são desativados.

**Razão**: o valor do sistema está em responder "quem estava com o quê, e quando". Apagar ou
reescrever destrói exatamente essa resposta.

### IV. O Entra ID é a fonte da verdade da identidade e é somente leitura

- Pessoas e licenças Microsoft 365 vêm do Entra ID.
- O sistema NUNCA escreve no tenant.
- Campos espelhados do Entra NÃO são editáveis no Deckard.

### V. Nada é revogado sem ação humana

- O sistema lista, lembra e registra.
- Encerramento de vínculos em massa só acontece no desligamento, e só depois que todas as tarefas
  do checklist forem resolvidas e registradas por uma pessoa.

### VI. Sinalizar em vez de bloquear

- Situações irregulares (sobrealocação, licença de teste em produção, titular desligado) DEVEM
  gerar notificação, não erro.

**Razão**: bloquear leva ao contorno por planilha; sinalizar leva à ação.

### VII. O schema SQL é a fonte da verdade

- NÃO há ORM nem migration gerada por código.
- Script de migration aplicado NUNCA é editado; toda mudança é um script novo.

### VIII. Contratos HTTP explícitos

- Todo endpoint DEVE retornar `TypedResults` e declarar na assinatura todos os resultados possíveis
  com `Results<...>` (ex.: `Results<Ok<AssetResponse>, NotFound<ProblemDetails>, ValidationProblem>`).
- Erros de validação retornam `ValidationProblem` (400).
- Todos os demais erros retornam `ProblemDetails` (RFC 9457) com o status HTTP correto.
- NÃO se usa `IResult` genérico nem `Results.*` não tipado.

### IX. Resiliência nas dependências externas

- Toda chamada a dependência externa (banco de dados, Microsoft Graph) DEVE ter política de retry com
  backoff exponencial e jitter, restrita a falhas transitórias, além de timeout.
- Retry só se aplica a operações idempotentes ou à transação inteira, NUNCA a um passo isolado
  dentro de uma transação.
- Esgotadas as tentativas, a falha DEVE ser registrada em log e propagada como erro, NUNCA engolida.

### X. Segurança por padrão

- Toda rota da API exige autenticação, exceto o health check. Os arquivos estáticos da SPA (incluindo o
  fallback para `index.html`) são públicos: a SPA precisa carregar antes do login e não contém dados.
- Escrita de dados do sistema (cadastros, vínculos, acessos, desligamentos, avisos e demais dados de
  negócio) exige o papel Admin.
- A preferência de interface do próprio usuário (ex.: tema) não é dado do sistema: qualquer usuário
  com papel (Admin ou Viewer) pode gravá-la, somente para si mesmo. Nenhuma outra escrita é liberada
  ao Viewer.
- Nenhum segredo é versionado.
- Segredo obrigatório ausente impede a aplicação de iniciar.

### XI. Deploy em containers

- Backend e frontend são publicados exclusivamente como imagens Docker.
- O SQL Server roda em Docker somente em desenvolvimento e testes (incluindo Testcontainers); em
  produção, o banco é o SQL Server da VM da empresa, fora de Docker.

### XII. Testes de integração contra banco real

- Regras que dependem do banco (unicidade de vínculo aberto, transações do desligamento) DEVEM ser
  testadas contra SQL Server real, não contra mocks.

### XIII. Idiomas

- Código, identificadores, comentários e mensagens de log em inglês.
- Interface e documentação em português (pt-BR).

## Restrições de Plataforma

Valem para todas as features. Os planos escolhem versões exatas e bibliotecas dentro destes limites.

| Camada     | Restrição                                                                                       |
|------------|-------------------------------------------------------------------------------------------------|
| Backend    | .NET na versão LTS vigente (hoje, .NET 10), ASP.NET Core Minimal APIs. Sem controllers, sem MediatR |
| Dados      | SQL Server: 2017 na VM da empresa em produção, em contêiner na mesma versão principal em dev/teste; acesso com Dapper; migrations com DbUp em projeto console separado |
| Frontend   | React com TypeScript em modo strict, build com Vite. Sem `any`                                  |
| Identidade | Entra ID (OIDC) para autenticação; papéis Admin e Viewer                                        |
| Entrega    | Imagens Docker (princípio XI)                                                                   |

## Fluxo de Desenvolvimento

- O projeto segue Spec-Driven Development com o Spec Kit: `spec.md`, `plan.md` e `tasks.md` em
  `specs/NNN-*/` definem o que construir e como.
- Implementa-se apenas o que está em `tasks.md`, uma task por vez, na ordem.
- NÃO se adiciona funcionalidade, dependência ou infraestrutura que não esteja no plan.

## Governança

- Esta constitution prevalece sobre specs, plans e tasks. Conflito encontrado ⇒ parar e perguntar.
- Ambiguidade em spec, plan ou task ⇒ parar e perguntar, nunca decidir sozinho e seguir.
- Alterações exigem aprovação explícita do responsável pelo projeto e registro da razão.
- Versionamento semântico da constitution:
  - MAJOR: remoção ou redefinição incompatível de princípio ou regra de governança.
  - MINOR: princípio ou seção nova, ou orientação materialmente ampliada.
  - PATCH: esclarecimento, redação, correção de digitação.
- Todo plan DEVE verificar conformidade com esta constitution antes do design (Constitution Check)
  e justificar explicitamente qualquer exceção.

**Version**: 3.0.1 | **Ratified**: 2026-10-28 | **Last Amended**: 2026-11-27
