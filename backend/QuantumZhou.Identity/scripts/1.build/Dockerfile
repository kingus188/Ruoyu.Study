# ========== Stage 1: Build Frontend ==========
FROM node:20-alpine AS frontend-build
WORKDIR /app
COPY admin_web/package*.json ./
RUN npm ci
COPY admin_web/ ./
RUN npm run build

# ========== Stage 2: Build & Publish Backend ==========
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend-build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY . .
RUN dotnet restore "QuantumZhou.Identity.sln"
COPY --from=frontend-build /app/dist ./src/Host/wwwroot
RUN dotnet publish "src/Host/QuantumZhou.Identity.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# ========== Stage 3: Runtime ==========
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=backend-build /app/publish .
RUN mkdir -p /app/master-key /app/admin-credentials && \
    chown -R app:app /app/master-key /app/admin-credentials && \
    chmod -R 755 /app/master-key /app/admin-credentials

EXPOSE 5001
EXPOSE 5002
EXPOSE 5010

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5010/health || exit 1

ENTRYPOINT ["dotnet", "QuantumZhou.Identity.Host.dll"]
