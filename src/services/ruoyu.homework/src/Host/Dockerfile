ARG ASPNET_IMAGE=mcr.microsoft.com/dotnet/aspnet:10.0
ARG SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0
FROM ${ASPNET_IMAGE} AS base
WORKDIR /app
EXPOSE 5009

FROM ${SDK_IMAGE} AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY src/services/ruoyu.homework/src/Database/Ruoyu.Study.Homework.Database.csproj src/services/ruoyu.homework/src/Database/
COPY src/services/ruoyu.homework/src/Domain/Ruoyu.Study.Homework.Domain.csproj src/services/ruoyu.homework/src/Domain/
COPY src/services/ruoyu.homework/src/Service/Ruoyu.Study.Homework.Service.csproj src/services/ruoyu.homework/src/Service/
COPY src/services/ruoyu.homework/src/Host/Ruoyu.Study.Homework.Host.csproj src/services/ruoyu.homework/src/Host/
COPY src/ruoyu.common/backend/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj src/ruoyu.common/backend/Ruoyu.Study.Common/
COPY src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared/Ruoyu.Study.Consul.Shared.csproj src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared/

RUN dotnet restore "src/services/ruoyu.homework/src/Host/Ruoyu.Study.Homework.Host.csproj"

COPY src/services/ruoyu.homework/src src/services/ruoyu.homework/src
COPY src/ruoyu.common src/ruoyu.common

RUN dotnet publish "src/services/ruoyu.homework/src/Host/Ruoyu.Study.Homework.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "Ruoyu.Study.Homework.Host.dll"]
