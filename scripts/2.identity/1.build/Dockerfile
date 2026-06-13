# ========== Stage 1: Build Frontend ==========
FROM node:20-alpine AS frontend-build
ARG NPM_REGISTRY=https://mirrors.huaweicloud.com/repository/npm/
ENV npm_config_registry=${NPM_REGISTRY}
ENV npm_config_replace_registry_host=always
WORKDIR /app
COPY backend/QuantumZhou.Identity/admin_frontend/package*.json ./
RUN npm ci --registry=${NPM_REGISTRY}
COPY backend/QuantumZhou.Identity/admin_frontend/ ./
RUN npm run build

# ========== Stage 2: Build & Publish Backend ==========
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend-build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# Copy csproj files first for layer cache optimization
COPY backend/QuantumZhou.Identity/backend/Contract/QuantumZhou.Identity.Contract.csproj backend/QuantumZhou.Identity/backend/Contract/
COPY backend/QuantumZhou.Identity/backend/Database/QuantumZhou.Identity.Database.csproj backend/QuantumZhou.Identity/backend/Database/
COPY backend/QuantumZhou.Identity/backend/Domain/QuantumZhou.Identity.Domain.csproj backend/QuantumZhou.Identity/backend/Domain/
COPY backend/QuantumZhou.Identity/backend/Service/QuantumZhou.Identity.Service.csproj backend/QuantumZhou.Identity/backend/Service/
COPY backend/QuantumZhou.Identity/backend/Host/QuantumZhou.Identity.Host.csproj backend/QuantumZhou.Identity/backend/Host/
RUN dotnet restore "backend/QuantumZhou.Identity/backend/Host/QuantumZhou.Identity.Host.csproj"

# Copy source code and publish
COPY backend/QuantumZhou.Identity/ backend/QuantumZhou.Identity/
COPY --from=frontend-build /app/dist backend/QuantumZhou.Identity/backend/Host/wwwroot
RUN dotnet publish "backend/QuantumZhou.Identity/backend/Host/QuantumZhou.Identity.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish --no-restore /p:UseAppHost=false

# ========== Stage 3: Runtime ==========
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=backend-build /app/publish .
RUN mkdir -p /app/master-key && \
    chown -R app:app /app/master-key && \
    chmod -R 755 /app/master-key

EXPOSE 5001
EXPOSE 5002

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5002/health || exit 1

ENTRYPOINT ["dotnet", "QuantumZhou.Identity.Host.dll"]
