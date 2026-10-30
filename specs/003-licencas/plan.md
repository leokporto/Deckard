# Implementation Plan: Licenças

**Branch**: `spec003-licences` | **Date**: 2026-10-30 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/003-licencas/spec.md`

## Summary

Licenças de software sobre as pessoas e os ativos da 001: cadastro com métrica, origem, cobrança,
vigência, custo, titular e restrição a dev/teste; pacotes de um nível com validade herdada;
concessões append-only a exatamente uma pessoa ou um ativo; consumo e disponibilidade sempre
calculados; sobrealocação aceita e sinalizada; Microsoft 365 espelhado do Entra ID na sincronização
existente.

Abordagem: base técnica da 001 sem alteração. Uma migration aditiva (`0002_licenses.sql`) cria
`license` (licença e pacote na mesma tabela, `parent_id`), `license_grant` (alvo único por `CHECK`,
uma aberta por licença e alvo por índices únicos filtrados) e a view `v_license_usage`. As regras
ficam puras em `Deckard.Core/Licenses` e `Deckard.Core/Sync/M365SyncPlanner`; a sincronização da 001
passa a ler `subscribedSkus` e `assignedLicenses` e aplica pessoas e licenças na mesma transação.
A mudança de estado do ativo para desativado/perdido encerra as concessões dele e desativa as OEM na
mesma transação. A SPA ganha a feature `licenses` e seções nas telas de pessoa e ativo. Tudo é
construído e validado só em desenvolvimento; a publicação é da 006.

## Technical Context

**Language/Version**: C# / .NET 10 (LTS); TypeScript ~6.0 strict (sem mudança)

**Primary Dependencies**: as da 001, sem pacote novo. Relevantes: Dapper, Microsoft.Data.SqlClient,
dbup-sqlserver, FluentValidation, Microsoft.Graph + Azure.Identity, Microsoft.Extensions.Resilience;
React 19, TanStack Query/Table, react-hook-form + zod, shadcn/ui

**Storage**: SQL Server 2017 em Docker (`compose.yaml`, porta 14330) em dev e Testcontainers nos
testes. Script novo e aditivo `0002_licenses.sql` (research R1); produção fica para a 006

**Testing**: xUnit v3 (Microsoft.Testing.Platform), Shouldly, NSubstitute, Testcontainers.MsSql,
WebApplicationFactory com auth de teste; Vitest + Testing Library

**Target Platform**: desenvolvimento local: API (`:5080`) e SPA (`:5173`) no host, banco em Docker.
Mesmo tenant e app registration da 001, somente leitura

**Project Type**: aplicação web (API + SPA), feature de domínio

**Performance Goals**: nenhuma meta além de respostas imediatas com dezenas de registros
(constitution I)

**Constraints**: histórico de concessões imutável; Entra somente leitura e campos espelhados não
editáveis; consumo nunca armazenado; migration só aditiva; T-SQL compatível com SQL Server 2017 (sem
`GREATEST`/`LEAST`); interface pt-BR; datas no calendário de São Paulo

**Scale/Scope**: ~30 pessoas, ~40 ativos, dezenas de licenças, 1–3 usuários. 2 telas novas (lista em
árvore, detalhe de licença/pacote), 2 seções novas (pessoa, ativo), 1 script SQL, 11 rotas novas

Nenhum item `NEEDS CLARIFICATION`: as decisões estão em [research.md](research.md).

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

Verificado contra a constitution 3.0.0.

| Princípio | Como o plan atende | Status |
|---|---|---|
| I. Escala pequena | Sem paginação nem filtro no servidor; árvore montada no cliente (R11); view simples, sem materialização | ✅ |
| II. Simplicidade | Licença e pacote numa tabela; um nível; nenhum pacote, projeto ou infraestrutura nova; notificações (005), desligamento (004) e publicação (006) fora | ✅ |
| III. Histórico imutável | `license_grant` append-only; único `UPDATE` é fechar a concessão aberta; correção como motivo com observação; licenças desativadas, nunca excluídas | ✅ |
| IV. Entra somente leitura | Só `GET /subscribedSkus` e `GET /users`; permissões já consentidas (`Organization.Read.All`, `User.Read.All`); nome, quantidade e concessões `entra` recusados pela API (R9) | ✅ |
| V. Nada revogado sem ação humana | Concessões manuais só são encerradas por ação do Admin (remoção, correção, desativação da licença ou do ativo). A sincronização encerra só concessões `entra` cuja atribuição ou cujo plano alguém removeu no Entra (ver notas 1 e 3) | ✅ |
| VI. Sinalizar, não bloquear | Sobrealocação aceita e sinalizada; pessoa desabilitada no Entra, licença vencida e licença dev/teste em produção aceitas (ver nota 2) | ✅ |
| VII. Schema SQL é a fonte | `0002_licenses.sql` novo; `0001` intocado; DbUp | ✅ |
| VIII. Contratos HTTP explícitos | Todo endpoint novo com `Results<...>`/`TypedResults` ([contracts/http-api.md](contracts/http-api.md)) | ✅ |
| IX. Resiliência | Pipeline `sql` da 001 com retry da transação inteira; Graph com o retry nativo e o timeout existentes; ordem fixa de bloqueio ativo → licença (R6) | ✅ |
| X. Segurança por padrão | Rotas sob a fallback policy autenticada; escrita só `Admin`; leitura `Reader`; nenhum segredo novo | ✅ |
| XI. Deploy em containers | Nenhuma mudança de imagem ou compose de produção (006); SQL Server em Docker só em dev/teste | ✅ |
| XII. Testes contra banco real | Alvo único, concessão aberta única, view de consumo, encerramento junto com o ativo e sincronização testados com Testcontainers.MsSql | ✅ |
| XIII. Idiomas | Código/log em inglês; rótulos, mensagens e docs em pt-BR | ✅ |
| Restrições de plataforma | Minimal APIs, Dapper, DbUp em console, React strict sem `any`, Entra OIDC; T-SQL do 2017 | ✅ |

**Nota 1**: a 001 diz que a sincronização nunca fecha vínculo de ativo. Para Microsoft 365, a spec
(FR-029) e a constitution IV fazem do Entra a fonte da verdade: a concessão `entra` espelha a
atribuição feita por uma pessoa no Entra. O Deckard não decide revogar nada.

**Nota 2**: recusas estruturais não são "situações irregulares" do princípio VI. Alvo incompatível
com a métrica, OEM em outro ativo, pacote concedido diretamente e alteração de métrica/origem com
concessão aberta deixariam os dados sem sentido, como o terceirizado desativado da 001 (nota 1 da
001). Foram decididas pelo responsável no `/speckit-specify` e no `/speckit-clarify`.

**Nota 3**: o "encerramento de vínculos em massa" que o princípio V reserva ao desligamento é o de
fechar tudo de uma **pessoa**. Os encerramentos automáticos desta feature são consequência de uma
decisão humana sobre um único item, confirmada pelo responsável no `/speckit-analyze` (2026-10-30):
desativar uma licença encerra as concessões dela para todos (FR-025); desativar ou perder um ativo
encerra as concessões dele, a OEM deixa de existir e as demais (ex.: Bitdefender) voltam a ficar
disponíveis (FR-024, FR-026); um plano Microsoft 365 descontinuado ou expirado no tenant encerra as
concessões de quem o tinha (FR-029, nota 1). Nenhum deles revoga acesso fora do Deckard.

**Re-check pós-design**: research, data-model, contrato e quickstart mantêm todos os itens. Complexity
Tracking vazio.

## Project Structure

### Documentation (this feature)

```text
specs/003-licencas/
├── spec.md
├── plan.md              # este arquivo
├── research.md          # R1–R13
├── data-model.md        # license, license_grant, v_license_usage, sync_run (acréscimo)
├── quickstart.md        # validação em dev
├── contracts/
│   └── http-api.md      # rotas novas e acréscimos
├── checklists/
│   └── requirements.md
└── tasks.md             # /speckit-tasks
```

### Source Code (repository root)

```text
api/
├── src/
│   ├── Deckard.Api/
│   │   ├── Contracts/LicenseContracts.cs        # novo: requests/responses de licenças e concessões
│   │   ├── Contracts/SyncContracts.cs           # + contagens de licenças
│   │   ├── Endpoints/LicenseEndpoints.cs        # novo: /api/licenses, /api/license-grants
│   │   ├── Endpoints/PersonEndpoints.cs         # + GET /api/persons/{id}/licenses
│   │   ├── Endpoints/AssetEndpoints.cs          # + GET /api/assets/{id}/licenses
│   │   ├── Endpoints/SyncEndpoints.cs           # resposta com as contagens novas
│   │   ├── Errors/ConstraintMessages.cs         # + nomes de constraint de 0002
│   │   ├── Validation/LicenseValidators.cs      # novo
│   │   └── Program.cs                           # MapLicenseEndpoints
│   ├── Deckard.Core/
│   │   ├── Licenses/                            # novo: enums, LicenseRules, LicenseEditRules
│   │   └── Sync/                                # EntraUser + AssignedSkuIds; novos EntraSku, M365SyncPlanner, SkuNames
│   ├── Deckard.Infrastructure/
│   │   ├── Data/LicenseStore.cs                 # novo: cadastro, lista com a view, detalhe, consultas de pessoa/ativo
│   │   ├── Data/LicenseGrants.cs                # novo: conceder, encerrar, corrigir, CloseForAssetAsync
│   │   ├── Data/AssetMovements.cs               # retired/lost → CloseForAssetAsync (R7)
│   │   ├── Data/SyncRunStore.cs                 # + colunas de contagem
│   │   ├── Graph/IEntraDirectoryReader.cs       # + ListSubscribedSkusAsync
│   │   ├── Graph/GraphEntraDirectoryReader.cs   # subscribedSkus; assignedLicenses → AssignedSkuIds
│   │   ├── Graph/EntraSyncService.cs            # aplica o plano M365 na mesma transação
│   │   └── DependencyInjection.cs               # registra LicenseStore e LicenseGrants
│   └── Deckard.Migrator/Scripts/0002_licenses.sql   # novo, aditivo
└── tests/
    ├── Deckard.UnitTests/Licenses/              # LicenseRules, LicenseEditRules
    ├── Deckard.UnitTests/Sync/                  # M365SyncPlannerTests
    └── Deckard.IntegrationTests/
        ├── Licenses/                            # endpoints, concessões, view, pessoa/ativo/hospedeiro
        ├── Assets/                              # desativar/perder ativo encerra concessões
        ├── Sync/                                # sincronização M365, idempotência, rollback
        └── Infrastructure/                      # TestData e limpeza com as tabelas novas (ordem de FK)

web/src/src/
├── app/router.tsx, app/Layout.tsx               # rotas /licencas e /licencas/:id; item de menu
├── lib/format.ts                                # rótulos pt-BR dos enums novos
├── features/licenses/                           # novo: LicenseListPage, LicenseDetailPage, LicenseForm,
│                                                # GrantDialogs, api.ts, testes
├── features/people/                             # PersonLicensesSection; SyncButton com contagens
└── features/assets/                             # AssetLicensesSection; invalidação após mudança de estado
```

**Structure Decision**: mesma estrutura da 001, sem projeto novo. Regras puras em `Deckard.Core`
(`Licenses/`, `Sync/`); SQL e transações em `Deckard.Infrastructure/Data`; a única fronteira mockada
continua sendo `IEntraDirectoryReader`. Nenhuma mudança em `Dockerfile`, `compose.prod.yaml` ou
`deploy/` (006).

## Ordem sugerida de implementação

1. `0002_licenses.sql`, enums em Core, ida e volta dos enums em `TypeMappingTests` e limpeza dos
   testes de integração com as tabelas novas.
2. `LicenseRules`/`LicenseEditRules` com testes de unidade.
3. US1: `LicenseStore`, `LicenseGrants`, endpoints de licença e concessão, view; lista e detalhe na
   SPA com conceder, encerrar e corrigir. Integração com `AssetMovements` (R7).
4. US2: `M365SyncPlanner` (unidade), Graph reader, `EntraSyncService`, contagens em `sync_run` e no
   `SyncButton`.
5. US3: pacotes (filhas, validade herdada, detalhe do pacote).
6. US4: árvore na lista, seções da pessoa e do ativo, cobertura pelo hospedeiro.
7. US5: seats pagos sem dono e link do portal.
8. Roteiro manual do [quickstart.md](quickstart.md) em dev.

## Complexity Tracking

Sem violações da constitution a justificar.
