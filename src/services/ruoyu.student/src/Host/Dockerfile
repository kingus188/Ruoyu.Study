FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5005

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY src/services/ruoyu.student/src/Database/Ruoyu.Study.Student.Database.csproj src/services/ruoyu.student/src/Database/
COPY src/services/ruoyu.student/src/Domain/Ruoyu.Study.Student.Domain.csproj src/services/ruoyu.student/src/Domain/
COPY src/services/ruoyu.student/src/Service/Ruoyu.Study.Student.Service.csproj src/services/ruoyu.student/src/Service/
COPY src/services/ruoyu.student/src/Host/Ruoyu.Study.Student.Host.csproj src/services/ruoyu.student/src/Host/
COPY src/services/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj src/services/ruoyu.common/src/Ruoyu.Study.Common/
COPY src/services/ruoyu.common/src/Ruoyu.Study.Consul.Shared/Ruoyu.Study.Consul.Shared.csproj src/services/ruoyu.common/src/Ruoyu.Study.Consul.Shared/

RUN dotnet restore "src/services/ruoyu.student/src/Host/Ruoyu.Study.Student.Host.csproj"

COPY src/services/ruoyu.student/src src/services/ruoyu.student/src
COPY src/services/ruoyu.common src/services/ruoyu.common

RUN dotnet publish "src/services/ruoyu.student/src/Host/Ruoyu.Study.Student.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "Ruoyu.Study.Student.Host.dll"]
