# Quickstart: 001-pessoas-ativos

Guia para rodar e validar a feature de ponta a ponta. Contratos em
[contracts/http-api.md](contracts/http-api.md); regras em [data-model.md](data-model.md).

## Pré-requisitos

- .NET SDK 10, Node 22, Docker Desktop.
- Registro de aplicativo no Entra ID (um para API + SPA):
  - app roles `Admin` e `Viewer`; escopo `access_as_user`;
  - plataforma SPA com redirect `http://localhost:5173`;
  - segredo de cliente e permissões de aplicação `User.Read.All` e `Organization.Read.All` com
    consentimento de administrador;
  - três contas de teste: uma com `Admin`, uma com `Viewer`, uma sem papel.

## Configuração (dev)

```bash
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Database:ConnectionString" "Host=localhost;Port=5433;Database=deckard;Username=deckard;Password=devpassword"
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Entra:TenantId" "<tenant-id>"
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Entra:ClientId" "<client-id>"
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Entra:ClientSecret" "<segredo>"
dotnet user-secrets --project api/src/Deckard.Api set "Deckard:Entra:Audience" "api://<client-id>"
dotnet user-secrets --project api/src/Deckard.Migrator set "Deckard:Database:ConnectionString" "<mesma string>"
```

`web/src/.env.local`: `VITE_ENTRA_TENANT_ID`, `VITE_ENTRA_CLIENT_ID`, `VITE_API_SCOPE=api://<client-id>/access_as_user`.

Verificação de segredo obrigatório: remover `Deckard:Entra:ClientSecret` e rodar a API → ela não sobe e
o log aponta a opção ausente (princípio X).

## Subir

```bash
docker compose up -d db adminer
dotnet run --project api/src/Deckard.Migrator      # aplica 0001; segunda execução não faz nada
dotnet watch --project api/src/Deckard.Api         # :5080
cd web/src && npm ci && npm run dev                # :5173
```

## Testes automatizados

```bash
dotnet test api/Deckard.slnx                       # unidade + integração (Testcontainers, exige Docker)
cd web/src && npx tsc --noEmit && npm run lint && npx vitest run
```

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
| 17 | Parar o banco (`docker compose stop db`) e abrir `/ativos` | Erro 503 com mensagem pt-BR após as tentativas; log com o erro |

## Produção (validação antes do go-live)

```bash
docker compose -f compose.yaml config        # falha se faltar variável obrigatória
docker compose -f compose.yaml up -d         # migrator roda e termina; app sobe depois
```

- Nenhuma porta publicada (`docker compose -f compose.yaml ps`); acesso só pelo Cloudflare Tunnel.
- Backup e restauração conforme `deploy/README.md`: restaurar o dump mais recente num banco descartável
  e conferir contagens de `person`, `asset` e `asset_assignment`.
