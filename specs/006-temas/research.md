# Research: 006-temas

Decisões técnicas da feature. Cada item: decisão, razão e alternativas descartadas.

## R1. Onde e como a preferência é gravada

- **Decisão**: tabela `user_preference` (migration nova `0005_user_preference.sql`), uma linha por
  usuário, chave `user_oid`. Sem linha = segue o sistema. A gravação é um upsert numa transação
  (`Db.InTransactionAsync`):

  1. `UPDATE user_preference WITH (UPDLOCK, HOLDLOCK) SET theme, updated_at, updated_by WHERE user_oid = @Oid`;
  2. se `@@ROWCOUNT = 0`, `INSERT`.

  O `HOLDLOCK` (serializable) mantém o lock de intervalo da chave mesmo quando a linha ainda não
  existe; um segundo pedido do mesmo usuário espera o primeiro terminar e então encontra a linha no
  UPDATE. Nunca há DELETE. Leitura com `Db.ReadAsync`.
- **Razão**: o input fixa a forma (UPDATE, depois INSERT, com lock). O `HOLDLOCK` é o que impede
  duas primeiras escolhas simultâneas de baterem na PK. Deadlock (1205) já é transitório em
  `SqlErrors` e o retry é da transação inteira (constitution IX).
- **Configuração, não vínculo**: a tabela guarda o estado atual de uma escolha de interface; não
  liga pessoa a ativo, licença ou acesso. A regra de append-only (constitution III, CLAUDE.md
  regra 4) não se aplica; a regra de não apagar (regra 5) se aplica (plan, nota 1).
- **Alternativas descartadas**: `MERGE` (problemas conhecidos de concorrência no SQL Server sem
  `HOLDLOCK`, e o input pede UPDATE/INSERT); capturar a violação 2627 e repetir (funciona, mas
  mistura erro esperado com erro real); `sp_getapplock` (lock global para algo que é por usuário).

## R2. Identidade do usuário

- **Decisão**: `CurrentUser.ObjectId` (`Guid`) lê o claim `oid`. Como `MapInboundClaims = false`
  em `AuthSetup.cs`, o nome do claim chega cru. Sem `oid` ou com valor que não é GUID, lança
  `InvalidOperationException`, como `Username` já faz: tokens do Entra para o app sempre têm `oid`.
  `updated_by` grava `CurrentUser.Username`, só para diagnóstico. As rotas nunca recebem id do
  cliente.
- **Auth de teste**: `TestAuthHandler` passa a emitir `oid` a partir do cabeçalho `X-Test-Oid`; sem
  ele, um GUID determinístico derivado do usuário (MD5 do nome). Assim `AdminClient` e
  `ViewerClient` têm `oid` diferentes sem mudar os testes existentes, e um teste pode usar o mesmo
  `oid` com outro nome para provar que o e-mail não é a chave (US2, cenário 4).
- **Alternativas descartadas**: e-mail ou `preferred_username` (mudam; FR-013); `sub` (é por
  aplicação e não é o identificador que o Entra mostra); `person.id` (nem todo usuário com papel
  precisa estar sincronizado como pessoa, e ligaria uma preferência de interface a um cadastro).

## R3. Forma da API

- **Decisão**: `GET /api/me/preferences` → `200 { theme: "light" | "dark" | null }`;
  `PUT /api/me/preferences { theme }` → `200` com o valor gravado; `400` (FluentValidation) para
  valor ausente ou fora de `light`/`dark`. Policy `Reader`; sem papel → 403 (FR-016). `GET /api/me`
  não muda: continua lendo só o token, porque a tela "sem acesso" depende dele.
- **Razão**: o PUT é idempotente (gravar o mesmo tema de novo só atualiza `updated_at`), o que
  combina com o retry. `null` deixa explícito "segue o sistema" sem 404. Não há rota de remoção
  (FR-014).
- **Alternativas descartadas**: incluir a preferência em `/api/me` (exigiria banco numa rota que
  hoje só lê o token e que a tela "sem acesso" usa); `PATCH` (há um só campo).

## R4. Tokens de cor e contraste

- **Decisão**: `:root` passa a ser o Off-white e `.dark` o Nord, nos mesmos tokens shadcn (OKLCH)
  que `index.css` já declara. Entram três tokens novos nos dois temas e no `@theme inline`:
  `--warning` (texto de atenção), `--warning-soft` (fundo de selo de atenção) e
  `--destructive-soft` (fundo de selo e botão destrutivo).
- **Por que tokens novos**: o padrão shadcn pinta selos destrutivos com `destructive` a 10%/20%
  sobre o fundo. No Nord, o vermelho Aurora (`#BF616A`) e até versões mais claras ficam abaixo de
  4,5:1 sobre esse fundo translúcido em cima do card (3,2–4,1:1). Um fundo sólido por tema resolve.
  O âmbar fixo (`amber-*`) das features 003–005 tinha o mesmo problema e vira `warning`.
- **Paleta** (hex de referência → valor em `index.css`):

| Token | Off-white | Nord |
|---|---|---|
| background | `#F2F0EF` papel · `oklch(0.956 0.003 48.7)` | `#2E3440` nord0 · `oklch(0.324 0.023 264.2)` |
| foreground | `#2E3440` grafite · `oklch(0.324 0.023 264.2)` | `#ECEFF4` nord6 · `oklch(0.951 0.007 260.7)` |
| card, popover | `#F9F8F7` · `oklch(0.980 0.002 67.8)` | `#3B4252` nord1 · `oklch(0.379 0.029 266.5)` |
| card-, popover-foreground | = foreground | = foreground |
| primary | `#3B4252` · `oklch(0.379 0.029 266.5)` | `#88C0D0` nord8 · `oklch(0.775 0.062 217.5)` |
| primary-foreground | `#F9F8F7` · `oklch(0.980 0.002 67.8)` | `#2E3440` · `oklch(0.324 0.023 264.2)` |
| secondary, muted, accent | `#E5E2E0` · `oklch(0.915 0.004 56.4)` | `#434C5E` nord2 · `oklch(0.416 0.032 264.1)` |
| secondary-, accent-foreground | = foreground | = foreground |
| muted-foreground | `#5A6070` · `oklch(0.490 0.027 269.1)` | `#C0C8D6` · `oklch(0.831 0.021 261.8)` |
| destructive | `#A8323C` · `oklch(0.497 0.153 20.1)` | `#EBA3A9` (nord11 clareado) · `oklch(0.786 0.086 13.7)` |
| destructive-soft | `#F6E1DF` · `oklch(0.926 0.023 24.1)` | `#45363F` · `oklch(0.353 0.026 341.8)` |
| warning | `#7A5200` · `oklch(0.471 0.099 76.3)` | `#EBCB8B` nord13 · `oklch(0.855 0.089 84.1)` |
| warning-soft | `#F3E6C8` · `oklch(0.928 0.042 87.4)` | `#46423A` · `oklch(0.380 0.014 84.6)` |
| border, input | `#D3CFCC` · `oklch(0.857 0.006 59.6)` | `#4C566A` nord3 · `oklch(0.452 0.035 264.1)` |
| ring | `#5E81AC` nord10 · `oklch(0.594 0.077 254.0)` | `#81A1C1` nord9 · `oklch(0.697 0.059 248.7)` |
| chart-1…5 | nord10, nord14 escurecido, nord12 escurecido, nord15 escurecido, nord11 | nord8, nord14, nord12, nord15, nord11 |
| sidebar-* | iguais a card / foreground / primary / accent / border / ring | idem |

  Os tokens `chart-*` e `sidebar-*` não são usados hoje; ficam coerentes com a paleta para não
  sobrar cinza do shadcn.

- **Contraste conferido** (WCAG 2.x, razão de luminância; mínimo 4,5:1):

| Par (texto sobre fundo) | Off-white | Nord |
|---|---|---|
| foreground / background | 10,99 | 10,84 |
| foreground / card (= popover, toast) | 11,77 | 8,73 |
| foreground / muted (= secondary, accent) | 9,69 | 7,49 |
| muted-foreground / background | 5,53 | 7,42 |
| muted-foreground / card | 5,92 | 5,98 |
| muted-foreground / muted | 4,87 | 5,12 |
| primary-foreground / primary (botão) | 9,49 | 6,24 |
| primary / background (link, destaque) | 8,86 | 6,24 |
| destructive / background | 5,80 | 6,15 |
| destructive / card | 6,21 | 4,96 |
| destructive / destructive-soft (selo, botão) | 5,26 | 5,58 |
| background / destructive (contador de não lidos) | 5,80 | 6,15 |
| warning / warning-soft (selo de atenção) | 5,59 | 6,40 |
| warning / background | 6,09 | 8,00 |
| warning / card | 6,52 | 6,44 |

  Restrição registrada: no Nord, `destructive` sobre `muted` sólido dá 4,25:1. Nenhuma tela usa
  essa combinação hoje (o hover de linha é `muted/50`, mais escuro); o quickstart confere.
- **Sem branco puro**: o claro mais claro do Off-white é `#F9F8F7` (card); nenhum token é
  `oklch(1 0 0)` (SC-007).
- **Alternativas descartadas**: manter só os tokens shadcn e baixar a opacidade dos selos no Nord
  (não chega a 4,5:1 sobre o card); usar nord11 puro como texto (3,3:1 sobre o card).

## R5. Estado do tema na SPA

- **Decisão**: `lib/theme.ts`, módulo sem React, guarda a escolha (`'light' | 'dark' | null`) e
  observa `matchMedia('(prefers-color-scheme: dark)')`. O tema efetivo é a escolha ou, sem escolha, o
  do sistema. A cada mudança, liga ou desliga a classe `dark` em `document.documentElement` e
  ajusta `color-scheme` (barras de rolagem e campos nativos). Expõe `setChoice`, `getActiveTheme`,
  `subscribe` e o hook `useActiveTheme` (`useSyncExternalStore`).
- **Sem `localStorage`**: a preferência mora no banco (FR-011). Antes do login não se sabe quem é o
  usuário, e um valor local de outro usuário no mesmo navegador violaria SC-004. A tela de
  carregamento no tema do sistema é aceita pela spec (edge case "tela antes do login").
- **Alternativas descartadas**: `next-themes` (dependência nova, pensada para Next e para
  `localStorage`); contexto React (precisa existir antes do primeiro render, R6).

## R6. Sem tema errado depois do login (FR-012, SC-005)

- **Decisão**:
  1. `main.tsx` aplica o tema do sistema antes de `ensureSignedIn` e do primeiro render.
  2. O `Layout` já mostra "Entrando…" enquanto `/api/me` carrega. Com papel, passa a esperar também
     `usePreferences()` e só desenha cabeçalho e conteúdo quando a consulta termina, com sucesso ou
     erro.
  3. Com sucesso e tema gravado, chama `setChoice(theme)` uma única vez num `useLayoutEffect`
     (guardado por `useRef`), que roda antes da pintura: o React refaz o render dos assinantes de
     `useActiveTheme` de forma síncrona, ainda antes de o navegador pintar. Assim o conteúdo nunca é
     pintado no tema errado, e nenhum assinante é notificado durante um render (achado U1 do
     `/speckit-analyze`). Com `null` ou erro, segue o sistema. Na implementação, o "Entrando…" fica só
     enquanto a consulta está pendente: um estado "pronto" via `setState` no efeito foi recusado pelo
     lint (`react-hooks/set-state-in-effect`), e o primeiro passo de render, que nunca é pintado, já
     pode montar o conteúdo.
- A tela "sem acesso" fica fora do `Layout` e não consulta a preferência: tema do sistema, sem
  botões (FR-016).
- Se a leitura falha com 503 (banco fora), o aviso de indisponibilidade da 002 aparece, como em
  qualquer outra consulta; o Deckard segue no tema do sistema (FR-020).
- **Alternativas descartadas**: script inline no `index.html` (não sabe o usuário antes do login e
  exigiria `localStorage`); desenhar o conteúdo e trocar o tema depois (piscaria).

## R7. Troca otimista, volta e cliques seguidos

- **Decisão**: `useSetTheme` (TanStack Query `useMutation`):
  - `onMutate`: aplica o tema na hora (`setChoice`), sem esperar a API (SC-001).
  - As mutações usam `scope: { id: 'theme' }`, que as executa em série: os PUTs chegam ao servidor
    na ordem dos cliques, e a última escolha é a que fica gravada (FR-021).
  - `onSuccess`: grava o valor na cache de `usePreferences` (o último tema confirmado).
  - `onError`: se não há outra troca pendente, volta ao último tema confirmado (ou ao sistema, se
    nunca houve gravação) e mostra o toast "Não foi possível salvar o tema." (FR-019). Se há uma troca
    mais nova pendente, não mexe na tela: a mais nova decide.
  - Clicar no botão do tema ativo não dispara PUT.
- **Alternativas descartadas**: esperar o PUT para trocar (lento e contra SC-001); `debounce`
  (atrasa a gravação e ainda permite respostas fora de ordem).

## R8. Botões de tema e acessibilidade

- **Decisão**: `ThemeToggle` com dois `Button` `variant="ghost" size="icon"`, ícones `Sun` e `Moon`
  do `lucide-react`, cada um dentro de `Tooltip` ("Tema claro" / "Tema escuro"), com
  `aria-label` igual à dica e `aria-pressed` no ativo (FR-006, FR-007). O ativo recebe
  `bg-accent text-accent-foreground`. Teclado e foco vêm do `<button>` nativo (FR-008). Fica no
  cabeçalho antes de `{me.data.name}`, igual para Admin e Viewer.
- **Alternativas descartadas**: um único botão que alterna (a spec pede dois, com estado);
  `ToggleGroup` do shadcn (componente novo a instalar, sem ganho para dois botões).

## R9. Logo

- **Decisão**: `<img alt="Deckard">` com `/deckardb.png` (ciano) no Nord e `/deckardw.png` (grafite)
  no Off-white, escolhido por `useActiveTheme`; altura fixa de 24 px (largura proporcional, 512×85).
  As duas imagens ficam em PNG: 22 KB cada, RGBA 512×85, já transparentes. Converter para SVG ou
  WebP exigiria ferramenta nova sem ganho perceptível. Já estão versionadas (commit `7f1728c`). Se a
  imagem falhar, o texto alternativo "Deckard" aparece no lugar.
- Contraste de logotipo é isento no WCAG; o quickstart confere a legibilidade a olho nos dois
  fundos.
- **Alternativas descartadas**: uma imagem só com filtro CSS (cor imprecisa); trocar por CSS
  `content` (pior para leitor de tela).

## R10. Cores fixas e componentes a revisar

| Arquivo | Hoje | Passa a |
|---|---|---|
| `components/ui/sonner.tsx` | `theme="light"` fixo | `theme={useActiveTheme()}` |
| `components/ui/badge.tsx` (variante destructive) | `bg-destructive/10 … dark:bg-destructive/20` | `bg-destructive-soft text-destructive` |
| `components/ui/button.tsx` (variante destructive) | `bg-destructive/10 hover:bg-destructive/20 … dark:*` | `bg-destructive-soft text-destructive hover:bg-destructive-soft/80` |
| `features/alerts/AlertCard.tsx` | crítico `bg-destructive/10`; atenção `bg-amber-100 text-amber-900 dark:…` | `bg-destructive-soft text-destructive`; `bg-warning-soft text-warning` |
| `features/alerts/UnreadBadge.tsx` | `bg-destructive … text-white` | `bg-destructive text-background` |
| `features/licenses/UnassignedSeats.tsx` | `border-amber-500 text-amber-700` (sem `dark:`) | `border-warning text-warning` |
| `features/offboarding/OffboardingPage.tsx` | `text-amber-700 dark:text-amber-400` | `text-warning` |
| `components/ui/dialog.tsx` | overlay `bg-black/10` | sem mudança de texto; o fundo escurecido não carrega texto |
| `web/src/index.html` | `lang="en"`, `<title>src</title>` | `lang="pt-BR"`, `<title>Deckard</title>` |

- Levantamento feito com busca por `bg-|text-|border-` seguidos de cores do Tailwind
  (`amber`, `red`, `green`, `white`, `black`…) em `web/src/src`; essas são todas as ocorrências.
  `alert.tsx` (variante destructive) já usa `text-destructive` sobre `bg-card` e passa (6,16 / 4,96).

## R11. Testes

- **Integração** (`Preferences/PreferenceEndpointsTests.cs`, Testcontainers): GET sem linha → `null`;
  PUT e GET → tema gravado; PUT de novo → atualiza sem duplicar (uma linha); dois usuários não se
  afetam; mesmo `oid` com outro nome mantém a escolha; valor inválido ou ausente → 400; sem papel →
  403; Viewer grava a própria. `ResetSql` do `SqlServerFixture` passa a limpar `user_preference`.
- **Vitest**: `test/setup.ts` ganha um `matchMedia` simulado e controlável (jsdom não tem). Casos:
  clicar na lua aplica `dark` e faz o PUT; PUT que falha volta ao tema anterior e mostra o toast; sem
  preferência, segue o `matchMedia`, inclusive quando ele muda; com preferência, ignora a mudança
  do sistema; o logo troca com o tema; `aria-pressed` acompanha o tema ativo.
- **Contraste** (`web/src/src/lib/contrast.test.ts`, achado C1 do `/speckit-analyze`): lê
  `index.css` com `?raw`, extrai os tokens de `:root` e `.dark`, converte OKLCH → sRGB (conversão de
  ~20 linhas no próprio teste, sem dependência nova) e confere 4,5:1 em cada par da tabela de R4 nos
  dois temas; confere também que nenhum token do Off-white é `oklch(1 0 0)` (SC-007). Um token
  alterado depois que quebre o contraste falha o teste. O roteiro manual continua conferindo telas
  reais (SC-002).

## R12. Ambiente e escopo

- Construída e validada só em desenvolvimento. `0005_user_preference.sql` é aplicado só no banco de
  dev (`dotnet run --project api/src/Deckard.Migrator`). A implantação em produção, que a 005
  atribuía à "006", fica para a feature seguinte, junto com as migrations `0004` e `0005`.
- `updated_at` é `datetime2(3)` em UTC, como pedido no input. As demais tabelas usam
  `datetimeoffset(3)`; a diferença não afeta comportamento (o valor é só informativo).
