# 00 — Decisões de Arquitetura

Decisões fechadas antes do início do desenvolvimento. Elas são **normativas**: o Claude Code não deve alterá-las sem confirmação explícita.

---

## Contexto

Sistema interno de ITAM/SAM da Spin Engenharia de Automação. Escopo pequeno e estável:

| Item | Volume estimado |
|---|---|
| Colaboradores | ~30 |
| Notebooks / desktops | ~30 |
| Servidores físicos | 5 |
| Servidores virtuais | 5 |
| Ativos de rede (firewall, roteador, switch) | 3 |
| Produtos de software rastreados | ~20 |
| Usuários simultâneos do sistema | 1–3 |

**Implicação:** não há problema de escala. Nenhuma decisão deve ser justificada por performance. Otimize para clareza, rastreabilidade e baixo custo de manutenção.

---

## D1 — Banco de dados: PostgreSQL 17

O SQL Server existente hospeda aplicações em produção e não há DBA. Criar database novo ali é tecnicamente de baixo risco, mas cria acoplamento operacional (backup, janela de manutenção, contenção) sem ganho.

**Decisão:** PostgreSQL 17 em container, tanto em desenvolvimento quanto em produção. Mesmo engine nos dois ambientes e nos testes de integração (Testcontainers).

**Consequência aceita:** o schema usa recursos específicos do PostgreSQL — `EXCLUDE USING gist` para impedir sobreposição de intervalos temporais, `jsonb` para atributos variáveis, triggers de auditoria. Portar para SQL Server exigiria reescrever essas partes. Isso é aceito conscientemente: as exclusion constraints são o que garante a integridade do histórico temporal no banco, e não na aplicação.

Convenção de nomes no banco: **snake_case**. Dapper configurado com `DefaultTypeMap.MatchNamesWithUnderscores = true`.

---

## D2 — Acesso a dados: Dapper + DbUp

Sem ORM. **O schema SQL é a fonte da verdade** — não existem entidades EF, não existe migration gerada por código.

- `docs/spec/02-schema.sql` é o retrato autoritativo do schema.
- Alterações entram como novo script incremental em `src/Spin.Itam.Migrator/Scripts/NNNN_descricao.sql`, jamais editando script já aplicado.
- DbUp roda como **projeto console separado**, executado antes da API subir (step do compose / entrypoint), não dentro do processo da API.

---

## D3 — Temporalidade

Duas perguntas de negócio precisam ser respondidas para qualquer data no passado:

1. Quem estava com o ativo X em `data`?
2. Quais licenças do produto Y estavam alocadas em `data`?

**Decisão:** tabelas de vínculo (`assignment`, `license_allocation`) são **append-only**, com intervalo semiaberto `[from, to)`. `to IS NULL` significa vínculo corrente.

- **Nunca** fazer `UPDATE` em `assigned_from` / `allocated_from`.
- Transferência = fecha o registro atual (`to = now()`) e insere um novo, na **mesma transação**.
- Sobreposição é impedida por constraint no banco, não por código.

Para as tabelas de cadastro (`person`, `asset`, `software_product`, `license_entitlement`), a rastreabilidade vem de um `audit_log` genérico alimentado por trigger.

---

## D4 — Autenticação e autorização

**Entra ID (OIDC)**, uma única app registration `Spin.ITAM`:

- Plataforma **SPA** com redirect URIs (dev e prod)
- **Expose an API** com o scope `access_as_user`
- **App roles:** `Admin`, `Viewer` (atribuídos a usuários ou grupos de segurança)
- **Application permissions** (client credentials, com secret) para o daemon de sync: `User.Read.All`, `Organization.Read.All`

Frontend usa `@azure/msal-react`; a API valida JWT com `Microsoft.Identity.Web`.

| Role | Permissões |
|---|---|
| `Admin` | Tudo: CRUD, atribuições, lotes, undo, disparo de sync |
| `Viewer` | Somente leitura (`GET`) e exportações |

Sem role atribuída ⇒ `403`. Não existe acesso anônimo além de `/api/health`.

**O Graph é somente leitura.** O sistema nunca atribui licença M365 de volta ao tenant. Atribuição real continua no admin center.

---

## D5 — Publicação

Rede interna, sem exposição pública.

- **Dev:** `docker compose` com `compose.override.yaml` — Postgres em container, API com hot reload, Vite dev server com proxy para `/api`.
- **Produção:** VM Ubuntu com Docker. **Imagem única** contendo a API e o bundle estático do SPA (`wwwroot`), mais o container do Postgres e o do `cloudflared`.
- **TLS:** terminado na borda da Cloudflare via **Cloudflare Tunnel**. Não há nginx, não há certificado na VM, não há porta aberta no firewall de entrada.

Se o túnel for descartado no futuro, o plano B é nginx + certificado interno — mas isso está fora do escopo atual.

---

## D6 — Tempo real e jobs

- **SignalR** (`/hubs/jobs`), um único hub, exclusivamente para progresso de operações longas: sync do Entra e operações de licença em lote. Não é usado para atualizar grids.
- **Job noturno** às **03:00 (America/Sao_Paulo)**: sync do Entra (usuários + SKUs), avaliação de vencimentos e shelfware, geração de notificações.
- Implementado como `BackgroundService` com `PeriodicTimer`, sem Quartz/Hangfire. Idempotência garantida pela tabela `job_run` (chave `job_name + scheduled_for`).
- Notificações são **persistidas** na tabela `notification` e, se SMTP estiver configurado, enviadas por e-mail (MailKit). Sem SMTP, o sistema continua funcionando com as notificações apenas na UI.

---

## D7 — Convenções transversais

| Tema | Decisão |
|---|---|
| PK | `int GENERATED ALWAYS AS IDENTITY` |
| Datas | `timestamptz`, sempre UTC no banco; formatação pt-BR só no frontend |
| Concorrência | coluna `row_version bigint`, incrementada por trigger; `409 Conflict` em divergência |
| Erros | `ProblemDetails` (RFC 9457) em toda resposta de erro |
| Exclusão | não existe `DELETE` de cadastro; usa-se `status` / `is_active` |
| Campos variáveis por tipo | coluna `attributes jsonb` — nunca EAV |
| Logs | Serilog, JSON no console (o Docker coleta) |
| Validação | FluentValidation nos endpoints de escrita |
| Segredos | `dotnet user-secrets` em dev; variáveis de ambiente em produção. Nenhum segredo versionado |

---

## D8 — Fora do escopo do MVP

Registrar aqui evita discussão durante a execução:

- Upload de anexos (nota fiscal, contrato em PDF)
- Aprovação/workflow de solicitação de ativo
- Integração com helpdesk da terceirizada
- Escrita de licenças no M365 via Graph
- Cálculo de licenciamento por core/CPU com virtualização (Oracle, SQL Server)
- Multi-tenant / multi-empresa
- App mobile
