# 05 — Infraestrutura

---

## Topologia

**Desenvolvimento (máquina do dev)**

```
Vite dev server :5173  ──proxy /api──▶  dotnet watch :5080  ──▶  postgres:5432 (container)
```

Só o Postgres roda em container. A API roda no host com `dotnet watch` — hot reload de C# dentro de container é sofrimento desnecessário para um time pequeno.

**Produção (VM Ubuntu)**

```
Internet ──▶ Cloudflare (TLS) ──tunnel──▶ cloudflared ──▶ spin-itam-app :8080 ──▶ postgres :5432
                                                            (API + wwwroot)
```

Três containers. Nenhuma porta publicada para fora da VM. Sem nginx, sem certificado local.

---

## Imagem da aplicação

Dockerfile multi-estágio na raiz, construindo frontend e backend numa imagem só.

```dockerfile
# ---- frontend ----
FROM node:22-alpine AS web-build
WORKDIR /src
COPY web/package*.json ./
RUN npm ci
COPY web/ ./
RUN npm run build          # gera /src/dist

# ---- backend ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api-build
WORKDIR /src
COPY *.sln .
COPY src/ src/
RUN dotnet restore
RUN dotnet publish src/Spin.Itam.Api/Spin.Itam.Api.csproj -c Release -o /app/api
RUN dotnet publish src/Spin.Itam.Migrator/Spin.Itam.Migrator.csproj -c Release -o /app/migrator

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=api-build /app/api .
COPY --from=api-build /app/migrator ./migrator
COPY --from=web-build /src/dist ./wwwroot
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Spin.Itam.Api.dll"]
```

`.dockerignore` na raiz: `**/bin`, `**/obj`, `**/node_modules`, `.git`, `web/dist`, `**/.env`.

**Migrations** rodam como serviço separado no compose (`spin-itam-migrator`), com `restart: "no"`, e o app depende dele com `condition: service_completed_successfully`. Não coloque o DbUp no entrypoint da API — com uma réplica funciona, mas cria acoplamento que atrapalha depois.

---

## compose.yaml (base, produção)

```yaml
name: spin-itam

services:
  db:
    image: postgres:17-alpine
    restart: unless-stopped
    environment:
      POSTGRES_DB: ${POSTGRES_DB:-spin_itam}
      POSTGRES_USER: ${POSTGRES_USER:-spin_itam}
      POSTGRES_PASSWORD: ${POSTGRES_PASSWORD:?required}
      TZ: America/Sao_Paulo
    volumes:
      - pgdata:/var/lib/postgresql/data
      - ./backup:/backup
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U ${POSTGRES_USER:-spin_itam}"]
      interval: 10s
      timeout: 5s
      retries: 5

  migrator:
    build: { context: ., dockerfile: Dockerfile }
    restart: "no"
    entrypoint: ["dotnet", "/app/migrator/Spin.Itam.Migrator.dll"]
    environment:
      Spin__Database__ConnectionString: ${DB_CONNECTION_STRING:?required}
    depends_on:
      db: { condition: service_healthy }

  app:
    build: { context: ., dockerfile: Dockerfile }
    restart: unless-stopped
    environment:
      ASPNETCORE_ENVIRONMENT: Production
      TZ: America/Sao_Paulo
      Spin__Database__ConnectionString: ${DB_CONNECTION_STRING:?required}
      Spin__Entra__TenantId: ${ENTRA_TENANT_ID:?required}
      Spin__Entra__ClientId: ${ENTRA_CLIENT_ID:?required}
      Spin__Entra__ClientSecret: ${ENTRA_CLIENT_SECRET:?required}
      Spin__Entra__Audience: ${ENTRA_AUDIENCE:?required}
      Spin__Jobs__NightlyEnabled: "true"
      Spin__Notifications__Smtp__Host: ${SMTP_HOST:-}
      Spin__Notifications__Smtp__Port: ${SMTP_PORT:-587}
      Spin__Notifications__Smtp__User: ${SMTP_USER:-}
      Spin__Notifications__Smtp__Password: ${SMTP_PASSWORD:-}
      Spin__Notifications__Smtp__From: ${SMTP_FROM:-}
      Spin__Notifications__Recipients: ${NOTIFICATION_RECIPIENTS:-}
    depends_on:
      db:       { condition: service_healthy }
      migrator: { condition: service_completed_successfully }
    healthcheck:
      test: ["CMD", "wget", "-qO-", "http://localhost:8080/api/health"]
      interval: 30s
      timeout: 5s
      retries: 3

  cloudflared:
    image: cloudflare/cloudflared:latest
    restart: unless-stopped
    command: tunnel --no-autoupdate run
    environment:
      TUNNEL_TOKEN: ${CLOUDFLARE_TUNNEL_TOKEN:?required}
    depends_on:
      app: { condition: service_started }

volumes:
  pgdata:
```

`${VAR:?required}` faz o compose **falhar** quando a variável está ausente, em vez de subir com string vazia. Use isso em tudo que é obrigatório.

## compose.override.yaml (desenvolvimento)

Aplicado automaticamente por `docker compose up`. Em dev, sobe **só o banco** e ferramentas.

```yaml
services:
  db:
    ports:
      - "5433:5432"          # 5433 evita colisão com Postgres local
    environment:
      POSTGRES_PASSWORD: devpassword

  migrator:
    profiles: ["never"]
  app:
    profiles: ["never"]
  cloudflared:
    profiles: ["never"]

  adminer:
    image: adminer:latest
    restart: unless-stopped
    ports:
      - "8081:8080"
    depends_on:
      db: { condition: service_healthy }
```

Fluxo de dev:

```bash
docker compose up -d db adminer
dotnet run --project src/Spin.Itam.Migrator
dotnet watch --project src/Spin.Itam.Api          # :5080
cd web && npm run dev                              # :5173
```

Para validar o stack completo antes de publicar: `docker compose -f compose.yaml up --build`.

---

## Segredos

**Regra:** nenhum segredo em arquivo versionado. `.env` está no `.gitignore`; `.env.example` está versionado com todas as chaves e valores vazios ou fictícios.

**Desenvolvimento — user secrets** (fora da árvore do repositório, em `~/.microsoft/usersecrets`):

```bash
cd src/Spin.Itam.Api
dotnet user-secrets init
dotnet user-secrets set "Spin:Database:ConnectionString" \
  "Host=localhost;Port=5433;Database=spin_itam;Username=spin_itam;Password=devpassword"
dotnet user-secrets set "Spin:Entra:TenantId"     "<tenant-id>"
dotnet user-secrets set "Spin:Entra:ClientId"     "<client-id>"
dotnet user-secrets set "Spin:Entra:ClientSecret" "<secret>"
dotnet user-secrets set "Spin:Entra:Audience"     "api://<client-id>"
```

Faça o mesmo no `Spin.Itam.Migrator` (só a connection string) e nos testes de integração (nada — Testcontainers gera a própria).

Nos user secrets a separação é `:`; em variável de ambiente é `__`. É o mesmo caminho de configuração.

**Frontend em dev:** `web/.env.local` (ignorado pelo git) com as `VITE_*`. `web/.env.example` versionado.

**Produção:** arquivo `.env` na VM, ao lado do compose, com permissão `600` e dono do usuário do serviço. Se o projeto crescer, migre para Docker secrets ou um cofre — mas para 30 pessoas, `.env` com 600 é proporcional ao risco.

Precedência da configuração, do menos para o mais específico: `appsettings.json` → `appsettings.{Environment}.json` → user secrets (só em Development) → variáveis de ambiente. Variável de ambiente sempre vence.

---

## Registro no Entra ID

Uma app registration: **Spin ITAM**.

1. **Authentication** → plataforma *Single-page application*, redirect URIs:
   - `http://localhost:5173`
   - `https://itam.<seu-dominio>` (produção)
   Marque *Access tokens* e *ID tokens*.
2. **Expose an API** → Application ID URI `api://<client-id>`; adicione o scope `access_as_user` (admin e user consent).
3. **App roles** → crie `Admin` e `Viewer`, tipo *Users/Groups*. Atribua em *Enterprise applications → Users and groups* (ideal: dois grupos de segurança, não pessoas soltas).
4. **API permissions** → *Application permissions*: `User.Read.All`, `Organization.Read.All`. Clique **Grant admin consent** — sem isso o sync devolve 403.
   Opcional, para uso real de licença: `AuditLog.Read.All` (exige Entra ID P1).
5. **Certificates & secrets** → client secret. Anote a **data de expiração** e cadastre um lembrete: secret vencido derruba o sync silenciosamente. (Depois vale trocar por federated credential.)
6. **Token configuration** → nada obrigatório; o claim `roles` já vem por padrão.

---

## Backup

Um cron na VM, sem cerimônia:

```bash
0 2 * * * docker exec spin-itam-db-1 pg_dump -U spin_itam -Fc spin_itam \
  > /opt/spin-itam/backup/itam_$(date +\%Y\%m\%d).dump && \
  find /opt/spin-itam/backup -name '*.dump' -mtime +30 -delete
```

Copie os dumps para fora da VM (o mesmo destino dos outros backups da empresa). **Teste a restauração uma vez** antes de considerar o sistema em produção — backup não testado é decoração.

---

## Publicação

MVP, manual e suficiente:

```bash
ssh vm-itam
cd /opt/spin-itam
git pull
docker compose -f compose.yaml up -d --build
docker compose logs -f app
```

Fica registrado para depois (não é escopo agora): GitHub Actions com build da imagem, push para GHCR e `docker compose pull && up -d` via SSH. Vale como exercício quando o fluxo manual já estiver estável.

**Cloudflare Tunnel:** crie o túnel no Zero Trust dashboard, aponte o public hostname para `http://app:8080`, copie o token para `CLOUDFLARE_TUNNEL_TOKEN`. Se quiser fechar o acesso, use uma Access Policy exigindo o mesmo Entra ID — vira dupla camada de autenticação, o que para um sistema de inventário é razoável.

---

## Observabilidade

Proporcional ao tamanho:

- Serilog escrevendo JSON no console; `docker compose logs` é a ferramenta
- `/api/health` verificando banco, consumido pelo healthcheck do compose
- Tabelas `sync_run` e `job_run` são o log de negócio — a tela de admin lê delas
- Falha do job noturno gera notificação `critical` e e-mail

Sem Prometheus, sem Grafana, sem OpenTelemetry no MVP. Se um dia precisar, o Serilog já está estruturado.
