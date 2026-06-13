FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5008
EXPOSE 5009

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY services/ruoyu.homework/src/Contract/Ruoyu.Study.Homework.Contract.csproj services/ruoyu.homework/src/Contract/
COPY services/ruoyu.homework/src/Database/Ruoyu.Study.Homework.Database.csproj services/ruoyu.homework/src/Database/
COPY services/ruoyu.homework/src/Domain/Ruoyu.Study.Homework.Domain.csproj services/ruoyu.homework/src/Domain/
COPY services/ruoyu.homework/src/Service/Ruoyu.Study.Homework.Service.csproj services/ruoyu.homework/src/Service/
COPY services/ruoyu.homework/src/Host/Ruoyu.Study.Homework.Host.csproj services/ruoyu.homework/src/Host/
COPY services/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj services/ruoyu.common/src/Ruoyu.Study.Common/

RUN dotnet restore "services/ruoyu.homework/src/Host/Ruoyu.Study.Homework.Host.csproj"

COPY services/ruoyu.homework/src services/ruoyu.homework/src
COPY services/ruoyu.common services/ruoyu.common

RUN dotnet publish "services/ruoyu.homework/src/Host/Ruoyu.Study.Homework.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5009/ || exit 1

ENTRYPOINT ["dotnet", "Ruoyu.Study.Homework.Host.dll"]
