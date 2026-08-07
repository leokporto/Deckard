# Setup inicial — antes de abrir o Claude Code

Objetivo desta etapa: criar o esqueleto de arquivos e pastas, instalar dependências e commitar. **Nenhum código de negócio.** O Claude Code assume a partir da Fatia 0 do `BACKLOG.md`.

Pré-requisitos: .NET SDK 10, Node 22+, Docker, Git, `gh` (opcional).

---

## 1. Repositório

```bash
mkdir spin-itam && cd spin-itam
git init -b main

mkdir -p docs/spec src tests web scripts

# copie os arquivos da spec para docs/spec/ e a raiz:
#   docs/spec/00-decisions.md
#   docs/spec/01-domain.md
#   docs/spec/02-schema.sql
#   docs/spec/03-api.md
#   docs/spec/04-frontend.md
#   docs/spec/05-infra.md
#   BACKLOG.md
#   SETUP.md
```

---

## 2. Solution e projetos .NET

```bash
dotnet new gitignore
dotnet new sln -n Spin.Itam

dotnet new webapi   -n Spin.Itam.Api            -o src/Spin.Itam.Api
dotnet new classlib -n Spin.Itam.Core           -o src/Spin.Itam.Core
dotnet new classlib -n Spin.Itam.Infrastructure -o src/Spin.Itam.Infrastructure
dotnet new console  -n Spin.Itam.Migrator       -o src/Spin.Itam.Migrator

# templates do xUnit v3
dotnet new install xunit.v3.templates
dotnet new xunit3 -n Spin.Itam.UnitTests        -o tests/Spin.Itam.UnitTests
dotnet new xunit3 -n Spin.Itam.IntegrationTests -o tests/Spin.Itam.IntegrationTests

dotnet sln add \
  src/Spin.Itam.Api src/Spin.Itam.Core src/Spin.Itam.Infrastructure src/Spin.Itam.Migrator \
  tests/Spin.Itam.UnitTests tests/Spin.Itam.IntegrationTests
```

> `dotnet new webapi` já gera Minimal API no .NET 10 — não passe `--use-controllers`.
> Se `xunit3` não for encontrado após o install, use `dotnet new list xunit` para ver o nome exato do template na sua versão de SDK.

### Referências entre projetos

```bash
dotnet add src/Spin.Itam.Infrastructure reference src/Spin.Itam.Core
dotnet add src/Spin.Itam.Api            reference src/Spin.Itam.Core src/Spin.Itam.Infrastructure
dotnet add tests/Spin.Itam.UnitTests        reference src/Spin.Itam.Core src/Spin.Itam.Infrastructure
dotnet add tests/Spin.Itam.IntegrationTests reference src/Spin.Itam.Api src/Spin.Itam.Migrator
```

### Pacotes

```bash
# API
dotnet add src/Spin.Itam.Api package Microsoft.Identity.Web
dotnet add src/Spin.Itam.Api package Serilog.AspNetCore
dotnet add src/Spin.Itam.Api package Serilog.Formatting.Compact
dotnet add src/Spin.Itam.Api package FluentValidation.DependencyInjectionExtensions
dotnet add src/Spin.Itam.Api package Scalar.AspNetCore
dotnet add src/Spin.Itam.Api package CsvHelper

# Infrastructure
dotnet add src/Spin.Itam.Infrastructure package Dapper
dotnet add src/Spin.Itam.Infrastructure package Npgsql
dotnet add src/Spin.Itam.Infrastructure package Microsoft.Graph
dotnet add src/Spin.Itam.Infrastructure package Azure.Identity
dotnet add src/Spin.Itam.Infrastructure package MailKit
dotnet add src/Spin.Itam.Infrastructure package Microsoft.Extensions.Options.ConfigurationExtensions
dotnet add src/Spin.Itam.Infrastructure package Microsoft.Extensions.Hosting.Abstractions
dotnet add src/Spin.Itam.Infrastructure package Microsoft.Extensions.Caching.Memory

# Migrator
dotnet add src/Spin.Itam.Migrator package dbup-postgresql
dotnet add src/Spin.Itam.Migrator package Microsoft.Extensions.Configuration
dotnet add src/Spin.Itam.Migrator package Microsoft.Extensions.Configuration.EnvironmentVariables
dotnet add src/Spin.Itam.Migrator package Microsoft.Extensions.Configuration.Json
dotnet add src/Spin.Itam.Migrator package Microsoft.Extensions.Configuration.UserSecrets

# Testes
for p in tests/Spin.Itam.UnitTests tests/Spin.Itam.IntegrationTests; do
  dotnet add $p package Bogus
  dotnet add $p package NSubstitute
  dotnet add $p package Shouldly
done
dotnet add tests/Spin.Itam.IntegrationTests package Testcontainers.PostgreSql
dotnet add tests/Spin.Itam.IntegrationTests package Microsoft.AspNetCore.Mvc.Testing
dotnet add tests/Spin.Itam.IntegrationTests package Dapper
dotnet add tests/Spin.Itam.IntegrationTests package Npgsql
```

> **Assertions:** use Shouldly. FluentAssertions mudou o licenciamento a partir da v8 e passou a exigir licença paga em uso comercial. Se preferir, os asserts nativos do xUnit também servem — mas não misture as três abordagens.

### Pastas e scripts do Migrator

```bash
mkdir -p src/Spin.Itam.Migrator/Scripts
touch src/Spin.Itam.Migrator/Scripts/0001_initial_schema.sql
```

Adicione ao `Spin.Itam.Migrator.csproj`, dentro de `<Project>`:

```xml
<ItemGroup>
  <EmbeddedResource Include="Scripts\**\*.sql" />
  <None Remove="Scripts\**\*.sql" />
</ItemGroup>
```

Os scripts precisam ser **embedded resources** — é assim que o DbUp os localiza no assembly.

### Directory.Build.props (raiz)

```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
    <InvariantGlobalization>false</InvariantGlobalization>
  </PropertyGroup>
</Project>
```

`InvariantGlobalization` precisa ficar `false` — a formatação pt-BR e o fuso `America/Sao_Paulo` dependem dos dados de globalização.

### User secrets

```bash
cd src/Spin.Itam.Api && dotnet user-secrets init && cd ../..
cd src/Spin.Itam.Migrator && dotnet user-secrets init && cd ../..

dotnet user-secrets --project src/Spin.Itam.Api set \
  "Spin:Database:ConnectionString" \
  "Host=localhost;Port=5433;Database=spin_itam;Username=spin_itam;Password=devpassword"

dotnet user-secrets --project src/Spin.Itam.Migrator set \
  "Spin:Database:ConnectionString" \
  "Host=localhost;Port=5433;Database=spin_itam;Username=spin_itam;Password=devpassword"

# preencher depois de criar a app registration no Entra
dotnet user-secrets --project src/Spin.Itam.Api set "Spin:Entra:TenantId"     "<tenant-id>"
dotnet user-secrets --project src/Spin.Itam.Api set "Spin:Entra:ClientId"     "<client-id>"
dotnet user-secrets --project src/Spin.Itam.Api set "Spin:Entra:ClientSecret" "<secret>"
dotnet user-secrets --project src/Spin.Itam.Api set "Spin:Entra:Audience"     "api://<client-id>"
```

Fixe a porta da API em `src/Spin.Itam.Api/Properties/launchSettings.json`: `http://localhost:5080`. O proxy do Vite depende disso.

---

## 3. Frontend

```bash
npm create vite@latest web -- --template react-ts
cd web
npm install

npm install react-router-dom @tanstack/react-query @tanstack/react-table \
            react-hook-form @hookform/resolvers zod \
            @azure/msal-browser @azure/msal-react \
            @microsoft/signalr date-fns lucide-react \
            clsx tailwind-merge class-variance-authority

npm install -D tailwindcss @tailwindcss/vite \
               vitest @vitest/ui jsdom \
               @testing-library/react @testing-library/user-event @testing-library/jest-dom \
               msw prettier eslint-config-prettier
```

`vite.config.ts`:

```ts
import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';
import path from 'node:path';

export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: { alias: { '@': path.resolve(__dirname, './src') } },
  server: {
    port: 5173,
    proxy: {
      '/api':  { target: 'http://localhost:5080', changeOrigin: true },
      '/hubs': { target: 'http://localhost:5080', ws: true, changeOrigin: true },
    },
  },
  test: { environment: 'jsdom', setupFiles: './src/test/setup.ts', globals: true },
});
```

`src/index.css` (Tailwind v4 — sem `tailwind.config.js`, sem diretivas `@tailwind`):

```css
@import "tailwindcss";
```

Alias `@` também no `tsconfig.json`:

```json
{
  "compilerOptions": {
    "baseUrl": ".",
    "paths": { "@/*": ["./src/*"] }
  }
}
```

shadcn/ui:

```bash
npx shadcn@latest init
npx shadcn@latest add button input label select table dialog dropdown-menu \
                      badge card tabs form textarea checkbox tooltip \
                      alert sonner popover calendar separator skeleton
cd ..
```

`web/.env.example`:

```
VITE_ENTRA_CLIENT_ID=
VITE_ENTRA_TENANT_ID=
VITE_API_SCOPE=api://<client-id>/access_as_user
VITE_API_BASE_URL=/api
```

Crie `web/.env.local` com os valores reais (fica fora do git).

---

## 4. Docker e configuração

Crie na raiz: `compose.yaml`, `compose.override.yaml`, `Dockerfile`, `.dockerignore`, `.env.example` — conteúdo em `docs/spec/05-infra.md`.

`.env` local para o compose de dev:

```bash
cp .env.example .env
echo "POSTGRES_PASSWORD=devpassword" >> .env
```

Acrescente ao `.gitignore`:

```
.env
web/.env.local
web/dist
```

Suba o banco e confirme:

```bash
docker compose up -d db adminer
docker compose ps               # db healthy
# Adminer em http://localhost:8081  (server: db, user: spin_itam)
```

---

## 5. Commit inicial

```bash
git add -A
git commit -m "chore: scaffold da solution, frontend e infraestrutura de dev"

gh repo create spin-itam --private --source=. --remote=origin --push
# ou: git remote add origin git@github.com:<org>/spin-itam.git && git push -u origin main
```

---

## 6. Verificação antes de chamar o Claude Code

```bash
dotnet build                                  # sem erro
dotnet test                                   # roda (mesmo sem testes reais)
cd web && npm run build && npx tsc --noEmit   # sem erro
docker compose ps                             # db healthy
```

Os quatro verdes? Pode abrir o Claude Code.

---

## 7. Primeiro prompt no Claude Code

```
Leia docs/spec/00-decisions.md, 01-domain.md, 02-schema.sql, 03-api.md,
04-frontend.md, 05-infra.md e BACKLOG.md.

Depois:
1. Crie o CLAUDE.md na raiz, consolidando stack, convenções, comandos de build/test/run,
   estrutura de pastas e as regras que você não deve violar (schema como fonte da verdade,
   scripts de migration imutáveis, append-only nas tabelas temporais, sem ORM,
   sem segredo versionado, uma fatia por vez).
2. Liste as dúvidas e ambiguidades que encontrou na spec. Não comece a implementar
   antes de eu responder.
```

Depois de resolver as dúvidas:

```
Implemente a Fatia 0 do BACKLOG.md. Não avance para a Fatia 1.
Ao final, execute os comandos de aceite e me mostre a saída.
```

---

## Notas de execução

- **Uma fatia por sessão.** Contexto longo degrada a qualidade; feche e reabra entre fatias.
- **Revise o SQL manualmente.** É a parte que mais custa a corrigir depois e a que o modelo tem mais liberdade para improvisar.
- **Rode `dotnet test` a cada fatia.** Se ficar vermelho, resolva antes de seguir — dívida de teste acumula rápido.
- **Não deixe o Claude Code editar script de migration já aplicado**, mesmo que pareça mais limpo. É a regra que mais protege o projeto.
- A app registration no Entra (passo 3 de `05-infra.md`) precisa estar pronta antes da **Fatia 1**. Faça isso enquanto a Fatia 0 é implementada.
