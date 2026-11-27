# Implementation Plan: Temas da interface

**Branch**: `spec006-addthemes` | **Date**: 2026-11-27 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/006-temas/spec.md`

## Summary

Dois temas, Nord (escuro) e Off-white (claro), escolhidos por dois botões só com ícone no cabeçalho
e guardados no banco por usuário, identificado pelo `oid` do token. Quem nunca escolheu segue o
`prefers-color-scheme` do sistema, também ao vivo. A troca é otimista: aplica a classe `dark` no
`<html>` na hora e grava em segundo plano; se a gravação falhar, volta ao último tema confirmado e
mostra um toast. Depois do login, o `Layout` já espera `/api/me` mostrando "Entrando…"; passa a
esperar também a preferência e só então desenha o conteúdo, de modo que nenhuma tela com conteúdo
aparece no tema errado. O logo (`deckardb.png` / `deckardw.png`) substitui o texto "Deckard".

Abordagem: base técnica da 001–005, sem dependência nova (sem `next-themes`). Uma migration aditiva
(`0005_user_preference.sql`, tabela `user_preference`). Duas rotas em `MeEndpoints.cs` sob a policy
`Reader`, sempre com o `oid` do token. Na SPA, os tokens shadcn de `index.css` passam a ser o
Off-white (`:root`) e o Nord (`.dark`), com contraste conferido par a par
([research.md](research.md) R4). Tudo construído e validado só em desenvolvimento; a implantação em
produção fica para a feature seguinte.

## Technical Context

**Language/Version**: C# / .NET 10 (LTS); TypeScript strict (sem mudança)

**Primary Dependencies**: as da 001–005. Nenhum pacote novo na API nem na SPA: o tema é uma classe
no `<html>` controlada por `lib/theme.ts`; ícones `Sun`/`Moon` do `lucide-react` e `Tooltip` do
shadcn já existentes; `sonner` já instalado

**Storage**: SQL Server 2017 em Docker (`compose.yaml`, porta 14330) em dev e Testcontainers nos
testes. Script novo e aditivo `0005_user_preference.sql`, aplicado só no banco de dev

**Testing**: xUnit v3 (Microsoft.Testing.Platform), Shouldly, Testcontainers.MsSql,
WebApplicationFactory com auth de teste (passa a emitir `oid`, R2); Vitest + Testing Library, com
`matchMedia` simulado (R11)

**Target Platform**: desenvolvimento local: API (`:5080`) e SPA (`:5173`) no host, banco em Docker.
Mesmo tenant e app registration, somente leitura, contas de teste Admin, Viewer e sem papel

**Project Type**: aplicação web (API + SPA); feature de interface com uma preferência por usuário

**Performance Goals**: troca de tema visível em menos de 1 s (SC-001): só troca de classe CSS, sem
esperar a API

**Constraints**: Entra somente leitura; sem DELETE; migration só aditiva; T-SQL do SQL Server 2017;
contraste mínimo 4,5:1 em todo texto nos dois temas; sem branco puro no Off-white; interface pt-BR

**Scale/Scope**: 1 tabela, 2 rotas, 1 componente de cabeçalho (botões e logo), 1 módulo de tema,
tokens de cor de `index.css` e revisão das cores fixas em 6 componentes

Nenhum item `NEEDS CLARIFICATION`: as decisões estão em [research.md](research.md). O conflito da
spec com o princípio X foi resolvido antes do plan (constitution 3.0.1, clarificação da spec).

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

Verificado contra a constitution 3.0.1.

| Princípio | Como o plan atende | Status |
|---|---|---|
| I. Escala pequena | Uma linha por usuário; sem cache nem sincronização entre abas | ✅ |
| II. Simplicidade | Sem dependência nova (sem `next-themes`); PNG mantido sem conversão (R9); sem `localStorage` (R5) | ✅ |
| III. Histórico imutável | `user_preference` é configuração, não vínculo: atualizada no lugar e nunca apagada (FR-014); nenhum vínculo é tocado (nota 1) | ✅ |
| IV. Entra somente leitura | Só lê o claim `oid` do token já recebido; nenhuma chamada ao Graph | ✅ |
| V. Nada revogado sem ação humana | Não se aplica: a feature não encerra nada | ✅ |
| VI. Sinalizar, não bloquear | Falha do tema não bloqueia nada: leitura cai no tema do sistema, gravação volta e avisa (FR-019, FR-020) | ✅ |
| VII. Schema SQL é a fonte | `0005` novo e só aditivo; `0001`–`0004` intocados | ✅ |
| VIII. Contratos HTTP explícitos | `Results<Ok<PreferenceResponse>, ValidationProblem>` com `TypedResults` ([contracts/http-api.md](contracts/http-api.md)) | ✅ |
| IX. Resiliência | Leitura pelo `Db.ReadAsync` e gravação pelo `Db.InTransactionAsync` existentes: retry da transação inteira no pipeline `sql`, com timeout; falha esgotada vai ao log e sobe como 503 | ✅ |
| X. Segurança por padrão | Rotas sob `Reader` (Admin ou Viewer); sem papel → 403; o usuário é sempre o `oid` do token, nunca um id do cliente; a gravação do Viewer é a exceção da 3.0.1 (preferência de interface do próprio usuário) | ✅ |
| XI. Deploy em containers | Nenhuma mudança de imagem, compose de produção ou `deploy/` | ✅ |
| XII. Testes contra banco real | Upsert, unicidade por usuário e isolamento entre usuários testados com Testcontainers.MsSql | ✅ |
| XIII. Idiomas | Código e log em inglês; dicas, toast e textos alternativos em pt-BR | ✅ |
| Restrições de plataforma | Minimal APIs, Dapper com SQL em `const string`, DbUp em console, React strict sem `any` | ✅ |

**Nota 1 (III)**: a regra "tabelas de vínculo são append-only" (CLAUDE.md, regra 4) não se aplica a
`user_preference`. Ela não liga pessoa a ativo, licença ou acesso e não responde "quem estava com o
quê, e quando"; é a configuração atual de um usuário. Por isso a gravação é um upsert (UPDATE no
lugar; INSERT só na primeira escolha), sem histórico. A regra 5 (sem DELETE) vale: nenhuma rota nem
código apaga a linha (FR-014).

**Re-check pós-design**: research, data-model, contrato e quickstart mantêm todos os itens.
Complexity Tracking vazio.

## Project Structure

### Documentation (this feature)

```text
specs/006-temas/
├── spec.md
├── plan.md              # este arquivo
├── research.md          # R1–R12
├── data-model.md        # user_preference, tokens de cor
├── quickstart.md        # validação em dev
├── contracts/
│   └── http-api.md      # GET e PUT /api/me/preferences
├── checklists/
│   └── requirements.md
└── tasks.md             # /speckit-tasks
```

### Source Code (repository root)

```text
api/
├── src/
│   ├── Deckard.Api/
│   │   ├── Auth/CurrentUser.cs                    # + ObjectId (claim "oid")
│   │   ├── Contracts/PreferenceContracts.cs       # novo: PreferenceResponse, UpdatePreferenceRequest
│   │   ├── Validation/PreferenceValidators.cs     # novo: theme ∈ {light, dark}
│   │   ├── Endpoints/MeEndpoints.cs               # + GET e PUT /api/me/preferences (Reader); /api/me sem mudança
│   │   └── Deckard.Api.http                       # + exemplos
│   ├── Deckard.Infrastructure/
│   │   ├── Data/UserPreferenceStore.cs            # novo: GetThemeAsync, SetThemeAsync (upsert com lock)
│   │   └── DependencyInjection.cs                 # registra UserPreferenceStore
│   └── Deckard.Migrator/Scripts/0005_user_preference.sql   # novo
└── tests/
    └── Deckard.IntegrationTests/
        ├── Preferences/PreferenceEndpointsTests.cs  # novo
        └── Infrastructure/                          # TestAuthHandler emite oid; ResetSql limpa user_preference

web/src/
├── index.html                                     # lang="pt-BR", <title>Deckard</title>
└── src/
    ├── index.css                                  # :root = Off-white, .dark = Nord; + tokens warning, warning-soft, destructive-soft
    ├── main.tsx                                   # aplica o tema do sistema antes de ensureSignedIn e do primeiro render
    ├── lib/theme.ts                               # novo: escolha, tema do sistema ao vivo, classe "dark", useActiveTheme
    ├── lib/theme.test.ts                          # novo: sistema sem escolha, escolha ignora o sistema
    ├── lib/contrast.test.ts                       # novo: 4,5:1 nos pares de R4, sem branco puro (SC-002, SC-007)
    ├── app/Layout.tsx                             # espera a preferência antes do conteúdo; logo; ThemeToggle antes do nome
    ├── features/theme/api.ts                      # novo: usePreferences, useSetTheme
    ├── features/theme/ThemeToggle.tsx             # novo: sol e lua, Tooltip, aria-pressed
    ├── features/theme/*.test.tsx                  # novo
    ├── components/ui/sonner.tsx                   # theme do tema ativo
    ├── components/ui/badge.tsx, button.tsx        # variante destructive com destructive-soft
    ├── features/alerts/AlertCard.tsx, UnreadBadge.tsx
    ├── features/licenses/UnassignedSeats.tsx
    ├── features/offboarding/OffboardingPage.tsx   # cores fixas → tokens (R10)
    └── test/setup.ts                              # matchMedia simulado
```

**Structure Decision**: mesma estrutura da 001–005, sem projeto novo. A preferência fica em
`Infrastructure/Data`, como os demais stores; as rotas ficam em `MeEndpoints.cs` porque tratam do
próprio usuário. Na SPA, uma pasta `features/theme` nova e um módulo `lib/theme.ts` sem React para
o que precisa rodar antes do primeiro render. As imagens `deckardb.png` e `deckardw.png` já estão
versionadas em `web/src/public` (commit `7f1728c`). Nenhuma mudança em `Dockerfile`,
`compose.prod.yaml` ou `deploy/`.

## Ordem sugerida de implementação

1. `0005_user_preference.sql`, `ResetSql` com `user_preference` e `oid` na auth de teste.
2. API: `CurrentUser.ObjectId`, `UserPreferenceStore`, contratos, validador e as duas rotas, com os
   testes de integração; exemplos no `Deckard.Api.http`.
3. SPA, US1: tokens de `index.css` (R4), revisão das cores fixas (R10), `lib/theme.ts`,
   `ThemeToggle`, logo e `sonner`.
4. SPA, US2 e US3: preferência no `Layout` antes do conteúdo, tema do sistema em `main.tsx`,
   seguir o sistema sem escolha.
5. SPA, US4: troca otimista com volta e toast; leitura que falha cai no sistema.
6. Roteiro manual do [quickstart.md](quickstart.md) em dev, nos dois temas.

## Complexity Tracking

Sem violações da constitution a justificar.
