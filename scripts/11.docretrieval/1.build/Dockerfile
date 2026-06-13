# ========== Stage 1: Build Frontend ==========
FROM node:20-alpine AS frontend-build
ARG NPM_REGISTRY=https://mirrors.huaweicloud.com/repository/npm/
ENV npm_config_registry=${NPM_REGISTRY}
ENV npm_config_replace_registry_host=always
WORKDIR /frontend
COPY backend/ruoyu.docretrieval/admin_frontend/package*json ./
RUN npm ci --registry=${NPM_REGISTRY}
COPY backend/ruoyu.docretrieval/admin_frontend/ ./
RUN npm run build

# ========== Stage 2: Build & Publish Backend ==========
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend-build
WORKDIR /src

# Mirror repo structure so relative ProjectReferences resolve correctly:
#   backend/ruoyu.docretrieval/src/Domain/ references ../../../ruoyu.common/
#   which resolves to backend/ruoyu.common/ — same as in the repo.

# Copy csproj files for restore (layer caching)
COPY backend/ruoyu.docretrieval/src/Contract/Ruoyu.Study.DocRetrieval.Contract.csproj ./backend/ruoyu.docretrieval/src/Contract/
COPY backend/ruoyu.docretrieval/src/Database/Ruoyu.Study.DocRetrieval.Database.csproj ./backend/ruoyu.docretrieval/src/Database/
COPY backend/ruoyu.docretrieval/src/Domain/Ruoyu.Study.DocRetrieval.Domain.csproj ./backend/ruoyu.docretrieval/src/Domain/
COPY backend/ruoyu.docretrieval/src/Service/Ruoyu.Study.DocRetrieval.Service.csproj ./backend/ruoyu.docretrieval/src/Service/
COPY backend/ruoyu.docretrieval/src/Host/Ruoyu.Study.DocRetrieval.Host.csproj ./backend/ruoyu.docretrieval/src/Host/
COPY backend/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj ./backend/ruoyu.common/src/Ruoyu.Study.Common/
RUN dotnet restore "backend/ruoyu.docretrieval/src/Host/Ruoyu.Study.DocRetrieval.Host.csproj"

# Copy source and publish
COPY backend/ruoyu.docretrieval/src/ ./backend/ruoyu.docretrieval/src/
COPY backend/ruoyu.common/src/Ruoyu.Study.Common/ ./backend/ruoyu.common/src/Ruoyu.Study.Common/
COPY --from=frontend-build /frontend/dist ./backend/ruoyu.docretrieval/src/Host/wwwroot
RUN dotnet publish "backend/ruoyu.docretrieval/src/Host/Ruoyu.Study.DocRetrieval.Host.csproj" -c Release -o /app/publish /p:UseAppHost=false --no-restore

# ========== Stage 3: Runtime ==========
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=backend-build /app/publish .

EXPOSE 5011 5012
ENV Endpoints__Grpc=5011
ENV Endpoints__Http=5012

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5012/health || exit 1

ENTRYPOINT ["dotnet", "Ruoyu.Study.DocRetrieval.Host.dll"]
