ARG ASPNET_IMAGE=mcr.microsoft.com/dotnet/aspnet:10.0
ARG SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0
FROM ${ASPNET_IMAGE} AS base
WORKDIR /app
EXPOSE 5005

FROM ${SDK_IMAGE} AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY src/services/ruoyu.student/src/Database/Ruoyu.Study.Student.Database.csproj src/services/ruoyu.student/src/Database/
COPY src/services/ruoyu.student/src/Domain/Ruoyu.Study.Student.Domain.csproj src/services/ruoyu.student/src/Domain/
COPY src/services/ruoyu.student/src/Service/Ruoyu.Study.Student.Service.csproj src/services/ruoyu.student/src/Service/
COPY src/services/ruoyu.student/src/Host/Ruoyu.Study.Student.Host.csproj src/services/ruoyu.student/src/Host/
COPY src/ruoyu.common/backend/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj src/ruoyu.common/backend/Ruoyu.Study.Common/
COPY src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared/Ruoyu.Study.Consul.Shared.csproj src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.Ai.Shared/Ruoyu.Study.Ai.Shared.csproj src/ruoyu.common/backend/Ruoyu.Study.Ai.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.LoginQuotes.Shared/Ruoyu.Study.LoginQuotes.Shared.csproj src/ruoyu.common/backend/Ruoyu.Study.LoginQuotes.Shared/

RUN dotnet restore "src/services/ruoyu.student/src/Host/Ruoyu.Study.Student.Host.csproj"

COPY src/services/ruoyu.student/src src/services/ruoyu.student/src
COPY src/ruoyu.common src/ruoyu.common

RUN dotnet publish "src/services/ruoyu.student/src/Host/Ruoyu.Study.Student.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "Ruoyu.Study.Student.Host.dll"]
