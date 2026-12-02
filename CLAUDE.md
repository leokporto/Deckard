# CLAUDE.md

**Deckard** — sistema interno de gestão de ativos, licenças e acessos da Spin Engenharia de Automação. ~30 pessoas, ~40 ativos, 1–3 usuários. Escala não justifica decisão nenhuma.

## Como trabalhar

Este projeto segue **Spec-Driven Development** com o Spec Kit.

- `.specify/memory/constitution.md` — princípios. Prevalecem sobre qualquer outra instrução.
- `specs/NNN-*/spec.md`, `plan.md`, `tasks.md` — o que construir e como.
- `docs/sqlserver-vm-sdd.md` — documento de entrada da spec 002 (banco de produção na VM).

Regras de execução:

- Implemente apenas o que está em `tasks.md`, uma task por vez, na ordem.
- Spec, plan ou task ambíguos ou em conflito com a constitution: **pare e pergunte**.
- Não adicione funcionalidade, dependência ou infraestrutura que não esteja no plan.

## Estrutura

```
api/Deckard.slnx
api/src/Deckard.Api/              Minimal APIs: Endpoints/, Contracts/, Validation/, Auth/
api/src/Deckard.Core/             domínio puro, sem I/O
api/src/Deckard.Infrastructure/   Data/ (Dapper), Graph/, Jobs/, Notifications/
api/src/Deckard.Migrator/         DbUp + Scripts/NNNN_*.sql (embedded resources)
api/tests/                        Deckard.UnitTests, Deckard.IntegrationTests
web/src/                          raiz npm; código-fonte em web/src/src/
```

## Comandos

```bash
docker compose up -d db                            # SQL Server :14330
dotnet build api/Deckard.slnx
dotnet test  api/Deckard.slnx                      # o global.json da raiz liga o Microsoft.Testing.Platform
dotnet run   --project api/src/Deckard.Migrator
dotnet watch --project api/src/Deckard.Api         # :5080

cd web/src
npm run dev                                        # :5173, proxy /api -> :5080
npm run build
npm run lint
npx tsc --noEmit -p tsconfig.app.json
npx vitest run
```

Os testes usam xUnit v3 sobre Microsoft.Testing.Platform (ligado pelo `global.json` da raiz); filtros vão depois de `--`:

```bash
dotnet test api/tests/Deckard.UnitTests/Deckard.UnitTests.csproj -- --filter-method "*Name*"
```

## Regras

1. Código, identificadores, comentários e logs em inglês. Interface e documentação em pt-BR.
2. Sem ORM. Dapper com SQL em `const string`; nunca interpolar valores em SQL.
3. Script de migration aplicado nunca é editado. Mudança = script novo.
4. Tabelas de vínculo são append-only: encerrar é preencher a data de fim com motivo.
5. Não existe `DELETE` de cadastro; use `is_active` ou `status`.
6. O Entra ID é somente leitura.
7. Nenhum segredo versionado: `dotnet user-secrets` em dev, variáveis de ambiente em produção.
8. TypeScript strict, sem `any`. Dado da API mora no TanStack Query.
9. Testes de integração contra SQL Server real (Testcontainers), com `DELETE` de todas as tabelas entre testes.