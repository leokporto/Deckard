# Quickstart: 001-pessoas-ativos

Guia para rodar e validar a feature de ponta a ponta. Contratos em
[contracts/http-api.md](contracts/http-api.md); regras em [data-model.md](data-model.md).

## Pré-requisitos

- .NET SDK 10, Node 22, Docker Desktop (contêineres Linux; o SQL Server pede ~2 GB de memória).
- Para consultar o banco: extensão MSSQL do VS Code ou SSMS.
- Registro de aplicativo no Entra ID, configurado como na seção abaixo.
- Três contas de teste: uma com `Admin`, uma com `Viewer` e uma sem papel.

## Registro do aplicativo no Entra ID

Um único registro (ex.: `DeckardApp`) serve à SPA e à API. No portal do Entra ID → **App registrations**:

1. **Overview**: anote o *Application (client) ID* e o *Directory (tenant) ID*. Eles vão para
   `VITE_ENTRA_CLIENT_ID`/`Deckard:Entra:ClientId` e `VITE_ENTRA_TENANT_ID`/`Deckard:Entra:TenantId`.
2. **Authentication** → **Add a platform** → **Single-page application**, com redirect
   `http://localhost:5173` (e a URL de produção). Tem que ser *Single-page application*, não *Web*.
3. **Expose an API**:
   - **Application ID URI** → **Add**, aceitando o padrão `api://<client-id>`. Ele vai para
     `Deckard:Entra:Audience`. Sem esse passo, o login falha com `AADSTS500011`;
   - **Add a scope** com o nome `access_as_user`, *Who can consent*: Admins and users, *State*: Enabled. O
     valor completo `api://<client-id>/access_as_user` vai para `VITE_API_SCOPE`.
4. **App roles** → crie `Admin` e `Viewer` (*Allowed member types*: Users/Groups; *Value* exatamente
   `Admin` e `Viewer`).
5. **API permissions**:
   - **Add a permission** → **My APIs** → o próprio app → *Delegated* → `access_as_user`;
   - **Add a permission** → **Microsoft Graph** → *Application* → `User.Read.All` e
     `Organization.Read.All`;
   - por último, **Grant admin consent**.
6. **Certificates & secrets** → **New client secret**. O valor vai para `Deckard:Entra:ClientSecret`.
7. **Enterprise applications** → o mesmo app → **Users and groups** → atribua `Admin` e `Viewer` às
   contas de teste. A conta sem papel não recebe atribuição.

O token de acesso pode ser v1 (padrão de um registro novo) ou v2: a API lê o usuário de
`preferred_username`, `upn`, `unique_name` ou `oid`, nessa ordem.

## Configuração (dev)

```bash
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Database:ConnectionString" "Server=localhost,14330;Database=deckard;User ID=sa;Password=<senha do compose.yaml>;Encrypt=True;TrustServerCertificate=True"
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Entra:TenantId" "<tenant-id>"
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Entra:ClientId" "<client-id>"
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Entra:ClientSecret" "<segredo>"
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Entra:Audience" "api://<client-id>"
dotnet user-secrets --project api/src/Deckard.Migrator set "Deckard:Database:ConnectionString" "<mesma string>"
```

`web/src/.env.local` (modelo em `web/src/.env.example`): `VITE_ENTRA_TENANT_ID`, `VITE_ENTRA_CLIENT_ID`,
`VITE_API_SCOPE=api://<client-id>/access_as_user`. Depois de alterar, reinicie o `npm run dev`.

Verificação de segredo obrigatório: remover `Deckard:Entra:ClientSecret` e rodar a API → ela não sobe e
o log aponta a opção ausente (princípio X).

## Subir

```bash
docker compose up -d db                            # SQL Server em :14330; aguarde o healthcheck
dotnet run --project api/src/Deckard.Migrator      # cria o banco (dev), aplica 0001; segunda execução não faz nada
dotnet watch --project api/src/Deckard.Api         # :5080
cd web/src && npm ci && npm run dev                # :5173
```

## Testes automatizados

```bash
dotnet test api/Deckard.slnx                       # da raiz; unidade + integração (Testcontainers.MsSql, exige Docker)
cd web/src && npx tsc --noEmit -p tsconfig.app.json && npm run lint && npx vitest run
```

Com a API rodando em `dotnet watch`, o executável fica travado e o `dotnet test` falha ao copiar
`Deckard.Api.exe`. Pare a API ou compile os testes em outra pasta:
`dotnet test api/Deckard.slnx --artifacts-path <pasta-temporária>`.

## Problemas comuns

| Sintoma | Causa | Solução |
|---|---|---|
| `dotnet test` falha com "Testing with VSTest target is no longer supported" | Comando rodado fora do alcance do `global.json` da raiz | Rode a partir do repositório (o `global.json` da raiz liga o Microsoft.Testing.Platform) |
| Tela "Não foi possível iniciar o login" citando `Configuração ausente` | Variável `VITE_*` vazia | Preencha `web/src/.env.local` e reinicie o `npm run dev` |
| `AADSTS500011: The resource principal named api://… was not found` | *Application ID URI* não definido em **Expose an API** | Passo 3 do registro do aplicativo |
| `AADSTS50011` (redirect URI) | `http://localhost:5173` ausente ou cadastrado como *Web* | Passo 2: plataforma *Single-page application* |
| Tela "sem acesso" com conta que deveria ser Admin | Papel não atribuído, ou token antigo sem o papel | Passo 7; saia e entre de novo |
| "Não foi possível carregar o Deckard" e `/api/me` com 500 | Audiência ou segredos da API divergentes do registro | Confira `Deckard:Entra:*` nos user-secrets e o log da API |

Ao trocar a configuração do Entra, abra o Deckard numa aba nova ou anônima: o MSAL guarda a tentativa
anterior no `sessionStorage`.

## Validação manual (mapeada às histórias)

| # | Passo | Resultado esperado |
|---|---|---|
| 1 | Entrar com a conta sem papel | Tela "sem acesso" com nome e usuário da conta; nenhuma chamada de dados retorna 200 |
| 2 | Entrar como Viewer e abrir `/ativos` | Dados visíveis; botões de ação desabilitados com tooltip |
| 3 | Como Admin, `/pessoas` → "Sincronizar com o Entra ID" | Resumo com contagens; colaboradores com licença aparecem com origem Entra |
| 4 | Sincronizar de novo | Resumo com 0 criadas, 0 atualizadas, 0 desabilitadas (SC-006) |
| 5 | Abrir pessoa do Entra e tentar editar nome | Campo somente leitura; só "Observações" editável |
| 6 | Cadastrar terceirizado | Aparece como origem manual, ativo |
| 7 | Cadastrar notebook `NB-001` | Estado "em reserva", sem detentor; etiqueta repetida é recusada |
| 8 | Entregar `NB-001` à pessoa A | "Em uso", detentor A |
| 9 | Tentar entregar `NB-001` à pessoa B | Recusado, sugerindo transferência |
| 10 | Transferir para B; enviar para reparo; voltar para "em uso" | Detentor continua B durante o reparo |
| 11 | Registrar período anterior de C de 2023-01-01 a 2023-12-31 | Aparece como "registro retroativo"; período sobreposto a A ou B é recusado |
| 12 | Abrir a pessoa B | `NB-001` em uso, com A e C como detentores anteriores e períodos (SC-001) |
| 13 | Entregar `NB-002` a A por engano e corrigir | Lançamento marcado como correção; `NB-002` volta a "em reserva"; A não lista `NB-002` como "já teve" |
| 14 | Marcar `NB-001` como perdido | Vínculo com B encerrado com motivo perda; nova entrega é recusada |
| 15 | Abrir a linha do tempo de `NB-001` | Vínculos e mudanças de estado intercalados, com autor e momento |
| 16 | Desabilitar a conta de A no Entra e sincronizar | A desabilitada; vínculos e histórico intactos |
| 17 | Parar o banco (`docker compose stop db`) e abrir `/ativos` | Erro 503 com a mensagem "O banco de dados está indisponível no momento. Tente novamente." (FR-003 da [002-sqlserver-vm](../002-sqlserver-vm/spec.md); conexão recusada não é transitória, então vem sem esperar as tentativas); log com o número do erro |

## Produção (validação antes do go-live)

Substituída pela [002-sqlserver-vm](../002-sqlserver-vm/spec.md): o banco de produção é o SQL Server
2017 da VM da empresa. Os passos estão em "Contra a VM" de
[`specs/002-sqlserver-vm/quickstart.md`](../002-sqlserver-vm/quickstart.md), e a preparação do banco em
`deploy/README.md`.
