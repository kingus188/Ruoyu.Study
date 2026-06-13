FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5006
EXPOSE 5007

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# 复制 csproj 文件用于 restore（层缓存优化）
COPY backend/ruoyu.mistake/src/Contract/Ruoyu.Study.Mistake.Contract.csproj backend/ruoyu.mistake/src/Contract/
COPY backend/ruoyu.mistake/src/Database/Ruoyu.Study.Mistake.Database.csproj backend/ruoyu.mistake/src/Database/
COPY backend/ruoyu.mistake/src/Domain/Ruoyu.Study.Mistake.Domain.csproj backend/ruoyu.mistake/src/Domain/
COPY backend/ruoyu.mistake/src/Service/Ruoyu.Study.Mistake.Service.csproj backend/ruoyu.mistake/src/Service/
COPY backend/ruoyu.mistake/src/Host/Ruoyu.Study.Mistake.Host.csproj backend/ruoyu.mistake/src/Host/
COPY backend/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj backend/ruoyu.common/src/Ruoyu.Study.Common/
COPY backend/ruoyu.student/src/Contract/Ruoyu.Study.Student.Contract.csproj backend/ruoyu.student/src/Contract/

RUN dotnet restore "backend/ruoyu.mistake/src/Host/Ruoyu.Study.Mistake.Host.csproj"

# 复制源码
COPY backend/ruoyu.mistake/src backend/ruoyu.mistake/src
COPY backend/ruoyu.common backend/ruoyu.common
COPY backend/ruoyu.student/src/Contract backend/ruoyu.student/src/Contract

RUN dotnet publish "backend/ruoyu.mistake/src/Host/Ruoyu.Study.Mistake.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5007/ || exit 1

ENTRYPOINT ["dotnet", "Ruoyu.Study.Mistake.Host.dll"]
