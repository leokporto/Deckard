---

description: "Task list for 006-temas"
---

# Tasks: Temas da interface

**Input**: Design documents from `specs/006-temas/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/http-api.md, quickstart.md

**Tests**: incluídos. O plan lista os testes de integração (Testcontainers) e de Vitest, e a
constitution (XII) exige banco real para o upsert e a unicidade por usuário. Em cada história, os
testes vêm antes da implementação e devem falhar primeiro.

**Escopo de ambiente**: só desenvolvimento. Nenhuma tarefa mexe em `Dockerfile`, `compose.prod.yaml`,
`deploy/` ou banco de produção; a implantação fica para a feature seguinte (R12).

**Organization**: tarefas agrupadas por história de usuário (spec.md), para que cada uma seja
implementável e testável de forma independente.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: pode rodar em paralelo (arquivos diferentes, sem dependência de tarefa incompleta)
- **[Story]**: história de usuário (US1–US4)

## Path Conventions

- Backend: `api/src/Deckard.*/`, testes em `api/tests/Deckard.*Tests/`
- Frontend: raiz npm em `web/src/`, código em `web/src/src/`
- Referências: DM = data-model.md, CT = contracts/http-api.md, R# = research.md, FR-### = spec.md

---

## Phase 1: Setup

**Purpose**: confirmar a linha de base. Nenhuma dependência nova (plan).

- [X] T001 Verificar a linha de base: `docker compose up -d db` fica `healthy`, `dotnet test api/Deckard.slnx` passa e `cd web/src && npm run lint && npx tsc --noEmit -p tsconfig.app.json && npx vitest run` passa, sem nenhuma alteração de código; confirmar que `web/src/public/deckardb.png` e `web/src/public/deckardw.png` estão versionados (`git ls-files web/src/public`)

---

## Phase 2: Foundational (pré-requisitos bloqueantes)

**Purpose**: schema, identidade do usuário, infraestrutura de teste e o módulo de tema da SPA, que
todas as histórias usam.

**⚠️ CRITICAL**: nenhuma história começa antes do fim desta fase.

- [X] T002 Escrever `api/src/Deckard.Migrator/Scripts/0005_user_preference.sql` em T-SQL compatível com SQL Server 2017, schema `dbo`, sem `GO`, **só aditivo** (não editar `0001`–`0004`): tabela `user_preference` (DM) com `user_oid uniqueidentifier NOT NULL` (PK `pk_user_preference`), `theme varchar(10) NOT NULL` com `ck_user_preference_theme` (`theme IN ('light', 'dark')`), `updated_at datetime2(3) NOT NULL`, `updated_by nvarchar(256) NOT NULL`; sem FK para `person`. Confirmar que o script entra como embedded resource como os anteriores
- [X] T003 Em `api/tests/Deckard.IntegrationTests/Infrastructure/SqlServerFixture.cs`, acrescentar `DELETE FROM user_preference;` ao `ResetSql` (tabela sem FK; posição livre)
- [X] T004 Em `api/tests/Deckard.IntegrationTests/Infrastructure/TestAuthHandler.cs`, emitir o claim `oid` (R2): valor do novo cabeçalho `X-Test-Oid` (constante `OidHeader`) quando presente; senão, um GUID determinístico derivado do usuário (`new Guid(MD5.HashData(Encoding.UTF8.GetBytes(user)))`). Em `DeckardApiFactory.cs`, acrescentar uma sobrecarga `CreateClient(string? user, Guid oid, params string[] roles)` que envia `X-Test-Oid`. Os testes existentes não mudam
- [X] T005 Em `api/src/Deckard.Api/Auth/CurrentUser.cs`, acrescentar `public Guid ObjectId` que lê o claim `oid` (nome cru, `MapInboundClaims = false` em `AuthSetup.cs`) e lança `InvalidOperationException("The authenticated user has no valid oid claim.")` se ausente ou não for GUID (R2)
- [X] T006 [P] Em `web/src/src/test/setup.ts`, acrescentar um `matchMedia` simulado e controlável (jsdom não tem): estado `prefersDark` (padrão `false`), `MediaQueryList` com `matches`, `addEventListener`/`removeEventListener('change')`, e um helper exportado em `web/src/src/test/matchMedia.ts` (`setSystemDark(dark: boolean)`) que muda o estado e dispara `change`; resetar para claro em `afterEach`
- [X] T007 Criar `web/src/src/lib/theme.ts` (R5), sem React exceto o hook: tipo `Theme = 'light' | 'dark'`; estado interno `choice: Theme | null`; `systemTheme()` por `matchMedia('(prefers-color-scheme: dark)')` (`dark` → `'dark'`, qualquer outro → `'light'`); `getActiveTheme()` = `choice ?? systemTheme()`; `apply()` liga/desliga a classe `dark` em `document.documentElement` e define `style.colorScheme`; `initTheme()` aplica e registra o listener de `change` do `matchMedia`, que reaplica só enquanto `choice === null` (FR-017, FR-018); `setChoice(theme: Theme | null)`; `getChoice()`; `subscribe(listener)`; `useActiveTheme()` com `useSyncExternalStore`. Exportar também `resetThemeForTests()` para os testes
- [X] T008 [P] Em `web/src/src/test/render.tsx`, fazer `createTestQueryClient` semear a preferência padrão `{ theme: null }` na chave de `usePreferences` (definir a chave como `preferenceKeys.me = ['me', 'preferences']`, exportada por `web/src/src/features/theme/api.ts`, criado aqui só com `preferenceKeys` e o tipo `PreferenceResponse { theme: Theme | null }`), para que os testes do `Layout` (ex.: `UnreadBadge.test.tsx`) não fiquem presos esperando a preferência; acrescentar parâmetro opcional para semear outro tema

**Checkpoint**: `dotnet build api/Deckard.slnx` e `npx tsc --noEmit -p tsconfig.app.json` verdes; testes existentes verdes.

---

## Phase 3: User Story 1 - Escolher o tema e vê-lo valer na hora (Priority: P1) 🎯 MVP

**Goal**: dois temas legíveis em todas as telas, botões sol/lua e logo no cabeçalho, troca imediata.

**Independent Test**: como Admin e Viewer, alternar os temas em listas, detalhes, diálogos e avisos;
conferir troca imediata, logo, destaque e dicas, e legibilidade (quickstart passos 2, 3, 10, 11).

### Tests for User Story 1

- [X] T009 [P] [US1] Criar `web/src/src/features/theme/ThemeToggle.test.tsx`, renderizando o `Layout` com `renderWithProviders` (como `UnreadBadge.test.tsx`) e `fetch` simulado para o PUT: (a) clicar na lua liga a classe `dark` no `<html>`, faz `PUT /api/me/preferences` com `{ "theme": "dark" }` e deixa a lua com `aria-pressed="true"` e o sol `"false"`; (b) os botões têm nome acessível "Tema claro" e "Tema escuro" e mostram a dica ao focar; (c) clicar no botão do tema ativo não faz PUT; (d) o logo é `img` com `alt="Deckard"` e `src` `/deckardw.png` no claro e `/deckardb.png` no escuro; (e) os botões aparecem igual para `admin` e `viewer`; (f) com o foco na lua (Tab), `userEvent.keyboard('{Enter}')` troca para `dark` e, com o foco no sol, `userEvent.keyboard(' ')` volta para `light` (FR-008). Chamar `resetThemeForTests()` em `afterEach`
- [X] T010 [P] [US1] Criar `web/src/src/lib/contrast.test.ts` (R11, SC-002, SC-007): importar `@/index.css?raw`, extrair as variáveis de `:root` e de `.dark`, converter `oklch(L C H)` → sRGB (OKLCH → OKLab → LMS → sRGB linear, com recorte em [0, 1]; conversão no próprio teste, sem dependência nova), calcular a luminância relativa e conferir razão ≥ 4,5 em cada par da tabela "Contraste conferido" de R4 nos dois temas (foreground/background, foreground/card, foreground/muted, muted-foreground/background, muted-foreground/card, muted-foreground/muted, primary-foreground/primary, primary/background, destructive/background, destructive/card, destructive/destructive-soft, background/destructive, warning/warning-soft, warning/background, warning/card); conferir também que nenhum token de `:root` é `oklch(1 0 0)`. Falha antes de T011 (os tokens novos ainda não existem)

### Implementation for User Story 1

- [X] T011 [US1] Em `web/src/src/index.css`, substituir os valores de `:root` (Off-white) e `.dark` (Nord) pelos da tabela de R4, token por token (background, foreground, card, card-foreground, popover, popover-foreground, primary, primary-foreground, secondary, secondary-foreground, muted, muted-foreground, accent, accent-foreground, destructive, border, input, ring, chart-1…5, sidebar-*), nos valores `oklch(...)` de R4; acrescentar `--destructive-soft`, `--warning` e `--warning-soft` nos dois blocos e `--color-destructive-soft`, `--color-warning`, `--color-warning-soft` no `@theme inline`. Nenhum token pode ficar `oklch(1 0 0)` (SC-007)
- [X] T012 [P] [US1] Revisar cores fixas e variantes destrutivas conforme a tabela de R10: `web/src/src/components/ui/badge.tsx` (variante destructive → `bg-destructive-soft text-destructive`, sem `dark:bg-destructive/*`), `web/src/src/components/ui/button.tsx` (variante destructive → `bg-destructive-soft text-destructive hover:bg-destructive-soft/80`, sem `dark:bg-destructive/*`), `web/src/src/features/alerts/AlertCard.tsx` (critical → `bg-destructive-soft text-destructive`; warning → `bg-warning-soft text-warning`), `web/src/src/features/alerts/UnreadBadge.tsx` (`text-white` → `text-background`), `web/src/src/features/licenses/UnassignedSeats.tsx` (`border-warning text-warning`), `web/src/src/features/offboarding/OffboardingPage.tsx` (`text-warning`); depois, buscar de novo por `(bg|text|border)-(amber|red|green|emerald|yellow|orange|blue|sky|slate|gray|zinc|neutral|white|black)` em `web/src/src` e confirmar que só resta o overlay `bg-black/10` de `dialog.tsx`
- [X] T013 [P] [US1] Em `web/src/src/components/ui/sonner.tsx`, trocar `theme="light"` por `theme={useActiveTheme()}` (de `@/lib/theme`)
- [X] T014 [P] [US1] Em `web/src/index.html`, `lang="pt-BR"` e `<title>Deckard</title>`
- [X] T015 [US1] Completar `web/src/src/features/theme/api.ts` com `useSetTheme()` (primeira versão): `useMutation` que em `onMutate` chama `setChoice(theme)` (troca imediata, SC-001) e faz `PUT /api/me/preferences` com `apiFetch` + `jsonBody({ theme })`, e em `onSuccess` grava `{ theme }` na cache de `preferenceKeys.me`. (Volta em caso de erro e serialização entram na US4)
- [X] T016 [US1] Criar `web/src/src/features/theme/ThemeToggle.tsx` (R8): dois `Button` `variant="ghost" size="icon"` com `Sun` e `Moon` do `lucide-react`, cada um em `Tooltip` ("Tema claro" / "Tema escuro"), `aria-label` igual à dica, `aria-pressed` conforme `useActiveTheme()`, ativo com `bg-accent text-accent-foreground`; clique no inativo chama `useSetTheme().mutate(theme)`, no ativo não faz nada (FR-005 a FR-010)
- [X] T017 [US1] Em `web/src/src/app/Layout.tsx`, trocar `<span className="text-lg font-semibold">Deckard</span>` pelo logo `<img alt="Deckard" className="h-6 w-auto" src={theme === 'dark' ? '/deckardb.png' : '/deckardw.png'}>` com `theme = useActiveTheme()` (R9, FR-004), e colocar `<ThemeToggle />` à direita, logo antes de `{me.data.name}` (o `ml-auto` passa para o grupo botões + nome)

**Checkpoint**: T009 e T010 verdes; troca de tema funcionando na sessão (ainda sem ler a preferência ao entrar).

---

## Phase 4: User Story 2 - A escolha acompanha o usuário (Priority: P1)

**Goal**: preferência gravada no banco por `oid` e aplicada antes de qualquer conteúdo depois do login.

**Independent Test**: escolher Nord, recarregar e entrar em outro navegador; outro usuário mantém o
seu tema; nenhuma tela com conteúdo no tema errado (quickstart passos 5, 6).

### Tests for User Story 2

- [X] T018 [P] [US2] Criar `api/tests/Deckard.IntegrationTests/Preferences/PreferenceEndpointsTests.cs` (Testcontainers, CT): (a) `GET /api/me/preferences` sem linha → 200 `{ "theme": null }`; (b) `PUT { "theme": "dark" }` → 200 `{ "theme": "dark" }` e `GET` → `dark`; (c) `PUT` de novo com `light` → 200, `GET` → `light` e `SELECT COUNT(*) FROM user_preference` = 1, com `updated_at` avançado e `updated_by` = usuário do token; (d) Admin com `dark` e Viewer com `light` não se afetam (duas linhas, cada GET devolve o seu); (e) mesmo `oid` com outro nome de usuário (sobrecarga de T004) lê a escolha gravada (US2 cenário 4); (f) `PUT { "theme": "sepia" }`, `PUT { }` e `PUT { "theme": null }` → 400 `ValidationProblem` com erro em `theme` ("Tema inválido."); (g) usuário autenticado sem papel → 403 no GET e no PUT, e nenhuma linha gravada; (h) anônimo → 401; (i) Viewer grava a própria preferência (200). Usar o `FixedTimeProvider` da factory para `updated_at`
- [X] T019 [P] [US2] Criar `web/src/src/features/theme/Preferences.test.tsx`: (a) com a preferência `{ theme: 'dark' }` semeada e o sistema claro, o `Layout` desenha o conteúdo já com `dark` no `<html>` e a lua pressionada; (b) com a consulta da preferência pendente, o `Layout` mostra só "Entrando…" e nenhum conteúdo da rota (FR-012); (c) a tela "sem acesso" (`NoAccessRoute` com usuário sem papel) não consulta `/api/me/preferences` e não mostra botões de tema (FR-016)

### Implementation for User Story 2

- [X] T020 [P] [US2] Criar `api/src/Deckard.Infrastructure/Data/UserPreferenceStore.cs` (R1, DM), Dapper com SQL em `const string`, sem interpolar valores: `Task<string?> GetThemeAsync(Guid userOid, CancellationToken)` via `db.ReadAsync` (`SELECT theme FROM user_preference WHERE user_oid = @UserOid`); `Task SetThemeAsync(Guid userOid, string theme, string updatedBy, DateTimeOffset now, CancellationToken)` via `db.InTransactionAsync`: `UPDATE user_preference WITH (UPDLOCK, HOLDLOCK) SET theme = @Theme, updated_at = @Now, updated_by = @UpdatedBy WHERE user_oid = @UserOid`; se `@@ROWCOUNT = 0`, `INSERT` (pode ser um único comando com `IF @@ROWCOUNT = 0 INSERT ...`). `@Now` gravado como UTC (`now.UtcDateTime`, coluna `datetime2(3)`). Nunca DELETE. Comentário em inglês registrando que é configuração, não vínculo (plan nota 1). Registrar com `services.AddSingleton<UserPreferenceStore>()` em `api/src/Deckard.Infrastructure/DependencyInjection.cs`, como os demais stores
- [X] T021 [P] [US2] Criar `api/src/Deckard.Api/Contracts/PreferenceContracts.cs`: `PreferenceResponse(string? Theme)` e `UpdatePreferenceRequest(string? Theme)`; e `api/src/Deckard.Api/Validation/PreferenceValidators.cs`: `UpdatePreferenceRequestValidator` (FluentValidation) com `Theme` obrigatório e `Must(t => t is "light" or "dark")`, mensagem "Tema inválido." (CT), registrado como os demais validadores
- [X] T022 [US2] Em `api/src/Deckard.Api/Endpoints/MeEndpoints.cs`, acrescentar (CT, R3) um grupo com `RequireAuthorization(Policies.Reader)`: `GET /api/me/preferences` → `Ok<PreferenceResponse>` com `store.GetThemeAsync(user.ObjectId, ct)`; `PUT /api/me/preferences` → `Results<Ok<PreferenceResponse>, ValidationProblem>` com `WithValidation<UpdatePreferenceRequest>()` (padrão das outras rotas), gravando com `user.ObjectId`, `user.Username` e `TimeProvider.GetUtcNow()`, e devolvendo o valor gravado. Nenhum id vem do cliente. `GET /api/me` não muda (continua só com o token)
- [X] T023 [P] [US2] Em `api/src/Deckard.Api/Deckard.Api.http`, acrescentar exemplos de `GET /api/me/preferences`, `PUT` com `dark` e `PUT` inválido (CT, "Exemplos")
- [X] T024 [US2] Em `web/src/src/features/theme/api.ts`, acrescentar `usePreferences(enabled: boolean)` (`useQuery` em `preferenceKeys.me`, `apiFetch<PreferenceResponse>('/api/me/preferences')`, `staleTime: Infinity`)
- [X] T025 [US2] Em `web/src/src/app/Layout.tsx` (R6): com papel, chamar `usePreferences(true)` e, enquanto `isPending`, mostrar o mesmo "Entrando…"; com sucesso e `theme` não nulo, chamar `setChoice(theme)` num `useLayoutEffect` (roda antes da pintura) e, enquanto `getChoice()` ainda for diferente da preferência, continuar mostrando só "Entrando…"; nunca chamar `setChoice` no corpo do render, que notificaria os assinantes de `useActiveTheme` durante um render (R6, achado U1); com `null` ou erro, não mexer (segue o sistema). Sem papel continua o `Navigate` para `/sem-acesso` antes de consultar a preferência
- [X] T026 [US2] Em `web/src/src/main.tsx`, chamar `initTheme()` de `@/lib/theme` antes de `ensureSignedIn()` e de `createRoot(...).render`, para que a tela antes do login, o "Entrando…" e a tela de erro de inicialização já usem o tema do sistema

**Checkpoint**: T018 e T019 verdes; a escolha sobrevive a recarregar e a outro navegador.

---

## Phase 5: User Story 3 - Seguir o sistema até a primeira escolha (Priority: P2)

**Goal**: sem escolha, o Deckard segue o tema do sistema ao vivo; depois da escolha, ignora o sistema.

**Independent Test**: com usuário sem escolha, alternar o tema do Windows com o Deckard aberto;
escolher um tema e alternar de novo (quickstart passos 1, 4).

### Tests for User Story 3

- [X] T027 [P] [US3] Criar `web/src/src/lib/theme.test.ts` e casos em `web/src/src/features/theme/Preferences.test.tsx`: (a) sem escolha e sistema escuro (`setSystemDark(true)` antes de `initTheme`) → `dark` no `<html>` e lua pressionada; sistema claro → sem `dark` e sol pressionado; (b) sem escolha, `setSystemDark(true)` com a página aberta liga `dark` sem recarregar e o botão ativo acompanha; (c) com escolha `light`, `setSystemDark(true)` não muda nada; (d) `color-scheme` do `<html>` acompanha o tema efetivo

### Implementation for User Story 3

- [X] T028 [US3] Ajustar `web/src/src/lib/theme.ts` e `web/src/src/features/theme/ThemeToggle.tsx` até T027 passar: o listener do `matchMedia` notifica os assinantes (`useActiveTheme`) quando o tema efetivo muda sem escolha; com escolha, não reaplica (FR-017, FR-018)

**Checkpoint**: T027 verde.

---

## Phase 6: User Story 4 - Falhas não atrapalham o uso (Priority: P2)

**Goal**: gravação que falha volta ao último tema confirmado com aviso; leitura que falha cai no
sistema; cliques seguidos terminam na última escolha.

**Independent Test**: parar o banco e trocar o tema; parar o banco e recarregar (quickstart passos 8, 9).

### Tests for User Story 4

- [X] T029 [P] [US4] Acrescentar a `web/src/src/features/theme/ThemeToggle.test.tsx`: (a) PUT que responde 503 com tema confirmado `light` → volta para `light` (sem `dark` no `<html>`, sol pressionado) e mostra o toast "Não foi possível salvar o tema."; (b) sem preferência gravada e sistema escuro, PUT de `light` que falha volta ao tema do sistema (`dark`); (c) cliques lua → sol → lua com o primeiro PUT lento: os PUTs saem em série, na ordem dos cliques, e o tema final é `dark`; uma falha do primeiro PUT não desfaz a escolha mais nova (FR-021)
- [X] T030 [P] [US4] Acrescentar a `web/src/src/features/theme/Preferences.test.tsx`: `GET /api/me/preferences` que falha (500 e 503) → o `Layout` desenha o conteúdo no tema do sistema, que continua sendo seguido, e as demais partes (menu, rota) aparecem (FR-020)

### Implementation for User Story 4

- [X] T031 [US4] Em `web/src/src/features/theme/api.ts`, completar `useSetTheme` (R7): `mutationKey: ['theme']` e `scope: { id: 'theme' }` para executar os PUTs em série; `onError`: se não há outra mutação de tema pendente além desta (`queryClient.isMutating({ mutationKey: ['theme'] }) <= 1`), voltar com `setChoice(cache de preferenceKeys.me?.theme ?? null)` e mostrar `toast.error('Não foi possível salvar o tema.')` (FR-019); se há troca mais nova pendente, não mexer na tela
- [X] T032 [US4] Em `web/src/src/app/Layout.tsx`, garantir que erro em `usePreferences` não vira `ErrorPage` nem bloqueia: o conteúdo é desenhado no tema do sistema (o aviso de indisponibilidade da 002 continua aparecendo para 503, como nas demais consultas)

**Checkpoint**: T029 e T030 verdes.

---

## Phase 7: Polish & Cross-Cutting Concerns

- [X] T033 Aplicar `0005_user_preference.sql` no banco de dev (`dotnet run --project api/src/Deckard.Migrator`) e conferir `user_preference` vazia com a constraint `ck_user_preference_theme`
- [X] T034 Rodar tudo: `dotnet build api/Deckard.slnx` sem avisos, `dotnet test api/Deckard.slnx`, e em `web/src`: `npm run lint`, `npx tsc --noEmit -p tsconfig.app.json`, `npx vitest run`, `npm run build`
- [ ] T035 Roteiro manual de `specs/006-temas/quickstart.md`, passos 1 a 11, com as contas de teste Admin, Viewer e sem papel; registrar data e diferenças na seção "Registro da validação" do quickstart. Diferença vira pergunta ao responsável, não correção silenciosa

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: sem dependências.
- **Foundational (Phase 2)**: depende do Setup; bloqueia todas as histórias. T005 depende de T004
  só para testes; T008 cria o esqueleto de `features/theme/api.ts` usado por T015 e T024.
- **US1 (Phase 3)**: depende da Foundational. MVP: tema trocável na sessão.
- **US2 (Phase 4)**: depende da Foundational; a parte da SPA (T025) usa `ThemeToggle` e `Layout` da
  US1, então na prática vem depois dela. O backend (T018, T020–T023) pode correr em paralelo à US1.
- **US3 (Phase 5)**: depende de T007 e da US1 (botão ativo).
- **US4 (Phase 6)**: depende de T015 (US1) e T024/T025 (US2).
- **Polish (Phase 7)**: depois de todas as histórias.

### Within Each User Story

- Testes primeiro, falhando; depois a implementação até ficarem verdes.
- `index.css` (T011) antes da revisão de cores (T012), que usa os tokens novos.

### Parallel Opportunities

- Foundational: T006 e T008 em paralelo a T002–T005.
- US1: T009 e T010 (testes) em paralelo; T012, T013, T014 em paralelo depois de T011.
- US2: T018, T019, T020, T021, T023 em paralelo; backend da US2 em paralelo à SPA da US1.
- US3 e US4: T027, T029, T030 em paralelo (arquivos de teste diferentes ou casos independentes).

---

## Parallel Example: User Story 2

```text
Task: "T018 PreferenceEndpointsTests.cs (integração)"
Task: "T020 UserPreferenceStore.cs + DependencyInjection.cs"
Task: "T021 PreferenceContracts.cs + PreferenceValidators.cs"
Task: "T023 exemplos em Deckard.Api.http"
```

---

## Implementation Strategy

### MVP First (User Story 1)

1. Phase 1 e Phase 2.
2. US1: temas, botões e logo funcionando na sessão.
3. Validar os passos 2, 3, 10 e 11 do quickstart; os dois temas já podem ser revisados visualmente.

### Incremental Delivery

1. US1 → temas na tela.
2. US2 → a escolha fica guardada e é aplicada antes do conteúdo.
3. US3 → quem não escolheu segue o sistema ao vivo.
4. US4 → falhas tratadas.
5. Polish → migration no dev, suíte completa, roteiro manual.
