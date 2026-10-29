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
COPY api/Directory.Build.props ./
COPY api/src/ src/
RUN dotnet restore src/Deckard.Api/Deckard.Api.csproj \
 && dotnet restore src/Deckard.Migrator/Deckard.Migrator.csproj
RUN dotnet publish src/Deckard.Api/Deckard.Api.csproj -c Release --no-restore -o /app/api
RUN dotnet publish src/Deckard.Migrator/Deckard.Migrator.csproj -c Release --no-restore -o /app/migrator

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
