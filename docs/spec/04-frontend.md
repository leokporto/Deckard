# 04 — Frontend

React 19 + TypeScript + Vite. Aplicação interna, desktop-first, alto volume de tabela e formulário.

---

## Stack

| Camada | Escolha |
|---|---|
| Build | Vite 7 |
| Roteamento | React Router v7 (modo declarativo, sem framework/SSR) |
| Estado de servidor | TanStack Query v5 |
| Estado local | `useState` / `useReducer`. **Sem Redux, Zustand ou Context global de dados** |
| Formulários | react-hook-form + zod |
| Estilo | Tailwind CSS v4 |
| Componentes | shadcn/ui |
| Ícones | lucide-react |
| Tabelas | TanStack Table v8 (headless) |
| Auth | @azure/msal-browser + @azure/msal-react |
| Tempo real | @microsoft/signalr |
| Datas | date-fns + locale pt-BR |
| Testes | Vitest + Testing Library + MSW |

Regra sobre estado: se o dado vem da API, ele mora no TanStack Query. Não copie resposta de query para `useState`.

---

## Estrutura

```
web/src/
  main.tsx
  App.tsx
  routes/                  uma pasta por área
    assets/                AssetListPage, AssetDetailPage, AssetFormDialog
    people/
    software/
    licenses/              EntitlementDetailPage, BatchOperationPage
    reports/
    notifications/
    admin/                 SyncPage, AuditPage
  components/
    ui/                    shadcn (gerado)
    DataTable.tsx          wrapper único sobre TanStack Table
    AsOfDatePicker.tsx
    TimelineList.tsx       histórico [from, to)
    StatusBadge.tsx
    EmptyState.tsx
    ConfirmDialog.tsx
  api/
    client.ts              fetch com token, tratamento de ProblemDetails
    types.ts               tipos espelhando os DTOs
    assets.ts, people.ts, licenses.ts, ...   hooks de query/mutation
  auth/
    msalConfig.ts
    AuthProvider.tsx
    useRole.ts             { isAdmin, isViewer }
  hooks/
    useJobHub.ts           conexão SignalR
    useDebounce.ts
  lib/
    format.ts              datas, moeda, números em pt-BR
    problemDetails.ts
```

---

## Autenticação

`msalConfig.ts` lê de `import.meta.env`:

```
VITE_ENTRA_CLIENT_ID
VITE_ENTRA_TENANT_ID
VITE_API_SCOPE          api://<client-id>/access_as_user
VITE_API_BASE_URL       /api  (o mesmo host em produção)
```

- `MsalProvider` no topo, `MsalAuthenticationTemplate` com `InteractionType.Redirect`. Login silencioso quando há sessão.
- Token adquirido com `acquireTokenSilent`, com fallback para redirect em `InteractionRequiredAuthError`.
- Roles lidas do claim `roles` do **id token**. `useRole()` expõe `isAdmin`.
- Elemento de escrita (botão, campo) fica **desabilitado com tooltip** para `Viewer` — não escondido. Esconder gera chamado de suporte; desabilitar com motivo, não.
- Usuário autenticado sem role: tela dedicada explicando que falta atribuição de acesso, com o UPN visível para facilitar o pedido.

`VITE_*` vai para o bundle e é público. Client ID e tenant ID podem estar lá; **nada mais**. Nunca coloque client secret no frontend.

---

## Cliente HTTP

`api/client.ts` centraliza:

1. Aquisição do token e header `Authorization`
2. `Content-Type` e serialização
3. Conversão de `ProblemDetails` numa classe `ApiError` com `status`, `type`, `title`, `errors`
4. `409 concurrency-conflict` → mensagem específica: "Registro alterado por outra pessoa. Recarregue."
5. `401` → tenta refresh silencioso uma vez, depois redirect de login

Todo hook de mutation invalida as queries afetadas no `onSuccess`. Optimistic update só em `POST /notifications/{id}/read`.

---

## Telas

### Dashboard (`/`)

Cartões: total de ativos por status, ativos sem titular, licenças vencendo em 30 dias, sobrealocações, notificações não lidas, último sync. Cada cartão é um link para a lista filtrada correspondente.

### Ativos (`/assets`)

Tabela: tag, tipo, modelo, serial, status, titular atual, garantia. Filtros: busca livre, tipo, status, titular, "garantia vencendo em N dias". Ação em massa: nenhuma no MVP.

**Detalhe (`/assets/:id`)** em abas:

- **Dados** — cadastro + editor de `attributes` (pares chave/valor livres, com sugestões por tipo)
- **Histórico** — timeline das assignments, mais antigo embaixo, intervalo formatado com duração ("14/03/2025 – 02/08/2026 · 1 ano e 5 meses"), motivo de encerramento como badge
- **Licenças** — allocations `per_device` deste ativo
- **Filhos** — assets com `parentAssetId` apontando para este (VMs do host)
- **Auditoria** — só para `Admin`

Ações: Atribuir / Devolver / Transferir, cada uma em diálogo com confirmação. `effectiveAt` fica atrás de um "lançamento retroativo" recolhido — não é o caminho padrão.

### Pessoas (`/people`)

Tabela: nome, e-mail, departamento, cargo, origem (badge Entra/Manual), ativa, nº de ativos, nº de licenças.

**Detalhe (`/people/:id`)**: dados, ativos (atuais e histórico), licenças, e — quando inativa com pendências — um painel de **offboarding** no topo listando o que precisa ser devolvido/revogado, com ação direta em cada item.

Campos gerenciados pelo Entra vêm com ícone de cadeado e tooltip "gerenciado pelo Entra ID".

### Software (`/software`)

Lista de produtos com: fornecedor, nome, edição, métrica, total de licenças, alocadas, disponíveis, próximo vencimento. Linha com `available < 0` em vermelho; produto com métrica não calculável mostra "—" em vez de número.

**Detalhe do produto** → lista de entitlements. **Detalhe da entitlement (`/entitlements/:id`)**:

- Cabeçalho: quantidade, alocadas, disponíveis, vencimento, contrato, custo
- Barra de ocupação visual (verde/amarelo/vermelho)
- Tabela de allocations abertas, com filtro as-of e toggle "incluir encerradas"
- Botões: **Alocar** (individual), **Operação em lote**, **Histórico de lotes**

### Operação em lote (`/entitlements/:id/batch`)

O fluxo mais importante da UI. Três passos numa página só:

**Passo 1 — Entrada.** Abas: *Colar e-mails* (textarea, um por linha ou `;`), *Selecionar pessoas* (busca com multiselect), *Por departamento* (dropdown). Toggle assign/revoke no topo.

**Passo 2 — Preview.** Chama `POST /batch/preview`. Quatro blocos colapsáveis com contadores: **Serão aplicados** (verde), **Não encontrados** (vermelho), **Já possuem** (cinza), **Inativos** (âmbar). Rodapé fixo com saldo antes → depois. Se `willOverallocate`, banner âmbar exigindo marcar um checkbox de ciência antes de habilitar o commit.

**Passo 3 — Resultado.** Confirmação com o `batchId`, link para o lote e **botão Desfazer visível na própria tela**. Se o lote tiver mais de 10 alvos, mostra barra de progresso alimentada pelo hub.

**Histórico de lotes**: tabela com data, tipo, quem executou, quantidade, nota, status (aplicado / desfeito) e ação de desfazer. Lote desfeito aparece riscado.

### Relatórios (`/reports`)

Uma página com cartões, cada um abrindo a tabela correspondente. Todos com botão **Exportar CSV** que só acrescenta `format=csv` na mesma URL da query.

**Inventário as-of** é o destaque: seletor de data no topo, e a tabela inteira reflete aquele instante. Deixe explícito na UI ("situação em 12/03/2025"), com banner de cor diferente quando a data não é hoje — para ninguém confundir histórico com atual.

### Notificações (`/notifications`)

Lista agrupada por severidade, filtro de não lidas, ação de marcar lida. Sino no header com contador, atualizado por `NotificationCreated` no hub e por refetch a cada 60s.

### Administração (`/admin`)

Só `Admin`. Status do último sync por origem, botões de disparo manual com progresso ao vivo, histórico de `sync_run`, e consulta ao `audit_log` com filtro por tabela/registro/período.

---

## SignalR no cliente

`useJobHub.ts`: conexão única no nível do `App`, com `withAutomaticReconnect`, token via `accessTokenFactory`.

- Não renderize nada bloqueante enquanto conecta. Falha de conexão é degradação silenciosa (só um indicador discreto de "tempo real indisponível").
- Eventos de progresso alimentam um store leve em memória (`Map<jobId, progress>`) via `useSyncExternalStore` ou um `useState` no provider — não precisa de biblioteca.
- `JobCompleted` dispara `queryClient.invalidateQueries` das chaves afetadas.

---

## Formatação pt-BR

Centralizada em `lib/format.ts`. Nada de `toLocaleString` espalhado.

- Data: `dd/MM/yyyy` · Data e hora: `dd/MM/yyyy HH:mm`
- Moeda: `R$ 1.234,56`
- Duração: `formatDistanceStrict` com locale pt-BR
- **A API trabalha em UTC.** Converta para `America/Sao_Paulo` só na exibição; ao enviar `asOf`, converta de volta para UTC. Erro aqui produz relatório as-of errado por 3 horas — teste esse caminho.

---

## Vite

```ts
// vite.config.ts
server: {
  port: 5173,
  proxy: {
    '/api':  { target: 'http://localhost:5080', changeOrigin: true },
    '/hubs': { target: 'http://localhost:5080', ws: true, changeOrigin: true }
  }
}
```

Em produção o bundle é copiado para o `wwwroot` da API e servido pelo mesmo host — sem CORS, sem proxy. A API precisa de `MapFallbackToFile("index.html")` para o roteamento client-side funcionar em refresh.

---

## Qualidade

- ESLint flat config + `typescript-eslint` strict, `eslint-plugin-react-hooks`
- Prettier
- `tsc --noEmit` no CI
- `strict: true` no tsconfig. **Sem `any`** — se o tipo é desconhecido, é `unknown` com narrowing
- Testes: um por fluxo crítico (preview de lote, as-of, transferência de ativo) com MSW. Não persiga cobertura.
