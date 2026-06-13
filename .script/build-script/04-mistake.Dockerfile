FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5006
EXPOSE 5007

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY services/ruoyu.mistake/src/Contract/Ruoyu.Study.Mistake.Contract.csproj services/ruoyu.mistake/src/Contract/
COPY services/ruoyu.mistake/src/Database/Ruoyu.Study.Mistake.Database.csproj services/ruoyu.mistake/src/Database/
COPY services/ruoyu.mistake/src/Domain/Ruoyu.Study.Mistake.Domain.csproj services/ruoyu.mistake/src/Domain/
COPY services/ruoyu.mistake/src/Service/Ruoyu.Study.Mistake.Service.csproj services/ruoyu.mistake/src/Service/
COPY services/ruoyu.mistake/src/Host/Ruoyu.Study.Mistake.Host.csproj services/ruoyu.mistake/src/Host/
COPY services/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj services/ruoyu.common/src/Ruoyu.Study.Common/
COPY services/ruoyu.student/src/Contract/Ruoyu.Study.Student.Contract.csproj services/ruoyu.student/src/Contract/

RUN dotnet restore "services/ruoyu.mistake/src/Host/Ruoyu.Study.Mistake.Host.csproj"

COPY services/ruoyu.mistake/src services/ruoyu.mistake/src
COPY services/ruoyu.common services/ruoyu.common
COPY services/ruoyu.student/src/Contract services/ruoyu.student/src/Contract

RUN dotnet publish "services/ruoyu.mistake/src/Host/Ruoyu.Study.Mistake.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5007/ || exit 1

ENTRYPOINT ["dotnet", "Ruoyu.Study.Mistake.Host.dll"]
