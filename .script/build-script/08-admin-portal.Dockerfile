# ========== Stage 1: Build Frontend ==========
FROM node:20-alpine AS frontend-build
ARG NPM_REGISTRY=https://mirrors.huaweicloud.com/repository/npm/
ENV npm_config_registry=${NPM_REGISTRY}
ENV npm_config_replace_registry_host=always
WORKDIR /frontend
COPY admin_portal/frontend/package*json ./
RUN npm ci --registry=${NPM_REGISTRY}
COPY admin_portal/frontend/ ./
RUN npm run build

# ========== Stage 2: Build & Publish Backend ==========
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend-build
WORKDIR /src

COPY admin_portal/backend/Admin.WebApi.csproj ./admin_portal/backend/
COPY services/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj ./services/ruoyu.common/src/Ruoyu.Study.Common/
RUN dotnet restore "admin_portal/backend/Admin.WebApi.csproj"

COPY admin_portal/backend/ ./admin_portal/backend/
COPY services/ruoyu.student/src/Contract/ ./services/ruoyu.student/src/Contract/
COPY services/ruoyu.mistake/src/Contract/ ./services/ruoyu.mistake/src/Contract/
COPY services/ruoyu.common/src/Ruoyu.Study.Common/ ./services/ruoyu.common/src/Ruoyu.Study.Common/
COPY --from=frontend-build /frontend/dist ./admin_portal/backend/wwwroot
RUN dotnet publish "admin_portal/backend/Admin.WebApi.csproj" -c Release -o /app/publish /p:UseAppHost=false --no-restore

# ========== Stage 3: Runtime ==========
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=backend-build /app/publish .

EXPOSE 5020
ENV ASPNETCORE_URLS=http://+:5020

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5020/ || exit 1

ENTRYPOINT ["dotnet", "Admin.WebApi.dll"]
