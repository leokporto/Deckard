# ---- frontend ----
FROM node:22-alpine AS web-build
WORKDIR /src
COPY web/src/package*.json ./
RUN npm ci
COPY web/src/ ./
RUN npm run build          # gera /src/dist

# ---- backend ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api-build
WORKDIR /src
COPY api/Deckard.slnx .
COPY api/src/ src/
RUN dotnet restore Deckard.slnx
RUN dotnet publish src/Deckard.Api/Deckard.Api.csproj -c Release -o /app/api
RUN dotnet publish src/Deckard.Migrator/Deckard.Migrator.csproj -c Release -o /app/migrator

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=api-build /app/api .
COPY --from=api-build /app/migrator ./migrator
COPY --from=web-build /src/dist ./wwwroot
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Deckard.Api.dll"]
