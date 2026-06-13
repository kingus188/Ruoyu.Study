FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5008
EXPOSE 5009

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# Copy csproj files for restore (layer cache optimization)
COPY backend/ruoyu.homework/src/Contract/Ruoyu.Study.Homework.Contract.csproj backend/ruoyu.homework/src/Contract/
COPY backend/ruoyu.homework/src/Database/Ruoyu.Study.Homework.Database.csproj backend/ruoyu.homework/src/Database/
COPY backend/ruoyu.homework/src/Domain/Ruoyu.Study.Homework.Domain.csproj backend/ruoyu.homework/src/Domain/
COPY backend/ruoyu.homework/src/Service/Ruoyu.Study.Homework.Service.csproj backend/ruoyu.homework/src/Service/
COPY backend/ruoyu.homework/src/Host/Ruoyu.Study.Homework.Host.csproj backend/ruoyu.homework/src/Host/
COPY backend/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj backend/ruoyu.common/src/Ruoyu.Study.Common/

RUN dotnet restore "backend/ruoyu.homework/src/Host/Ruoyu.Study.Homework.Host.csproj"

# Copy source code
COPY backend/ruoyu.homework/src backend/ruoyu.homework/src
COPY backend/ruoyu.common backend/ruoyu.common

RUN dotnet publish "backend/ruoyu.homework/src/Host/Ruoyu.Study.Homework.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5009/ || exit 1

ENTRYPOINT ["dotnet", "Ruoyu.Study.Homework.Host.dll"]
