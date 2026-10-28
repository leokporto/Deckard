<!--
Sync Impact Report
==================
Version change: (template, sem versão) → 1.0.0
Bump rationale: primeira ratificação; todos os placeholders do template substituídos.

Princípios definidos (template tinha 5 slots; o projeto define 13):
  I. Escala pequena é premissa, não limitação
  II. Simplicidade antes de completude
  III. Histórico é imutável
  IV. Entra ID como fonte da verdade, somente leitura
  V. Nada é revogado sem ação humana
  VI. Sinalizar em vez de bloquear
  VII. O schema SQL é a fonte da verdade
  VIII. Contratos HTTP explícitos
  IX. Resiliência nas dependências externas
  X. Segurança por padrão
  XI. Deploy em containers
  XII. Testes de integração contra banco real
  XIII. Idiomas

Seções adicionadas:
  - Restrições de Plataforma ([SECTION_2_NAME])
  - Fluxo de Desenvolvimento ([SECTION_3_NAME]), derivado de CLAUDE.md
  - Governança

Seções removidas: nenhuma.

Templates dependentes: não alterados por este comando (leem a constitution em tempo de execução).

TODOs: nenhum. RATIFICATION_DATE definido como a data desta primeira adoção (2026-10-28).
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

- Toda chamada a dependência externa (PostgreSQL, Microsoft Graph) DEVE ter política de retry com
  backoff exponencial e jitter, restrita a falhas transitórias, além de timeout.
- Retry só se aplica a operações idempotentes ou à transação inteira, NUNCA a um passo isolado
  dentro de uma transação.
- Esgotadas as tentativas, a falha DEVE ser registrada em log e propagada como erro, NUNCA engolida.

### X. Segurança por padrão

- Toda rota exige autenticação, exceto o health check.
- Escrita exige o papel Admin.
- Nenhum segredo é versionado.
- Segredo obrigatório ausente impede a aplicação de iniciar.

### XI. Deploy em containers

- Backend e frontend são publicados exclusivamente como imagens Docker.
- O PostgreSQL roda em Docker somente em desenvolvimento e testes (incluindo Testcontainers); em
  produção, ele é uma instância fora de Docker.

### XII. Testes de integração contra banco real

- Regras que dependem do banco (unicidade de vínculo aberto, transações do desligamento) DEVEM ser
  testadas contra PostgreSQL real, não contra mocks.

### XIII. Idiomas

- Código, identificadores, comentários e mensagens de log em inglês.
- Interface e documentação em português (pt-BR).

## Restrições de Plataforma

Valem para todas as features. Os planos escolhem versões exatas e bibliotecas dentro destes limites.

| Camada     | Restrição                                                                                       |
|------------|-------------------------------------------------------------------------------------------------|
| Backend    | .NET na versão LTS vigente (hoje, .NET 10), ASP.NET Core Minimal APIs. Sem controllers, sem MediatR |
| Dados      | PostgreSQL; acesso com Dapper; migrations com DbUp em projeto console separado                  |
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

**Version**: 1.0.0 | **Ratified**: 2026-10-28 | **Last Amended**: 2026-10-28
